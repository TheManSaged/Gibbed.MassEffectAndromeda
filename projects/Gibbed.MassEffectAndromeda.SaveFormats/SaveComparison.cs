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
using Gibbed.MassEffectAndromeda.FileFormats;
using Gibbed.MassEffectAndromeda.SaveFormats.Components;
using Gibbed.MassEffectAndromeda.SaveFormats.Items;

namespace Gibbed.MassEffectAndromeda.SaveFormats
{
    public enum SaveDifferenceCategory
    {
        Metadata,
        Progression,
        Inventory,
        PlotFlag,
    }

    /// <summary>One value that differs between two saves.</summary>
    public class SaveDifference
    {
        /// <summary>Shown when the entry doesn't exist in one of the saves.</summary>
        public const string NotPresent = "(not present)";

        public SaveDifferenceCategory Category { get; internal set; }

        public string CategoryText
        {
            get { return this.Category == SaveDifferenceCategory.PlotFlag ? "Plot flag" : this.Category.ToString(); }
        }

        /// <summary>Kind of value: item type, plot flag type, or empty.</summary>
        public string Type { get; internal set; }

        /// <summary>Readable name, or empty if there is none (plot flags).</summary>
        public string Name { get; internal set; }

        /// <summary>Raw ID: metadata key hash, progression field, item ID, or plot flag GUID.</summary>
        public string Id { get; internal set; }

        public string ValueA { get; internal set; }
        public string ValueB { get; internal set; }

        /// <summary>The name, with the type in front if there is one.</summary>
        public string Title
        {
            get
            {
                return string.IsNullOrEmpty(this.Name) == true
                           ? this.Type
                           : string.IsNullOrEmpty(this.Type) == true ? this.Name : this.Type + ": " + this.Name;
            }
        }

        /// <summary>Differs in almost any two saves: when it was saved, and the play time.</summary>
        public bool IsTime
        {
            get
            {
                return this.Category == SaveDifferenceCategory.Metadata &&
                       (this.Name == "DateTime" || this.Name == "TotalPlaytime");
            }
        }

        /// <summary>A plot value that is a position and direction.</summary>
        public bool IsPosition
        {
            get { return this.Category == SaveDifferenceCategory.PlotFlag && this.Type == "Transform"; }
        }

        public override string ToString()
        {
            return string.Join("\t", this.CategoryText, this.Type, this.Name, this.Id, this.ValueA, this.ValueB);
        }
    }

    /// <summary>
    /// Compares the metadata, Ryder's progression, Ryder's inventory quantities and the plot flags
    /// of two saves (PC or PS4). Nothing else in the saves is compared, and neither is changed.
    /// </summary>
    public class SaveComparison
    {
        private readonly List<SaveDifference> _Differences = new List<SaveDifference>();
        private readonly List<string> _Notes = new List<string>();

        private SaveComparison()
        {
        }

        public List<SaveDifference> Differences
        {
            get { return this._Differences; }
        }

        /// <summary>Things the user should know that aren't differences in a compared value.</summary>
        public List<string> Notes
        {
            get { return this._Notes; }
        }

        public int Count(SaveDifferenceCategory category)
        {
            return this._Differences.Count(d => d.Category == category);
        }

        public static SaveComparison Compare(SaveFile a, SaveFile b)
        {
            if (a == null)
            {
                throw new ArgumentNullException("a");
            }

            if (b == null)
            {
                throw new ArgumentNullException("b");
            }

            var comparison = new SaveComparison();
            comparison.CompareMetadata(a.MetaHeader, b.MetaHeader);

            var ryderA = comparison.ReadRyder(a.Data, "A");
            var ryderB = comparison.ReadRyder(b.Data, "B");
            comparison.CompareProgression(ryderA == null ? null : ryderA.Progression,
                                          ryderB == null ? null : ryderB.Progression);
            comparison.CompareInventory(ryderA == null ? null : ryderA.Inventory,
                                        ryderB == null ? null : ryderB.Inventory);
            comparison.ComparePlot(comparison.GetPlot(a.Data, "A"), comparison.GetPlot(b.Data, "B"));
            return comparison;
        }

        private void Add(SaveDifferenceCategory category, string type, string name, string id, string a, string b)
        {
            this._Differences.Add(new SaveDifference()
            {
                Category = category,
                Type = type,
                Name = name,
                Id = id,
                ValueA = a ?? SaveDifference.NotPresent,
                ValueB = b ?? SaveDifference.NotPresent,
            });
        }

        #region Metadata
        private void CompareMetadata(SaveMetaHeader a, SaveMetaHeader b)
        {
            var entriesA = GetMetadata(a);
            var entriesB = GetMetadata(b);
            foreach (var hash in entriesA.Keys.Union(entriesB.Keys))
            {
                SaveMetaEntry entryA, entryB;
                entriesA.TryGetValue(hash, out entryA);
                entriesB.TryGetValue(hash, out entryB);
                if (entryA != null && entryB != null && entryA.Value == entryB.Value)
                {
                    continue;
                }
                var entry = entryA ?? entryB;
                this.Add(SaveDifferenceCategory.Metadata,
                         "",
                         entry.NameText,
                         entry.HashText,
                         FormatMetadata(entryA),
                         FormatMetadata(entryB));
            }
        }

        // A key that occurs more than once is compared as one entry with all its values.
        private static Dictionary<uint, SaveMetaEntry> GetMetadata(SaveMetaHeader header)
        {
            return SaveMetaEntry.GetEntries(header)
                                .GroupBy(e => e.Hash)
                                .ToDictionary(g => g.Key,
                                              g => new SaveMetaEntry(g.Key, string.Join(" | ", g.Select(e => e.Value))));
        }

        private static string FormatMetadata(SaveMetaEntry entry)
        {
            if (entry == null)
            {
                return null;
            }
            return entry.DisplayValue == entry.Value
                       ? entry.Value
                       : string.Format(CultureInfo.InvariantCulture, "{0} ({1})", entry.Value, entry.DisplayValue);
        }
        #endregion

        #region Ryder
        private Data.PartyMember ReadRyder(SaveData data, string label)
        {
            var agent = data.GetAgent<Agents.PartyManagerAgent>();
            GameInfo.PartyMemberDefinition definition;
            if (agent != null && GameInfo.InfoManager.PartyMembers.TryGetValue("0", out definition) == true)
            {
                for (int i = 0; i < agent.Squad.MemberSnapshots.Count; i++)
                {
                    if (agent.Squad.MemberSnapshots[i].CharacterId != 0)
                    {
                        continue;
                    }

                    var dataBytes = agent.Squad.MemberRawData[i].DataBytes;
                    if (dataBytes == null || dataBytes.Length == 0)
                    {
                        continue;
                    }

                    var member = new Data.PartyMember(definition.ExcludePresets, definition.ExcludeProfiles);
                    member.Read(new BitReader(dataBytes));
                    return member;
                }
            }

            this._Notes.Add("Save " + label + " has no data for Ryder, so its progression and inventory count as empty.");
            return null;
        }

        private void CompareProgression(ProgressionComponent a, ProgressionComponent b)
        {
            var valuesA = GetProgressionValues(a);
            var valuesB = GetProgressionValues(b);
            var lookupA = valuesA.ToDictionary(v => v.Item1);
            var lookupB = valuesB.ToDictionary(v => v.Item1);
            foreach (var value in valuesA.Concat(valuesB.Where(v => lookupA.ContainsKey(v.Item1) == false)))
            {
                Tuple<string, string, string> valueA, valueB;
                lookupA.TryGetValue(value.Item1, out valueA);
                lookupB.TryGetValue(value.Item1, out valueB);
                if (valueA != null && valueB != null && valueA.Item3 == valueB.Item3)
                {
                    continue;
                }
                this.Add(SaveDifferenceCategory.Progression,
                         "",
                         value.Item2,
                         value.Item1,
                         valueA == null ? null : valueA.Item3,
                         valueB == null ? null : valueB.Item3);
            }
        }

        // field, readable name, value
        private static List<Tuple<string, string, string>> GetProgressionValues(ProgressionComponent progression)
        {
            var values = new List<Tuple<string, string, string>>();
            if (progression == null)
            {
                return values;
            }

            Action<string, string, IFormattable> add =
                (field, name, value) => values.Add(Tuple.Create(field, name, Format(value)));

            add("Level", "Level (as in the game)", progression.Level + ProgressionComponent.DisplayLevelOffset);
            add("Unknown1", "Progress to next level", progression.Unknown1);
            add("Unknown2", "Unspent skill points", progression.Unknown2);
            add("Unknown3", "Unspent skill points (second copy)", progression.Unknown3);

            for (int i = 0; i < progression.SkillGroups.Count; i++)
            {
                var lines = progression.SkillGroups[i].SkillLines;
                for (int j = 0; j < lines.Count; j++)
                {
                    var field = string.Format(CultureInfo.InvariantCulture, "SkillGroups[{0}].SkillLines[{1}]", i, j);
                    add(field + ".Unknown", "Skill (unknown value)", lines[j].Unknown);
                    for (int k = 0; k < lines[j].SkillRanks.Count; k++)
                    {
                        add(field + ".SkillRanks[" + Format(k) + "]", "Skill rank", lines[j].SkillRanks[k]);
                    }
                }
            }

            add("CurrentProfileId", "Active profile", progression.CurrentProfileId);
            for (int i = 0; i < progression.Profiles.Count; i++)
            {
                var field = "Profiles[" + Format(i) + "]";
                add(field + ".Level", "Profile level", progression.Profiles[i].Level);
                values.Add(Tuple.Create(field + ".IsNew", "Profile marked as new", progression.Profiles[i].IsNew.ToString()));
            }

            add("CurrentPresetIndex", "Active favorite", progression.CurrentPresetIndex);
            for (int i = 0; i < progression.Presets.Count; i++)
            {
                var preset = progression.Presets[i];
                var field = "Presets[" + Format(i) + "]";
                add(field + ".ProfileId", "Favorite: profile", preset.ProfileId);
                for (int j = 0; j < preset.Powers.Count; j++)
                {
                    var power = field + ".Powers[" + Format(j) + "]";
                    add(power + ".Id", "Favorite: power", preset.Powers[j].Id);
                    add(power + ".Unknown1", "Favorite: power (unknown value)", preset.Powers[j].Unknown1);
                    add(power + ".Unknown2", "Favorite: power (unknown value)", preset.Powers[j].Unknown2);
                    add(power + ".Unknown3", "Favorite: power (unknown value)", preset.Powers[j].Unknown3);
                }
            }
            return values;
        }
        #endregion

        #region Inventory
        private class Stack
        {
            public uint Id;
            public ItemData Item; // null if the item couldn't be read
            public InventoryComponent.RawItemData Raw;
        }

        private static List<Stack> GetStacks(InventoryComponent inventory)
        {
            var stacks = new List<Stack>();
            if (inventory == null)
            {
                return stacks;
            }

            foreach (var raw in inventory.Items)
            {
                var stack = new Stack() { Id = raw.Id, Raw = raw };
                try
                {
                    stack.Item = InventoryComponent.ReadItemData(new BitReader(raw.DataBytes, raw.DataLength),
                                                                inventory.ReadVersion);
                }
                catch (Exception)
                {
                    // Same as the Inventory tab: items the editor doesn't know are kept as raw data.
                    stack.Item = null;
                }
                stacks.Add(stack);
            }
            return stacks;
        }

        private void CompareInventory(InventoryComponent a, InventoryComponent b)
        {
            var remainingA = GetStacks(a);
            var remainingB = GetStacks(b);
            var pairs = new List<Tuple<Stack, Stack>>();

            // The same item normally keeps its ID. If not (another playthrough, or the item was
            // replaced), match by item, preferring equal quantities so that fewer stacks differ.
            Match(remainingA, remainingB, pairs, (x, y) => x.Id == y.Id && IsSameItem(x, y));
            Match(remainingA, remainingB, pairs, (x, y) => IsSameKnownItem(x, y) && x.Item.Quantity == y.Item.Quantity);
            Match(remainingA, remainingB, pairs, IsSameKnownItem);

            int otherDifferences = 0;
            foreach (var pair in pairs)
            {
                if (pair.Item1.Item == null)
                {
                    if (GetData(pair.Item1).SequenceEqual(GetData(pair.Item2)) == false)
                    {
                        this.AddStack(pair.Item1, pair.Item2);
                    }
                }
                else if (pair.Item1.Item.Quantity != pair.Item2.Item.Quantity)
                {
                    this.AddStack(pair.Item1, pair.Item2);
                }
                else if (GetData(pair.Item1).SequenceEqual(GetData(pair.Item2)) == false)
                {
                    otherDifferences++;
                }
            }

            remainingA.ForEach(s => this.AddStack(s, null));
            remainingB.ForEach(s => this.AddStack(null, s));

            if (otherDifferences > 0)
            {
                this._Notes.Add(string.Format(CultureInfo.InvariantCulture,
                                              "{0} item(s) have the same quantity but other differences, such as mods, " +
                                              "ammo, a custom name or the \"new\" mark. These aren't listed.",
                                              otherDifferences));
            }
        }

        private static void Match(List<Stack> remainingA,
                                  List<Stack> remainingB,
                                  List<Tuple<Stack, Stack>> pairs,
                                  Func<Stack, Stack, bool> isMatch)
        {
            foreach (var a in remainingA.ToArray())
            {
                var index = remainingB.FindIndex(b => isMatch(a, b));
                if (index < 0)
                {
                    continue;
                }
                pairs.Add(Tuple.Create(a, remainingB[index]));
                remainingB.RemoveAt(index);
                remainingA.Remove(a);
            }
        }

        private static bool IsSameItem(Stack a, Stack b)
        {
            return a.Item == null || b.Item == null
                       ? a.Item == null && b.Item == null
                       : a.Item.PartitionName == b.Item.PartitionName;
        }

        private static bool IsSameKnownItem(Stack a, Stack b)
        {
            return a.Item != null && IsSameItem(a, b) == true;
        }

        // Encoded the same way for both saves, so only real differences count.
        private static byte[] GetData(Stack stack)
        {
            if (stack.Item == null)
            {
                return stack.Raw.DataBytes ?? new byte[0];
            }
            var writer = new BitWriter(0x1000);
            InventoryComponent.WriteItemData(writer, stack.Item);
            return writer.GetBytes();
        }

        private void AddStack(Stack a, Stack b)
        {
            var stack = a ?? b;
            var id = Format(stack.Id);
            if (a != null && b != null && a.Id != b.Id)
            {
                id += " / " + Format(b.Id);
            }
            this.Add(SaveDifferenceCategory.Inventory,
                     stack.Item == null ? "Unknown" : stack.Item.Definition.Type.ToString(),
                     stack.Item == null
                         ? "(item the editor can't read)"
                         : GetItemName(stack.Item),
                     id,
                     FormatStack(a),
                     FormatStack(b));
        }

        private static string GetItemName(ItemData item)
        {
            return string.IsNullOrEmpty(item.Definition.Name) == true
                       ? item.PartitionName
                       : string.Format(CultureInfo.InvariantCulture, "{0} ({1})", item.Definition.Name, item.PartitionName);
        }

        private static string FormatStack(Stack stack)
        {
            if (stack == null)
            {
                return null;
            }
            return stack.Item != null
                       ? Format(stack.Item.Quantity)
                       : "raw " + BitConverter.ToString(GetData(stack)).Replace("-", "");
        }
        #endregion

        #region Plot
        private Data.Plot GetPlot(SaveData data, string label)
        {
            var agent = data.GetAgent<Agents.PlotAgent>();
            if (agent != null)
            {
                return agent.Plot;
            }
            this._Notes.Add("Save " + label + " has no plot data, so its plot flags count as not present.");
            return new Data.Plot();
        }

        private void ComparePlot(Data.Plot a, Data.Plot b)
        {
            this.ComparePlotValues("Boolean", a.Bools, b.Bools, v => v.ToString());
            this.ComparePlotValues("Integer", a.Ints, b.Ints, v => Format(v));
            this.ComparePlotValues("Float", a.Floats, b.Floats, v => Format(v));
            this.ComparePlotValues("Transform", a.Transforms, b.Transforms, FormatTransform);
            this.ComparePlotValues("Unknown", Group(a.Unknown), Group(b.Unknown), v => v);
        }

        // A key can occur more than once here. All its values are compared as one.
        private static Dictionary<uint, string> Group(IEnumerable<KeyValuePair<uint, Guid>> entries)
        {
            return entries.GroupBy(kv => kv.Key)
                          .ToDictionary(g => g.Key, g => string.Join(" | ", g.Select(kv => kv.Value.ToString())));
        }

        private void ComparePlotValues<TKey, TValue>(string type,
                                                     Dictionary<TKey, TValue> a,
                                                     Dictionary<TKey, TValue> b,
                                                     Func<TValue, string> format)
        {
            foreach (var key in a.Keys.Union(b.Keys).OrderBy(k => k.ToString(), StringComparer.Ordinal))
            {
                TValue value;
                var valueA = a.TryGetValue(key, out value) == true ? format(value) : null;
                var valueB = b.TryGetValue(key, out value) == true ? format(value) : null;
                if (valueA != valueB)
                {
                    this.Add(SaveDifferenceCategory.PlotFlag, type, "", key.ToString(), valueA, valueB);
                }
            }
        }

        private static string FormatTransform(Transform t)
        {
            return string.Join(" ",
                               new[] { t.Right, t.Up, t.Forward, t.Translate }.Select(
                                   v => "(" + Format(v.X) + ", " + Format(v.Y) + ", " + Format(v.Z) + ")"));
        }
        #endregion

        // Floats use 9 digits, so two different values never look the same.
        private static string Format(IFormattable value)
        {
            return value.ToString(value is float ? "G9" : null, CultureInfo.InvariantCulture);
        }
    }
}
