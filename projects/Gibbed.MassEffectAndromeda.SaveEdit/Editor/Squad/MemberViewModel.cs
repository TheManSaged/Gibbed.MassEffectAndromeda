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
using Caliburn.Micro;
using Gibbed.MassEffectAndromeda.FileFormats;
using Gibbed.MassEffectAndromeda.SaveFormats.Components;
using Gibbed.MassEffectAndromeda.SaveFormats.Data;
using Gibbed.MassEffectAndromeda.SaveFormats.Items;

namespace Gibbed.MassEffectAndromeda.SaveEdit.Squad
{
    internal class MemberViewModel : PropertyChangedBase
    {
        #region Fields
        private readonly Core.InventoryViewModel _Inventory;
        private readonly int _Index;
        private readonly GameInfo.PartyMemberDefinition _Definition;
        private PartyMemberSnapshot _Snapshot;
        private PartyMember _Data;
        #endregion

        public MemberViewModel(Core.InventoryViewModel inventory, int index, GameInfo.PartyMemberDefinition definition)
        {
            this._Inventory = inventory;
            this._Index = index;
            this._Definition = definition;
        }

        #region Properties
        public int Index
        {
            get { return this._Index; }
        }

        public GameInfo.PartyMemberDefinition Definition
        {
            get { return this._Definition; }
        }

        public PartyMemberSnapshot Snapshot
        {
            get { return this._Snapshot; }
            set
            {
                this._Snapshot = value;
                this.NotifyOfPropertyChange(() => this.Snapshot);
            }
        }

        public PartyMember Data
        {
            get { return this._Data; }
            set
            {
                this._Data = value;
                this.NotifyOfPropertyChange(() => this.Data);
            }
        }

        public Editing.RiskInfo LevelRisk
        {
            get { return Editing.RiskInfo.Level; }
        }

        public Editing.RiskInfo SkillPointsRisk
        {
            get { return Editing.RiskInfo.Simple; }
        }

        public Editing.RiskInfo UnknownRisk
        {
            get { return Editing.RiskInfo.UnknownValue; }
        }

        public bool IsRyder
        {
            get { return this._Snapshot != null && this._Snapshot.CharacterId == 0; }
        }

        // MODIFIED: the game reads level and unspent skill points from the member's
        // ProgressionComponent, not from the snapshot (which is only a display cache).
        public bool HasProgression
        {
            get { return this._Data != null && this._Data.Progression != null; }
        }

        /// <summary>The level as the game shows it, which is one higher than the stored value.</summary>
        public int Level
        {
            get
            {
                return this.HasProgression == true
                           ? this._Data.Progression.Level + ProgressionComponent.DisplayLevelOffset
                           : 0;
            }
            set
            {
                if (this.HasProgression == false || value < ProgressionComponent.DisplayLevelOffset)
                {
                    return;
                }
                this._Data.Progression.Level = value - ProgressionComponent.DisplayLevelOffset;
                if (this._Snapshot != null)
                {
                    this._Snapshot.Level = value - ProgressionComponent.DisplayLevelOffset;
                }
                this.NotifyOfPropertyChange(() => this.Level);
                this.NotifyOfPropertyChange(() => this.CanRaiseToLevel);
            }
        }

        #region Quick buttons (MODIFIED: not part of Gibbed's original)
        private const int _QuickLevel = 50;
        private const int _QuickSkillPoints = 300;

        // They only raise, so a click can never take something away.
        public bool CanRaiseToLevel
        {
            get { return this.HasProgression == true && this.Level < _QuickLevel; }
        }

        public void RaiseToLevel()
        {
            if (this.CanRaiseToLevel == true)
            {
                this.Level = _QuickLevel;
            }
        }

        public bool CanRaiseSkillPoints
        {
            get { return this.HasProgression == true && this.SkillPoints < _QuickSkillPoints; }
        }

        public void RaiseSkillPoints()
        {
            if (this.CanRaiseSkillPoints == true)
            {
                this.SkillPoints = _QuickSkillPoints;
            }
        }
        #endregion

        public int SkillPoints
        {
            get { return this.HasProgression == true ? (int)this._Data.Progression.Unknown2 : 0; }
            set
            {
                if (this.HasProgression == false || value < 0)
                {
                    return;
                }
                this._Data.Progression.Unknown2 = (uint)value;
                this._Data.Progression.Unknown3 = (uint)value;
                if (this._Snapshot != null)
                {
                    this._Snapshot.SkillPointCount = value;
                }
                this.NotifyOfPropertyChange(() => this.SkillPoints);
                this.NotifyOfPropertyChange(() => this.SkillPointFields);
                this.NotifyOfPropertyChange(() => this.CanRaiseSkillPoints);
            }
        }

        /// <summary>Both stored copies of the unspent skill points.</summary>
        public string SkillPointFields
        {
            get
            {
                return this.HasProgression == true
                           ? string.Format("Unknown2 = {0}, Unknown3 = {1}",
                                           this._Data.Progression.Unknown2,
                                           this._Data.Progression.Unknown3)
                           : "";
            }
        }
        #endregion

        public void ImportData(PartyMemberSnapshot snapshot, PartyMember data)
        {
            this._Snapshot = snapshot;
            this._Data = data;

            if (this._Inventory != null)
            {
                if (data.Inventory != null)
                {
                    foreach (var rawItem in data.Inventory.Items)
                    {
                        if (rawItem.DataBytes == null || rawItem.DataLength == 0)
                        {
                            this._Inventory.RawItems.Add(rawItem);
                            continue;
                        }

                        var bitReader = new BitReader(rawItem.DataBytes, rawItem.DataLength);
                        ItemData item;
                        try
                        {
                            item = InventoryComponent.ReadItemData(bitReader, data.Inventory.ReadVersion);
                        }
                        catch (Exception e)
                        {
                            this._Inventory.RawItems.Add(rawItem);
                            continue;
                        }

                        Items.ItemViewModel viewModel;
                        if (item.GetType() == typeof(ItemData))
                        {
                            viewModel = new Items.ItemViewModel(rawItem.Id, item);
                        }
                        else if (item.GetType() == typeof(GearItemData))
                        {
                            viewModel = new Items.GearItemViewModel(rawItem.Id, (GearItemData)item);
                        }
                        else if (item.GetType() == typeof(RangedWeaponItemData))
                        {
                            viewModel = new Items.RangedWeaponItemViewModel(rawItem.Id, (RangedWeaponItemData)item);
                        }
                        else if (item.GetType() == typeof(PowerItemData))
                        {
                            viewModel = new Items.PowerItemViewModel(rawItem.Id, (PowerItemData)item);
                        }
                        else
                        {
                            this._Inventory.RawItems.Add(rawItem);
                            continue;
                        }
                        this._Inventory.Items.Add(viewModel);
                    }
                }
            }
        }

        public void ExportData(out PartyMemberSnapshot snapshot, out PartyMember data)
        {
            snapshot = this._Snapshot;
            data = this._Data;

            if (this._Inventory != null)
            {
                if (data.Inventory == null)
                {
                    data.Inventory = new InventoryComponent();
                }
                else
                {
                    data.Inventory.Items.Clear();
                }

                data.Inventory.Items.AddRange(this._Inventory.RawItems);

                foreach (var viewModel in this._Inventory.Items)
                {
                    var bitWriter = new BitWriter(0x1000);
                    InventoryComponent.WriteItemData(bitWriter, viewModel.Data);
                    var rawItem = new InventoryComponent.RawItemData();
                    rawItem.Id = viewModel.Id;
                    rawItem.DataBytes = bitWriter.GetBytes();
                    rawItem.DataLength = bitWriter.Position;
                    data.Inventory.Items.Add(rawItem);
                }
            }
        }
    }
}
