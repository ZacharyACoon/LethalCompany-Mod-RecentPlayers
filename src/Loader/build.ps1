# Builds the standalone loader into <project>\build\version.dll with the Zig toolchain in <project>\tools\zig.
$ErrorActionPreference = 'Stop'
$root = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
New-Item -ItemType Directory -Force "$root\build" | Out-Null
& "$root\tools\zig\zig.exe" cc -target x86_64-windows-gnu -shared -O2 -s `
    -o "$root\build\version.dll" "$PSScriptRoot\version.c" "$PSScriptRoot\version.def"
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
Remove-Item -ErrorAction SilentlyContinue "$root\build\version.lib", "$root\build\version.pdb"
Write-Host "Built $root\build\version.dll"
