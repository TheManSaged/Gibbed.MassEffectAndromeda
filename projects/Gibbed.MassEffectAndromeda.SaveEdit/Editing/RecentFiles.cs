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
using System.IO;
using System.Linq;
using Newtonsoft.Json;

namespace Gibbed.MassEffectAndromeda.SaveEdit.Editing
{
    /// <summary>
    /// The last opened and saved files, kept in a small file in the user's local application data. It is only a
    /// convenience, so problems with that file are ignored.
    /// </summary>
    internal static class RecentFiles
    {
        private const int _MaximumCount = 10;

        [JsonObject(MemberSerialization.OptIn)]
        internal class Entry
        {
            [JsonProperty("path")]
            public string Path { get; set; }

            [JsonProperty("description")]
            public string Description { get; set; }

            [JsonProperty("time")]
            public DateTime Time { get; set; }
        }

        internal static string FilePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MEA SaveEdit", "recent.json");

        public static event EventHandler Changed;

        /// <summary>Newest first.</summary>
        public static List<Entry> GetEntries()
        {
            try
            {
                var entries = JsonConvert.DeserializeObject<List<Entry>>(File.ReadAllText(FilePath));
                return entries == null
                           ? new List<Entry>()
                           : entries.Where(e => e != null && string.IsNullOrEmpty(e.Path) == false).Take(_MaximumCount).ToList();
            }
            catch (Exception)
            {
                return new List<Entry>();
            }
        }

        public static void Add(string path, string description)
        {
            path = Path.GetFullPath(path);
            var entries = GetEntries();
            entries.RemoveAll(e => string.Equals(e.Path, path, StringComparison.OrdinalIgnoreCase));
            entries.Insert(0, new Entry() { Path = path, Description = description, Time = DateTime.Now });
            Store(entries.Take(_MaximumCount).ToList());
        }

        public static void Remove(string path)
        {
            Store(GetEntries().Where(e => string.Equals(e.Path, path, StringComparison.OrdinalIgnoreCase) == false).ToList());
        }

        public static void Clear()
        {
            Store(new List<Entry>());
        }

        private static void Store(List<Entry> entries)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                File.WriteAllText(FilePath, JsonConvert.SerializeObject(entries, Formatting.Indented));
            }
            catch (Exception)
            {
            }
            if (Changed != null)
            {
                Changed(null, EventArgs.Empty);
            }
        }
    }
}
