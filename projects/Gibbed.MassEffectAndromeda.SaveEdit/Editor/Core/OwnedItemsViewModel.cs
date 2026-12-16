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
using Gibbed.MassEffectAndromeda.SaveFormats.Items;

namespace Gibbed.MassEffectAndromeda.SaveEdit.Core
{
    /// <summary>"Your items" on the Inventory tab. Edits change the inventory in the editor and wait for the review.</summary>
    internal class OwnedItemsViewModel : ItemListViewModel
    {
        private readonly Dictionary<AddableItems.Group, ItemRow> _RowsByGroup = new Dictionary<AddableItems.Group, ItemRow>();
        private List<ItemRow> _AllRows = new List<ItemRow>();

        public OwnedItemsViewModel(InventoryViewModel inventory)
            : base(inventory)
        {
        }

        protected override List<ItemRow> AllRows
        {
            get { return this._AllRows; }
        }

        protected override List<ItemRow> LoadedRows
        {
            get { return this._AllRows; }
        }

        protected override int GetRank(ItemRow row)
        {
            return row.HighestRank;
        }

        // Protected, but they are in the inventory. Advanced mode can change them.
        protected override IEnumerable<ItemCategory> ExtraCategories
        {
            get { return new[] { ItemCategory.Research, ItemCategory.PowersAndSkills, ItemCategory.Plot }; }
        }

        public override void UpdateOwned()
        {
            var groups = this.Inventory.Items.GroupBy(i => i.Group).ToList();
            foreach (var gone in this._RowsByGroup.Keys.Except(groups.Select(g => g.Key)).ToList())
            {
                this._RowsByGroup.Remove(gone);
            }
            foreach (var group in groups)
            {
                ItemRow row;
                if (this._RowsByGroup.TryGetValue(group.Key, out row) == false)
                {
                    this._RowsByGroup[group.Key] = row = new ItemRow(group.Key);
                }
                row.Update(group);
                row.IsShortTitle = true;
            }
            foreach (var row in this._RowsByGroup.Values.GroupBy(r => r.Title, StringComparer.OrdinalIgnoreCase)
                                    .Where(g => g.Count() > 1)
                                    .SelectMany(g => g)
                                    .ToList())
            {
                row.IsShortTitle = false;
            }

            var selected = this.Inventory.SelectedItem;
            this._AllRows = groups.Select(g => this._RowsByGroup[g.Key]).ToList();
            this.UpdateCategories();
            this.UpdateRows();
            this.Inventory.SelectedItem = selected;
        }

        protected override void OnSelectedRowChanged()
        {
            if (this.SelectedRow != null && this.SelectedRow.Copies.Contains(this.Inventory.SelectedItem) == false)
            {
                this.Inventory.SelectedItem = this.SelectedRow.Copies.FirstOrDefault();
            }
            this.NotifyOfPropertyChange(() => this.HasSelection);
            this.NotifyOfPropertyChange(() => this.HasNoSelection);
        }

        public bool HasSelection
        {
            get { return this.SelectedRow != null; }
        }

        public bool HasNoSelection
        {
            get { return this.SelectedRow == null; }
        }

        /// <summary>Called when another copy was selected.</summary>
        internal void SelectRowOf(Items.ItemViewModel item)
        {
            this.SelectedRow = item == null ? null : this.Rows.FirstOrDefault(r => r.Copies.Contains(item));
        }

        /// <summary>Shows an item, without a search that could hide it.</summary>
        public void ShowItem(Items.ItemViewModel item)
        {
            this.SelectedCategory = this.Categories[0];
            this.Filter = "";
            this.Inventory.SelectedItem = item;
            if (this.SelectedRow != null && this.SelectedRow.Copies.Count > 1)
            {
                this.SelectedRow.IsExpanded = true;
            }
        }

        public void Select(Items.ItemViewModel item)
        {
            this.Inventory.SelectedItem = item;
        }

        public void Remove(Items.ItemViewModel item)
        {
            if (item == null || this.Inventory.CanChange(item) == false || this.Inventory.ConfirmDelete(item) == false)
            {
                return;
            }

            // The next copy, or the item in the next row.
            var row = this.Rows.FirstOrDefault(r => r.Copies.Contains(item));
            var near = row == null
                           ? new List<Items.ItemViewModel>()
                           : row.Copies.Count > 1
                                 ? row.Copies.ToList()
                                 : this.Rows.Select(r => r.Copies[0]).ToList();
            var index = near.IndexOf(item);
            var next = index < 0 || near.Count < 2 ? null : near[index + 1 < near.Count ? index + 1 : index - 1];
            this.Queue(() =>
            {
                this.Inventory.Items.Remove(item);
                this.Inventory.SelectedItem = next;
                return "Removed " + item.DisplayName + ".";
            });
        }

        public void Duplicate(Items.ItemViewModel item)
        {
            if (item == null || this.Inventory.CanChange(item) == false)
            {
                return;
            }
            this.Queue(() =>
            {
                this.Inventory.SelectedItem = this.Inventory.AddCopy(item);
                return "Added a copy of " + item.DisplayName + ".";
            });
        }
    }
}
