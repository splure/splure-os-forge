$ErrorActionPreference = 'Stop'

$src = Join-Path $PSScriptRoot 'app'
$dst = Join-Path $env:ProgramFiles 'Splure OS Forge'

New-Item $dst -ItemType Directory -Force | Out-Null
Copy-Item (Join-Path $src '*') $dst -Recurse -Force

$lnk = Join-Path $env:ProgramData 'Microsoft\Windows\Start Menu\Programs\Splure OS Forge.lnk'
$shell = New-Object -ComObject WScript.Shell
$s = $shell.CreateShortcut($lnk)
$s.TargetPath = Join-Path $dst 'SplureOSForge.exe'
$s.WorkingDirectory = $dst
$s.Description = 'Splure OS Forge'
$s.Save()
