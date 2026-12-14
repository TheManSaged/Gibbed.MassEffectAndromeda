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
        }

        #region Add item (MODIFIED: not part of Gibbed's original)
        private List<ItemCatalog.Entry> _AddableItems;
        private readonly ObservableCollection<ItemCatalog.Entry> _FilteredAddableItems =
            new ObservableCollection<ItemCatalog.Entry>();
        private ItemCatalog.Entry _SelectedAddableItem;
        private string _AddItemFilter = "";

        public ObservableCollection<ItemCatalog.Entry> FilteredAddableItems
        {
            get
            {
                if (this._AddableItems == null)
                {
                    this.UpdateAddableFilter();
                }
                return this._FilteredAddableItems;
            }
        }

        public ItemCatalog.Entry SelectedAddableItem
        {
            get { return this._SelectedAddableItem; }
            set
            {
                this._SelectedAddableItem = value;
                this.NotifyOfPropertyChange(() => this.SelectedAddableItem);
                this.NotifyOfPropertyChange(() => this.CanAddItem);
            }
        }

        public string AddItemFilter
        {
            get { return this._AddItemFilter; }
            set
            {
                this._AddItemFilter = value ?? "";
                this.NotifyOfPropertyChange(() => this.AddItemFilter);
                this.UpdateAddableFilter();
            }
        }

        private void UpdateAddableFilter()
        {
            if (this._AddableItems == null)
            {
                this._AddableItems = ItemCatalog.GetAddableItems();
            }

            var words = this._AddItemFilter.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            this._FilteredAddableItems.Clear();
            foreach (var entry in this._AddableItems)
            {
                if (words.All(w => entry.DisplayName.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0))
                {
                    this._FilteredAddableItems.Add(entry);
                }
            }

            if (this._SelectedAddableItem != null && this._FilteredAddableItems.Contains(this._SelectedAddableItem) == false)
            {
                this.SelectedAddableItem = null;
            }
        }

        public bool CanAddItem
        {
            get { return this._SelectedAddableItem != null; }
        }

        public IEnumerable<IResult> AddItem()
        {
            var entry = this._SelectedAddableItem;
            if (entry == null)
            {
                yield break;
            }

            if (this.Shell != null && this.Shell.SaveFile == null)
            {
                yield return new MyMessageBox("Open a save first.", "Add item")
                    .WithIcon(System.Windows.MessageBoxImage.Information);
                yield break;
            }

            // Stackable items (no gear data) the save already has: edit the existing stack instead.
            var existing = this.Items.FirstOrDefault(i => i.PartitionName == entry.PartitionName);
            if (existing != null && existing.Data.GetType() == typeof(ItemData))
            {
                this.SelectedItem = existing;
                yield return new MyMessageBox(
                    "You already have this item. It is now selected: change its Quantity instead.",
                    "Add item")
                    .WithIcon(System.Windows.MessageBoxImage.Information);
                yield break;
            }

            var item = ItemCatalog.CreateItem(entry.PartitionName, entry.Definition, this.Items.Select(i => i.Data));
            var viewModel = CreateViewModel(this.NextItemId++, item);
            this.Items.Add(viewModel);
            this.SelectedItem = viewModel;
        }
        #endregion

        private static Items.ItemViewModel CreateViewModel(uint id, ItemData item)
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
            if (this.SelectedItem == null)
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
            if (this.SelectedItem == null)
            {
                return;
            }

            this.Items.Remove(this.SelectedItem);
            this.SelectedItem = this.Items.FirstOrDefault();
        }
    }
}
