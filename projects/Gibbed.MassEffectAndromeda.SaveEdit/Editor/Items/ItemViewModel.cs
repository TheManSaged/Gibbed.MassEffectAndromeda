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

        #region Risk (MODIFIED: not part of Gibbed's original)
        /// <summary>From the user's own game, or null.</summary>
        public System.Windows.Media.ImageSource Icon
        {
            get { return Editing.ItemIcons.Instance.Get(this._Item.PartitionName); }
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

        public bool UsesTier
        {
            get
            {
                return this._Item.Definition.Type == GameInfo.ItemType.MeleeWeapon ||
                       this._Item.Definition.Type == GameInfo.ItemType.RangedWeapon ||
                       this._Item.Definition.Type == GameInfo.ItemType.Gear ||
                       this._Item.Definition.Type == GameInfo.ItemType.Research;
            }
        }

        public virtual string DisplayName
        {
            get { return this.GetDisplayName(); }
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

        private string GetDisplayName()
        {
            var name = string.IsNullOrEmpty(this._Item.Definition.Name)
                           ? this._Item.PartitionName
                           : this._Item.Definition.Name;

            if (this.UsesTier == true)
            {
                var tier = this._Item.Definition.Tier;
                if (tier >= 0)
                {
                    switch (tier)
                    {
                        case 0:
                        {
                            name += " I";
                            break;
                        }

                        case 1:
                        {
                            name += " II";
                            break;
                        }

                        case 2:
                        {
                            name += " III";
                            break;
                        }

                        case 3:
                        {
                            name += " IV";
                            break;
                        }

                        case 4:
                        {
                            name += " V";
                            break;
                        }

                        case 5:
                        {
                            name += " VI";
                            break;
                        }

                        case 6:
                        {
                            name += " VII";
                            break;
                        }

                        case 7:
                        {
                            name += " VIII";
                            break;
                        }

                        case 8:
                        {
                            name += " IX";
                            break;
                        }

                        case 9:
                        {
                            name += " X";
                            break;
                        }

                        default:
                        {
                            name += " #" + tier;
                            break;
                        }
                    }
                }
            }
            return name;
        }
    }
}
