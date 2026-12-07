use std::collections::HashSet;

use super::process::{self, last_line};

const OK_CODES: [i32; 3] = [0, 0x8A15_002Bu32 as i32, 0x8A15_0061u32 as i32];

pub fn winget_available() -> bool {
    process::run("winget", &["--version"]).map_or(false, |r| r.code == 0)
}

pub fn installed_ids() -> Result<HashSet<String>, String> {
    let tmp = std::env::temp_dir().join(format!(
        "splure-winget-{}-{}.json",
        std::process::id(),
        std::time::SystemTime::now()
            .duration_since(std::time::UNIX_EPOCH)
            .map(|d| d.as_millis())
            .unwrap_or(0)
    ));
    let path = tmp.to_string_lossy().to_string();
    let _ = process::run(
        "winget",
        &[
            "export",
            "-o",
            &path,
            "--accept-source-agreements",
            "--disable-interactivity",
        ],
    );
    let text = std::fs::read_to_string(&tmp);
    let _ = std::fs::remove_file(&tmp);
    let text = text.map_err(|e| format!("winget export failed: {e}"))?;
    let doc: serde_json::Value =
        serde_json::from_str(text.trim_start_matches('\u{feff}')).map_err(|e| e.to_string())?;
    let mut ids = HashSet::new();
    for src in doc["Sources"].as_array().into_iter().flatten() {
        for pkg in src["Packages"].as_array().into_iter().flatten() {
            if let Some(id) = pkg["PackageIdentifier"].as_str() {
                ids.insert(id.to_ascii_lowercase());
            }
        }
    }
    Ok(ids)
}

#[derive(Clone, Copy, PartialEq)]
pub enum AppMode {
    Install,
    Uninstall,
    Upgrade,
}

impl AppMode {
    pub fn verb(self) -> &'static str {
        match self {
            AppMode::Install => "install",
            AppMode::Uninstall => "uninstall",
            AppMode::Upgrade => "upgrade",
        }
    }
}

pub fn upgradable(ids: &[String]) -> HashSet<String> {
    let out = process::run(
        "winget",
        &[
            "upgrade",
            "--include-unknown",
            "--accept-source-agreements",
            "--disable-interactivity",
        ],
    )
    .map(|r| r.output.to_ascii_lowercase())
    .unwrap_or_default();
    ids.iter()
        .filter(|id| {
            let id = id.to_ascii_lowercase();
            out.split_whitespace().any(|w| w == id)
        })
        .map(|id| id.to_ascii_lowercase())
        .collect()
}

pub fn windows_version() -> String {
    let key = r"HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion";
    let text = |name: &str| match super::registry::get(key, name) {
        Some(super::registry::RegData::Text(s)) => s,
        _ => String::new(),
    };
    let build: u32 = text("CurrentBuild").parse().unwrap_or(0);
    let name = if build >= 22000 {
        "Windows 11"
    } else if build > 0 {
        "Windows 10"
    } else {
        "Windows"
    };
    let display = text("DisplayVersion");
    if display.is_empty() {
        name.to_string()
    } else {
        format!("{name} {display}")
    }
}

pub fn restart_pc() -> Result<(), String> {
    let r = process::run("shutdown", &["/r", "/t", "5"])?;
    if r.code == 0 {
        Ok(())
    } else {
        Err(r.output)
    }
}

pub fn winget(mode: AppMode, id: &str) -> Result<(), String> {
    let install = mode != AppMode::Uninstall;
    let mut args = vec![mode.verb(), "--id", id, "-e", "--silent"];
    if install {
        args.push("--accept-package-agreements");
    }
    args.extend(["--accept-source-agreements", "--disable-interactivity"]);
    let r = process::run("winget", &args)?;
    if OK_CODES.contains(&r.code) {
        Ok(())
    } else {
        Err(format!("0x{:08X}: {}", r.code as u32, last_line(&r.output)))
    }
}

pub fn create_restore_point() -> Result<(), String> {
    let script = "Set-ItemProperty -Path 'HKLM:\\SOFTWARE\\Microsoft\\Windows NT\\CurrentVersion\\SystemRestore' -Name SystemRestorePointCreationFrequency -Value 0 -Type DWord; \
Enable-ComputerRestore -Drive \"$env:SystemDrive\\\"; \
Checkpoint-Computer -Description 'Splure OS Forge' -RestorePointType MODIFY_SETTINGS";
    let r = process::powershell(script)?;
    if r.code == 0 {
        Ok(())
    } else {
        Err(r.output)
    }
}

pub struct Release {
    pub tag: String,
    pub url: String,
}

fn version(s: &str) -> Vec<u32> {
    let mut v: Vec<u32> = s
        .trim()
        .trim_start_matches(['v', 'V'])
        .split('.')
        .map(|p| p.trim().parse().unwrap_or(0))
        .collect();
    v.resize(3, 0);
    v
}

pub fn is_newer(remote: &str, current: &str) -> bool {
    version(remote) > version(current)
}

pub fn latest_release(repo: &str) -> Result<Release, String> {
    let script = format!(
        "try {{ \
$r = Invoke-RestMethod -Uri 'https://api.github.com/repos/{repo}/releases/latest' -Headers @{{ 'User-Agent' = 'SplureOSForge'; 'Accept' = 'application/vnd.github+json' }} -TimeoutSec 15; \
[pscustomobject]@{{ tag = $r.tag_name; url = $r.html_url }} | ConvertTo-Json -Compress \
}} catch {{ \
$code = 0; if ($_.Exception.Response) {{ $code = [int]$_.Exception.Response.StatusCode }}; \
[pscustomobject]@{{ error = $code }} | ConvertTo-Json -Compress \
}}"
    );
    let r = process::powershell(&script)?;
    let v: serde_json::Value = serde_json::from_str(last_line(&r.output))
        .map_err(|_| "Couldn't reach GitHub.".to_string())?;
    if let Some(code) = v.get("error").and_then(|c| c.as_i64()) {
        return Err(match code {
            404 => "No releases published yet.".to_string(),
            403 | 429 => "GitHub rate limit reached. Try again later.".to_string(),
            0 => "Couldn't reach GitHub. Check your connection.".to_string(),
            c => format!("GitHub returned an error ({c})."),
        });
    }
    let tag = v["tag"].as_str().unwrap_or("").to_string();
    if tag.is_empty() {
        return Err("No releases published yet.".into());
    }
    Ok(Release {
        url: v["url"]
            .as_str()
            .map(str::to_string)
            .unwrap_or_else(|| format!("https://github.com/{repo}/releases")),
        tag,
    })
}

#[cfg(test)]
mod tests {
    #[test]
    fn compares_versions() {
        assert!(super::is_newer("v1.0.2", "1.0.1"));
        assert!(super::is_newer("2.0", "1.9.9"));
        assert!(!super::is_newer("v1.0.1", "1.0.1"));
        assert!(!super::is_newer("1.0", "1.0.1"));
    }
}
