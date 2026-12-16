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
using Gibbed.MassEffectAndromeda.SaveFormats;
using Gibbed.MassEffectAndromeda.SaveFormats.Components;
using Gibbed.MassEffectAndromeda.SaveFormats.Items;
using Agents = Gibbed.MassEffectAndromeda.SaveFormats.Agents;
using CustomizationAgent = Gibbed.MassEffectAndromeda.SaveFormats.ComponentContainerAgents.CustomizationAgent;

namespace Gibbed.MassEffectAndromeda.SaveEdit.Editing
{
    /// <summary>One difference between two states, with a way to take it back.</summary>
    internal class Change
    {
        public string Section { get; set; }
        public string Name { get; set; }
        public string Before { get; set; }
        public string After { get; set; }
        public RiskInfo Risk { get; set; }

        /// <summary>Puts the old value into a state.</summary>
        public Action<EditorState> Revert { get; set; }

        public override string ToString()
        {
            return string.Format("{0}: {1}: {2} -> {3}", this.Section, this.Name, this.Before, this.After);
        }
    }

    /// <summary>
    /// Everything the editor can change in a save, at one moment. Undo, the list of changes and the check after
    /// saving all compare or restore these, so an edit can't be missed because some tab forgot to report it.
    /// States share unchanged items; nothing in a captured state is modified afterwards.
    /// </summary>
    internal class EditorState
    {
        #region Parts
        private class Member
        {
            public int Index;
            public string Name;
            public int[] Values;
        }

        private class Item
        {
            public uint Id;
            public ItemData Data; // private copy
            public byte[] Bytes;
        }

        private class MemberValue
        {
            public readonly Func<SaveFormats.Data.PartyMemberSnapshot, ProgressionComponent, int> Get;
            public readonly Action<SaveFormats.Data.PartyMemberSnapshot, ProgressionComponent, int> Set;

            public MemberValue(Func<SaveFormats.Data.PartyMemberSnapshot, ProgressionComponent, int> get,
                               Action<SaveFormats.Data.PartyMemberSnapshot, ProgressionComponent, int> set)
            {
                this.Get = get;
                this.Set = set;
            }
        }

        private static readonly MemberValue[] _MemberValues =
        {
            new MemberValue((s, p) => p == null ? 0 : p.Level, (s, p, v) => { if (p != null) { p.Level = v; } }),
            new MemberValue((s, p) => s.Level, (s, p, v) => s.Level = v),
            new MemberValue((s, p) => p == null ? 0 : (int)p.Unknown2, (s, p, v) => { if (p != null) { p.Unknown2 = (uint)v; } }),
            new MemberValue((s, p) => p == null ? 0 : (int)p.Unknown3, (s, p, v) => { if (p != null) { p.Unknown3 = (uint)v; } }),
            new MemberValue((s, p) => s.SkillPointCount, (s, p, v) => s.SkillPointCount = v),
            new MemberValue((s, p) => s.LowestPurchasableSkillCost, (s, p, v) => s.LowestPurchasableSkillCost = v),
            new MemberValue((s, p) => s.SkillPointPerLevel, (s, p, v) => s.SkillPointPerLevel = v),
            new MemberValue((s, p) => s.MaximumHealth, (s, p, v) => s.MaximumHealth = v),
            new MemberValue((s, p) => s.MaximumShields, (s, p, v) => s.MaximumShields = v),
        };

        // Values that belong together are shown, and taken back, as one change.
        private static readonly KeyValuePair<string, int[]>[] _MemberLines =
        {
            new KeyValuePair<string, int[]>("Level", new[] { 0, 1 }),
            new KeyValuePair<string, int[]>("Skill points", new[] { 2, 3, 4 }),
            new KeyValuePair<string, int[]>("Lowest purchasable skill cost", new[] { 5 }),
            new KeyValuePair<string, int[]>("Skill points per level", new[] { 6 }),
            new KeyValuePair<string, int[]>("Maximum health", new[] { 7 }),
            new KeyValuePair<string, int[]>("Maximum shields", new[] { 8 }),
        };

        private class ItemField
        {
            public string Name;
            public Func<ItemData, object> Get; // null if the item doesn't have this field
            public Action<ItemData, ItemData> Copy; // from, to
        }

        private static ItemField Field<T>(string name, Func<T, object> get, Action<T, T> copy)
            where T : ItemData
        {
            return new ItemField()
            {
                Name = name,
                Get = i => i is T ? get((T)i) ?? "" : null,
                Copy = (from, to) => copy((T)from, (T)to),
            };
        }

        private static readonly ItemField[] _ItemFields =
        {
            Field<ItemData>("item or rank", i => i.PartitionName, (a, b) => b.ChangeDefinition(a.PartitionName, a.Definition)),
            Field<ItemData>("quantity", i => i.Quantity, (a, b) => b.Quantity = a.Quantity),
            Field<ItemData>("marked as new", i => i.IsNew, (a, b) => b.IsNew = a.IsNew),
            Field<ItemData>("rarity", i => i.Rarity, (a, b) => b.Rarity = a.Rarity),
            Field<GearItemData>("custom name", i => i.CustomName, (a, b) => b.CustomName = a.CustomName),
            Field<GearItemData>("Unknown 4", i => i.Unknown4, (a, b) => b.Unknown4 = a.Unknown4),
            Field<PowerItemData>("Unknown 5", i => i.Unknown5, (a, b) => b.Unknown5 = a.Unknown5),
            Field<PowerItemData>("Unknown 6", i => i.Unknown6, (a, b) => b.Unknown6 = a.Unknown6),
            Field<PowerItemData>("Unknown 7", i => i.Unknown7, (a, b) => b.Unknown7 = a.Unknown7),
            Field<PowerItemData>("Unknown 8", i => i.Unknown8, (a, b) => b.Unknown8 = a.Unknown8),
            Field<RangedWeaponItemData>("Unknown 5", i => i.Unknown5, (a, b) => b.Unknown5 = a.Unknown5),
            Field<RangedWeaponItemData>("Unknown 6", i => i.Unknown6, (a, b) => b.Unknown6 = a.Unknown6),
            Field<RangedWeaponItemData>("Unknown 7", i => i.Unknown7, (a, b) => b.Unknown7 = a.Unknown7),
            Field<RangedWeaponItemData>("Unknown 8", i => i.Unknown8, (a, b) => b.Unknown8 = a.Unknown8),
        };

        private const int _SlotCount = 2;
        #endregion

        #region Fields
        private List<Member> _Members = new List<Member>();
        private List<Item> _Items = new List<Item>();
        private List<KeyValuePair<uint, byte[]>> _RawItems = new List<KeyValuePair<uint, byte[]>>(); // can't be edited
        private CustomizationAgent.ComponentContainer[] _Slots = new CustomizationAgent.ComponentContainer[_SlotCount];
        private uint _NextItemId;
        #endregion

        private EditorState()
        {
        }

        #region Capture
        /// <summary>Reads the current values from the tabs. Unchanged items are shared with the previous state.</summary>
        public static EditorState Capture(ShellViewModel shell, EditorState previous)
        {
            var state = new EditorState();
            foreach (var member in shell.Squad.Members)
            {
                state.AddMember(member.Index, member.Definition.Name, member.Snapshot, member.Data.Progression);
            }

            var known = new Dictionary<uint, Item>();
            if (previous != null)
            {
                foreach (var item in previous._Items)
                {
                    known[item.Id] = item;
                }
            }
            foreach (var viewModel in shell.Inventory.Items)
            {
                var bytes = Encode(viewModel.Data);
                Item item;
                if (known.TryGetValue(viewModel.Id, out item) == false || item.Bytes.SequenceEqual(bytes) == false)
                {
                    item = new Item() { Id = viewModel.Id, Data = (ItemData)viewModel.Data.Clone(), Bytes = bytes };
                }
                state._Items.Add(item);
            }
            foreach (var raw in shell.Inventory.RawItems)
            {
                state._RawItems.Add(new KeyValuePair<uint, byte[]>(raw.Id, raw.DataBytes ?? new byte[0]));
            }

            state._NextItemId = shell.Inventory.NextItemId;
            state.AddSlots(shell.SaveFile.Data);
            return state;
        }

        /// <summary>Reads the values from a save that was just written, the same way the tabs would.</summary>
        public static EditorState Read(SaveData saveData)
        {
            var state = new EditorState();
            var agent = saveData.GetAgent<Agents.PartyManagerAgent>();
            if (agent != null)
            {
                state._NextItemId = agent.NextItemId;
                for (int i = 0; i < agent.Squad.MemberSnapshots.Count; i++)
                {
                    var snapshot = agent.Squad.MemberSnapshots[i];
                    var dataBytes = agent.Squad.MemberRawData[i].DataBytes;
                    GameInfo.PartyMemberDefinition definition;
                    if (snapshot.CharacterId == -1 || dataBytes == null || dataBytes.Length == 0 ||
                        GameInfo.InfoManager.PartyMembers.TryGetValue(
                            snapshot.CharacterId.ToString(CultureInfo.InvariantCulture), out definition) == false)
                    {
                        continue;
                    }

                    var data = new SaveFormats.Data.PartyMember(definition.ExcludePresets, definition.ExcludeProfiles);
                    data.Read(new BitReader(dataBytes));
                    state.AddMember(i, definition.Name, snapshot, data.Progression);
                    if (snapshot.CharacterId == 0 && data.Inventory != null)
                    {
                        state.AddItems(data.Inventory);
                    }
                }
            }
            state.AddSlots(saveData);
            return state;
        }

        private void AddMember(int index,
                               string name,
                               SaveFormats.Data.PartyMemberSnapshot snapshot,
                               ProgressionComponent progression)
        {
            this._Members.Add(new Member()
            {
                Index = index,
                Name = name,
                Values = _MemberValues.Select(v => v.Get(snapshot, progression)).ToArray(),
            });
        }

        private void AddItems(InventoryComponent inventory)
        {
            foreach (var raw in inventory.Items)
            {
                ItemData data = null;
                if (raw.DataBytes != null && raw.DataLength != 0)
                {
                    try
                    {
                        data = InventoryComponent.ReadItemData(new BitReader(raw.DataBytes, raw.DataLength),
                                                               inventory.ReadVersion);
                    }
                    catch (Exception)
                    {
                        // Same as the Inventory tab: kept as raw data.
                        data = null;
                    }
                }

                if (data == null)
                {
                    this._RawItems.Add(new KeyValuePair<uint, byte[]>(raw.Id, raw.DataBytes ?? new byte[0]));
                }
                else
                {
                    this._Items.Add(new Item() { Id = raw.Id, Data = data, Bytes = Encode(data) });
                }
            }
        }

        private void AddSlots(SaveData saveData)
        {
            for (uint i = 0; i < _SlotCount; i++)
            {
                this._Slots[i] = CustomizationFile.GetSlot(saveData, i + 1);
            }
        }

        private static byte[] Encode(ItemData item)
        {
            var writer = new BitWriter(0x200);
            InventoryComponent.WriteItemData(writer, item);
            return writer.GetBytes();
        }
        #endregion

        #region Compare
        private static bool IsSameSlot(CustomizationAgent.ComponentContainer a, CustomizationAgent.ComponentContainer b)
        {
            if (ReferenceEquals(a, b) == true)
            {
                return true;
            }
            if (a == null || b == null)
            {
                return false;
            }
            int lengthA, lengthB;
            var bytesA = CustomizationFile.EncodeSlot(a, out lengthA);
            var bytesB = CustomizationFile.EncodeSlot(b, out lengthB);
            return lengthA == lengthB && bytesA.SequenceEqual(bytesB);
        }

        public bool IsSame(EditorState other)
        {
            return this._NextItemId == other._NextItemId &&
                   this._Members.Count == other._Members.Count &&
                   this._Members.Zip(other._Members, (a, b) => a.Index == b.Index && a.Values.SequenceEqual(b.Values)).All(v => v) &&
                   this._Items.Count == other._Items.Count &&
                   this._Items.Zip(other._Items, IsSameItem).All(v => v) &&
                   this._RawItems.Count == other._RawItems.Count &&
                   this._RawItems.Zip(other._RawItems, (a, b) => a.Key == b.Key && a.Value.SequenceEqual(b.Value)).All(v => v) &&
                   this._Slots.Zip(other._Slots, IsSameSlot).All(v => v);
        }

        private static bool IsSameItem(Item a, Item b)
        {
            return ReferenceEquals(a, b) == true || (a.Id == b.Id && a.Bytes.SequenceEqual(b.Bytes) == true);
        }

        /// <summary>Lists what changed from one state to another.</summary>
        public static List<Change> Compare(EditorState before, EditorState after)
        {
            var changes = new List<Change>();
            foreach (var member in after._Members)
            {
                var old = before._Members.FirstOrDefault(m => m.Index == member.Index);
                if (old != null)
                {
                    CompareMember(changes, old, member);
                }
            }
            CompareItems(changes, before, after);

            for (int i = 0; i < _SlotCount; i++)
            {
                if (IsSameSlot(before._Slots[i], after._Slots[i]) == true)
                {
                    continue;
                }
                var slot = i;
                changes.Add(new Change()
                {
                    Section = "Customization",
                    Risk = RiskInfo.Customization,
                    Name = Core.FaceCard.GetName((uint)i + 1) + "'s face",
                    Before = DescribeSlot(before._Slots[i]),
                    After = "replaced, " + DescribeSlot(after._Slots[i]),
                    Revert = s => s._Slots[slot] = before._Slots[slot],
                });
            }
            return changes;
        }

        private static string DescribeSlot(CustomizationAgent.ComponentContainer slot)
        {
            return slot == null ? "empty" : string.Format("{0} components", slot.Components.Count);
        }

        private static void CompareMember(List<Change> changes, Member before, Member after)
        {
            foreach (var line in _MemberLines)
            {
                var values = line.Value.Where(i => before.Values[i] != after.Values[i]).ToList();
                if (values.Count == 0)
                {
                    continue;
                }
                var indices = line.Value;
                var offset = line.Key == "Level" ? ProgressionComponent.DisplayLevelOffset : 0;
                changes.Add(new Change()
                {
                    Section = "Squad",
                    Risk = RiskInfo.ForMember(line.Key),
                    Name = after.Name + ": " + line.Key,
                    Before = (before.Values[values[0]] + offset).ToString(CultureInfo.CurrentCulture),
                    After = (after.Values[values[0]] + offset).ToString(CultureInfo.CurrentCulture),
                    Revert = s =>
                    {
                        var member = s._Members.First(m => m.Index == before.Index);
                        foreach (var i in indices)
                        {
                            member.Values[i] = before.Values[i];
                        }
                    },
                });
            }
        }

        private static void CompareItems(List<Change> changes, EditorState before, EditorState after)
        {
            // IDs are unique in practice. If not, the first one counts, and the check after saving would catch it.
            var lookupBefore = before._Items.GroupBy(i => i.Id).ToDictionary(g => g.Key, g => g.First());
            var lookupAfter = after._Items.GroupBy(i => i.Id).ToDictionary(g => g.Key, g => g.First());

            foreach (var item in after._Items)
            {
                Item old;
                if (lookupBefore.TryGetValue(item.Id, out old) == false)
                {
                    var id = item.Id;
                    changes.Add(new Change()
                    {
                        Section = "Inventory",
                        Risk = RiskInfo.ForNewItem(item.Data),
                        Name = Describe(item),
                        Before = "(not in the save)",
                        After = "added, quantity " + item.Data.Quantity.ToString(CultureInfo.CurrentCulture),
                        Revert = s => s.RemoveItem(id, before),
                    });
                }
                else if (IsSameItem(old, item) == false)
                {
                    CompareItem(changes, old, item);
                }
            }

            foreach (var item in before._Items.Where(i => lookupAfter.ContainsKey(i.Id) == false))
            {
                var old = item;
                changes.Add(new Change()
                {
                    Section = "Inventory",
                    Risk = RiskInfo.ForDeletedItem(item.Data),
                    Name = Describe(item),
                    Before = "quantity " + item.Data.Quantity.ToString(CultureInfo.CurrentCulture),
                    After = "deleted",
                    Revert = s => s.InsertItem(old, before),
                });
            }
        }

        private static void CompareItem(List<Change> changes, Item before, Item after)
        {
            var id = after.Id;
            var fields = before.Data.GetType() == after.Data.GetType()
                             ? _ItemFields.Where(f => f.Get(after.Data) != null &&
                                                      f.Get(before.Data).Equals(f.Get(after.Data)) == false).ToList()
                             : new List<ItemField>();

            // Check that the fields explain the whole difference. If not, the item is one single change.
            var check = (ItemData)after.Data.Clone();
            fields.ForEach(f => f.Copy(before.Data, check));
            if (fields.Count == 0 || Encode(check).SequenceEqual(before.Bytes) == false)
            {
                changes.Add(new Change()
                {
                    Section = "Inventory",
                    Risk = RiskInfo.UnknownValue,
                    Name = Describe(after),
                    Before = "original data",
                    After = "changed",
                    Revert = s => s.ReplaceItem(id, d => (ItemData)before.Data.Clone()),
                });
                return;
            }

            foreach (var field in fields)
            {
                var current = field;
                changes.Add(new Change()
                {
                    Section = "Inventory",
                    Risk = RiskInfo.ForItemField(after.Data, field.Name),
                    Name = Describe(before) + ": " + field.Name,
                    Before = DescribeValue(before, field),
                    After = DescribeValue(after, field),
                    Revert = s => s.ReplaceItem(
                        id,
                        d =>
                        {
                            var data = (ItemData)d.Clone();
                            current.Copy(before.Data, data);
                            return data;
                        }),
                });
            }
        }

        private static string DescribeValue(Item item, ItemField field)
        {
            if (field.Copy == _ItemFields[0].Copy)
            {
                return new Items.ItemViewModel(item.Id, item.Data).DisplayName;
            }
            var text = Convert.ToString(field.Get(item.Data), CultureInfo.CurrentCulture);
            return text.Length == 0 ? "(none)" : text;
        }

        private static string Describe(Item item)
        {
            return string.Format("{0} (item {1})", new Items.ItemViewModel(item.Id, item.Data).DisplayName, item.Id);
        }
        #endregion

        #region Recipe
        /// <summary>
        /// The edits between two states as a recipe. Edits that make no sense in another save, or that aren't
        /// allowed in recipes, are listed in leftOut.
        /// </summary>
        public static Recipe CreateRecipe(EditorState before, EditorState after, List<string> leftOut)
        {
            var recipe = new Recipe();
            foreach (var member in after._Members)
            {
                var old = before._Members.FirstOrDefault(m => m.Index == member.Index);
                if (old == null)
                {
                    continue;
                }
                if (old.Values[0] != member.Values[0])
                {
                    recipe.Edits.Add(new Recipe.Edit()
                    {
                        Type = Recipe.LevelEdit,
                        Member = member.Name,
                        Value = member.Values[0] + ProgressionComponent.DisplayLevelOffset,
                    });
                }
                if (old.Values[2] != member.Values[2])
                {
                    recipe.Edits.Add(new Recipe.Edit()
                    {
                        Type = Recipe.SkillPointsEdit,
                        Member = member.Name,
                        Value = member.Values[2],
                    });
                }
                for (int i = 5; i < member.Values.Length; i++)
                {
                    if (old.Values[i] != member.Values[i])
                    {
                        leftOut.Add(member.Name + ": " + _MemberLines.First(l => l.Value.Contains(i)).Key +
                                    " (unknown effect)");
                    }
                }
            }

            var lookup = before._Items.GroupBy(i => i.Id).ToDictionary(g => g.Key, g => g.First());
            foreach (var item in after._Items)
            {
                Item old;
                lookup.TryGetValue(item.Id, out old);
                if (old == null || IsSameItem(old, item) == false)
                {
                    AddItemEdit(recipe, old, item, leftOut);
                }
            }

            var remaining = new HashSet<uint>(after._Items.Select(i => i.Id));
            leftOut.AddRange(before._Items.Where(i => remaining.Contains(i.Id) == false)
                                   .Select(i => Describe(i) + ": deleted (another save has other items)"));
            for (int i = 0; i < _SlotCount; i++)
            {
                if (IsSameSlot(before._Slots[i], after._Slots[i]) == false)
                {
                    leftOut.Add(Core.FaceCard.GetName((uint)i + 1) + "'s face (export it on the Customization tab)");
                }
            }

            // Anything the checks refuse is left out too, so a recipe can always be loaded again.
            foreach (var edit in recipe.Edits.ToArray())
            {
                var problem = Recipe.GetProblem(edit);
                if (problem != null)
                {
                    recipe.Edits.Remove(edit);
                    leftOut.Add((edit.Name ?? edit.Member) + ": " + problem);
                }
            }
            return recipe;
        }

        private static void AddItemEdit(Recipe recipe, Item before, Item after, List<string> leftOut)
        {
            var name = new Items.ItemViewModel(after.Id, after.Data).DisplayName;
            if (AddableItems.IsOffered(after.Data.PartitionName, after.Data.Definition) == false)
            {
                leftOut.Add(Describe(after) + ": protected, or not an item that can be added");
                return;
            }

            if (Recipe.IsStackable(after.Data.Definition) == true)
            {
                if (before == null || before.Data.Quantity != after.Data.Quantity)
                {
                    // A higher amount in the other save only has to go down if this edit lowered it too.
                    recipe.Edits.Add(new Recipe.Edit()
                    {
                        Type = Recipe.QuantityEdit,
                        Item = after.Data.PartitionName,
                        Name = name,
                        Value = after.Data.Quantity,
                        AtLeast = before == null || before.Data.Quantity < after.Data.Quantity,
                    });
                }
                if (before != null && before.Data.Rarity != after.Data.Rarity)
                {
                    leftOut.Add(Describe(after) + ": rarity of a material");
                }
                return;
            }

            var gear = (GearItemData)after.Data;
            var oldGear = before == null ? null : before.Data as GearItemData;
            var customName = (oldGear == null ? "" : oldGear.CustomName ?? "") == (gear.CustomName ?? "")
                                 ? null
                                 : gear.CustomName ?? "";
            if (gear.Quantity != (before == null ? 1 : before.Data.Quantity))
            {
                leftOut.Add(Describe(after) + ": quantity of a weapon or armor");
            }

            if (before == null)
            {
                if (gear.Mods.Any(m => m.Value != null) || gear.AugmentationItemHashes.Count > 0)
                {
                    leftOut.Add(Describe(after) + ": its mods and augmentations (the item itself is in the recipe)");
                }
                var rarity = gear.Rarity == (int)ItemRarity.None ? (int?)null : gear.Rarity;

                // The same new items become one edit with a number of copies.
                var same = recipe.Edits.FirstOrDefault(
                    e => e.Type == Recipe.AddEdit && e.Item == gear.PartitionName && e.CustomName == customName &&
                         e.Rarity == rarity && e.Value < 50);
                if (same != null)
                {
                    same.Value++;
                    return;
                }
                recipe.Edits.Add(new Recipe.Edit()
                {
                    Type = Recipe.AddEdit,
                    Item = gear.PartitionName,
                    Name = name,
                    Value = 1,
                    CustomName = customName,
                    Rarity = rarity,
                });
                return;
            }

            var to = before.Data.PartitionName == gear.PartitionName ? null : gear.PartitionName;
            var newRarity = before.Data.Rarity == gear.Rarity ? (int?)null : gear.Rarity;
            if (to != null || customName != null || newRarity != null)
            {
                recipe.Edits.Add(new Recipe.Edit()
                {
                    Type = Recipe.ChangeEdit,
                    Item = before.Data.PartitionName,
                    Name = new Items.ItemViewModel(before.Id, before.Data).DisplayName,
                    To = to,
                    CustomName = customName,
                    Rarity = newRarity,
                });
            }
            if (_ItemFields.Any(f => f.Name.StartsWith("Unknown", StringComparison.Ordinal) == true &&
                                     f.Get(gear) != null && f.Get(before.Data).Equals(f.Get(gear)) == false) == true)
            {
                leftOut.Add(Describe(after) + ": unknown values");
            }
        }
        #endregion

        #region Change
        /// <summary>A copy of this state with some changes taken back.</summary>
        public EditorState Without(IEnumerable<Change> changes)
        {
            var state = new EditorState()
            {
                _Members = this._Members.Select(m => new Member()
                {
                    Index = m.Index,
                    Name = m.Name,
                    Values = (int[])m.Values.Clone(),
                }).ToList(),
                _Items = this._Items.ToList(),
                _RawItems = this._RawItems,
                _Slots = (CustomizationAgent.ComponentContainer[])this._Slots.Clone(),
                _NextItemId = this._NextItemId,
            };
            foreach (var change in changes)
            {
                change.Revert(state);
            }
            return state;
        }

        private void RemoveItem(uint id, EditorState original)
        {
            this._Items.RemoveAll(i => i.Id == id);

            // Without any added items, the counter for new item IDs goes back too.
            if (this._Items.All(i => original._Items.Any(o => o.Id == i.Id)) == true)
            {
                this._NextItemId = original._NextItemId;
            }
        }

        // Back to where it was: right after the nearest earlier item that still exists.
        private void InsertItem(Item item, EditorState original)
        {
            var position = 0;
            for (int i = original._Items.IndexOf(item) - 1; i >= 0; i--)
            {
                var index = this._Items.FindIndex(o => o.Id == original._Items[i].Id);
                if (index >= 0)
                {
                    position = index + 1;
                    break;
                }
            }
            this._Items.Insert(position, item);
        }

        private void ReplaceItem(uint id, Func<ItemData, ItemData> change)
        {
            var index = this._Items.FindIndex(i => i.Id == id);
            var data = change(this._Items[index].Data);
            this._Items[index] = new Item() { Id = id, Data = data, Bytes = Encode(data) };
        }

        /// <summary>Puts this state into the tabs. Items that didn't change keep their place in the list.</summary>
        public void Restore(ShellViewModel shell)
        {
            foreach (var member in this._Members)
            {
                var viewModel = shell.Squad.Members.First(m => m.Index == member.Index);
                for (int i = 0; i < _MemberValues.Length; i++)
                {
                    _MemberValues[i].Set(viewModel.Snapshot, viewModel.Data.Progression, member.Values[i]);
                }
                viewModel.Refresh();
            }

            this.RestoreItems(shell.Inventory);
            shell.Inventory.NextItemId = this._NextItemId;

            var agent = shell.SaveFile.Data.GetComponentContainerAgent<CustomizationAgent>();
            if (agent != null)
            {
                for (uint i = 0; i < _SlotCount; i++)
                {
                    if (agent.ComponentContainers.ContainsKey(i + 1) == true)
                    {
                        agent.ComponentContainers[i + 1] = this._Slots[i];
                    }
                }
                shell.Customization.ImportData(shell.SaveFile.Data);
            }
        }

        private void RestoreItems(Core.InventoryViewModel inventory)
        {
            var selectedId = inventory.SelectedItem == null ? (uint?)null : inventory.SelectedItem.Id;
            var items = inventory.Items;
            var current = items.GroupBy(i => i.Id).ToDictionary(g => g.Key, g => g.First());
            var wanted = new List<Items.ItemViewModel>();
            foreach (var item in this._Items)
            {
                Items.ItemViewModel viewModel;
                if (current.TryGetValue(item.Id, out viewModel) == false ||
                    wanted.Contains(viewModel) == true ||
                    Encode(viewModel.Data).SequenceEqual(item.Bytes) == false)
                {
                    viewModel = Core.InventoryViewModel.CreateViewModel(item.Id, (ItemData)item.Data.Clone());
                }
                wanted.Add(viewModel);
            }

            var keep = new HashSet<Items.ItemViewModel>(wanted);
            for (int i = items.Count - 1; i >= 0; i--)
            {
                if (keep.Contains(items[i]) == false)
                {
                    items.RemoveAt(i);
                }
            }
            for (int i = 0; i < wanted.Count; i++)
            {
                if (i >= items.Count || ReferenceEquals(items[i], wanted[i]) == false)
                {
                    items.Insert(i, wanted[i]);
                }
            }
            if (items.Count != wanted.Count)
            {
                // Only possible if the order changed, which the editor never does.
                items.Clear();
                wanted.ForEach(items.Add);
            }

            inventory.SelectedItem = items.FirstOrDefault(i => i.Id == selectedId);
        }
        #endregion
    }
}
