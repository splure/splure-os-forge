use std::collections::HashSet;

use super::process::{self, last_line};

const OK_CODES: [i32; 3] = [0, 0x8A15_002Bu32 as i32, 0x8A15_0061u32 as i32];

#[cfg(windows)]
pub fn save_setup(json: &str) -> Result<Option<String>, String> {
    let Some(path) = rfd::FileDialog::new()
        .set_title("Export setup")
        .add_filter("Splure setup", &["splure"])
        .set_file_name("my-setup.splure")
        .save_file()
    else {
        return Ok(None);
    };
    std::fs::write(&path, json).map_err(|e| e.to_string())?;
    Ok(Some(path.display().to_string()))
}

#[cfg(windows)]
pub fn load_setup() -> Result<Option<String>, String> {
    let Some(path) = rfd::FileDialog::new()
        .set_title("Import setup")
        .add_filter("Splure setup", &["splure", "json"])
        .pick_file()
    else {
        return Ok(None);
    };
    std::fs::read_to_string(&path)
        .map(Some)
        .map_err(|e| e.to_string())
}

#[cfg(not(windows))]
pub fn save_setup(_: &str) -> Result<Option<String>, String> {
    Err("Only available on Windows.".into())
}

#[cfg(not(windows))]
pub fn load_setup() -> Result<Option<String>, String> {
    Err("Only available on Windows.".into())
}

pub fn tamper_on() -> bool {
    matches!(
        super::registry::get(
            "HKLM\\SOFTWARE\\Microsoft\\Windows Defender\\Features",
            "TamperProtection",
        ),
        Some(super::registry::RegData::Dword(d)) if d & 1 == 1
    )
}

pub fn open_tamper_settings() {
    #[cfg(windows)]
    {
        use std::os::windows::process::CommandExt;
        let _ = std::process::Command::new("explorer.exe")
            .arg("windowsdefender://threatsettings")
            .creation_flags(0x0800_0000)
            .spawn();
    }
}

pub fn online() -> bool {
    use std::net::{TcpStream, ToSocketAddrs};
    use std::time::Duration;
    ["cdn.winget.microsoft.com:443", "www.msftconnecttest.com:80"]
        .iter()
        .any(|host| {
            host.to_socket_addrs().is_ok_and(|mut addrs| {
                addrs.any(|a| TcpStream::connect_timeout(&a, Duration::from_secs(3)).is_ok())
            })
        })
}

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
    pub asset: Option<String>,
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
$a = $r.assets | Where-Object {{ $_.name -eq 'SplureOSForge.exe' }} | Select-Object -First 1; \
[pscustomobject]@{{ tag = $r.tag_name; url = $r.html_url; asset = $a.browser_download_url }} | ConvertTo-Json -Compress \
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
        asset: v["asset"]
            .as_str()
            .filter(|s| !s.is_empty())
            .map(str::to_string),
        tag,
    })
}

pub fn self_update(asset: &str) -> Result<(), String> {
    let exe = std::env::current_exe().map_err(|e| e.to_string())?;
    let dir = exe.parent().ok_or("Can't find the app folder.")?;
    let new = dir.join("SplureOSForge.new.exe");
    let old = dir.join("SplureOSForge.old.exe");
    let q = |s: &str| s.replace('\'', "''");
    let script = format!(
        "$ProgressPreference = 'SilentlyContinue'; [Net.ServicePointManager]::SecurityProtocol = 'Tls12'; \
Invoke-WebRequest -Uri '{}' -OutFile '{}' -UseBasicParsing -TimeoutSec 180",
        q(asset),
        q(&new.display().to_string())
    );
    let r = process::powershell(&script)?;
    let bytes = std::fs::read(&new).map_err(|_| {
        if r.code != 0 {
            "Download failed. Check your connection.".to_string()
        } else {
            "Download failed.".to_string()
        }
    })?;
    if bytes.len() < 1_000_000 || !bytes.starts_with(b"MZ") {
        let _ = std::fs::remove_file(&new);
        return Err("The download wasn't a valid app file.".into());
    }
    let _ = std::fs::remove_file(&old);
    std::fs::rename(&exe, &old).map_err(|e| format!("Couldn't replace the app: {e}"))?;
    if let Err(e) = std::fs::rename(&new, &exe) {
        let _ = std::fs::rename(&old, &exe);
        return Err(format!("Couldn't replace the app: {e}"));
    }
    std::process::Command::new(&exe)
        .spawn()
        .map_err(|e| format!("Updated, but couldn't restart: {e}"))?;
    Ok(())
}

pub fn cleanup_update() {
    if let Some(dir) = std::env::current_exe()
        .ok()
        .and_then(|e| e.parent().map(|d| d.to_path_buf()))
    {
        let _ = std::fs::remove_file(dir.join("SplureOSForge.old.exe"));
        let _ = std::fs::remove_file(dir.join("SplureOSForge.new.exe"));
    }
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
