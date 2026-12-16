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
using System.Collections.ObjectModel;
using System.Linq;
using Caliburn.Micro;
using Gibbed.MassEffectAndromeda.SaveEdit.Editing;
using Gibbed.MassEffectAndromeda.SaveFormats.Items;

namespace Gibbed.MassEffectAndromeda.SaveEdit.Core
{
    /// <summary>An item in all its ranks: one row in "Your items" and in "Add items".</summary>
    internal class ItemRow : PropertyChangedBase
    {
        private readonly AddableItems.Group _Group;
        private readonly ObservableCollection<Items.ItemViewModel> _Copies = new ObservableCollection<Items.ItemViewModel>();
        private bool _IsExpanded;

        public ItemRow(AddableItems.Group group)
        {
            this._Group = group;
        }

        public AddableItems.Group Group
        {
            get { return this._Group; }
        }

        public override string ToString()
        {
            return this.Title;
        }

        /// <summary>
        /// The name in the list. Some armor is renamed with higher ranks: owned items only show the names they have,
        /// and everything else all of them.
        /// </summary>
        public string Title
        {
            get
            {
                if (this._IsShortTitle == false || this._Copies.Count == 0)
                {
                    return this._Group.Label;
                }
                var copies = this._Copies.Select(c => c.Data).ToList();
                var gear = copies[0] as GearItemData;
                return copies.Count == 1 && gear != null && string.IsNullOrEmpty(gear.CustomName) == false
                           ? this._Copies[0].DisplayName
                           : AddableItems.GetLabel(this._Group, copies.Select(c => c.Definition.Name));
            }
        }

        private bool _IsShortTitle;

        /// <summary>For "Your items", as long as no other row gets the same title.</summary>
        public bool IsShortTitle
        {
            get { return this._IsShortTitle; }
            set
            {
                this._IsShortTitle = value;
                this.NotifyOfPropertyChange(() => this.Title);
            }
        }

        public string CategoryText
        {
            get { return AddableItems.GetCategoryName(this._Group.Category); }
        }

        public bool HasSlot
        {
            get { return this._Group.Slot != ArmorSlot.None; }
        }

        public System.Windows.Media.ImageSource Icon
        {
            get { return ItemIcons.Instance.Get(this._Group.Variants.Last().PartitionName); }
        }

        /// <summary>The ranks or the rarity the item comes in, or null.</summary>
        public BadgeInfo AvailableBadge
        {
            get { return ItemColors.Instance.ForGroup(this._Group); }
        }

        /// <summary>"Milky Way", "Heleus" or "Remnant", if it was read from the user's game.</summary>
        public string Tech
        {
            get { return GameItemInfo.Instance.GetTech(this._Group); }
        }

        public void UpdateGameInfo()
        {
            this.NotifyOfPropertyChange(() => this.Tech);
            this.UpdateColors();
        }

        #region Copies in the inventory
        /// <summary>By rank, then oldest first.</summary>
        public ObservableCollection<Items.ItemViewModel> Copies
        {
            get { return this._Copies; }
        }

        /// <summary>The copy that can be edited in the row itself, or null if there are more or none.</summary>
        public Items.ItemViewModel Single
        {
            get { return this._Copies.Count == 1 ? this._Copies[0] : null; }
        }

        /// <summary>Which control the row has for its copies: "None", "Quantity", "Rank", "Copy" or "Copies".</summary>
        public string EditorKind
        {
            get
            {
                return this._Copies.Count == 0
                           ? "None"
                           : this._Copies.Count > 1
                                 ? "Copies"
                                 : this._Group.IsStackable == true ? "Quantity" : this.Single.HasRanks == true ? "Rank" : "Copy";
            }
        }

        public bool CanExpand
        {
            get { return this._Copies.Count > 1 || (this._Copies.Count == 1 && this._Group.IsStackable == false); }
        }

        public bool IsExpanded
        {
            get { return this._IsExpanded; }
            set
            {
                this._IsExpanded = value && this.CanExpand;
                this.NotifyOfPropertyChange(() => this.IsExpanded);
            }
        }

        public string CopiesText
        {
            get { return this._Copies.Count == 1 ? "1 copy" : this._Copies.Count + " copies"; }
        }

        /// <summary>One for every owned rank. Empty if the item has no ranks.</summary>
        public List<BadgeInfo> OwnedBadges
        {
            get
            {
                return this._Copies.Where(this.HasBadge)
                           .GroupBy(c => c.Rank)
                           .OrderBy(g => g.Key)
                           .Select(g => ItemColors.Instance.ForRank(this._Group, g.Key, g.Count()))
                           .ToList();
            }
        }

        public bool HasOwnedBadges
        {
            get { return this._Copies.Any(this.HasBadge); }
        }

        private bool HasBadge(Items.ItemViewModel copy)
        {
            return copy.Rank > 0 || this._Group.IsTemplate == true;
        }

        public string OwnedText
        {
            get
            {
                var count = this._Copies.Sum(c => this._Group.IsStackable == true ? (long)c.Quantity : 1);
                return this._Copies.Count == 0 ? "new" : string.Format("owned {0:N0}", count);
            }
        }

        public int HighestRank
        {
            get { return this._Copies.Count == 0 ? 0 : this._Copies.Max(c => c.Rank); }
        }

        /// <summary>The game and the editor count item numbers up, so the highest one was added last.</summary>
        public long NewestId
        {
            get { return this._Copies.Count == 0 ? -1 : this._Copies.Max(c => (long)c.Id); }
        }

        public void Update(IEnumerable<Items.ItemViewModel> copies)
        {
            var wanted = copies.OrderBy(c => c.Rank).ThenBy(c => c.Id).ToList();
            if (wanted.SequenceEqual(this._Copies) == false)
            {
                // Only what changed, so that a copy that is being edited keeps its controls.
                foreach (var gone in this._Copies.Except(wanted).ToList())
                {
                    this._Copies.Remove(gone);
                }
                for (int i = 0; i < wanted.Count; i++)
                {
                    var index = this._Copies.IndexOf(wanted[i]);
                    if (index < 0)
                    {
                        this._Copies.Insert(i, wanted[i]);
                    }
                    else if (index != i)
                    {
                        this._Copies.Move(index, i);
                    }
                }
                this.NotifyOfPropertyChange(() => this.Single);
                this.NotifyOfPropertyChange(() => this.EditorKind);
                this.NotifyOfPropertyChange(() => this.CanExpand);
                if (this.CanExpand == false)
                {
                    this.IsExpanded = false;
                }
            }
            this.NotifyOfPropertyChange(() => this.Title);
            this.NotifyOfPropertyChange(() => this.CopiesText);
            this.NotifyOfPropertyChange(() => this.OwnedText);
            this.UpdateColors();
        }
        #endregion

        public void UpdateColors()
        {
            this.NotifyOfPropertyChange(() => this.AvailableBadge);
            this.NotifyOfPropertyChange(() => this.OwnedBadges);
            this.NotifyOfPropertyChange(() => this.HasOwnedBadges);
        }

        public void UpdateIcon()
        {
            this.NotifyOfPropertyChange(() => this.Icon);
        }

        /// <summary>All words must be in the name, kind, slot, category, rank, rarity, tech, internal or custom name.</summary>
        public bool IsMatch(string[] words)
        {
            var text = string.Join(" ",
                                   this._Group.Label,
                                   this._Group.Kind,
                                   this.CategoryText,
                                   this._Group.Badge,
                                   this._Group.InternalName,
                                   GameItemInfo.GetRarityName(GameItemInfo.Instance.GetRarity(this._Group)),
                                   this.Tech,
                                   string.Join(" ", this._Copies.Select(c => c.DisplayName).Distinct()));
            return words.All(w => text.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0);
        }
    }
}
