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
using Caliburn.Micro;
using Gibbed.MassEffectAndromeda.SaveEdit.Editing;
using Gibbed.MassEffectAndromeda.SaveFormats.Items;

namespace Gibbed.MassEffectAndromeda.SaveEdit.Core
{
    /// <summary>
    /// What "Your items" and "Add items" have in common: categories with counts, search, order, armor slots, colors,
    /// and edits that are one undo step. ItemBrowser.xaml shows it.
    /// </summary>
    internal abstract class ItemListViewModel : PropertyChangedBase
    {
        internal class Category : PropertyChangedBase
        {
            private int _Count;

            public ItemCategory? Value { get; set; }
            public string Name { get; set; }

            public int Count
            {
                get { return this._Count; }
                set
                {
                    this._Count = value;
                    this.NotifyOfPropertyChange(() => this.Count);
                    this.NotifyOfPropertyChange(() => this.IsEmpty);
                    this.NotifyOfPropertyChange(() => this.Text);
                }
            }

            public bool IsEmpty
            {
                get { return this._Count == 0; }
            }

            public string Text
            {
                get { return this.Name + " " + this._Count; }
            }

            public override string ToString()
            {
                return this.Text;
            }
        }

        internal enum Sort
        {
            Name,
            Rank,
            Type,
            Slot,
            RecentlyAdded,
        }

        internal class Option<T>
        {
            public T Value { get; set; }
            public string Text { get; set; }

            public override string ToString()
            {
                return this.Text;
            }
        }

        private static readonly List<Option<Sort>> _Sorts = new List<Option<Sort>>()
        {
            new Option<Sort>() { Value = Sort.Name, Text = "Name" },
            new Option<Sort>() { Value = Sort.Rank, Text = "Rank" },
            new Option<Sort>() { Value = Sort.Type, Text = "Type" },
            new Option<Sort>() { Value = Sort.Slot, Text = "Slot" },
            new Option<Sort>() { Value = Sort.RecentlyAdded, Text = "Recently added" },
        };

        private static readonly List<Option<ArmorSlot>> _Slots =
            Enum.GetValues(typeof(ArmorSlot))
                .Cast<ArmorSlot>()
                .Select(s => new Option<ArmorSlot>()
                {
                    Value = s,
                    Text = s == ArmorSlot.None ? "All slots" : ItemLabels.GetSlotName(s),
                })
                .ToList();

        #region Fields
        private readonly InventoryViewModel _Inventory;
        private List<ItemRow> _Rows = new List<ItemRow>();
        private List<Category> _Categories;
        private Category _SelectedCategory;
        private Option<Sort> _SelectedSort = _Sorts[0];
        private Option<ArmorSlot> _SelectedSlot = _Slots[0];
        private string _Filter = "";
        private string _Status = "";
        private ItemRow _SelectedRow;
        #endregion

        protected ItemListViewModel(InventoryViewModel inventory)
        {
            this._Inventory = inventory;
            ItemColors.Instance.PropertyChanged += (s, e) =>
            {
                if (e.PropertyName == "Mode")
                {
                    this.LoadedRows.ForEach(r => r.UpdateColors());
                }
            };
            GameItemInfo.Instance.PropertyChanged += (s, e) => this.LoadedRows.ForEach(r => r.UpdateGameInfo());
            ItemIcons.Instance.PropertyChanged += (s, e) => this.LoadedRows.ForEach(r => r.UpdateIcon());
        }

        /// <summary>Every row there is, before the category and the search.</summary>
        protected abstract List<ItemRow> AllRows { get; }

        /// <summary>The same, but empty if they weren't needed yet.</summary>
        protected abstract List<ItemRow> LoadedRows { get; }

        protected abstract int GetRank(ItemRow row);

        /// <summary>Categories that are only listed if there is something in them.</summary>
        protected virtual IEnumerable<ItemCategory> ExtraCategories
        {
            get { return Enumerable.Empty<ItemCategory>(); }
        }

        #region Properties
        public InventoryViewModel Inventory
        {
            get { return this._Inventory; }
        }

        protected bool HasSave
        {
            get { return this._Inventory.Shell != null && this._Inventory.Shell.SaveFile != null; }
        }

        public ItemColors Colors
        {
            get { return ItemColors.Instance; }
        }

        public List<Category> Categories
        {
            get
            {
                if (this._Categories == null)
                {
                    this.UpdateCategories();
                    this.UpdateRows();
                }
                return this._Categories;
            }
        }

        public Category SelectedCategory
        {
            get { return this._SelectedCategory; }
            set
            {
                if (value == null || value == this._SelectedCategory)
                {
                    return;
                }
                this._SelectedCategory = value;
                this._SelectedSlot = _Slots[0];
                this._Filter = ""; // a search covers all categories, so choosing one ends it
                this.NotifyOfPropertyChange(() => this.SelectedCategory);
                this.NotifyOfPropertyChange(() => this.SelectedSlot);
                this.NotifyOfPropertyChange(() => this.Filter);
                this.UpdateRows();
            }
        }

        public string Filter
        {
            get { return this._Filter; }
            set
            {
                this._Filter = value ?? "";
                this.NotifyOfPropertyChange(() => this.Filter);
                this.UpdateRows();
            }
        }

        private bool IsSearching
        {
            get { return this._Filter.Trim().Length > 0; }
        }

        public List<Option<Sort>> Sorts
        {
            get { return _Sorts; }
        }

        public Option<Sort> SelectedSort
        {
            get { return this._SelectedSort; }
            set
            {
                this._SelectedSort = value ?? _Sorts[0];
                this.NotifyOfPropertyChange(() => this.SelectedSort);
                this.UpdateRows();
            }
        }

        public List<Option<ArmorSlot>> Slots
        {
            get { return _Slots; }
        }

        public Option<ArmorSlot> SelectedSlot
        {
            get { return this._SelectedSlot; }
            set
            {
                this._SelectedSlot = value ?? _Slots[0];
                this.NotifyOfPropertyChange(() => this.SelectedSlot);
                this.UpdateRows();
            }
        }

        /// <summary>The slot can be chosen for armor. A search finds it by name instead.</summary>
        public bool HasSlots
        {
            get
            {
                return this.IsSearching == false && this._SelectedCategory != null &&
                       this._SelectedCategory.Value == ItemCategory.Armor;
            }
        }

        public List<ItemRow> Rows
        {
            get { return this._Rows; }
        }

        public string RowsText
        {
            get
            {
                return this.IsSearching == true
                           ? string.Format("{0} found in all categories", this._Rows.Count)
                           : string.Format("{0} items", this._Rows.Count);
            }
        }

        public ItemRow SelectedRow
        {
            get { return this._SelectedRow; }
            set
            {
                if (value != this._SelectedRow)
                {
                    this._SelectedRow = value;
                    this.OnSelectedRowChanged();
                    this.NotifyOfPropertyChange(() => this.SelectedRow);
                }
            }
        }

        protected virtual void OnSelectedRowChanged()
        {
        }

        public string Status
        {
            get { return this._Status; }
        }
        #endregion

        /// <summary>Searches for a row and selects it.</summary>
        public void ShowRow(ItemRow row)
        {
            this.SelectedCategory = this.Categories[0];
            this.Filter = row.Group.Label;
            this.SelectedRow = row;
        }

        protected void UpdateCategories()
        {
            var counts = this.AllRows.GroupBy(r => r.Group.Category).ToDictionary(g => g.Key, g => g.Count());
            Func<ItemCategory, int> getCount = c => counts.ContainsKey(c) == true ? counts[c] : 0;
            var wanted = Enum.GetValues(typeof(ItemCategory))
                             .Cast<ItemCategory>()
                             .Where(c => c < ItemCategory.Research ||
                                         (this.ExtraCategories.Contains(c) == true && getCount(c) > 0))
                             .ToList();

            if (this._Categories == null ||
                this._Categories.Skip(1).Select(c => c.Value.Value).SequenceEqual(wanted) == false)
            {
                var selected = this._SelectedCategory == null ? null : this._SelectedCategory.Value;
                var categories = new List<Category>() { new Category() { Name = "All" } };
                categories.AddRange(
                    wanted.Select(c => new Category() { Value = c, Name = AddableItems.GetCategoryName(c) }));
                this._Categories = categories;
                this._SelectedCategory = categories.FirstOrDefault(c => c.Value == selected) ?? categories[0];
                this.NotifyOfPropertyChange(() => this.Categories);
                this.NotifyOfPropertyChange(() => this.SelectedCategory);
            }
            foreach (var category in this._Categories)
            {
                category.Count = category.Value == null ? this.AllRows.Count : getCount(category.Value.Value);
            }
        }

        protected void UpdateRows()
        {
            var words = this._Filter.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            var category = this._SelectedCategory == null ? null : this._SelectedCategory.Value;
            var slot = this.HasSlots == true ? this._SelectedSlot.Value : ArmorSlot.None;
            var rows = this.Order(this.AllRows.Where(
                r => words.Length > 0
                         ? r.IsMatch(words)
                         : (category == null || category == r.Group.Category) &&
                           (slot == ArmorSlot.None || slot == r.Group.Slot)))
                           .ToList();
            if (rows.SequenceEqual(this._Rows) == false)
            {
                this._Rows = rows;
                if (this._SelectedRow != null && rows.Contains(this._SelectedRow) == false)
                {
                    this.SelectedRow = null;
                }
                var selected = this._SelectedRow;
                this.NotifyOfPropertyChange(() => this.Rows);
                this.SelectedRow = selected; // a new list clears the selection of the grid
                this.NotifyOfPropertyChange(() => this.SelectedRow);
            }
            this.NotifyOfPropertyChange(() => this.RowsText);
            this.NotifyOfPropertyChange(() => this.HasSlots);
        }

        private IEnumerable<ItemRow> Order(IEnumerable<ItemRow> rows)
        {
            // By category, then name. For armor: set, slot, and what has no rank last.
            var byName = rows.OrderBy(r => r.Group.Category)
                             .ThenBy(r => r.Group.SetName, StringComparer.OrdinalIgnoreCase)
                             .ThenBy(r => r.Group.Slot)
                             .ThenBy(r => r.Group.IsTemplate)
                             .ThenBy(r => r.Group.Label, StringComparer.OrdinalIgnoreCase);
            switch (this._SelectedSort.Value)
            {
                case Sort.Rank:
                {
                    return byName.OrderByDescending(this.GetRank);
                }

                case Sort.Type:
                {
                    return byName.OrderBy(r => r.Group.Category).ThenBy(r => r.Group.Kind, StringComparer.Ordinal);
                }

                case Sort.Slot:
                {
                    return byName.OrderBy(r => r.Group.Slot == ArmorSlot.None).ThenBy(r => r.Group.Slot);
                }

                case Sort.RecentlyAdded:
                {
                    return byName.OrderByDescending(r => r.NewestId);
                }
            }
            return byName;
        }

        /// <summary>Called after every change of the inventory.</summary>
        public abstract void UpdateOwned();

        #region Edits
        /// <summary>Everything in the action becomes one undo step. It returns what to tell the user.</summary>
        protected void Queue(Func<string> action)
        {
            if (this.HasSave == false)
            {
                this.SetStatus("Open a save first.");
                return;
            }
            var tracker = this._Inventory.Shell.Tracker;
            tracker.Flush();
            var before = tracker.Current;
            var text = action();
            tracker.Flush();
            this.SetStatus(ReferenceEquals(before, tracker.Current) == true
                               ? text
                               : text + " Not saved yet: see Changes at the top. Ctrl+Z takes it back.");
        }

        /// <summary>Called when another save was opened.</summary>
        public void ClearStatus()
        {
            this.SetStatus("");
        }

        private void SetStatus(string text)
        {
            this._Status = text;
            this.NotifyOfPropertyChange(() => this.Status);
        }
        #endregion
    }
}
