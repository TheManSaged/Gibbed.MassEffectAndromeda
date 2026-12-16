/* Copyright (c) 2017 Rick (rick 'at' gibbed 'dot' us)
 * 
 * This software is provided 'as-is', without any express or implied
 * warranty. In no event will the authors be held liable for any damages
 * arising from the use of this software.
 * 
 * Permission is granted to anyone to use this software for any purpose,
 * including commercial applications, and to alter it and redistribute it
 * freely, subject to the following restrictions:
 * 
 * 1. The origin of this software must not be misrepresented; you must not
 *    claim that you wrote the original software. If you use this software
 *    in a product, an acknowledgment in the product documentation would
 *    be appreciated but is not required.
 * 
 * 2. Altered source versions must be plainly marked as such, and must not
 *    be misrepresented as being the original software.
 * 
 * 3. This notice may not be removed or altered from any source
 *    distribution.
 */

// MODIFIED BUILD: new file, not part of Rick Gibbed's original source.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Gibbed.Frostbite3.Common.Hashing;

namespace Gibbed.MassEffectAndromeda.SaveFormats
{
    /// <summary>
    /// The PC settings file (ProfOpts), which holds the difficulty of every character.
    /// Only difficulty digits are ever changed, in place, so everything else stays as the game wrote it.
    ///
    /// Little-endian: "FBCHUNKS", u16 1, u32 metadata length, u32 data length, metadata, data.
    /// Both parts are [u32 CRC32, seed 0x12345678][body]. The data body is a list of sections,
    /// [u32 count][entries], zero-padded. An entry is [u32 type][u32 length][key\0][u32 length][value\0].
    /// </summary>
    public class ProfileOptionsFile
    {
        public const string FileName = "ProfOpts";

        private const uint _CrcSeed = 0x12345678;
        private const string _DifficultyKey = "GameDifficulty";
        private const string _CharactersKey = "GameProfileIdList";
        private const string _OrderKey = "GameProfileOrder";

        // Index = stored value. The first two follow from the menu order and weren't tested in-game.
        private static readonly string[] _DifficultyNames = { "Narrative", "Casual", "Normal", "Hardcore", "Insanity" };

        public class Character
        {
            /// <summary>Same number as the "ProfileId" metadata entry of the character's saves.</summary>
            public uint Id { get; internal set; }
            public string Name { get; internal set; }
            public int Difficulty { get; internal set; }

            /// <summary>The character played last. Its difficulty is stored a second time.</summary>
            public bool IsActive { get; internal set; }

            internal int Offset;
        }

        private struct Entry
        {
            public string Key;
            public string Value;
            public int ValueOffset;
        }

        private readonly byte[] _Bytes;
        private readonly int _DataOffset;
        private int _ActiveDifficultyOffset;
        private readonly List<Character> _Characters = new List<Character>();

        public static IList<string> DifficultyNames
        {
            get { return Array.AsReadOnly(_DifficultyNames); }
        }

        public static string GetDifficultyName(int difficulty)
        {
            return difficulty >= 0 && difficulty < _DifficultyNames.Length
                       ? _DifficultyNames[difficulty]
                       : string.Format(CultureInfo.InvariantCulture, "Unknown ({0})", difficulty);
        }

        /// <summary>All characters, in file order.</summary>
        public IList<Character> Characters
        {
            get { return this._Characters.AsReadOnly(); }
        }

        /// <summary>Reads and checks a file. Throws if anything in it isn't as expected.</summary>
        public ProfileOptionsFile(byte[] bytes)
        {
            this._Bytes = (byte[])bytes.Clone();

            byte[] meta, data;
            SaveFile.SplitPc(this._Bytes, out meta, out data);
            this._DataOffset = 18 + meta.Length;
            if (this._DataOffset + data.Length != this._Bytes.Length)
            {
                throw new SaveFormatException("the settings file has an unexpected length");
            }
            CheckCrc(meta);
            CheckCrc(data);

            this.ReadCharacters(this.ReadEntries());
        }

        public byte[] GetBytes()
        {
            return (byte[])this._Bytes.Clone();
        }

        /// <summary>Returns the whole file with one character's difficulty changed. This object stays as it is.</summary>
        public byte[] WithDifficulty(uint characterId, int difficulty)
        {
            if (difficulty < 0 || difficulty >= _DifficultyNames.Length)
            {
                throw new ArgumentOutOfRangeException("difficulty");
            }

            var character = this._Characters.SingleOrDefault(c => c.Id == characterId);
            if (character == null)
            {
                throw new SaveFormatException("the character isn't in the settings file");
            }

            var result = this.GetBytes();
            var digit = (byte)('0' + difficulty);
            result[character.Offset] = digit;
            if (character.IsActive == true)
            {
                result[this._ActiveDifficultyOffset] = digit;
            }

            var bodyOffset = this._DataOffset + 4;
            var crc = CRC32.Compute(result, bodyOffset, result.Length - bodyOffset, _CrcSeed);
            Array.Copy(BitConverter.GetBytes(crc), 0, result, this._DataOffset, 4);

            // Read it back, and make sure only this character changed.
            var check = new ProfileOptionsFile(result);
            for (int i = 0; i < this._Characters.Count; i++)
            {
                var before = this._Characters[i];
                var after = check._Characters[i];
                if (after.Id != before.Id || after.Name != before.Name || after.IsActive != before.IsActive ||
                    after.Difficulty != (before.Id == characterId ? difficulty : before.Difficulty))
                {
                    throw new SaveFormatException("the edited settings file didn't read back correctly");
                }
            }
            return result;
        }

        private static void CheckCrc(byte[] payload)
        {
            if (payload.Length < 4 ||
                BitConverter.ToUInt32(payload, 0) != CRC32.Compute(payload, 4, payload.Length - 4, _CrcSeed))
            {
                throw new SaveCorruptionException("the settings file has a wrong checksum");
            }
        }

        private List<Entry> ReadEntries()
        {
            var entries = new List<Entry>();
            var position = this._DataOffset + 4;
            while (position + 4 <= this._Bytes.Length)
            {
                var count = this.ReadLength(ref position);
                for (int i = 0; i < count; i++)
                {
                    this.ReadLength(ref position); // type
                    int dummy;
                    var key = this.ReadString(ref position, out dummy);
                    int valueOffset;
                    var value = this.ReadString(ref position, out valueOffset);
                    entries.Add(new Entry() { Key = key, Value = value, ValueOffset = valueOffset });
                }
            }
            return entries;
        }

        private int ReadLength(ref int position)
        {
            if (position + 4 > this._Bytes.Length)
            {
                throw new SaveFormatException("the settings file ends too early");
            }
            var value = BitConverter.ToUInt32(this._Bytes, position);
            position += 4;
            if (value > this._Bytes.Length)
            {
                throw new SaveFormatException("the settings file has an unexpected layout");
            }
            return (int)value;
        }

        private string ReadString(ref int position, out int offset)
        {
            var length = this.ReadLength(ref position);
            offset = position;
            if (position + length > this._Bytes.Length || (length > 0 && this._Bytes[position + length - 1] != 0))
            {
                throw new SaveFormatException("the settings file has an unexpected layout");
            }
            position += length;
            return length == 0 ? "" : Encoding.UTF8.GetString(this._Bytes, offset, length - 1);
        }

        private static Entry GetSingle(List<Entry> entries, string key)
        {
            var matches = entries.Where(e => e.Key == key).ToList();
            if (matches.Count != 1)
            {
                throw new SaveFormatException(string.Format("the settings file has {0} \"{1}\" entries", matches.Count, key));
            }
            return matches[0];
        }

        private void ReadCharacters(List<Entry> entries)
        {
            var list = GetSingle(entries, _CharactersKey);
            if (list.Value.Length == 0)
            {
                return;
            }

            // "id,name,name,difficulty;" for every character. A name with one of these separators
            // would make the list ambiguous, so anything unexpected is refused.
            var offset = list.ValueOffset;
            foreach (var part in list.Value.Split(';'))
            {
                var end = offset + Encoding.UTF8.GetByteCount(part);
                if (part.Length > 0)
                {
                    var fields = part.Split(',');
                    uint id;
                    if (fields.Length != 4 ||
                        uint.TryParse(fields[0], NumberStyles.None, CultureInfo.InvariantCulture, out id) == false ||
                        fields[3].Length != 1 || fields[3][0] < '0' || fields[3][0] > '9' ||
                        this._Characters.Any(c => c.Id == id) == true ||
                        this._Bytes[end - 1] != (byte)fields[3][0])
                    {
                        throw new SaveFormatException("the character list in the settings file can't be read safely");
                    }
                    this._Characters.Add(new Character()
                    {
                        Id = id,
                        Name = fields[1],
                        Difficulty = fields[3][0] - '0',
                        Offset = end - 1,
                    });
                }
                offset = end + 1;
            }

            // The character played last comes first in the order list, and has its difficulty in GameDifficulty too.
            var active = GetSingle(entries, _DifficultyKey);
            var first = GetSingle(entries, _OrderKey).Value.Split(';')[0];
            var character = this._Characters.SingleOrDefault(
                c => c.Id.ToString(CultureInfo.InvariantCulture) == first);
            if (character == null || active.Value != character.Difficulty.ToString(CultureInfo.InvariantCulture))
            {
                throw new SaveFormatException("the settings file doesn't show clearly which character is active");
            }
            character.IsActive = true;
            this._ActiveDifficultyOffset = active.ValueOffset;
        }

        /// <summary>
        /// Replaces the file on disk, if it is still the one that was read. Returns the backup of the old file.
        /// </summary>
        public static BackupStore.Backup Replace(string path,
                                                 byte[] expected,
                                                 byte[] replacement,
                                                 BackupStore backups,
                                                 string description)
        {
            new ProfileOptionsFile(replacement); // never write something that can't be read

            if (File.ReadAllBytes(path).SequenceEqual(expected) == false)
            {
                throw new IOException("the settings file was changed by something else in the meantime");
            }
            return backups.Write(path, replacement, "before changing the difficulty", description);
        }
    }
}
