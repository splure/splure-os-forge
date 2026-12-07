# Splure OS Forge

Companion app for Splure OS. Apply performance, privacy and debloat tweaks, install apps with winget, and keep your setup in place after Windows updates.

## Download

Grab `SplureOSForge.exe` from the [latest release](https://github.com/splure/splure-os-forge/releases/latest). It asks for administrator rights because tweaks change system settings.

## Build

Requires Rust (stable) and the Visual Studio C++ Build Tools.

```
cargo build --release
```

The executable is written to `target/release/SplureOSForge.exe`.

Or run `build.cmd`, which also copies the executable into `playbook/`.

## Playbook

`playbook/` holds the files the Splure OS playbook uses to install Forge:

- `Configuration/splure/install-forge.yml`
- `Executables/SplureOSForge/install-forge.ps1` and `SplureOSForge.exe`

Copy both folders into the playbook, or use `SplureOSForge-playbook.zip` from a release. Forge is installed to `Program Files\Splure OS Forge` with a Start menu shortcut and an entry in Installed apps.

## Data

Tweaks, apps and presets are defined in `data/` and compiled into the executable.

| File | Contents |
| --- | --- |
| `tweaks.json` | Tweaks with detect, apply and revert steps |
| `apps.json` | winget packages shown on the Apps page |
| `presets.json` | Tweak sets shown on the Home page |
| `config.json` | Links, update repo and Discord settings |

## Releasing

Bump `version` in `Cargo.toml`, then push a tag:

```
git tag v1.0.2
git push origin v1.0.2
```

GitHub Actions builds `SplureOSForge.exe` and `SplureOSForge-playbook.zip` and attaches both to the release.
