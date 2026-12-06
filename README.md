# Lethal Company - Recent Players Mod

## Authors

* Zachary A. Coon
* Anthropic Claude

Credit to `karmaisacat` for dll disassembly, previous mod knowledge, preventing me getting stuck, and help testing!

## Description

Adds a simple interface to recall recent players the player has encountered.

## Features

* Keep a list of the last 10 other players encountered.
* Esc menu entry "Recent players"
* "Recent players" menu listing recent players, linking to steam profiles.
* Refined to strictly follow existing Lethal Company styles cleanly.
* Supports the currently most common mod loader, BepInEx
* Supports being built as a standalone mod with loader, but that may end up conflicting with other mods.
* Overrides modded server check, as it is a Meta Quality of Life mod that does not change game play.

## Screenshots
<img src="./docs/mod-menu1.jpg" alt="Escape Menu Entry" width="50%">
<img src="./docs/mod-menu2.jpg" alt="Escape Menu Entry" width="50%">

## Dependencies

Just needs docker or .net sdk 11 installed.

## Build Instructions

The mod version is set in the `VERSION` file. It's used in the DLL file name and the in-game menu.
* **BepInEx** (default, preferred) 

  Run the build-bepinex .ps1 script, make sure the dll is copied into the correct Lethal Company game directory, usually like: `C:\Program Files (x86)\Steam\steamapps\common\Lethal Company\BepInEx\plugins\zacharyacoon_recent-players_v{version}_{sha256}.dll`.

* **Standalone** (backup, no bepinex needed)

  Run the build-standalone .ps1 script, make sure the `version.dll` and dll is copied into the correct Lethal Company game directory, usually like: `C:\Program Files (x86)\Steam\steamapps\common\Lethal Company\zacharyacoon_recent-players_v{version}_{sha256}.dll`, next to `version.dll`.

  Should work alongside BepInEx and stack with other mods.
