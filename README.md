# Mass Effect: Andromeda Save Editor — PS4 edition (modified build)

> **This is a modified version of [Gibbed's Mass Effect: Andromeda save editor](https://github.com/gibbed/Gibbed.MassEffectAndromeda)** (version 1.0.26, © 2017 Rick Gibbed, zlib license).
> It is **not** the original and is not made or supported by Gibbed. Please don't report problems with this build to him.

**Status: beta.** Tested only on game version **1.10**, save version **22**, single-player saves.

## What it adds

- **Open and save decrypted PS4 saves** directly (the `DATA` file exported by Save Wizard). No manual conversion step. Both checksums are validated on load, and the written file is read back and validated before the editor reports success. PC saves still work as before.
- **Real level and skill points.** The original Squad tab edited a display copy the game ignores. This build edits the values the game actually reads (the party member's progression data) and keeps the display copy in sync.
- **Add items** to Ryder's inventory from the game's own item list.
- **Change weapon/armor rank.** Weapons and armor that come in ranks (I–X) get a Rank dropdown. Mods, augmentations and the item itself are kept.

### New since the first beta

Only adding items has been tested in the game so far.

- **Faces:** export, import, or copy a whole face from another PC or PS4 save.
- **Add items:** categories, search, rank dropdown and presets. Plot items (except the Remnant Decryption Key), research, powers and multiplayer items aren't offered.
- **Your items:** the same list as Add items, with one row per item and its ranks. Change amounts and ranks in the row, or open it to see every copy. Armor shows its slot, and ranks have colors. With your own PC game, items can also show the game's rarity and where their technology comes from.
- **Safety:** automatic backups with restore, undo and redo, a review of all changes before saving, and a badge that shows whether the save is valid.
- **Risk levels:** every edit is marked low, medium or high. High-risk edits need the Advanced switch.
- **Difficulty (PC only):** changes it in the game's settings file, with a backup. It may affect the Unwavering trophy.
- **Compare saves**, **recipes** (reuse your edits on another save), **Ctrl+K** search, a dark theme, and optional item pictures read from your own game.

![Home](docs/screenshots/home.png)
![Your items](docs/screenshots/your_items.png)
![Add items](docs/screenshots/add_items.png)
![Faces](docs/screenshots/faces.png)
![Difficulty](docs/screenshots/difficulty.png)
![Dark theme](docs/screenshots/dark.png)

## Requirements

- Windows 10 or 11 (.NET Framework 4.8, built into Windows).
- **Save Wizard for PS4 MAX** (or another tool that can decrypt and re-encrypt PS4 saves, with Advanced Mode). This editor only works on **decrypted** saves; it cannot decrypt or encrypt anything itself.
- A PS4 Mass Effect: Andromeda save, game version 1.10.

## How to use it

1. **Back up your save first** (copy it to USB in the PS4's Saved Data Management, and keep a copy of the Save Wizard export).
2. In **Save Wizard**, select the Mass Effect: Andromeda save, open **Advanced Mode**, and **export the decrypted `DATA` file** to your PC.
3. Unzip the release and run `Gibbed.MassEffectAndromeda.SaveEdit.exe`. Keep all files from the zip in the same folder.
4. Click **Open** and pick the exported `DATA` file (choose the *PS4 Save Wizard DATA* file type if it isn't listed). The editor detects PS4 saves automatically.
5. Make your edits:
   - **Squad** tab: Level and Skill Points (real values).
   - **Inventory** tab: change quantities, use the **Add items** page, or pick a new **Rank** for a weapon or armor piece.
6. Click **Save**, check the list of changes, choose the *PS4 Save Wizard DATA* file type, and save to a **new** file. Don't overwrite your export.
7. If needed, rename the saved file to `DATA`. In **Save Wizard Advanced Mode**, **import** it back into the same save, then copy the save to your PS4.
8. Load the save in-game and check it before playing on. If anything is wrong, restore your backup.

## Warnings

- **Back up first.** Always. Keep the original export and the PS4 backup until you've checked the edited save in-game.
- **Never edit Plot.** Changing plot flags can break quests and story progression permanently.
- **Plot items and research** are not offered for adding, because they can confuse quests and the research screen.
- **Single-player only.** Don't use this on anything connected to multiplayer.
- **Beta.** Tested only on game 1.10 / save version 22, on a few saves. Other versions may not load or may break.
- Opening a save and saving it without changes gives back exactly the same file. Versions up to `v1.0.0-ps4-beta` did not: they dropped empty mod slots on weapons and armor, which could move a mod to another slot.

## Building from source

Needs Visual Studio 2022 or Build Tools 2022 with the ".NET desktop development" workload, and the `projects/Gibbed.IO` git submodule (`git submodule update --init`).

```
msbuild projects\Gibbed.MassEffectAndromeda.SaveEdit\Gibbed.MassEffectAndromeda.SaveEdit.csproj -t:restore -p:RestorePackagesConfig=true -p:SolutionDir=<repo>\
msbuild projects\Gibbed.MassEffectAndromeda.SaveEdit\Gibbed.MassEffectAndromeda.SaveEdit.csproj -p:Configuration=Release -p:TargetFrameworkVersion=v4.8 -p:TargetFrameworkProfile= -p:SolutionDir=<repo>\
```

The projects target .NET Framework 4.0; building against 4.8 (as above) avoids needing the old 4.0 targeting pack.

`tests/Ps4Tests/Program.cs` is a small console program used to test the PS4 round trip, progression edits, item adding and rank changes without the GUI.

Format notes for the PS4 save container and the progression data are in [docs/PS4_FORMAT.md](docs/PS4_FORMAT.md).

## Credits and license

- Original editor: **Rick Gibbed** — https://github.com/gibbed/Gibbed.MassEffectAndromeda — please support his work.
- This build modifies his source under the zlib license. The original `LICENSE.txt` is kept unchanged. Changed files are marked `MODIFIED` in comments, and the app's title and About tab say it is a modified version.
- Some icons by [Yusuke Kamiyamane](https://p.yusukekamiyamane.com/), licensed under [CC BY 3.0](https://creativecommons.org/licenses/by/3.0/).
- Libraries: Caliburn.Micro, Newtonsoft.Json, Extended WPF Toolkit 3.2.0 and System.Windows.Interactivity; the item picture tool also uses NLog, YamlDotNet and Zstandard. Their licenses are in [THIRD_PARTY_NOTICES.txt](THIRD_PARTY_NOTICES.txt), which must stay with every copy of the editor.
