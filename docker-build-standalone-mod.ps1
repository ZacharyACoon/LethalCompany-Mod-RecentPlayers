# Builds the standalone loader and mod in Docker into build\standalone:
#   build\standalone\version.dll                     (loader)
#   build\standalone\mod_zacharyacoon_recent-players_v{version}_{sha256}.dll
# Needs Docker running. No game files needed.
$ErrorActionPreference = 'Stop'

$out = "$PSScriptRoot\build\standalone"
Remove-Item $out -Recurse -Force -ErrorAction SilentlyContinue
# -dev version when there are uncommitted changes (checked here: inside Docker the copied files can look changed).
$dirty = if (git -C $PSScriptRoot status --porcelain) { 'true' } else { 'false' }
docker build --build-arg GIT_DIRTY=$dirty --target standalone-mod --output "type=local,dest=$out" $PSScriptRoot
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
