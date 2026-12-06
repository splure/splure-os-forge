# Splure OS Forge

_Formerly Splure Toolkit._

Post-install companion app for Splure OS, (C# / WPF, .NET 8).

| Page | What it does |
|---|---|
| Tweaks | Power, input, network, gaming, services, privacy toggles |
| Debloat | Copilot, Recall, Widgets, Edge, OneDrive, preinstalled Store apps |
| Customize | Dark mode, taskbar, Explorer, context menu |
| Apps | winget installer: pick apps, install/uninstall silently |
| Maintenance | Update check (GitHub releases), reapply Splure defaults, restore point, restart Explorer |

Every switch reads the **real** system state when the page opens, so it's always accurate, even after a Windows update undoes something.

## Build

1. Install the .NET 8 SDK once: `winget install Microsoft.DotNet.SDK.8`
2. Run `build.cmd`
3. Output: `publish\SplureOSForge.exe` + `publish\Data\` (keep them together)

For quick testing: `dotnet run` (accept the UAC prompt).

## Adding or changing tweaks without recompiling

Everything lives in `Data\tweaks.json` (and `apps.json`).

```json
{
  "id": "unique-id",
  "name": "Shown in the list",
  "description": "One line under the name",
  "category": "Tweaks | Debloat | Customization",
  "group": "Section header",
  "default": true,
  "canRevert": true,
  "requiresRestart": false,
  "restartExplorer": false,
  "warning": "optional: shown and confirmed before applying",
  "detect": [ ...rules, ALL must match for the switch to show ON... ],
  "apply":  [ ...actions... ],
  "revert": [ ...actions... ]
}
```

**Actions**

| type | fields |
|---|---|
| `registry` | `path` (HKLM\..., HKCU\...), `name` ("" = default value), `kind` (DWord, QWord, String, ExpandString), `value` (number, "0xffffffff", or string) |
| `registryDelete` | `path`, `name` |
| `registryDeleteKey` | `path` |
| `service` | `name`, `start` (2 auto, 3 manual, 4 disabled) |
| `cmd` | `command` |
| `powershell` | `command` (fails the toggle on non-zero exit) |

**Detect rules**: `registry` (path/name/value), `registryMissing`, `registryKeyExists`, `registryKeyMissing`, `service` (name/start), `fileExists`, `fileMissing` (env vars like `%LOCALAPPDATA%` work), `powershell` (last output line must be `True`).

> Ultimate Performance detection matches the GUID `99999999-9999-9999-9999-999999999999` (what the toolkit creates) or the stock `e9a42b02-...`. If the playbook duplicates the plan with a different GUID, put that GUID in the detect rule of `power-ultimate`.

## Turning Defender back on

`defender-on` (Tweaks -> Security) undoes the playbook's **Disable Defender** option. Admin isn't enough for Defender's keys and services, so it runs `Data\Scripts\enable-defender.ps1` as TrustedInstaller through `Data\Tools\MinSudo.exe` (both ship inside `Data\`). Log: `C:\ProgramData\AME\Logs\DefenderON.log`. One-way and not a default, so "Reapply Splure defaults" never touches it.

## Updates

Set `"updateRepo": "owner/repo"` in `Data\config.json`, then publish GitHub releases tagged like `v1.1.0`. Bump `<Version>` in `SplureOSForge.csproj` to match.

## Shipping it in the playbook

1. Build, then copy everything in `publish\` into your playbook at `Executables\SplureToolkit\app\`
2. Copy `playbook-integration\Executables\SplureToolkit\install-toolkit.ps1` -> `Executables\SplureToolkit\`
3. Copy `playbook-integration\Configuration\splure\install-toolkit.yml` -> `Configuration\splure\`
4. Call it from your main task file (wherever the Revision Tool install used to run):
   ```yaml
   - !task: {path: 'splure\install-toolkit.yml'}
   ```

Installs to `C:\Program Files\Splure OS Forge` with a Start menu shortcut.

## Rebrand

Accent colour: `AccentColor` in `App.xaml`. Name in the sidebar: `brandName` in `Data\config.json`.
