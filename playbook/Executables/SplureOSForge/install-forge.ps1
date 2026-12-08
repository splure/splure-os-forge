$ErrorActionPreference = 'Stop'

$src = Join-Path $PSScriptRoot 'SplureOSForge.exe'
$dst = Join-Path $env:ProgramFiles 'Splure OS Forge'
$exe = Join-Path $dst 'SplureOSForge.exe'

New-Item $dst -ItemType Directory -Force | Out-Null
Copy-Item $src $exe -Force

$shell = New-Object -ComObject WScript.Shell
$lnk = $shell.CreateShortcut((Join-Path $env:ProgramData 'Microsoft\Windows\Start Menu\Programs\Splure OS Forge.lnk'))
$lnk.TargetPath = $exe
$lnk.WorkingDirectory = $dst
$lnk.Description = 'Splure OS Forge'
$lnk.Save()

$version = (Get-Item $exe).VersionInfo.ProductVersion
$key = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\SplureOSForge'
New-Item $key -Force | Out-Null
Set-ItemProperty $key DisplayName 'Splure OS Forge'
Set-ItemProperty $key DisplayVersion $version
Set-ItemProperty $key Publisher 'Splure'
Set-ItemProperty $key DisplayIcon $exe
Set-ItemProperty $key InstallLocation $dst
Set-ItemProperty $key UninstallString "powershell.exe -NoProfile -ExecutionPolicy Bypass -Command `"Remove-Item -LiteralPath '$dst' -Recurse -Force; Remove-Item -LiteralPath '$($lnk.FullName)' -Force; Remove-Item -LiteralPath '$key' -Force`""
Set-ItemProperty $key NoModify 1 -Type DWord
Set-ItemProperty $key NoRepair 1 -Type DWord
