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

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel.Composition;
using System.Linq;
using Caliburn.Micro;
using Gibbed.MassEffectAndromeda.SaveFormats.Components;
using Gibbed.MassEffectAndromeda.SaveFormats.Items;

namespace Gibbed.MassEffectAndromeda.SaveEdit.Core
{
    [Export(typeof(InventoryViewModel))]
    internal class InventoryViewModel : PropertyChangedBase
    {
        #region Imports
        private ShellViewModel _Shell;
        private SaveLoad _SaveLoad;

        [Import(typeof(ShellViewModel))]
        public ShellViewModel Shell
        {
            get { return this._Shell; }
            set
            {
                this._Shell = value;
                this.NotifyOfPropertyChange(() => this.Shell);
            }
        }

        [Import(typeof(SaveLoad))]
        public SaveLoad SaveLoad
        {
            get { return this._SaveLoad; }
            set
            {
                this._SaveLoad = value;
                this.NotifyOfPropertyChange(() => this.SaveLoad);
            }
        }
        #endregion

        #region Fields
        private readonly ObservableCollection<Items.ItemViewModel> _Items;
        private readonly List<InventoryComponent.RawItemData> _RawItems;
        private Items.ItemViewModel _SelectedItem;
        private uint _NextItemId;
        #endregion

        #region Properties
        public ObservableCollection<Items.ItemViewModel> Items
        {
            get { return this._Items; }
        }

        public List<InventoryComponent.RawItemData> RawItems
        {
            get { return this._RawItems; }
        }

        public Items.ItemViewModel SelectedItem
        {
            get { return this._SelectedItem; }
            set
            {
                this._SelectedItem = value;
                this.NotifyOfPropertyChange(() => this.SelectedItem);
                this.NotifyOfPropertyChange(() => this.CanEditSelectedItem);
                this.NotifyOfPropertyChange(() => this.ShowProtectedNote);
            }
        }

        public uint NextItemId
        {
            get { return this._NextItemId; }
            set
            {
                this._NextItemId = value;
                this.NotifyOfPropertyChange(() => this.NextItemId);
            }
        }
        #endregion

        [ImportingConstructor]
        public InventoryViewModel()
        {
            this._Items = new ObservableCollection<Items.ItemViewModel>();
            this._RawItems = new List<InventoryComponent.RawItemData>();
            Editing.ItemIcons.Instance.PropertyChanged += (s, e) =>
            {
                foreach (var item in this._Items)
                {
                    item.NotifyOfPropertyChange(() => item.Icon);
                }
                this.AddItems.UpdateIcons();
            };
            Editing.AdvancedMode.Instance.PropertyChanged += (s, e) =>
            {
                this.NotifyOfPropertyChange(() => this.CanEditSelectedItem);
                this.NotifyOfPropertyChange(() => this.ShowProtectedNote);
            };
        }

        /// <summary>MODIFIED: plot items, research, powers and skills can only be changed in Advanced mode.</summary>
        public bool CanEditSelectedItem
        {
            get
            {
                return this._SelectedItem != null &&
                       (this._SelectedItem.IsProtected == false || Editing.AdvancedMode.Instance.IsOn == true);
            }
        }

        public bool ShowProtectedNote
        {
            get { return this._SelectedItem != null && this.CanEditSelectedItem == false; }
        }

        public Editing.RiskInfo RankRisk
        {
            get { return Editing.RiskInfo.NewItem; }
        }

        #region Add items, search and categories (MODIFIED: not part of Gibbed's original)
        internal class CategoryFilter
        {
            public ItemCategory? Value { get; set; }
            public string Text { get; set; }
        }

        private AddItemsViewModel _AddItems;
        private string _Filter = "";
        private List<CategoryFilter> _Categories;
        private CategoryFilter _SelectedCategory;

        private int _SelectedPage;

        /// <summary>0 = your items, 1 = add items.</summary>
        public int SelectedPage
        {
            get { return this._SelectedPage; }
            set
            {
                this._SelectedPage = value;
                this.NotifyOfPropertyChange(() => this.SelectedPage);
            }
        }

        /// <summary>Selects an item, without a search that could hide it.</summary>
        public void ShowItem(Items.ItemViewModel item)
        {
            this.SelectedPage = 0;
            this._SelectedCategory = this.Categories[0];
            this.Filter = "";
            this.SelectedItem = item;
        }

        /// <summary>Raised when other items should be shown. The view filters the list with IsShown.</summary>
        public event EventHandler FilterChanged;

        public AddItemsViewModel AddItems
        {
            get { return this._AddItems ?? (this._AddItems = new AddItemsViewModel(this)); }
        }

        public string Filter
        {
            get { return this._Filter; }
            set
            {
                this._Filter = value ?? "";
                this.OnFilterChanged();
            }
        }

        public List<CategoryFilter> Categories
        {
            get
            {
                if (this._Categories == null)
                {
                    this._Categories = new List<CategoryFilter>() { new CategoryFilter() { Text = "All categories" } };
                    this._Categories.AddRange(
                        Enum.GetValues(typeof(ItemCategory))
                            .Cast<ItemCategory>()
                            .Select(c => new CategoryFilter() { Value = c, Text = AddableItems.GetCategoryName(c) }));
                    this._SelectedCategory = this._Categories[0];
                }
                return this._Categories;
            }
        }

        public CategoryFilter SelectedCategory
        {
            get { return this._SelectedCategory; }
            set
            {
                this._SelectedCategory = value ?? this.Categories[0];
                this.OnFilterChanged();
            }
        }

        private void OnFilterChanged()
        {
            this.NotifyOfPropertyChange(() => this.Filter);
            this.NotifyOfPropertyChange(() => this.SelectedCategory);
            if (this.FilterChanged != null)
            {
                this.FilterChanged(this, EventArgs.Empty);
            }
        }

        public bool IsShown(Items.ItemViewModel item)
        {
            var category = AddableItems.GetCategory(item.PartitionName, item.Definition);
            if (this._SelectedCategory != null && this._SelectedCategory.Value != null && this._SelectedCategory.Value != category)
            {
                return false;
            }
            if (this._Filter.Trim().Length == 0)
            {
                return true;
            }
            var text = string.Join(" ",
                                   item.DisplayName,
                                   item.DisplayGroup,
                                   AddableItems.GetCategoryName(category),
                                   item.PartitionName.Substring(item.PartitionName.LastIndexOf('/') + 1));
            return this._Filter.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)
                       .All(w => text.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0);
        }
        #endregion

        /// <summary>MODIFIED: the only way new items are made, for "Add items" and for recipes.</summary>
        internal Items.ItemViewModel AddNewItem(string partitionName, GameInfo.ItemDefinition definition, int quantity)
        {
            if (AddableItems.IsOffered(partitionName, definition) == false)
            {
                throw new InvalidOperationException("this item can not be added: " + partitionName);
            }
            var item = ItemCatalog.CreateItem(partitionName, definition, this.Items.Select(i => i.Data));
            item.Quantity = quantity;
            var viewModel = CreateViewModel(this.NextItemId++, item);
            this.Items.Add(viewModel);
            return viewModel;
        }

        internal static Items.ItemViewModel CreateViewModel(uint id, ItemData item)
        {
            if (item.GetType() == typeof(ItemData))
            {
                return new Items.ItemViewModel(id, item);
            }
            if (item.GetType() == typeof(GearItemData))
            {
                return new Items.GearItemViewModel(id, (GearItemData)item);
            }
            if (item.GetType() == typeof(RangedWeaponItemData))
            {
                return new Items.RangedWeaponItemViewModel(id, (RangedWeaponItemData)item);
            }
            if (item.GetType() == typeof(PowerItemData))
            {
                return new Items.PowerItemViewModel(id, (PowerItemData)item);
            }
            throw new NotSupportedException();
        }

        public void DuplicateSelectedItem()
        {
            if (this.CanEditSelectedItem == false)
            {
                return;
            }

            var item = (ItemData)this.SelectedItem.Data.Clone();
            var id = this.NextItemId++;

            Items.ItemViewModel viewModel;
            if (item.GetType() == typeof(ItemData))
            {
                viewModel = new Items.ItemViewModel(id, item);
            }
            else if (item.GetType() == typeof(GearItemData))
            {
                viewModel = new Items.GearItemViewModel(id, (GearItemData)item);
            }
            else if (item.GetType() == typeof(RangedWeaponItemData))
            {
                viewModel = new Items.RangedWeaponItemViewModel(id, (RangedWeaponItemData)item);
            }
            else if (item.GetType() == typeof(PowerItemData))
            {
                viewModel = new Items.PowerItemViewModel(id, (PowerItemData)item);
            }
            else
            {
                throw new NotSupportedException();
            }

            this.Items.Add(viewModel);
            this.SelectedItem = viewModel;
        }

        public void DeleteSelectedItem()
        {
            if (this.CanEditSelectedItem == false)
            {
                return;
            }

            // MODIFIED: protected items only after a question, even in Advanced mode.
            if (this.SelectedItem.IsProtected == true &&
                this.Shell.AskRisk("Delete " + this.SelectedItem.DisplayName + "?\n\n" + Editing.RiskInfo.Protected.Text) == false)
            {
                return;
            }

            this.Items.Remove(this.SelectedItem);
            this.SelectedItem = this.Items.FirstOrDefault();
        }
    }
}
