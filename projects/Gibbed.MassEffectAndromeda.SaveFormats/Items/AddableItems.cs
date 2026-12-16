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

            /// <summary>The name with the armor slot and whatever else tells it apart. Different for every group.</summary>
            public string Label { get; internal set; }

            public ArmorSlot Slot { get; internal set; }

            /// <summary>The same for all pieces of an armor set, to list them together. The name for everything else.</summary>
            public string SetName { get; internal set; }

            /// <summary>Armor the game data also has without a rank.</summary>
            public bool IsTemplate { get; internal set; }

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

        private static readonly Regex _SetRegex =
            new Regex(@"/gear_(arms|chest|legs|helmet|full)_(?<set>.+?)(_\d{2})?$", RegexOptions.CultureInvariant);

        private static readonly Lazy<Groups> _Groups = new Lazy<Groups>(CreateGroups);

        private sealed class Groups
        {
            public List<Group> Offered;
            public Dictionary<string, Group> ByItem;
        }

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

        /// <summary>The groups offered for adding.</summary>
        public static List<Group> GetGroups()
        {
            return _Groups.Value.Offered;
        }

        /// <summary>The group of any item, also of items that aren't offered.</summary>
        public static Group GetGroup(string partitionName, GameInfo.ItemDefinition definition)
        {
            Group group;
            if (_Groups.Value.ByItem.TryGetValue(partitionName, out group) == false)
            {
                group = CreateGroup(new List<Variant>() { CreateVariant(partitionName, definition) });
                group.Label = ItemLabels.GetLabel(partitionName, definition);
            }
            return group;
        }

        /// <summary>The label with only some of the names the group has in its different ranks.</summary>
        public static string GetLabel(Group group, IEnumerable<string> names)
        {
            var first = group.Variants[0];
            var all = group.Variants.Select(v => v.Definition.Name).Distinct().ToList();
            var chosen = all.Where(n => string.IsNullOrEmpty(n) == false && names.Contains(n) == true).ToList();
            return chosen.Count == 0 || chosen.Count == all.Count
                       ? group.Label
                       : ItemLabels.CreateLabel(first.PartitionName, first.Definition, 0, string.Join(" / ", chosen));
        }
        private static Variant CreateVariant(string partitionName, GameInfo.ItemDefinition definition)
        {
            return new Variant()
            {
                PartitionName = partitionName,
                Definition = definition,
                Rank = IsRanked(partitionName, definition) == true
                           ? int.Parse(_RankRegex.Match(partitionName).Groups["rank"].Value, CultureInfo.InvariantCulture)
                           : 0,
            };
        }

        private static bool IsRanked(string partitionName, GameInfo.ItemDefinition definition)
        {
            var category = GetCategory(partitionName, definition);
            return (category == ItemCategory.Weapons || category == ItemCategory.Armor || category == ItemCategory.Mods ||
                    category == ItemCategory.Research) &&
                   _RankRegex.IsMatch(partitionName) == true;
        }

        private static Groups CreateGroups()
        {
            var items = GameInfo.InfoManager.Items.Items.ToList();
            var offered = CreateGroups(items.Where(kv => IsOffered(kv.Key, kv.Value) == true), true);
            var listed = new HashSet<string>(offered.SelectMany(g => g.Variants).Select(v => v.PartitionName));
            var others = CreateGroups(items.Where(kv => listed.Contains(kv.Key) == false), false);

            var all = offered.Concat(others).ToList();
            var labels = ItemLabels.MakeUnique(all.Select(g => new ItemLabels.Entry()
            {
                Key = g.Variants[0].PartitionName,
                Label = g.Label,
                ShortName = g.InternalName,
                IsPreferred = listed.Contains(g.Variants[0].PartitionName),
            }));
            foreach (var group in all)
            {
                group.Label = labels[group.Variants[0].PartitionName];
            }

            // Higher ranks and armor without a rank can have another name, so the set is called like its first rank.
            foreach (var set in all.Where(g => g.Category == ItemCategory.Armor)
                                   .GroupBy(g => _SetRegex.Match(g.Variants[0].PartitionName).Groups["set"].Value)
                                   .Where(s => s.Key.Length > 0))
            {
                var name = set.OrderBy(g => g.IsTemplate).ThenBy(g => g.Slot).First().Variants[0].Definition.Name;
                foreach (var group in set.Where(g => string.IsNullOrEmpty(name) == false))
                {
                    group.SetName = name.Replace(" ARMOR", "").Replace(" HELMET", "");
                }
            }

            return new Groups()
            {
                Offered = offered.OrderBy(g => g.Category)
                                 .ThenBy(g => g.SetName, StringComparer.OrdinalIgnoreCase)
                                 .ThenBy(g => g.Slot)
                                 .ThenBy(g => g.IsTemplate)
                                 .ThenBy(g => g.Label, StringComparer.OrdinalIgnoreCase)
                                 .ToList(),
                ByItem = all.SelectMany(g => g.Variants.Select(v => new { v.PartitionName, Group = g }))
                            .ToDictionary(x => x.PartitionName, x => x.Group),
            };
        }

        private static List<Group> CreateGroups(IEnumerable<KeyValuePair<string, GameInfo.ItemDefinition>> items, bool isOffered)
        {
            var groups = new Dictionary<string, List<Variant>>();
            foreach (var kv in items)
            {
                var variant = CreateVariant(kv.Key, kv.Value);
                var match = _RankRegex.Match(kv.Key);
                var key = variant.Rank > 0
                              ? match.Groups["prefix"].Value + "|" + match.Groups["letter"].Value + "|" + kv.Value.Type
                              : kv.Key;
                List<Variant> variants;
                if (groups.TryGetValue(key, out variants) == false)
                {
                    groups[key] = variants = new List<Variant>();
                }
                variants.Add(variant);
            }

            // A weapon or mod without a rank next to ranked ones with the same name is only their template. Armor like
            // that is listed, and says that it has no rank.
            return groups.Where(kv => isOffered == false || kv.Value[0].Rank > 0 ||
                                      kv.Value[0].Definition.Type == ItemType.Gear ||
                                      ItemLabels.IsTemplate(kv.Key, kv.Value[0].Definition) == false)
                         .Select(kv => CreateGroup(kv.Value))
                         .ToList();
        }
        private static Group CreateGroup(List<Variant> variants)
        {
            variants = variants.OrderBy(v => v.Rank).ToList();
            var first = variants[0];

            // Some armor has another name for higher ranks.
            var names = variants.Select(v => string.IsNullOrEmpty(v.Definition.Name) == true
                                              ? ItemLabels.GetShortName(v.PartitionName)
                                              : v.Definition.Name)
                                .Distinct()
                                .ToList();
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

            // Space tools are in the game data, but can't be in an inventory.
            var itemClass = first.Definition.Type == ItemType.SpaceTool
                                ? null
                                : ItemDataFactory.Create(first.Definition.Type).GetType();
            var name = string.Join(" / ", names);
            return new Group()
            {
                Name = name,
                Label = ItemLabels.CreateLabel(first.PartitionName, first.Definition, 0, name),
                Slot = ItemLabels.GetSlot(first.PartitionName, first.Definition),
                SetName = name,
                IsTemplate = ItemLabels.IsTemplate(first.PartitionName, first.Definition),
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

            if (ItemLabels.IsTemplate(variants[0].PartitionName, variants[0].Definition) == true)
            {
                return "No rank";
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
                    var slot = ItemLabels.GetSlotName(ItemLabels.GetSlot(partitionName, definition));
                    return slot.Length > 0 ? slot : "Armor";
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
