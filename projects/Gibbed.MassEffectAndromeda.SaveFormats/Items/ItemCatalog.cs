/* MODIFIED BUILD: this file is not part of Rick Gibbed's original source.
 * Item catalog helpers for "Add item" and "Change rank".
 * Released under the same zlib license as the rest of the project.
 */

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using GameInfo = Gibbed.MassEffectAndromeda.GameInfo;
using ItemType = Gibbed.MassEffectAndromeda.GameInfo.ItemType;

namespace Gibbed.MassEffectAndromeda.SaveFormats.Items
{
    public static class ItemCatalog
    {
        // Seen on every item in tested PS4 saves (game version 1.10); only used when a save has no items to copy from.
        public const uint DefaultUnknown1 = 606904756;

        internal const string PlotItemsPrefix = "game/items/plotitems/";
        public const string AllowedPlotItem = "game/items/plotitems/remdukoskip_item";

        private static readonly Regex _RankRegex = new Regex(@"^(?<prefix>.+_)(?<rank>\d{2})$", RegexOptions.CultureInvariant);

        public sealed class Entry
        {
            public string PartitionName { get; internal set; }
            public GameInfo.ItemDefinition Definition { get; internal set; }
            public string DisplayName { get; internal set; }

            public override string ToString()
            {
                return this.DisplayName;
            }
        }

        public sealed class RankOption
        {
            public int Rank { get; internal set; }
            public string PartitionName { get; internal set; }
            public GameInfo.ItemDefinition Definition { get; internal set; }

            public override string ToString()
            {
                return "Rank " + ToRoman(this.Rank);
            }
        }

        public static bool IsAddable(string partitionName, GameInfo.ItemDefinition definition)
        {
            if (string.IsNullOrEmpty(partitionName) == true || definition == null)
            {
                return false;
            }

            var name = partitionName.ToLowerInvariant();

            // Hard rule: never add the Remnant plot widget.
            if (name.Contains("remnant_plot_widget") == true)
            {
                return false;
            }

            // Plot items are blocked, except the Remnant decryption key.
            if (name.StartsWith(PlotItemsPrefix, StringComparison.Ordinal) == true)
            {
                return name == AllowedPlotItem;
            }

            // Squadmate-only (NPC) loadout items.
            if (name.StartsWith("game/ai/", StringComparison.Ordinal) == true)
            {
                return false;
            }

            switch (definition.Type)
            {
                case ItemType.Invalid:
                case ItemType.Research:
                case ItemType.Consumable:
                case ItemType.Resource:
                case ItemType.AugmentationMaterial:
                case ItemType.MakoSkin:
                case ItemType.MakoMod:
                case ItemType.Plot:
                case ItemType.PassiveSkill:
                case ItemType.RangedWeapon:
                case ItemType.CasualOutfit:
                case ItemType.Gear:
                case ItemType.GearPart:
                case ItemType.MeleeWeapon:
                case ItemType.WeaponPart:
                case ItemType.Power:
                {
                    return true;
                }
            }
            return false;
        }

        public static List<Entry> GetAddableItems()
        {
            var result = new List<Entry>();
            foreach (var kv in GameInfo.InfoManager.Items.Items)
            {
                if (IsAddable(kv.Key, kv.Value) == false)
                {
                    continue;
                }
                result.Add(new Entry()
                {
                    PartitionName = kv.Key,
                    Definition = kv.Value,
                    DisplayName = GetDisplayName(kv.Key, kv.Value),
                });
            }
            result.Sort((a, b) => string.Compare(a.DisplayName, b.DisplayName, StringComparison.OrdinalIgnoreCase));
            return result;
        }

        public static string GetDisplayName(string partitionName, GameInfo.ItemDefinition definition)
        {
            var name = string.IsNullOrEmpty(definition.Name) ? ShortName(partitionName) : definition.Name;
            var usesTier = definition.Type == ItemType.RangedWeapon ||
                           definition.Type == ItemType.MeleeWeapon ||
                           definition.Type == ItemType.Gear ||
                           definition.Type == ItemType.Research;
            if (usesTier == true && definition.Tier >= 0)
            {
                name += " " + ToRoman(definition.Tier + 1);
            }
            return string.Format(CultureInfo.InvariantCulture, "{0}  [{1}]  {2}", name, definition.Type, partitionName);
        }

        private static string ShortName(string partitionName)
        {
            var i = partitionName.LastIndexOf('/');
            return i >= 0 ? partitionName.Substring(i + 1) : partitionName;
        }

        public static string ToRoman(int n)
        {
            if (n <= 0 || n > 39)
            {
                return "#" + n.ToString(CultureInfo.InvariantCulture);
            }
            var tens = new[] { "", "X", "XX", "XXX" };
            var ones = new[] { "", "I", "II", "III", "IV", "V", "VI", "VII", "VIII", "IX" };
            return tens[n / 10] + ones[n % 10];
        }

        /// <summary>
        /// Rank variants for weapons and armor: definitions with the same name apart from the
        /// trailing _NN and the same item type. Empty if the item has no rank variants.
        /// </summary>
        public static List<RankOption> GetRankOptions(string partitionName, GameInfo.ItemDefinition definition)
        {
            var result = new List<RankOption>();
            if (partitionName == null || definition == null)
            {
                return result;
            }

            if (definition.Type != ItemType.RangedWeapon &&
                definition.Type != ItemType.MeleeWeapon &&
                definition.Type != ItemType.Gear)
            {
                return result;
            }

            var match = _RankRegex.Match(partitionName);
            if (match.Success == false)
            {
                return result;
            }
            var prefix = match.Groups["prefix"].Value;

            for (int rank = 1; rank <= 99; rank++)
            {
                var candidate = prefix + rank.ToString("D2", CultureInfo.InvariantCulture);
                GameInfo.ItemDefinition candidateDefinition;
                if (GameInfo.InfoManager.Items.TryGetValue(candidate, out candidateDefinition) == false ||
                    candidateDefinition.Type != definition.Type)
                {
                    continue;
                }
                result.Add(new RankOption()
                {
                    Rank = rank,
                    PartitionName = candidate,
                    Definition = candidateDefinition,
                });
            }

            if (result.Count < 2)
            {
                result.Clear();
            }
            return result;
        }

        /// <summary>
        /// Creates a new item for a definition, the way the game stores a freshly acquired one.
        /// Values the game sets per save (Unknown1, and Unknown4 for gear) are copied from the
        /// most common value among the existing items, of the same type where possible.
        /// </summary>
        public static ItemData CreateItem(string partitionName,
                                          GameInfo.ItemDefinition definition,
                                          IEnumerable<ItemData> existingItems)
        {
            if (IsAddable(partitionName, definition) == false)
            {
                throw new InvalidOperationException("this item can not be added: " + partitionName);
            }

            var existing = existingItems == null ? new List<ItemData>() : existingItems.ToList();
            var item = ItemData.CreateNew(partitionName.ToLowerInvariant(), definition);

            item.Unknown1 = existing.Count > 0
                                ? existing.GroupBy(i => i.Unknown1).OrderByDescending(g => g.Count()).First().Key
                                : DefaultUnknown1;

            var gear = item as GearItemData;
            if (gear != null)
            {
                var sameType = existing.OfType<GearItemData>()
                                       .Where(i => i.Definition != null && i.Definition.Type == definition.Type)
                                       .ToList();
                gear.Unknown4 = sameType.Count > 0
                                    ? sameType.GroupBy(i => i.Unknown4).OrderByDescending(g => g.Count()).First().Key
                                    : true;
                gear.CustomName = null;
            }

            // RangedWeaponItemData: Unknown5..8 stay 0 (no ammo state / no equipped ammo type),
            // the same as unmodified weapons in the tested saves.
            // PowerItemData: Unknown5..8 stay 0/false.
            return item;
        }
    }
}
