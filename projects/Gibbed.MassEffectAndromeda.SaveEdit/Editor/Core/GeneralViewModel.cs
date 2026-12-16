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

using System.Collections.Generic;
using System.ComponentModel.Composition;
using System.Linq;
using Caliburn.Micro;
using Gibbed.MassEffectAndromeda.SaveFormats;

namespace Gibbed.MassEffectAndromeda.SaveEdit.Core
{
    [Export(typeof(GeneralViewModel))]
    internal class GeneralViewModel : PropertyChangedBase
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

        // MODIFIED: this tab was "(todo)" in the original.
        #region Fields
        // Entries with their own labelled row, so they aren't repeated under "Other fields".
        private static readonly string[] _LabelledKeys =
        {
            "ProfileName", "LevelID", "PlayerLevel", "DateTime", "TotalPlaytime", "CompletionPercentage",
        };

        private List<SaveMetaEntry> _MetaEntries = new List<SaveMetaEntry>();
        private List<SaveMetaEntry> _OtherFields = new List<SaveMetaEntry>();
        private string _Platform;
        private string _SaveName;
        private Squad.MemberViewModel _Ryder;
        private readonly DifficultyViewModel _Difficulty = new DifficultyViewModel();
        #endregion

        #region Properties
        public string Platform
        {
            get { return this._Platform; }
        }

        public string SaveName
        {
            get { return this._SaveName; }
        }

        public string CharacterName
        {
            get { return this.GetMeta("ProfileName"); }
        }

        public string Location
        {
            get { return this.GetMeta("LevelID"); }
        }

        public string MetaLevel
        {
            get { return this.GetMeta("PlayerLevel"); }
        }

        public string Timestamp
        {
            get { return this.GetMeta("DateTime"); }
        }

        public string Playtime
        {
            get { return this.GetMeta("TotalPlaytime"); }
        }

        public string Completion
        {
            get { return this.GetMeta("CompletionPercentage"); }
        }

        /// <summary>Remaining numeric and true/false metadata entries.</summary>
        public List<SaveMetaEntry> OtherFields
        {
            get { return this._OtherFields; }
        }

        /// <summary>Every metadata entry, in file order.</summary>
        public List<SaveMetaEntry> MetaEntries
        {
            get { return this._MetaEntries; }
        }

        public string RawMetadataHeader
        {
            get { return string.Format("Raw metadata ({0} entries)", this._MetaEntries.Count); }
        }

        /// <summary>The same object the Squad tab edits, so both tabs always agree.</summary>
        public Squad.MemberViewModel Ryder
        {
            get { return this._Ryder; }
        }

        public DifficultyViewModel Difficulty
        {
            get { return this._Difficulty; }
        }
        #endregion

        [ImportingConstructor]
        public GeneralViewModel()
        {
        }

        private string GetMeta(string name)
        {
            var entry = this._MetaEntries.FirstOrDefault(e => e.Name == name);
            return entry == null ? "(not in this save)" : entry.DisplayValue;
        }

        // Must run after SquadViewModel.ImportData.
        public void ImportData(SaveFile saveFile, string savePath)
        {
            this._MetaEntries = SaveMetaEntry.GetEntries(saveFile.MetaHeader);
            this._OtherFields = this._MetaEntries
                                    .Where(e => _LabelledKeys.Contains(e.Name) == false)
                                    .Where(e => e.IsNumeric == true || e.Value == "true" || e.Value == "false")
                                    .ToList();
            this._Platform = saveFile.IsPs4 == true ? "PS4" : "PC";

            // The metadata has no save name, so this comes from the save data.
            this._SaveName = string.IsNullOrEmpty(saveFile.Data.SaveName) == true
                                 ? saveFile.Data.SaveFileName
                                 : string.Format("{0} ({1})", saveFile.Data.SaveName, saveFile.Data.SaveFileName);

            this._Ryder = this.Shell.Squad.Members.FirstOrDefault(m => m.IsRyder);
            this._Difficulty.ImportData(saveFile, savePath);
            this.Refresh();
        }
    }
}