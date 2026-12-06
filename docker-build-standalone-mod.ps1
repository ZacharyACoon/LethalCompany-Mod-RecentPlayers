# Builds the standalone loader and mod in Docker into bin\standalone:
#   bin\standalone\version.dll                     (loader)
#   bin\standalone\mod_zacharyacoon_recent-players_v{version}_{sha256}.dll
# Needs Docker running. No game files needed.
$ErrorActionPreference = 'Stop'

$out = "$PSScriptRoot\bin\standalone"
Remove-Item $out -Recurse -Force -ErrorAction SilentlyContinue
docker build --target standalone-mod --output "type=local,dest=$out" $PSScriptRoot
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
