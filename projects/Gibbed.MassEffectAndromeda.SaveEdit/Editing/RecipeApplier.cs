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
using System.Linq;
using Gibbed.MassEffectAndromeda.GameInfo;
using Gibbed.MassEffectAndromeda.SaveFormats;
using Gibbed.MassEffectAndromeda.SaveFormats.Items;

namespace Gibbed.MassEffectAndromeda.SaveEdit.Editing
{
    /// <summary>Puts the edits of a recipe into the open save, as if they were made by hand, in one undo step.</summary>
    internal class RecipeApplier
    {
        private readonly ShellViewModel _Shell;
        private readonly List<string> _Skipped = new List<string>();
        private readonly HashSet<Items.ItemViewModel> _Changed = new HashSet<Items.ItemViewModel>();
        private int _AppliedCount;

        public RecipeApplier(ShellViewModel shell)
        {
            this._Shell = shell;
        }

        public int AppliedCount
        {
            get { return this._AppliedCount; }
        }

        /// <summary>Edits that weren't needed or don't fit this save, with the reason.</summary>
        public List<string> Skipped
        {
            get { return this._Skipped; }
        }

        public void Apply(Recipe recipe)
        {
            this._Shell.Tracker.Flush();
            foreach (var edit in recipe.Edits)
            {
                var problem = Recipe.GetProblem(edit) ?? this.Apply(edit);
                if (problem == null)
                {
                    this._AppliedCount++;
                }
                else
                {
                    this._Skipped.Add(Describe(edit) + ": " + problem);
                }
            }
            this._Shell.Tracker.Flush();
        }

        /// <summary>Null if the edit was made, otherwise why not.</summary>
        private string Apply(Recipe.Edit edit)
        {
            switch (edit.Type)
            {
                case Recipe.LevelEdit:
                case Recipe.SkillPointsEdit:
                {
                    return this.ApplyMember(edit);
                }

                case Recipe.QuantityEdit:
                {
                    return this.ApplyQuantity(edit);
                }

                case Recipe.AddEdit:
                {
                    return this.ApplyAdd(edit);
                }

                case Recipe.ChangeEdit:
                {
                    return this.ApplyChange(edit);
                }
            }
            return "unknown kind of edit";
        }

        private string ApplyMember(Recipe.Edit edit)
        {
            var member = this._Shell.Squad.Members.FirstOrDefault(m => m.Definition.Name == edit.Member);
            if (member == null || member.HasProgression == false)
            {
                return "not in this save";
            }
            var value = edit.Value.Value;
            if (edit.Type == Recipe.LevelEdit)
            {
                if (member.Level == value)
                {
                    return "already like this";
                }
                member.Level = value;
            }
            else
            {
                if (member.SkillPoints == value)
                {
                    return "already like this";
                }
                member.SkillPoints = value;
            }
            return null;
        }

        private string ApplyQuantity(Recipe.Edit edit)
        {
            var value = edit.Value.Value;
            var stack = this._Shell.Inventory.Items.FirstOrDefault(i => i.PartitionName == edit.Item);
            if (stack == null)
            {
                this._Shell.Inventory.AddNewItem(edit.Item, GetDefinition(edit.Item), value);
                return null;
            }
            if (stack.Quantity == value || (edit.AtLeast == true && stack.Quantity > value))
            {
                return string.Format("there are already {0:N0}", stack.Quantity);
            }
            stack.Quantity = value;
            return null;
        }

        private string ApplyAdd(Recipe.Edit edit)
        {
            var definition = GetDefinition(edit.Item);
            if (definition.Type == ItemType.CasualOutfit &&
                this._Shell.Inventory.Items.Any(i => i.PartitionName == edit.Item) == true)
            {
                return "you already have this";
            }
            for (int i = 0; i < edit.Value.Value; i++)
            {
                var item = this._Shell.Inventory.AddNewItem(edit.Item, definition, 1);
                this._Changed.Add(item);
                SetDetails(item, edit);
            }
            return null;
        }

        // Every "change" takes another item, so a recipe can change two of the same weapon.
        private string ApplyChange(Recipe.Edit edit)
        {
            var item = this._Shell.Inventory.Items.FirstOrDefault(
                i => i.PartitionName == edit.Item && this._Changed.Contains(i) == false);
            if (item == null)
            {
                return "this save doesn't have the item";
            }
            this._Changed.Add(item);
            if (edit.To != null)
            {
                item.SelectedRank = item.RankOptions.First(o => o.PartitionName == edit.To);
            }
            SetDetails(item, edit);
            return null;
        }

        private static void SetDetails(Items.ItemViewModel item, Recipe.Edit edit)
        {
            var gear = item as Items.GearItemViewModel;
            if (edit.CustomName != null && gear != null)
            {
                gear.CustomName = edit.CustomName.Length == 0 ? null : edit.CustomName;
            }
            if (edit.Rarity != null)
            {
                item.Rarity = edit.Rarity.Value;
            }
        }

        private static ItemDefinition GetDefinition(string partitionName)
        {
            ItemDefinition definition;
            if (InfoManager.Items.TryGetValue(partitionName, out definition) == false)
            {
                throw new InvalidOperationException("unknown item " + partitionName);
            }
            return definition;
        }

        /// <summary>One line for an edit that was already checked, with the game's own item names.</summary>
        public static string Describe(Recipe.Edit edit)
        {
            switch (edit.Type)
            {
                case Recipe.LevelEdit:
                {
                    return string.Format("{0}: level {1}", edit.Member, edit.Value);
                }

                case Recipe.SkillPointsEdit:
                {
                    return string.Format("{0}: {1:N0} skill points", edit.Member, edit.Value);
                }

                case Recipe.QuantityEdit:
                {
                    return string.Format("{0}: {1}{2:N0}",
                                         GetName(edit.Item),
                                         edit.AtLeast == true ? "at least " : "",
                                         edit.Value);
                }

                case Recipe.AddEdit:
                {
                    return string.Format("Add {0} x {1}", edit.Value, GetName(edit.Item));
                }
            }

            var parts = new List<string>();
            if (edit.To != null)
            {
                parts.Add("to " + GetName(edit.To));
            }
            if (edit.CustomName != null)
            {
                parts.Add(edit.CustomName.Length == 0 ? "no custom name" : "custom name \"" + edit.CustomName + "\"");
            }
            if (edit.Rarity != null)
            {
                parts.Add("rarity " + edit.Rarity);
            }
            return "Change " + GetName(edit.Item) + " " + string.Join(", ", parts);
        }

        private static string GetName(string partitionName)
        {
            var definition = GetDefinition(partitionName);
            return new Items.ItemViewModel(0, ItemData.CreateNew(partitionName, definition)).DisplayName;
        }
    }
}
