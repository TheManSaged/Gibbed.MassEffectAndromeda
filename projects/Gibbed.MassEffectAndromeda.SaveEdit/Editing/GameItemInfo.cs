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
using System.Windows;
using Caliburn.Micro;
using Gibbed.MassEffectAndromeda.SaveFormats.Items;
using Newtonsoft.Json;

namespace Gibbed.MassEffectAndromeda.SaveEdit.Editing
{
    /// <summary>
    /// Rarity and tech type of the items, if the user had them read from their own game. They are in the same local
    /// cache as the item pictures, are never shipped with the editor, and everything works without them.
    /// </summary>
    internal class GameItemInfo : PropertyChangedBase
    {
        internal const string FileName = "iteminfo.json";

        private static readonly string[] _Techs = { "Milky Way", "Heleus", "Remnant" };
        private static readonly GameItemInfo _Instance = new GameItemInfo();

        [JsonObject(MemberSerialization.OptIn)]
        private class Info
        {
            [JsonProperty("rarity")]
            public int Rarity = -1;

            [JsonProperty("tech")]
            public string[] Tech;
        }

        private Dictionary<string, Info> _Items;

        public static GameItemInfo Instance
        {
            get { return _Instance; }
        }

        private Dictionary<string, Info> Items
        {
            get { return this._Items ?? (this._Items = Load()); }
        }

        public bool HasData
        {
            get { return this.Items.Count > 0; }
        }

        /// <summary>Space for the tech type in lists, only if it is known.</summary>
        public Visibility Visibility
        {
            get { return this.HasData == true ? Visibility.Visible : Visibility.Collapsed; }
        }

        private static Dictionary<string, Info> Load()
        {
            try
            {
                var items = JsonConvert.DeserializeObject<Dictionary<string, Info>>(
                    File.ReadAllText(Path.Combine(ItemIcons.CacheDirectory, FileName)));
                if (items != null && items.Values.All(i => i != null) == true)
                {
                    return items;
                }
            }
            catch (Exception)
            {
                // No file, or a damaged one: the editor works without it.
            }
            return new Dictionary<string, Info>();
        }

        /// <summary>Reads the file again.</summary>
        public void Reload()
        {
            this._Items = null;
            this.Refresh();
        }

        /// <summary>
        /// Common to ultra rare, or None: not known, or something the game doesn't give a rarity, like salvage and
        /// plot items. All ranks of an item have the same one, except for one gauntlet, where the highest counts.
        /// </summary>
        public ItemRarity GetRarity(AddableItems.Group group)
        {
            var rarity = group.Variants.Select(v => this.Get(v.PartitionName)).Where(i => i != null).Select(i => i.Rarity)
                              .DefaultIfEmpty(-1)
                              .Max();
            return rarity >= (int)ItemRarity.Common && rarity <= (int)ItemRarity.UltraRare ? (ItemRarity)rarity : ItemRarity.None;
        }

        public static string GetRarityName(ItemRarity rarity)
        {
            return rarity == ItemRarity.None ? "" : rarity == ItemRarity.UltraRare ? "Ultra rare" : rarity.ToString();
        }

        /// <summary>"Milky Way", "Heleus", "Remnant", more than one of them, or empty.</summary>
        public string GetTech(AddableItems.Group group)
        {
            var found = new HashSet<string>(
                group.Variants.Select(v => this.Get(v.PartitionName)).Where(i => i != null && i.Tech != null).SelectMany(i => i.Tech));
            return found.Count == 0 ? "" : string.Join(" / ", _Techs.Where(found.Contains));
        }

        private Info Get(string partitionName)
        {
            Info info;
            return this.Items.TryGetValue(partitionName, out info) == true ? info : null;
        }
    }
}
