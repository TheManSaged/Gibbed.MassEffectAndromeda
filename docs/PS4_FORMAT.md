# PS4 save format notes

Verified on real saves: game version 1.10, save version 22. Decrypted with Save Wizard (Advanced Mode export).

## 1. PS4 file layout (decrypted `DATA`)

A sequence of chunks, little-endian:

```
[u32 length][12-byte id][payload of `length` bytes]   x3
zero padding to end of file
```

| Chunk | Payload |
|---|---|
| 0 | Metadata block: `[u32 CRC]["FBHEADER" ...]` |
| 1 | 1 byte (seen as `0x00`). Kept as-is. |
| 2 | Data block: `[u32 CRC]["FB\0SAVE\n" bitstream ...]` |

- The 12-byte id has been the same, or nearly the same, across the three chunks of a file. Always keep the ids from the source file.
- The tested files had 20 bytes of zero padding at the end. Keep it from the source file.
- CRC = standard CRC32 (reflected, polynomial `0xEDB88320`) with seed `0x12345678` over the rest of the payload. Python: `zlib.crc32(data, 0x12345678)`. Same as `CRC32.Compute` in this project.
- Quick detection: a file whose bytes 20–27 are `FBHEADER` (after a u32 length, a 12-byte id and the u32 CRC).

### PC layout, for comparison (`SaveFile.cs`)

```
"FBCHUNKS"  u16 version = 1  u32 metaLength  u32 dataLength  meta  data
```

Converting between the two only swaps the wrapper: the metadata and data payloads (including their CRCs) are identical. PS4 → PC → PS4 is byte-identical when the original PS4 file is used as the template for the chunk ids, the middle chunk and the padding.

## 2. Real level and skill points

The Squad tab's Level and Skill Points in the original editor edit `PartyMemberSnapshot`, which is only a display cache. The game ignores it.

The real values are in each party member's `ProgressionComponent`, inside `SquadData.member_raw_data[i].data_bytes` (a raw bitstream parsed by `PartyMember.Read`):

| Field | Type | Meaning |
|---|---|---|
| `Level` | int32 | Level |
| `Unknown1` | float | Fraction of progress to the next level. Keep. |
| `Unknown2` | uint32 | Unspent skill points |
| `Unknown3` | uint32 | Unspent skill points (same value). Set both. |

- Ryder is member index 0 (character id 0). Squadmates use the same layout.
- Tested in-game: Level 50 and Unknown2 = Unknown3 = 300 for Ryder (and 50 / 1 + 48 × SkillPointPerLevel for two squadmates) updated level, skill points and research level gates. The game also added its own level-up points on load (300 → 556).
- Bit order is LSB-first. Frames use 24-bit lengths (`BitReader.PushFrameLength`). Layout walked to reach the progression frame: member magic (`"FB\0SAVE\n"` as u64) → optional 1+27 bits → u32 base version → u16 version (if base version ≥ 11) → three 24-bit-length frames (unknown, inventory, equipment) → the progression frame.

## 3. Inventory

- Saving re-serializes the inventory with a different order and encoding, so that region of the data block changes. In testing, everything outside it was identical (bit-shifted), and the game loaded the saves fine.
- Every item in the tested saves had the same `Unknown1` value (606904756), so it is not a per-item hash.
- Research data (Milky Way `milkywayrdipoints`, Heleus `alienrdipoints`, Remnant `remnantrdipoints`) and credits (`game/items/stackables/credit`) are `type: Invalid` items and show under "Misc".
- Weapons store ammo state in `Unknown5`–`Unknown7` and the equipped special-ammo item hash in `Unknown8`. Unmodified weapons have all four set to 0.

## 4. Weapon and armor ranks

Each rank is a separate item definition, e.g. `game/weapons/shotguns/disciple/gun_shotgun_mws_disciple_01` … `_10` (research projects: `researchproject_weapon_shotgun_disciple` … `_10`).

Changing rank = changing the item's partition name and definition to the other rank, keeping the rest of the item data (mods, augmentations, item id) unchanged.
