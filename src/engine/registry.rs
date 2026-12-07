use serde_json::Value;

#[derive(Debug, PartialEq)]
pub enum RegData {
    Dword(u32),
    Qword(u64),
    Text(String),
    Other,
}

fn parse_num(v: &Value) -> Result<u64, String> {
    match v {
        Value::Number(n) => n
            .as_u64()
            .or_else(|| n.as_i64().map(|i| i as u64))
            .ok_or_else(|| format!("bad number {n}")),
        Value::String(s) => {
            let s = s.trim();
            if let Some(hex) = s.strip_prefix("0x").or_else(|| s.strip_prefix("0X")) {
                u64::from_str_radix(hex, 16).map_err(|e| e.to_string())
            } else if s.starts_with('-') {
                s.parse::<i64>()
                    .map(|i| i as u64)
                    .map_err(|e| e.to_string())
            } else {
                s.parse::<u64>().map_err(|e| e.to_string())
            }
        }
        other => Err(format!("bad value {other}")),
    }
}

fn as_text(v: &Value) -> String {
    match v {
        Value::String(s) => s.clone(),
        other => other.to_string(),
    }
}

pub fn matches(actual: Option<RegData>, expected: &Value) -> bool {
    match actual {
        Some(RegData::Dword(d)) => parse_num(expected).map_or(false, |e| d == e as u32),
        Some(RegData::Qword(q)) => parse_num(expected).map_or(false, |e| q == e),
        Some(RegData::Text(s)) => s.eq_ignore_ascii_case(&as_text(expected)),
        _ => false,
    }
}

#[cfg(windows)]
mod imp {
    use super::{as_text, parse_num, RegData};
    use serde_json::Value;
    use winreg::enums::*;
    use winreg::{RegKey, RegValue};

    fn split(path: &str) -> Result<(RegKey, &str), String> {
        let (hive, sub) = path.split_once('\\').unwrap_or((path, ""));
        let root = match hive.to_ascii_uppercase().as_str() {
            "HKLM" | "HKEY_LOCAL_MACHINE" => HKEY_LOCAL_MACHINE,
            "HKCU" | "HKEY_CURRENT_USER" => HKEY_CURRENT_USER,
            "HKCR" | "HKEY_CLASSES_ROOT" => HKEY_CLASSES_ROOT,
            "HKU" | "HKEY_USERS" => HKEY_USERS,
            _ => return Err(format!("Unknown registry hive in '{path}'")),
        };
        Ok((RegKey::predef(root), sub))
    }

    fn open(path: &str, write: bool) -> Option<RegKey> {
        let (root, sub) = split(path).ok()?;
        let access = if write { KEY_ALL_ACCESS } else { KEY_READ };
        root.open_subkey_with_flags(sub, access | KEY_WOW64_64KEY)
            .ok()
    }

    pub fn key_exists(path: &str) -> bool {
        open(path, false).is_some()
    }

    pub fn get(path: &str, name: &str) -> Option<RegData> {
        let key = open(path, false)?;
        let raw = key.get_raw_value(name).ok()?;
        let b = &raw.bytes;
        Some(match raw.vtype {
            REG_DWORD if b.len() >= 4 => {
                RegData::Dword(u32::from_le_bytes([b[0], b[1], b[2], b[3]]))
            }
            REG_QWORD if b.len() >= 8 => RegData::Qword(u64::from_le_bytes([
                b[0], b[1], b[2], b[3], b[4], b[5], b[6], b[7],
            ])),
            REG_SZ | REG_EXPAND_SZ => {
                let units: Vec<u16> = b
                    .chunks_exact(2)
                    .map(|c| u16::from_le_bytes([c[0], c[1]]))
                    .collect();
                RegData::Text(
                    String::from_utf16_lossy(&units)
                        .trim_end_matches('\0')
                        .to_string(),
                )
            }
            _ => RegData::Other,
        })
    }

    pub fn set(path: &str, name: &str, kind: &str, value: &Value) -> Result<(), String> {
        let (root, sub) = split(path)?;
        let (key, _) = root
            .create_subkey_with_flags(sub, KEY_ALL_ACCESS | KEY_WOW64_64KEY)
            .map_err(|e| format!("{path}: {e}"))?;
        let r = match kind.to_ascii_lowercase().as_str() {
            "dword" => key.set_value(name, &(parse_num(value)? as u32)),
            "qword" => key.set_value(name, &parse_num(value)?),
            "string" => key.set_value(name, &as_text(value)),
            "expandstring" => {
                let mut bytes: Vec<u8> = as_text(value)
                    .encode_utf16()
                    .flat_map(|u| u.to_le_bytes())
                    .collect();
                bytes.extend_from_slice(&[0, 0]);
                key.set_raw_value(
                    name,
                    &RegValue {
                        bytes,
                        vtype: REG_EXPAND_SZ,
                    },
                )
            }
            other => return Err(format!("Unsupported registry kind '{other}'")),
        };
        r.map_err(|e| format!("{path}\\{name}: {e}"))
    }

    pub fn delete_value(path: &str, name: &str) -> Result<(), String> {
        match open(path, true) {
            Some(k) => match k.delete_value(name) {
                Err(e) if e.kind() != std::io::ErrorKind::NotFound => Err(e.to_string()),
                _ => Ok(()),
            },
            None => Ok(()),
        }
    }

    pub fn delete_key(path: &str) -> Result<(), String> {
        let (root, sub) = split(path)?;
        match root.delete_subkey_all(sub) {
            Err(e) if e.kind() != std::io::ErrorKind::NotFound => Err(e.to_string()),
            _ => Ok(()),
        }
    }
}

#[cfg(not(windows))]
mod imp {
    use super::RegData;
    use serde_json::Value;

    pub fn key_exists(_: &str) -> bool {
        false
    }
    pub fn get(_: &str, _: &str) -> Option<RegData> {
        None
    }
    pub fn set(_: &str, _: &str, _: &str, _: &Value) -> Result<(), String> {
        Err("registry is only available on Windows".into())
    }
    pub fn delete_value(_: &str, _: &str) -> Result<(), String> {
        Err("registry is only available on Windows".into())
    }
    pub fn delete_key(_: &str) -> Result<(), String> {
        Err("registry is only available on Windows".into())
    }
}

pub use imp::{delete_key, delete_value, get, key_exists, set};
