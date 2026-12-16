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
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using Caliburn.Micro;
using Gibbed.MassEffectAndromeda.SaveEdit.Editing;

namespace Gibbed.MassEffectAndromeda.SaveEdit.Core
{
    /// <summary>The first tab: open a file, recent files, and the steps for a PS4 save.</summary>
    internal class HomeViewModel : PropertyChangedBase
    {
        internal class RecentFile
        {
            private readonly RecentFiles.Entry _Entry;
            private readonly bool _IsMissing;

            public RecentFile(RecentFiles.Entry entry)
            {
                this._Entry = entry;
                this._IsMissing = File.Exists(entry.Path) == false;
            }

            public string Path
            {
                get { return this._Entry.Path; }
            }

            public string Name
            {
                get { return System.IO.Path.GetFileName(this._Entry.Path) + (this._IsMissing == true ? "  (missing)" : ""); }
            }

            public string Folder
            {
                get { return System.IO.Path.GetDirectoryName(this._Entry.Path); }
            }

            // Descriptions start with the platform, see Safety.Describe.
            public string Platform
            {
                get
                {
                    var text = this._Entry.Description ?? "";
                    return text.StartsWith("PS4: ", StringComparison.Ordinal) == true
                               ? "PS4"
                               : text.StartsWith("PC: ", StringComparison.Ordinal) == true ? "PC" : "?";
                }
            }

            public string PlatformColor
            {
                get { return this.Platform == "PS4" ? "RoyalBlue" : "DimGray"; }
            }

            public string Description
            {
                get
                {
                    return this.Platform == "?"
                               ? this._Entry.Description
                               : this._Entry.Description.Substring(this.Platform.Length + 2);
                }
            }

            public bool CanOpen
            {
                get { return this._IsMissing == false; }
            }
        }

        private readonly ShellViewModel _Shell;
        private List<RecentFile> _Recent = new List<RecentFile>();
        private string _CopyStatus = "";

        // Replaceable, so tests don't touch the real clipboard.
        internal static Func<string, bool> CopyText = text =>
        {
            try
            {
                Clipboard.SetDataObject(text, true);
                return true;
            }
            catch (ExternalException)
            {
                return false;
            }
        };

        public HomeViewModel(ShellViewModel shell)
        {
            this._Shell = shell;
            shell.PropertyChanged += (s, e) => this.Refresh();
            shell.Tracker.PropertyChanged += (s, e) => this.Refresh();
            RecentFiles.Changed += (s, e) => this.LoadRecent();
            this.LoadRecent();
        }

        private void LoadRecent()
        {
            this._Recent = RecentFiles.GetEntries().Select(e => new RecentFile(e)).ToList();
            this.Refresh();
        }

        #region Recent files
        public List<RecentFile> Recent
        {
            get { return this._Recent; }
        }

        public bool HasRecent
        {
            get { return this._Recent.Count > 0; }
        }

        public bool HasNoRecent
        {
            get { return this._Recent.Count == 0; }
        }

        public IEnumerable<IResult> OpenRecent(RecentFile file)
        {
            return this._Shell.OpenPath(file.Path);
        }

        public void RemoveRecent(RecentFile file)
        {
            RecentFiles.Remove(file.Path);
        }

        public void ClearRecent()
        {
            RecentFiles.Clear();
        }
        #endregion

        public IEnumerable<IResult> Open()
        {
            return this._Shell.ReadSave();
        }

        #region PS4 steps
        private bool HasPs4Save
        {
            get { return this._Shell.SaveFile != null && this._Shell.SaveFile.IsPs4 == true; }
        }

        private bool HasSavedPs4
        {
            get { return this.HasPs4Save == true && this._Shell.LastSavedPath != null; }
        }

        /// <summary>1 to 5, or 0 while a PC save is open.</summary>
        public int CurrentStep
        {
            get
            {
                if (this._Shell.SaveFile != null && this.HasPs4Save == false)
                {
                    return 0;
                }
                return this.HasPs4Save == false
                           ? 1
                           : this._Shell.Tracker.HasChanges == true ? 4 : this.HasSavedPs4 == true ? 5 : 3;
            }
        }

        public string StepText
        {
            get
            {
                switch (this.CurrentStep)
                {
                    case 0:
                    {
                        return "A PC save is open. These steps are only for PS4 saves.";
                    }

                    case 1:
                    {
                        return "Start with step 1.";
                    }

                    case 3:
                    {
                        return "Your PS4 save is open. Next: step 3.";
                    }

                    case 4:
                    {
                        return "You have changes that aren't saved. Next: step 4.";
                    }
                }
                return "The edited save is written. Next: step 5.";
            }
        }

        /// <summary>The folder of the open save, or the last one that was used.</summary>
        public string Folder
        {
            get
            {
                return this._Shell.OpenedPath != null
                           ? Path.GetDirectoryName(this._Shell.OpenedPath)
                           : this._Shell.SaveLoad.SavePath;
            }
        }

        public bool HasFolder
        {
            get { return string.IsNullOrEmpty(this.Folder) == false; }
        }

        public string SavedPath
        {
            get { return this.HasSavedPs4 == true ? this._Shell.LastSavedPath : null; }
        }

        public bool HasSavedPath
        {
            get { return this.SavedPath != null; }
        }

        public bool CanSave
        {
            get { return this.HasPs4Save; }
        }

        public IEnumerable<IResult> Save()
        {
            return this._Shell.WriteSave();
        }

        public void CopyFolder()
        {
            this.Copy(this.Folder);
        }

        public void CopySavedPath()
        {
            this.Copy(this.SavedPath);
        }

        public string CopyStatus
        {
            get { return this._CopyStatus; }
        }

        /// <summary>Called when another save was opened.</summary>
        public void ClearStatus()
        {
            this._CopyStatus = "";
            this.NotifyOfPropertyChange(() => this.CopyStatus);
        }

        private void Copy(string text)
        {
            if (string.IsNullOrEmpty(text) == true)
            {
                return;
            }
            this._CopyStatus = CopyText(text) == true
                                   ? "Copied: " + text
                                   : "The clipboard is in use by another program. Try again.";
            this.NotifyOfPropertyChange(() => this.CopyStatus);
        }
        #endregion
    }
}
