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
                this.OwnedItems.SelectRowOf(value); // MODIFIED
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
            this._OwnedItems = new OwnedItemsViewModel(this);
            this._AddItems = new AddItemsViewModel(this);
            Editing.AdvancedMode.Instance.PropertyChanged += (s, e) =>
            {
                foreach (var item in this._Items)
                {
                    item.NotifyOfPropertyChange(() => item.CanChange);
                }
                this.NotifyOfPropertyChange(() => this.CanEditSelectedItem);
                this.NotifyOfPropertyChange(() => this.ShowProtectedNote);
            };
        }

        /// <summary>MODIFIED: plot items, research, powers and skills can only be changed in Advanced mode.</summary>
        public bool CanEditSelectedItem
        {
            get { return this._SelectedItem != null && this.CanChange(this._SelectedItem); }
        }

        internal bool CanChange(Items.ItemViewModel item)
        {
            return item.CanChange;
        }

        public bool ShowProtectedNote
        {
            get { return this._SelectedItem != null && this.CanEditSelectedItem == false; }
        }

        #region Pages (MODIFIED: not part of Gibbed's original)
        private readonly OwnedItemsViewModel _OwnedItems;
        private readonly AddItemsViewModel _AddItems;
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

        public OwnedItemsViewModel OwnedItems
        {
            get { return this._OwnedItems; }
        }

        public AddItemsViewModel AddItems
        {
            get { return this._AddItems; }
        }

        /// <summary>Selects an item on "Your items".</summary>
        public void ShowItem(Items.ItemViewModel item)
        {
            this.SelectedPage = 0;
            this._OwnedItems.ShowItem(item);
        }

        /// <summary>Called after every change of the inventory.</summary>
        internal void UpdateOwned()
        {
            this.ClearStatus(); // what it says may have been undone
            this._OwnedItems.UpdateOwned();
            this._AddItems.UpdateOwned();
        }

        internal void ClearStatus()
        {
            this._OwnedItems.ClearStatus();
            this._AddItems.ClearStatus();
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

        /// <summary>MODIFIED: a copy of an item, with a number of its own.</summary>
        internal Items.ItemViewModel AddCopy(Items.ItemViewModel item)
        {
            var viewModel = CreateViewModel(this.NextItemId++, (ItemData)item.Data.Clone());
            this.Items.Add(viewModel);
            return viewModel;
        }

        /// <summary>MODIFIED: protected items only after a question, even in Advanced mode.</summary>
        internal bool ConfirmDelete(Items.ItemViewModel item)
        {
            return item.IsProtected == false ||
                   this.Shell.AskRisk("Delete " + item.DisplayName + "?\n\n" + Editing.RiskInfo.Protected.Text) == true;
        }

        public void DuplicateSelectedItem()
        {
            this._OwnedItems.Duplicate(this.SelectedItem);
        }

        public void DeleteSelectedItem()
        {
            this._OwnedItems.Remove(this.SelectedItem);
        }
    }
}
