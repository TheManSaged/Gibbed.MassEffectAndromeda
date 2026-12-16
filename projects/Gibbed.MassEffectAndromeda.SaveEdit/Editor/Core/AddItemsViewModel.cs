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
using Gibbed.MassEffectAndromeda.SaveFormats.Items;

namespace Gibbed.MassEffectAndromeda.SaveEdit.Core
{
    /// <summary>
    /// "Add items" on the Inventory tab. Adding changes the inventory in the editor, as one undo step, and shows
    /// up in the list of changes. Nothing is written before the changes were reviewed and saved.
    /// </summary>
    internal class AddItemsViewModel : PropertyChangedBase
    {
        /// <summary>Real saves have this much of some materials, and the game kept counting from there.</summary>
        internal const int MaximumMaterial = 1000000;

        /// <summary>For PS4 saves, until 1,000,000 is confirmed in the game there.</summary>
        internal const int Ps4SafeMaterial = 99999;

        private const int _MaximumAmount = 10000000;
        private const int _MaximumCopies = 50;

        internal class Category
        {
            public ItemCategory? Value { get; set; }
            public string Text { get; set; }
        }

        internal class Row : PropertyChangedBase
        {
            private readonly AddableItems.Group _Group;
            private string _OwnedText;

            public Row(AddableItems.Group group)
            {
                this._Group = group;
            }

            public AddableItems.Group Group
            {
                get { return this._Group; }
            }

            public System.Windows.Media.ImageSource Icon
            {
                get { return Editing.ItemIcons.Instance.Get(this._Group.Variants.Last().PartitionName); }
            }

            public string CategoryText
            {
                get { return AddableItems.GetCategoryName(this._Group.Category); }
            }

            public string OwnedText
            {
                get { return this._OwnedText; }
                set
                {
                    if (this._OwnedText != value)
                    {
                        this._OwnedText = value;
                        this.NotifyOfPropertyChange(() => this.OwnedText);
                    }
                }
            }
        }

        #region Fields
        private readonly InventoryViewModel _Inventory;
        private List<Row> _AllRows;
        private List<Row> _Rows = new List<Row>();
        private List<Category> _Categories;
        private Category _SelectedCategory;
        private string _Filter = "";
        private Row _SelectedRow;
        private AddableItems.Variant _SelectedVariant;
        private int _Amount = 1;
        private string _Status = "";
        #endregion

        public AddItemsViewModel(InventoryViewModel inventory)
        {
            this._Inventory = inventory;
        }

        #region Properties
        private List<Row> AllRows
        {
            get
            {
                if (this._AllRows == null)
                {
                    this._AllRows = AddableItems.GetGroups().Select(g => new Row(g)).ToList();
                    this.UpdateOwned();
                }
                return this._AllRows;
            }
        }

        #region Icons
        public Editing.ItemIcons Icons
        {
            get { return Editing.ItemIcons.Instance; }
        }

        public void UpdateIcons()
        {
            if (this._AllRows != null)
            {
                foreach (var row in this._AllRows)
                {
                    row.NotifyOfPropertyChange(() => row.Icon);
                }
            }
        }

        public IEnumerable<IResult> ImportIcons()
        {
            string fileName = null;
            var dialog = new MyOpenFileResult()
                .WithTitle("Choose MassEffectAndromeda.exe in your own game folder")
                .FilterFiles(ffc => ffc.AddFilter("MassEffectAndromeda.exe", true).WithDescription("Mass Effect: Andromeda"))
                .WithFileDo(s => fileName = s);
            var folder = Editing.ItemIcons.FindGame();
            yield return folder == null ? dialog : dialog.In(folder);
            if (fileName != null)
            {
                this.Icons.Import(System.IO.Path.GetDirectoryName(fileName));
            }
        }
        #endregion

        public IEnumerable<Row> GetAllRows()
        {
            return this.AllRows;
        }

        public void ShowRow(Row row)
        {
            this.Filter = row.Group.Name;
            this.SelectedRow = row;
        }

        public List<Category> Categories
        {
            get
            {
                if (this._Categories == null)
                {
                    this._Categories = new List<Category>()
                    {
                        new Category() { Value = null, Text = string.Format("All ({0})", this.AllRows.Count) },
                    };
                    this._Categories.AddRange(
                        this.AllRows
                            .GroupBy(r => r.Group.Category)
                            .OrderBy(g => g.Key)
                            .Select(g => new Category()
                            {
                                Value = g.Key,
                                Text = string.Format("{0} ({1})", AddableItems.GetCategoryName(g.Key), g.Count()),
                            }));
                    this._SelectedCategory = this._Categories[0];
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
                this._Filter = ""; // a search covers all categories, so choosing one ends it
                this.NotifyOfPropertyChange(() => this.SelectedCategory);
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

        public List<Row> Rows
        {
            get { return this._Rows; }
        }

        public string RowsText
        {
            get
            {
                return this._Filter.Trim().Length > 0
                           ? string.Format("{0} found in all categories", this._Rows.Count)
                           : string.Format("{0} items", this._Rows.Count);
            }
        }

        public Row SelectedRow
        {
            get { return this._SelectedRow; }
            set
            {
                if (value == this._SelectedRow)
                {
                    return;
                }
                this._SelectedRow = value;
                this._SelectedVariant = value == null ? null : value.Group.Variants.Last();
                this._Amount = 1;
                this.NotifySelection();
            }
        }

        public List<AddableItems.Variant> Variants
        {
            get { return this._SelectedRow == null ? null : this._SelectedRow.Group.Variants; }
        }

        public bool HasRanks
        {
            get { return this._SelectedRow != null && this._SelectedRow.Group.Variants[0].Rank > 0; }
        }

        public AddableItems.Variant SelectedVariant
        {
            get { return this._SelectedVariant; }
            set
            {
                if (value != null)
                {
                    this._SelectedVariant = value;
                }
                this.NotifySelection();
            }
        }

        public string AmountLabel
        {
            get { return this._SelectedRow != null && this._SelectedRow.Group.IsStackable == false ? "Copies:" : "Amount to add:"; }
        }

        public int MaximumAmount
        {
            get
            {
                return this._SelectedRow == null || this._SelectedRow.Group.IsUnique == true
                           ? 1
                           : this._SelectedRow.Group.IsStackable == true ? _MaximumAmount : _MaximumCopies;
            }
        }

        public int Amount
        {
            get { return this._Amount; }
            set
            {
                this._Amount = Math.Max(1, Math.Min(this.MaximumAmount, value));
                this.NotifyOfPropertyChange(() => this.Amount);
                this.NotifyOfPropertyChange(() => this.Preview);
            }
        }

        /// <summary>What clicking "Add" would do.</summary>
        public string Preview
        {
            get
            {
                if (this._SelectedVariant == null)
                {
                    return "Choose an item.";
                }
                var owned = this.GetOwned(this._SelectedVariant.PartitionName);
                if (this._SelectedRow.Group.IsUnique == true && owned > 0)
                {
                    return "You already have this.";
                }
                return owned == 0
                           ? "You don't have this yet."
                           : this._SelectedRow.Group.IsStackable == true
                                 ? string.Format("You have {0:N0}, and will have {1:N0}.", owned, (long)owned + this._Amount)
                                 : string.Format("You have {0} of this rank.", owned);
            }
        }

        public Editing.RiskInfo Risk
        {
            get
            {
                return this._SelectedRow == null
                           ? null
                           : this._SelectedRow.Group.IsStackable == true ? Editing.RiskInfo.Simple : Editing.RiskInfo.NewItem;
            }
        }

        public bool CanAdd
        {
            get
            {
                return this.HasSave == true && this._SelectedVariant != null &&
                       (this._SelectedRow.Group.IsUnique == false || this.GetOwned(this._SelectedVariant.PartitionName) == 0);
            }
        }

        private bool HasSave
        {
            get { return this._Inventory.Shell != null && this._Inventory.Shell.SaveFile != null; }
        }

        public string Status
        {
            get { return this._Status; }
        }
        #endregion

        /// <summary>Empty, or something to know before adding the selected item.</summary>
        public string Note
        {
            get
            {
                return this._SelectedRow != null && this._SelectedRow.Group.IsUnconfirmedVariant == true
                           ? "This weapon variant may be meant for multiplayer only: it has no research project, and no " +
                             "single-player save that was checked has one. Test it in the game first."
                           : "";
            }
        }

        private void NotifySelection()
        {
            this.NotifyOfPropertyChange(() => this.Note);
            this.NotifyOfPropertyChange(() => this.SelectedRow);
            this.NotifyOfPropertyChange(() => this.Variants);
            this.NotifyOfPropertyChange(() => this.HasRanks);
            this.NotifyOfPropertyChange(() => this.SelectedVariant);
            this.NotifyOfPropertyChange(() => this.AmountLabel);
            this.NotifyOfPropertyChange(() => this.MaximumAmount);
            this.NotifyOfPropertyChange(() => this.Amount);
            this.NotifyOfPropertyChange(() => this.Preview);
            this.NotifyOfPropertyChange(() => this.Risk);
            this.NotifyOfPropertyChange(() => this.CanAdd);
        }

        private void UpdateRows()
        {
            var words = this._Filter.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            this._Rows = this.AllRows
                             .Where(r => words.Length > 0
                                             ? IsMatch(r, words)
                                             : this._SelectedCategory == null || this._SelectedCategory.Value == null ||
                                               this._SelectedCategory.Value == r.Group.Category)
                             .ToList();
            if (this._SelectedRow != null && this._Rows.Contains(this._SelectedRow) == false)
            {
                this.SelectedRow = null;
            }
            this.NotifyOfPropertyChange(() => this.Rows);
            this.NotifyOfPropertyChange(() => this.RowsText);
        }

        private static bool IsMatch(Row row, string[] words)
        {
            var text = string.Join(" ", row.Group.Name, row.Group.Kind, row.CategoryText, row.Group.Badge, row.Group.InternalName);
            return words.All(w => text.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        #region Owned
        private Dictionary<string, int> _Owned = new Dictionary<string, int>();

        // Quantity for stacks, number of items for everything else.
        private int GetOwned(string partitionName)
        {
            int count;
            return this._Owned.TryGetValue(partitionName, out count) == true ? count : 0;
        }

        /// <summary>Counts again. Called after every change of the inventory.</summary>
        public void UpdateOwned()
        {
            this._Owned = this._Inventory.Items
                              .GroupBy(i => i.PartitionName)
                              .ToDictionary(g => g.Key,
                                            g => (int)Math.Min(int.MaxValue,
                                                               g.Sum(i => i.Data.GetType() == typeof(ItemData)
                                                                              ? (long)i.Quantity
                                                                              : 1)));
            if (this._AllRows == null)
            {
                return;
            }
            foreach (var row in this._AllRows)
            {
                var count = row.Group.Variants.Sum(v => (long)this.GetOwned(v.PartitionName));
                row.OwnedText = count == 0 ? "new" : string.Format("owned {0:N0}", count);
            }
            this.NotifyOfPropertyChange(() => this.Preview);
            this.NotifyOfPropertyChange(() => this.CanAdd);
        }
        #endregion

        #region Add
        public void Add()
        {
            if (this.CanAdd == false)
            {
                return;
            }
            var group = this._SelectedRow.Group;
            var variant = this._SelectedVariant;
            var amount = this._Amount;
            this.Queue(() =>
            {
                this.AddItem(variant, group.IsStackable, amount);
                return string.Format("Added {0:N0} x {1}.", amount, GetText(variant));
            });
        }

        private static string GetText(AddableItems.Variant variant)
        {
            return variant.Definition.Name + (variant.Rank > 0 ? " " + ItemCatalog.ToRoman(variant.Rank) : "");
        }

        // Everything in the action becomes one undo step.
        private void Queue(Func<string> action)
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

        private void AddItem(AddableItems.Variant variant, bool isStackable, int amount)
        {
            if (isStackable == true)
            {
                var stack = this._Inventory.Items.FirstOrDefault(i => i.PartitionName == variant.PartitionName);
                if (stack != null)
                {
                    stack.Quantity = (int)Math.Min(int.MaxValue, (long)stack.Quantity + amount);
                    return;
                }
                this.AddNew(variant, amount);
                return;
            }

            for (int i = 0; i < amount; i++)
            {
                this.AddNew(variant, 1);
            }
        }

        private void AddNew(AddableItems.Variant variant, int quantity)
        {
            this._Inventory.AddNewItem(variant.PartitionName, variant.Definition, quantity);
        }
        #endregion

        #region Presets
        public void MaximizeMinerals()
        {
            this.RaiseMinerals(MaximumMaterial);
        }

        public void MaximizeMineralsPs4()
        {
            this.RaiseMinerals(Ps4SafeMaterial);
        }

        private void RaiseMinerals(int maximum)
        {
            this.Queue(() =>
            {
                int count = 0;
                foreach (var row in this.AllRows.Where(r => r.Group.Category == ItemCategory.Minerals))
                {
                    var variant = row.Group.Variants[0];
                    var missing = maximum - this.GetOwned(variant.PartitionName);
                    if (missing > 0)
                    {
                        this.AddItem(variant, true, missing);
                        count++;
                    }
                }
                if (count == 0)
                {
                    return string.Format("All minerals are already at {0:N0} or more.", maximum);
                }
                return string.Format("Set {0} minerals to {1:N0}.{2}",
                                     count,
                                     maximum,
                                     maximum > Ps4SafeMaterial && this._Inventory.Shell.SaveFile.IsPs4 == true
                                         ? " This much isn't confirmed on PS4 yet: the PS4-safe preset is the careful choice."
                                         : "");
            });
        }

        // The game renames this set with higher ranks, so the highest rank is called "HELEUS ICON".
        public void AddHeleusDefenderKit()
        {
            this.Queue(() =>
            {
                var added = new List<string>();
                var rows = this.AllRows.Where(r => r.Group.Category == ItemCategory.Armor &&
                                                   r.Group.Name.StartsWith("HELEUS DEFENDER", StringComparison.Ordinal) == true);
                foreach (var row in rows)
                {
                    var variant = row.Group.Variants.Last();
                    if (this.GetOwned(variant.PartitionName) == 0)
                    {
                        this.AddItem(variant, false, 1);
                        added.Add(GetText(variant));
                    }
                }
                return added.Count == 0
                           ? "You already have the whole Heleus Defender kit."
                           : "Added " + string.Join(" and ", added) + ". Armor can need a minimum level: below it, " +
                             "you have the armor but can't equip it yet.";
            });
        }

        public void AddDecryptionKeys()
        {
            this.Queue(() =>
            {
                var row = this.AllRows.Single(r => r.Group.Variants[0].PartitionName == ItemCatalog.AllowedPlotItem);
                this.AddItem(row.Group.Variants[0], true, 25);
                return "Added 25 Remnant Decryption Keys.";
            });
        }
        #endregion
    }
}
