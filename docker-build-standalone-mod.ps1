# Builds the standalone loader and mod in Docker into bin\standalone-mod:
#   bin\standalone-mod\version.dll                     (loader)
#   bin\standalone-mod\mod_zacharyacoon_recent-players_v{version}_{sha256}.dll
# Needs Docker running. No game files needed.
$ErrorActionPreference = 'Stop'

$out = "$PSScriptRoot\bin\standalone-mod"
Remove-Item $out -Recurse -Force -ErrorAction SilentlyContinue
docker build --target standalone-mod --output "type=local,dest=$out" $PSScriptRoot
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
