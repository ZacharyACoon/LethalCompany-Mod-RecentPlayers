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
* Marked vanilla-compatible, as it is a Meta Quality of Life mod that does not change game play: with the Vanilla Compatible mod, lobbies stay labeled unmodded when every loaded mod is vanilla-compatible (BepInEx build).

## Screenshots
<img src="./docs/mod-menu1.jpg" alt="Escape Menu Entry" width="50%">
<img src="./docs/mod-menu2.jpg" alt="Recent Players Menu Example" width="50%">

## Dependencies

Just needs docker or .net sdk 11 installed.

## Build Instructions

The mod version comes from git tags: a commit tagged `v1.2.3` builds as 1.2.3, later commits as 1.2.4-dev. It's used in the DLL file name and the in-game menu. Pushing a `v1.2.3` tag to GitHub publishes a release with both DLLs.
* **BepInEx** (default, preferred) 

  Run the build-bepinex .ps1 script, make sure the dll is copied into the correct Lethal Company game directory, usually like: `C:\Program Files (x86)\Steam\steamapps\common\Lethal Company\BepInEx\plugins\mod_zacharyacoon_recent-players_v{version}_{sha256}.dll`.

* **Standalone** (backup, no bepinex needed)

  Run the build-standalone .ps1 script, make sure the `version.dll` and dll is copied into the correct Lethal Company game directory, usually like: `C:\Program Files (x86)\Steam\steamapps\common\Lethal Company\mod_zacharyacoon_recent-players_v{version}_{sha256}.dll`, next to `version.dll`.

  Should work alongside BepInEx and stack with other mods.

## Vanilla Compatible

This mod uses my other mod [Vanilla Compatible](https://github.com/ZacharyACoon/LethalCompany-Mod-VanillaCompatible) to keep a server apeparing unmodded as long as mods are not game changing.
