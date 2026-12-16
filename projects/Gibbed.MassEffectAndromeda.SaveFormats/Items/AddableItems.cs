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
    public enum ItemCategory
    {
        Minerals,
        BioMaterials,
        FactionMaterials,
        Augments,
        Weapons,
        Armor,
        Mods,
        KeysAndMisc,

        // Never offered for adding, but an inventory has them.
        Research,
        PowersAndSkills,
        Plot,
    }

    /// <summary>
    /// The list for "Add items": what is offered, in which category, and with all ranks of an item in one entry.
    /// ItemCatalog.IsAddable is the hard rule. This list is stricter, and leaves out things that aren't useful.
    /// </summary>
    public static class AddableItems
    {
        public sealed class Variant
        {
            public string PartitionName { get; internal set; }
            public GameInfo.ItemDefinition Definition { get; internal set; }

            /// <summary>1 and up, or 0 if the item has no ranks.</summary>
            public int Rank { get; internal set; }
            public string Label { get; internal set; }

            public override string ToString()
            {
                return this.Label;
            }
        }

        public sealed class Group
        {
            public string Name { get; internal set; }

            /// <summary>For example "Shotgun" or "Helmet".</summary>
            public string Kind { get; internal set; }
            public ItemCategory Category { get; internal set; }

            /// <summary>The ranks there are, or the rarity if it is known. Can be empty.</summary>
            public string Badge { get; internal set; }

            /// <summary>Last part of the partition name, to tell apart items with the same name.</summary>
            public string InternalName { get; internal set; }

            /// <summary>Lowest rank first.</summary>
            public List<Variant> Variants { get; internal set; }

            /// <summary>True if the save has one stack with a quantity, false if every copy is its own item.</summary>
            public bool IsStackable { get; internal set; }

            /// <summary>True if having more than one makes no sense, like a Nomad skin.</summary>
            public bool IsUnique { get; internal set; }

            /// <summary>
            /// The Bulwark, Concussive and Siphon weapons. They have no research projects, and none of the 122 real
            /// saves that were checked has one, so they may only be meant for multiplayer.
            /// </summary>
            public bool IsUnconfirmedVariant { get; internal set; }
        }

        // Rank variants end with _NN. Weapon mods have up to three different mods per rank: _NN, _NNb and _NNc.
        private static readonly Regex _RankRegex =
            new Regex(@"^(?<prefix>.+)_(?<rank>\d{2})(?<letter>[a-z]?)$", RegexOptions.CultureInvariant);

        // Multiplayer, test, cutscene and marketing items, and the mods a new character starts with.
        private static readonly Regex _HiddenPathRegex =
            new Regex(@"placeholder|multiplayer|/orbit/|/characters/kits/|^dev/|^qa/|/marketing/|/test|startingmod|_cine_|/mp_|_mp(_|$)",
                      RegexOptions.CultureInvariant);

        private static readonly Regex _VariantRegex =
            new Regex(@"_(detonator|teamdefense|vampire)_\d{2}$", RegexOptions.CultureInvariant);

        private static readonly Regex _HiddenNameRegex =
            new Regex(@"^CUT\b|\bBUG\b|NOT USED|DEFAULT WEAPON NAME|DO NOT USE", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

        private static readonly string[] _HiddenItems =
        {
            "game/items/stackables/craftingresearchpoints", // also called "CREDITS", but not the real credits
            "game/items/stackables/salvage", // the group, not an item
            "game/items/mining/mining_drone_item",
            "game/melee/meleeweapons/meleeweapon", // template
        };

        public static string GetCategoryName(ItemCategory category)
        {
            switch (category)
            {
                case ItemCategory.BioMaterials:
                {
                    return "Bio materials";
                }

                case ItemCategory.FactionMaterials:
                {
                    return "Faction materials";
                }

                case ItemCategory.KeysAndMisc:
                {
                    return "Keys and misc";
                }

                case ItemCategory.PowersAndSkills:
                {
                    return "Powers and skills";
                }
            }
            return category.ToString();
        }

        public static ItemCategory GetCategory(string partitionName, GameInfo.ItemDefinition definition)
        {
            var name = partitionName.ToLowerInvariant();
            if (definition.Type == ItemType.Plot ||
                (name.StartsWith(ItemCatalog.PlotItemsPrefix, StringComparison.Ordinal) == true &&
                 name != ItemCatalog.AllowedPlotItem) ||
                name.Contains("/materials/plot/") == true)
            {
                return ItemCategory.Plot;
            }

            switch (definition.Type)
            {
                case ItemType.Research:
                {
                    return ItemCategory.Research;
                }

                case ItemType.Power:
                case ItemType.PassiveSkill:
                {
                    return ItemCategory.PowersAndSkills;
                }

                case ItemType.AugmentationMaterial:
                {
                    return ItemCategory.Augments;
                }

                case ItemType.RangedWeapon:
                case ItemType.MeleeWeapon:
                {
                    return ItemCategory.Weapons;
                }

                case ItemType.Gear:
                case ItemType.CasualOutfit:
                {
                    return ItemCategory.Armor;
                }

                case ItemType.GearPart:
                case ItemType.WeaponPart:
                {
                    return ItemCategory.Mods;
                }
            }

            return name.Contains("/materials/mineral/") == true
                       ? ItemCategory.Minerals
                       : name.Contains("/materials/hunting/") == true
                             ? ItemCategory.BioMaterials
                             : name.Contains("/materials/faction/") == true
                                   ? ItemCategory.FactionMaterials
                                   : ItemCategory.KeysAndMisc;
        }

        /// <summary>Whether the item is in the list. Everything offered is also allowed by ItemCatalog.IsAddable.</summary>
        public static bool IsOffered(string partitionName, GameInfo.ItemDefinition definition)
        {
            if (ItemCatalog.IsAddable(partitionName, definition) == false ||
                string.IsNullOrEmpty(definition.Name) == true ||
                GetCategory(partitionName, definition) >= ItemCategory.Research)
            {
                return false;
            }
            var name = partitionName.ToLowerInvariant();
            return _HiddenPathRegex.IsMatch(name) == false &&
                   _HiddenNameRegex.IsMatch(definition.Name) == false &&
                   _HiddenItems.Contains(name) == false;
        }

        public static List<Group> GetGroups()
        {
            var groups = new Dictionary<string, List<Variant>>();
            foreach (var kv in GameInfo.InfoManager.Items.Items)
            {
                if (IsOffered(kv.Key, kv.Value) == false)
                {
                    continue;
                }

                var match = _RankRegex.Match(kv.Key);
                var isRanked = match.Success == true &&
                               (GetCategory(kv.Key, kv.Value) == ItemCategory.Weapons ||
                                GetCategory(kv.Key, kv.Value) == ItemCategory.Armor ||
                                GetCategory(kv.Key, kv.Value) == ItemCategory.Mods);
                var key = isRanked == true
                              ? match.Groups["prefix"].Value + "|" + match.Groups["letter"].Value
                              : kv.Key;
                List<Variant> variants;
                if (groups.TryGetValue(key, out variants) == false)
                {
                    groups[key] = variants = new List<Variant>();
                }
                variants.Add(new Variant()
                {
                    PartitionName = kv.Key,
                    Definition = kv.Value,
                    Rank = isRanked == true ? int.Parse(match.Groups["rank"].Value, CultureInfo.InvariantCulture) : 0,
                });
            }

            var result = new List<Group>();
            foreach (var kv in groups)
            {
                // An item without a rank next to ranked ones with the same name is only their template.
                if (kv.Value[0].Rank == 0 && groups.ContainsKey(kv.Key + "|") == true)
                {
                    continue;
                }
                result.Add(CreateGroup(kv.Value));
            }
            return result.OrderBy(g => g.Category)
                         .ThenBy(g => g.Name, StringComparer.OrdinalIgnoreCase)
                         .ThenBy(g => g.InternalName, StringComparer.Ordinal)
                         .ToList();
        }

        private static Group CreateGroup(List<Variant> variants)
        {
            variants = variants.OrderBy(v => v.Rank).ToList();
            var first = variants[0];

            // Some armor has another name for higher ranks.
            var names = variants.Select(v => v.Definition.Name).Distinct().ToList();
            foreach (var variant in variants)
            {
                variant.Label = variant.Rank == 0
                                    ? "-"
                                    : "Rank " + ItemCatalog.ToRoman(variant.Rank) +
                                      (names.Count > 1 ? "  " + variant.Definition.Name : "");
            }

            var internalName = first.PartitionName.Substring(first.PartitionName.LastIndexOf('/') + 1);
            if (first.Rank > 0)
            {
                // Without the rank, but with the letter that tells weapon mods apart.
                var match = _RankRegex.Match(internalName);
                internalName = match.Groups["prefix"].Value +
                               (match.Groups["letter"].Length > 0 ? " (" + match.Groups["letter"].Value + ")" : "");
            }

            var itemClass = ItemDataFactory.Create(first.Definition.Type).GetType();
            return new Group()
            {
                Name = string.Join(" / ", names),
                Kind = GetKind(first.PartitionName, first.Definition),
                Category = GetCategory(first.PartitionName, first.Definition),
                Badge = GetBadge(variants),
                InternalName = internalName,
                Variants = variants,
                IsStackable = itemClass == typeof(ItemData),
                IsUnconfirmedVariant = _VariantRegex.IsMatch(first.PartitionName),
                IsUnique = first.Definition.Type == ItemType.MakoSkin ||
                           first.Definition.Type == ItemType.MakoMod ||
                           first.Definition.Type == ItemType.CasualOutfit,
            };
        }

        private static string GetBadge(List<Variant> variants)
        {
            if (variants[0].Rank > 0)
            {
                var first = ItemCatalog.ToRoman(variants[0].Rank);
                var last = ItemCatalog.ToRoman(variants[variants.Count - 1].Rank);
                return first == last ? first : first + " - " + last;
            }

            // The definitions have no rarity, but salvage has it in the name.
            var name = variants[0].PartitionName;
            return name.Contains("_veryrare_") == true
                       ? "Very rare"
                       : name.Contains("_rare_") == true
                             ? "Rare"
                             : name.Contains("_common_") == true ? "Common" : "";
        }

        private static string GetKind(string partitionName, GameInfo.ItemDefinition definition)
        {
            var name = partitionName.ToLowerInvariant();
            switch (definition.Type)
            {
                case ItemType.RangedWeapon:
                {
                    return name.Contains("smg") == true ? "SMG" : GetWeaponKind(name);
                }

                case ItemType.WeaponPart:
                {
                    return GetWeaponKind(name) + " mod";
                }

                case ItemType.MeleeWeapon:
                {
                    return "Melee weapon";
                }

                case ItemType.GearPart:
                {
                    return "Fusion mod";
                }

                case ItemType.CasualOutfit:
                {
                    return "Casual outfit";
                }

                case ItemType.Gear:
                {
                    return name.Contains("helmet") == true || name.Contains("/head/") == true
                               ? "Helmet"
                               : name.Contains("_chest_") == true
                                     ? "Chest"
                                     : name.Contains("_arms_") == true
                                           ? "Arms"
                                           : name.Contains("_legs_") == true ? "Legs" : "Full armor";
                }

                case ItemType.AugmentationMaterial:
                {
                    return "Augment";
                }

                case ItemType.Consumable:
                {
                    return "Consumable";
                }

                case ItemType.MakoMod:
                {
                    return "Nomad upgrade";
                }

                case ItemType.MakoSkin:
                {
                    return "Nomad skin";
                }
            }

            return name == ItemCatalog.AllowedPlotItem
                       ? "Key"
                       : name.Contains("/salvage") == true
                             ? "Salvage"
                             : name.Contains("/materials/") == true
                                   ? "Material"
                                   : name.Contains("rdipoints") == true ? "Research data" : "Other";
        }

        private static string GetWeaponKind(string name)
        {
            return name.Contains("assaultrifle") == true
                       ? "Assault rifle"
                       : name.Contains("sniperrifle") == true
                             ? "Sniper rifle"
                             : name.Contains("shotgun") == true
                                   ? "Shotgun"
                                   : name.Contains("pistol") == true ? "Pistol" : "Weapon";
        }
    }
}
