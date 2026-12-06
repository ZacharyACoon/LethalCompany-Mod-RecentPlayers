# Builds the BepInEx mod in Docker into bin\bepinex-mod:
#   bin\bepinex-mod\mod_zacharyacoon_recent-players_v{version}_{sha256}.dll
# Needs Docker running. No game files needed.
$ErrorActionPreference = 'Stop'

$out = "$PSScriptRoot\bin\bepinex-mod"
Remove-Item $out -Recurse -Force -ErrorAction SilentlyContinue
docker build --target bepinex-mod --output "type=local,dest=$out" $PSScriptRoot
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
