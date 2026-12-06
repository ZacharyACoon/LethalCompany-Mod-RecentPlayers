# Builds the BepInEx mod in Docker into build\bepinex:
#   build\bepinex\mod_zacharyacoon_recent-players_v{version}_{sha256}.dll
# Needs Docker running. No game files needed.
$ErrorActionPreference = 'Stop'

$out = "$PSScriptRoot\build\bepinex"
Remove-Item $out -Recurse -Force -ErrorAction SilentlyContinue
docker build --target bepinex-mod --output "type=local,dest=$out" $PSScriptRoot
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
