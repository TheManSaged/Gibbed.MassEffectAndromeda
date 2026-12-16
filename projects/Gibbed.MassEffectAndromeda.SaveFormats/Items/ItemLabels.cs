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
using System.Linq;
using System.Text.RegularExpressions;
using ItemType = Gibbed.MassEffectAndromeda.GameInfo.ItemType;

namespace Gibbed.MassEffectAndromeda.SaveFormats.Items
{
    /// <summary>In the order they are listed.</summary>
    public enum ArmorSlot
    {
        None,
        Helmet,
        Chest,
        Arms,
        Legs,
        FullArmor,
        CasualOutfit,
    }

    /// <summary>
    /// The text shown for an item. The game's names leave things out: chest, arms and legs are all "INITIATIVE ARMOR",
    /// and all ten ranks of a mod have one name. Two different items never get the same label.
    /// </summary>
    public static class ItemLabels
    {
        private static readonly Regex _SuffixRegex =
            new Regex(@"_(?<rank>\d{2})(?<letter>[a-z]?)$", RegexOptions.CultureInvariant);

        private static readonly Regex _SlotRegex =
            new Regex(@"/gear/(?<slot>head|chest|arms|legs|full)/|[/_](?<slot>helmet|chest|arms|legs)_", RegexOptions.CultureInvariant);

        private static readonly Lazy<Dictionary<string, string>> _Labels =
            new Lazy<Dictionary<string, string>>(CreateLabels);

        /// <summary>From the folder in the path, because the name doesn't have it.</summary>
        public static ArmorSlot GetSlot(string partitionName, GameInfo.ItemDefinition definition)
        {
            if (definition.Type == ItemType.CasualOutfit)
            {
                return ArmorSlot.CasualOutfit;
            }
            if (definition.Type != ItemType.Gear && definition.Type != ItemType.Research)
            {
                return ArmorSlot.None;
            }

            switch (_SlotRegex.Match(partitionName.ToLowerInvariant()).Groups["slot"].Value)
            {
                case "head":
                case "helmet":
                {
                    return ArmorSlot.Helmet;
                }

                case "chest":
                {
                    return ArmorSlot.Chest;
                }

                case "arms":
                {
                    return ArmorSlot.Arms;
                }

                case "legs":
                {
                    return ArmorSlot.Legs;
                }

                case "full":
                {
                    return ArmorSlot.FullArmor;
                }
            }
            return ArmorSlot.None;
        }

        public static string GetSlotName(ArmorSlot slot)
        {
            return slot == ArmorSlot.FullArmor
                       ? "Full armor"
                       : slot == ArmorSlot.CasualOutfit
                             ? "Casual outfit"
                             : slot == ArmorSlot.None ? "" : slot.ToString();
        }

        /// <summary>
        /// 1 and up, or 0 without a rank. The end of the path counts: the tier in the game data is the same for all
        /// ranks of the Pathfinder weapons, and 100 for armor without a rank.
        /// </summary>
        public static int GetRank(string partitionName, GameInfo.ItemDefinition definition)
        {
            if (HasRankType(definition.Type) == false)
            {
                return 0;
            }
            var match = _SuffixRegex.Match(partitionName);
            if (match.Success == true)
            {
                return int.Parse(match.Groups["rank"].Value, CultureInfo.InvariantCulture);
            }
            return IsTemplate(partitionName, definition) == false && definition.Type != ItemType.WeaponPart &&
                   definition.Tier >= 0 && definition.Tier < 10
                       ? definition.Tier + 1
                       : 0;
        }

        /// <summary>True for the entry without a rank that the game has next to the ranked ones.</summary>
        public static bool IsTemplate(string partitionName, GameInfo.ItemDefinition definition)
        {
            GameInfo.ItemDefinition ranked;
            return HasRankType(definition.Type) == true &&
                   _SuffixRegex.IsMatch(partitionName) == false &&
                   GameInfo.InfoManager.Items.TryGetValue(partitionName + "_01", out ranked) == true &&
                   ranked.Type == definition.Type;
        }

        private static bool HasRankType(ItemType type)
        {
            return type == ItemType.RangedWeapon || type == ItemType.MeleeWeapon || type == ItemType.Gear ||
                   type == ItemType.WeaponPart || type == ItemType.Research;
        }

        /// <summary>For example "INITIATIVE ARMOR I (Chest)". Different for every item of the game.</summary>
        public static string GetLabel(string partitionName, GameInfo.ItemDefinition definition)
        {
            string label;
            return _Labels.Value.TryGetValue(partitionName.ToLowerInvariant(), out label) == true
                       ? label
                       : CreateLabel(partitionName, definition, GetRank(partitionName, definition), definition.Name);
        }

        internal static string GetShortName(string partitionName)
        {
            return partitionName.Substring(partitionName.LastIndexOf('/') + 1);
        }

        /// <summary>Not always different yet.</summary>
        internal static string CreateLabel(string partitionName, GameInfo.ItemDefinition definition, int rank, string name)
        {
            if (string.IsNullOrEmpty(name) == true)
            {
                return partitionName;
            }

            var details = new List<string>();
            var variant = GetWeaponVariant(partitionName);
            if (variant != null && name.IndexOf(variant, StringComparison.OrdinalIgnoreCase) < 0)
            {
                name += " (" + variant.ToUpperInvariant() + ")"; // like the game writes it for other weapons
            }
            var slot = GetSlot(partitionName, definition);
            if (slot != ArmorSlot.None && slot != ArmorSlot.CasualOutfit &&
                (slot != ArmorSlot.Helmet || name.IndexOf("HELMET", StringComparison.OrdinalIgnoreCase) < 0))
            {
                details.Add(GetSlotName(slot));
            }
            if (definition.Type == ItemType.MakoSkin)
            {
                details.Add("Nomad skin"); // there is also a mineral called platinum
            }
            if (definition.Type == ItemType.Research)
            {
                details.Add("research");
            }
            if (IsTemplate(partitionName, definition) == true)
            {
                details.Add("no rank");
            }
            return name + (rank > 0 ? " " + ItemCatalog.ToRoman(rank) : "") +
                   (details.Count > 0 ? " (" + string.Join(", ", details) + ")" : "");
        }

        private static string GetWeaponVariant(string partitionName)
        {
            return partitionName.Contains("_detonator_") == true
                       ? "Concussive"
                       : partitionName.Contains("_teamdefense_") == true
                             ? "Bulwark"
                             : partitionName.Contains("_vampire_") == true ? "Siphon" : null;
        }

        private static Dictionary<string, string> CreateLabels()
        {
            var items = GameInfo.InfoManager.Items.Items.ToList();
            return MakeUnique(
                items.Select(kv => new Entry()
                {
                    Key = kv.Key,
                    Label = CreateLabel(kv.Key, kv.Value, GetRank(kv.Key, kv.Value), kv.Value.Name),
                    ShortName = GetShortName(kv.Key),
                    IsPreferred = AddableItems.IsOffered(kv.Key, kv.Value),
                }));
        }

        internal sealed class Entry
        {
            public string Key;
            public string Label;
            public string ShortName;

            /// <summary>Keeps its label if it is the only one of those with the same label.</summary>
            public bool IsPreferred;
        }

        /// <summary>Adds the internal name where a label is there twice, and the whole key if that isn't enough.</summary>
        internal static Dictionary<string, string> MakeUnique(IEnumerable<Entry> entries)
        {
            var result = new Dictionary<string, string>();
            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var rest = new List<Entry>();
            foreach (var same in entries.GroupBy(e => e.Label, StringComparer.OrdinalIgnoreCase))
            {
                var list = same.ToList();
                var keeps = list.Count == 1
                                ? list[0]
                                : list.Count(e => e.IsPreferred) == 1 ? list.Single(e => e.IsPreferred) : null;
                if (keeps != null)
                {
                    result.Add(keeps.Key, keeps.Label);
                    used.Add(keeps.Label);
                }
                rest.AddRange(list.Where(e => e != keeps));
            }

            foreach (var same in rest.GroupBy(e => e.Label + " [" + e.ShortName + "]", StringComparer.OrdinalIgnoreCase))
            {
                var isUnique = same.Count() == 1 && used.Contains(same.Key) == false;
                foreach (var entry in same)
                {
                    var label = isUnique == true ? same.Key : entry.Label + " [" + entry.Key + "]";
                    result.Add(entry.Key, label);
                    used.Add(label);
                }
            }
            return result;
        }
    }
}
