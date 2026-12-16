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
using Gibbed.MassEffectAndromeda.SaveFormats;

namespace Gibbed.MassEffectAndromeda.SaveEdit.Core
{
    /// <summary>The line above the tabs: whose save it is, and whether it is valid.</summary>
    internal class SummaryViewModel : PropertyChangedBase
    {
        // From the names of the load-screen pictures. The two marked ones have development names there.
        private static readonly Dictionary<string, string> _Places =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "HUB_Tempest", "Tempest" },
                { "HUB_Nexus", "Nexus" },
                { "HUB_Aya", "Aya" },
                { "HUB_Kadara", "Kadara Port" },
                { "HUB_Meridian", "Meridian" },
                { "UNC_Eos", "Eos" },
                { "UNC_Kadara", "Kadara" },
                { "UNC_Eladen", "Elaaden" },
                { "UNC_FenHajan", "Voeld" }, // level "UNC_Ice"
                { "UNC_MaeArla", "Havarl" }, // level "UNC_BioLumin"
                { "M0", "Prologue" },
                { "M1", "Prologue" },
            };

        private readonly ShellViewModel _Shell;
        private List<SaveMetaEntry> _Entries = new List<SaveMetaEntry>();

        public SummaryViewModel(ShellViewModel shell)
        {
            this._Shell = shell;
            shell.PropertyChanged += (s, e) => this.Reload();
            shell.General.Difficulty.PropertyChanged += (s, e) => this.Reload();
            shell.Tracker.PropertyChanged += (s, e) => this.Reload();
            this.Reload();
        }

        private void Reload()
        {
            this._Entries = this._Shell.SaveFile == null
                                ? new List<SaveMetaEntry>()
                                : SaveMetaEntry.GetEntries(this._Shell.SaveFile.MetaHeader);
            this.Refresh();
        }

        private string Get(string name)
        {
            return this._Entries.Where(e => e.Name == name).Select(e => e.DisplayValue).FirstOrDefault() ?? "";
        }

        public bool HasSave
        {
            get { return this._Shell.SaveFile != null; }
        }

        public bool HasNoSave
        {
            get { return this.HasSave == false; }
        }

        public string Name
        {
            get { return this.Get("ProfileName"); }
        }

        /// <summary>The current level, including an edit that isn't saved yet.</summary>
        public string Level
        {
            get
            {
                var ryder = this._Shell.General.Ryder;
                return ryder != null && ryder.HasProgression == true
                           ? "Level " + ryder.Level
                           : "Level " + this.Get("PlayerLevel");
            }
        }

        public string Location
        {
            get { return GetPlace(this.Get("AreaThumbnailTextureId"), this.Get("LevelID")); }
        }

        public string Playtime
        {
            get { return this.Get("TotalPlaytime") + " played"; }
        }

        public string Platform
        {
            get { return this.HasSave == true && this._Shell.SaveFile.IsPs4 == true ? "PS4" : "PC"; }
        }

        public string PlatformColor
        {
            get { return this.Platform == "PS4" ? "RoyalBlue" : "DimGray"; }
        }

        public string Difficulty
        {
            get { return this._Shell.General.Difficulty.SaveDifficulty ?? "Difficulty unknown"; }
        }

        #region Status bar
        public string FilePath
        {
            get { return this._Shell.OpenedPath; }
        }

        public string FileText
        {
            get
            {
                return this.HasSave == false
                           ? "No file open"
                           : System.IO.Path.GetFileName(this._Shell.OpenedPath) + "  (" + this.Platform + ")";
            }
        }

        public string ChangesText
        {
            get
            {
                var count = this._Shell.Tracker.Changes.Count;
                return this.HasSave == false
                           ? ""
                           : count == 0
                                 ? "No unsaved changes"
                                 : count == 1 ? "1 unsaved change" : string.Format("{0} unsaved changes", count);
            }
        }

        public System.Windows.FontWeight ChangesWeight
        {
            get
            {
                return this._Shell.Tracker.HasChanges == true
                           ? System.Windows.FontWeights.Bold
                           : System.Windows.FontWeights.Normal;
            }
        }
        #endregion

        public string DifficultyDetails
        {
            get { return this._Shell.General.Difficulty.Status; }
        }

        /// <summary>A readable place, or a cleaned-up level name if the place isn't known.</summary>
        internal static string GetPlace(string picture, string level)
        {
            const string prefix = "SavedGame_";
            var key = picture.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) == true
                          ? picture.Substring(prefix.Length)
                          : picture;
            string place;
            if (_Places.TryGetValue(key, out place) == true)
            {
                return place;
            }
            const string loyalty = "Loyalty_";
            if (key.StartsWith(loyalty, StringComparison.OrdinalIgnoreCase) == true)
            {
                return key.Substring(loyalty.Length) + "'s loyalty mission";
            }
            if (key.Length == 2 && key[0] == 'M' && char.IsDigit(key[1]) == true)
            {
                return "Main story mission";
            }
            var name = level.Substring(level.LastIndexOf('/') + 1).Replace('_', ' ');
            return name.Length == 0 ? "Unknown place" : name;
        }
    }
}
