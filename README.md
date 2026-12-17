# BA Skirmish Save

By Jalfrez Factory.

Save and load **solo Skirmish games against AI** in Broken Arrow.

The game's own save system (added in 1.5.0) only works in the campaign and single-player scenarios. Skirmish runs through a game server even when you play alone, so the Save button is hidden. This mod starts a solo Skirmish **locally on your PC** using a launch path that already exists in the game. The game's own **Esc → Saves** menu then works as it does in the campaign.

Version 1.0.0. **Game version: 1.5.x** (tested on 1.5.0.1, with MelonLoader 0.7.3). Does not work on versions before 1.5.0, which have no save system.

## Download

**[Download the latest version](https://github.com/Finplayer/BASkirmishSave/releases/latest)**: get `BASkirmishSave-<version>.zip` under Assets. Read the anti-cheat section below before installing.

## Important: anti-cheat

- **Start the game with Steam's "anticheat off" launch option** (Steam → Play → anticheat off). The mod does not work with EasyAntiCheat, and EAC will not start while MelonLoader is installed.
- **Never start the game with anti-cheat on while MelonLoader is installed.** Remove MelonLoader first (see Uninstall). Otherwise you risk an anti-cheat ban.
- The mod is for **solo play against AI only**. It never sends a modded match to the game servers. If the local start fails, Start is blocked rather than falling back to an online match.

## Install

1. Install [MelonLoader](https://github.com/LavaGang/MelonLoader/releases) 0.7.3 into the Broken Arrow folder.
2. Copy `BASkirmishSave.dll` into `Broken Arrow\Mods\`.
3. Start with Steam → Play → **anticheat off**. The first start takes a few minutes while MelonLoader sets itself up.

## Use

1. Play → Skirmish → set up the lobby with you as the **only human player** (AI in the other slots).
2. Press **Launch**. The battle starts locally on your PC with the deck you picked in the lobby, and the game leaves the online lobby.
3. Save with **Esc → Saves**.
4. To load, either:
   - **From the lobby:** open a Skirmish lobby (any map), press **LOAD SAVE** next to Leave Lobby and click a save. The save's own map is loaded.
   - **In a running battle:** Esc → Saves → Load.

   Set the lobby difficulty to the same level as when you saved.

Saves are stored with the game's own saves in `%USERPROFILE%\AppData\LocalLow\SteelBalalaikaStudio\BrokenArrow\Saves\`.

## Limitations

- Solo only: the lobby must contain exactly one human player.
- The AI probably plays with its country's default deck, not the AI deck picked in the lobby.
- Saves made before mod version 1.0.0 may contain the game's demo deck (99 of every card).
- A game update can break the mod. Saves from an older game version still load (the game shows a version warning), but may behave differently.

## Uninstall

Delete `version.dll`, the folders `MelonLoader`, `Plugins`, `UserData` and `UserLibs`, and `Mods\BASkirmishSave.dll` from the Broken Arrow folder (keep the game's own `Mods\Scenarios` folder). After that you can play online with anti-cheat on again.

## Building from source

Needs the .NET SDK (6 or newer). Start the game once with MelonLoader installed so that it creates `MelonLoader\Il2CppAssemblies`, then run:

```
dotnet build -c Release -p:GameDir="C:\Path\To\broken_arrow"
```

The result is `bin\Release\BASkirmishSave.dll`. The repository contains no game files; the references are read from your own game folder.

## License

MIT, see `LICENSE`.

## Disclaimer

Unofficial fan mod, not affiliated with or endorsed by Steel Balalaika or Slitherine. Use at your own risk.
