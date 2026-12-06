# Builds the standalone loader and mod with docker-build-standalone-mod.ps1, then installs them into the game folder:
#   <game>\version.dll                                            (loader)
#   <game>\mod_zacharyacoon_recent-players_v{version}_{sha256}.dll    (mod)
# Your recent players history (<game>\mod_zacharyacoon_recent-players.json) is kept. On first run the mod
# imports history from the old <game>\zacharyacoon_recent-players folder if there is one.
# Needs Docker running. Close the game first.
# Other install folder: .\docker-build-standalone-mod-and-install.ps1 -GameDir "D:\Games\Lethal Company"
param([string]$GameDir = 'C:\Program Files (x86)\Steam\steamapps\common\Lethal Company')
$ErrorActionPreference = 'Stop'

if (Get-Process 'Lethal Company' -ErrorAction SilentlyContinue) { throw 'Close Lethal Company first.' }
if (-not (Test-Path "$GameDir\Lethal Company.exe")) { throw "Lethal Company.exe not found in $GameDir" }
$gameLoader = "$GameDir\version.dll"
if ((Test-Path $gameLoader) -and -not [IO.File]::ReadAllText($gameLoader).Contains('RecentPlayers.Standalone')) {
    throw "$gameLoader exists and isn't this mod's loader; not replacing it."
}

& "$PSScriptRoot\docker-build-standalone-mod.ps1"
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

# Replace any earlier build, including one in the old subfolder (its history file is left for import).
Remove-Item "$GameDir\mod_zacharyacoon_recent-players_v*.dll", "$GameDir\zacharyacoon_recent-players_v*.dll", "$GameDir\zacharyacoon_recent-players\zacharyacoon_recent-players_v*.dll" -Force -ErrorAction SilentlyContinue
$out = "$PSScriptRoot\bin\standalone-mod"
Copy-Item "$out\mod_zacharyacoon_recent-players_v*.dll" $GameDir
Copy-Item "$out\version.dll" $gameLoader -Force
Get-ChildItem $gameLoader, "$GameDir\mod_zacharyacoon_recent-players_v*.dll" | ForEach-Object { "Installed $($_.FullName)" }
