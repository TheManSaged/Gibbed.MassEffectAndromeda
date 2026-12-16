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

namespace Gibbed.MassEffectAndromeda.SaveFormats
{
    /// <summary>One FBHEADER key/value entry with its key name (if known) and a readable value.</summary>
    public class SaveMetaEntry
    {
        // DateTime is in seconds, offset so that 210866803200 is the unix epoch (same as SaveData.Timestamp).
        private const ulong _UnixEpochOffset = 210866803200ul;

        private readonly uint _Hash;
        private readonly string _Name;
        private readonly string _Value;

        public SaveMetaEntry(uint hash, string value)
        {
            string name;
            this._Hash = hash;
            this._Name = SaveMetaHeader.GetKey(hash, out name) == true ? name : null;
            this._Value = value ?? "";
        }

        public uint Hash
        {
            get { return this._Hash; }
        }

        public string HashText
        {
            get { return "0x" + this._Hash.ToString("X8", CultureInfo.InvariantCulture); }
        }

        /// <summary>Key name, or null if the hash is not known.</summary>
        public string Name
        {
            get { return this._Name; }
        }

        public string NameText
        {
            get { return this._Name ?? "(unknown)"; }
        }

        /// <summary>Value exactly as stored.</summary>
        public string Value
        {
            get { return this._Value; }
        }

        public bool IsNumeric
        {
            get
            {
                double dummy;
                return double.TryParse(this._Value, NumberStyles.Float, CultureInfo.InvariantCulture, out dummy);
            }
        }

        /// <summary>Readable form of the value. Falls back to the stored text.</summary>
        public string DisplayValue
        {
            get
            {
                double number;
                switch (this._Name)
                {
                    case "DateTime":
                    {
                        DateTime dateTime;
                        return TryGetDateTime(this._Value, out dateTime) == true
                                   ? dateTime.ToLocalTime().ToString("f", CultureInfo.CurrentCulture)
                                   : this._Value;
                    }

                    case "TotalPlaytime":
                    {
                        if (TryGetNumber(this._Value, out number) == false || number < 0 || number > int.MaxValue)
                        {
                            return this._Value;
                        }
                        var span = TimeSpan.FromSeconds(Math.Floor(number));
                        return string.Format(CultureInfo.InvariantCulture,
                                             "{0}h {1:00}m {2:00}s",
                                             (int)span.TotalHours,
                                             span.Minutes,
                                             span.Seconds);
                    }

                    case "CompletionPercentage":
                    {
                        return TryGetNumber(this._Value, out number) == true
                                   ? number.ToString("0.0", CultureInfo.InvariantCulture) + "%"
                                   : this._Value;
                    }
                }
                return this._Value;
            }
        }

        public static List<SaveMetaEntry> GetEntries(SaveMetaHeader header)
        {
            var entries = new List<SaveMetaEntry>();
            foreach (var kv in header.Values)
            {
                entries.Add(new SaveMetaEntry(kv.Key, kv.Value));
            }
            return entries;
        }

        /// <summary>Converts a stored DateTime value to UTC.</summary>
        public static bool TryGetDateTime(string value, out DateTime dateTime)
        {
            dateTime = default(DateTime);
            ulong seconds;
            if (ulong.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out seconds) == false ||
                seconds < _UnixEpochOffset)
            {
                return false;
            }

            var epoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            seconds -= _UnixEpochOffset;
            if (seconds > (ulong)(DateTime.MaxValue - epoch).TotalSeconds - 86400)
            {
                return false;
            }
            dateTime = epoch.AddSeconds(seconds);
            return true;
        }

        private static bool TryGetNumber(string value, out double number)
        {
            return double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out number) == true &&
                   double.IsNaN(number) == false && double.IsInfinity(number) == false;
        }
    }
}