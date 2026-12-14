# Mass Effect: Andromeda Save Editor — PS4 edition (modified build)

> **This is a modified version of [Gibbed's Mass Effect: Andromeda save editor](https://github.com/gibbed/Gibbed.MassEffectAndromeda)** (version 1.0.26, © 2017 Rick Gibbed, zlib license).
> It is **not** the original and is not made or supported by Gibbed. Please don't report problems with this build to him.

**Status: beta.** Tested only on game version **1.10**, save version **22**, single-player saves.

## What it adds

- **Open and save decrypted PS4 saves** directly (the `DATA` file exported by Save Wizard). No manual conversion step. Both checksums are validated on load, and the written file is read back and validated before the editor reports success. PC saves still work as before.
- **Real level and skill points.** The original Squad tab edited a display copy the game ignores. This build edits the values the game actually reads (the party member's progression data) and keeps the display copy in sync.
- **Add items.** Search the game's item list and add an item to Ryder's inventory. Plot items are not offered (except the Remnant Decryption Key).
- **Change weapon/armor rank.** Weapons and armor that come in ranks (I–X) get a Rank dropdown. Mods, augmentations and the item itself are kept.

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
   - **Inventory** tab: change quantities, use **Add item** at the top, or pick a new **Rank** for a weapon or armor piece.
6. Click **Save**, choose the *PS4 Save Wizard DATA* file type, and save to a **new** file. Don't overwrite your export.
7. If needed, rename the saved file to `DATA`. In **Save Wizard Advanced Mode**, **import** it back into the same save, then copy the save to your PS4.
8. Load the save in-game and check it before playing on. If anything is wrong, restore your backup.

## Warnings

- **Back up first.** Always. Keep the original export and the PS4 backup until you've checked the edited save in-game.
- **Never edit Plot.** Changing plot flags can break quests and story progression permanently.
- **Don't add plot or research items.** Adding quest items or research projects can confuse quests and the research screen. The editor already blocks plot items (except the Remnant Decryption Key), but research projects are listed — leave them alone unless you know what you're doing.
- **Single-player only.** Don't use this on anything connected to multiplayer.
- **Beta.** Tested only on game 1.10 / save version 22, on a few saves. Other versions may not load or may break.
- Saving rewrites the inventory section of the save in a different (but valid) encoding. That is expected; the editor shows the same data after reloading.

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
