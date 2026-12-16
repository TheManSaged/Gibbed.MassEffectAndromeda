using Caliburn.Micro;
using Gibbed.MassEffectAndromeda.SaveFormats.Items;

namespace Gibbed.MassEffectAndromeda.SaveEdit.Items
{
    internal class ItemViewModel : PropertyChangedBase
    {
        #region Fields
        private readonly uint _Id;
        private readonly ItemData _Item;
        #endregion

        public ItemViewModel(uint id, ItemData item)
        {
            this._Id = id;
            this._Item = item;
        }

        #region Rank (MODIFIED: not part of Gibbed's original)
        private System.Collections.Generic.List<ItemCatalog.RankOption> _RankOptions;

        public System.Collections.Generic.List<ItemCatalog.RankOption> RankOptions
        {
            get
            {
                if (this._RankOptions == null)
                {
                    this._RankOptions = ItemCatalog.GetRankOptions(this._Item.PartitionName, this._Item.Definition);
                }
                return this._RankOptions;
            }
        }

        public bool HasRanks
        {
            get { return this.RankOptions.Count > 0; }
        }

        public ItemCatalog.RankOption SelectedRank
        {
            get
            {
                foreach (var option in this.RankOptions)
                {
                    if (option.PartitionName == this._Item.PartitionName)
                    {
                        return option;
                    }
                }
                return null;
            }
            set
            {
                if (value == null || value.PartitionName == this._Item.PartitionName)
                {
                    return;
                }
                // Swap the definition only; mods, augments, ammo state and the item id stay.
                this._Item.ChangeDefinition(value.PartitionName, value.Definition);
                this.Refresh();
            }
        }
        #endregion

        #region List (MODIFIED: not part of Gibbed's original)
        /// <summary>All ranks of this item, for the row it is in.</summary>
        public AddableItems.Group Group
        {
            get { return AddableItems.GetGroup(this._Item.PartitionName, this._Item.Definition); }
        }

        /// <summary>1 and up, or 0 without a rank.</summary>
        public int Rank
        {
            get { return ItemLabels.GetRank(this._Item.PartitionName, this._Item.Definition); }
        }

        public bool IsStack
        {
            get { return this._Item.GetType() == typeof(ItemData); }
        }

        /// <summary>Plot items, research, powers and skills can only be changed in Advanced mode.</summary>
        public bool CanChange
        {
            get { return this.IsProtected == false || Editing.AdvancedMode.Instance.IsOn == true; }
        }
        #endregion

        #region Risk (MODIFIED: not part of Gibbed's original)
        public Editing.RiskInfo RankRisk
        {
            get { return Editing.RiskInfo.NewItem; }
        }

        public bool IsProtected
        {
            get { return Editing.RiskInfo.IsProtected(this._Item); }
        }

        public Editing.RiskInfo QuantityRisk
        {
            get { return Editing.RiskInfo.ForItemField(this._Item, "quantity"); }
        }

        public Editing.RiskInfo IsNewRisk
        {
            get { return Editing.RiskInfo.ForItemField(this._Item, "marked as new"); }
        }

        public Editing.RiskInfo RarityRisk
        {
            get { return Editing.RiskInfo.ForItemField(this._Item, "rarity"); }
        }

        public Editing.RiskInfo CustomNameRisk
        {
            get { return Editing.RiskInfo.ForItemField(this._Item, "custom name"); }
        }

        public Editing.RiskInfo UnknownRisk
        {
            get { return Editing.RiskInfo.UnknownValue; }
        }
        #endregion

        #region Properties
        public GameInfo.ItemDefinition Definition
        {
            get { return this._Item.Definition; }
        }

        public uint Id
        {
            get { return this._Id; }
        }

        public ItemData Data
        {
            get { return this._Item; }
        }

        public virtual string DisplayName
        {
            get { return ItemLabels.GetLabel(this._Item.PartitionName, this._Item.Definition); } // MODIFIED: slot, unique
        }

        public string DisplayGroup
        {
            get { return GetDisplayGroup(this.Definition.Type); }
        }

        public int DisplayGroupOrder
        {
            get { return GetDisplayGroupOrder(this.Definition.Type); }
        }

        public uint Unknown1
        {
            get { return this._Item.Unknown1; }
            set
            {
                this._Item.Unknown1 = value;
                this.NotifyOfPropertyChange(() => this.Unknown1);
            }
        }

        public string PartitionName
        {
            get { return this._Item.PartitionName; }
        }

        public int Quantity
        {
            get { return this._Item.Quantity; }
            set
            {
                this._Item.Quantity = value;
                this.NotifyOfPropertyChange(() => this.Quantity);
                this.NotifyOfPropertyChange(() => this.QuantityRisk);
            }
        }

        public bool IsNew
        {
            get { return this._Item.IsNew; }
            set
            {
                this._Item.IsNew = value;
                this.NotifyOfPropertyChange(() => this.IsNew);
            }
        }

        public int Rarity
        {
            get { return this._Item.Rarity; }
            set
            {
                this._Item.Rarity = value;
                this.NotifyOfPropertyChange(() => this.Rarity);
            }
        }
        #endregion

        private static string GetDisplayGroup(GameInfo.ItemType type)
        {
            return type.GetDisplayName() ?? "#" + type;
        }

        private int GetDisplayGroupOrder(GameInfo.ItemType type)
        {
            return type.GetDisplayOrder();
        }
    }
}
