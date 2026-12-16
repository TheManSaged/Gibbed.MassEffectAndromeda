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
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Data;
using Caliburn.Micro;
using Gibbed.MassEffectAndromeda.SaveFormats;

namespace Gibbed.MassEffectAndromeda.SaveEdit.Core
{
    /// <summary>The "Compare saves" window. Only reads the two files, and doesn't touch the open save.</summary>
    internal class CompareViewModel : PropertyChangedBase
    {
        #region Fields
        private string _Directory;
        private string _PathA;
        private string _PathB;
        private SaveFile _SaveA;
        private SaveFile _SaveB;
        private SaveComparison _Comparison;
        private ICollectionView _Differences;
        private string _Summary;
        private string _Filter;
        private readonly bool[] _IsShown;
        private bool _HideTime = true;
        private bool _HidePosition = true;
        #endregion

        public CompareViewModel(string directory)
        {
            this._Directory = directory;
            this._Summary = "Choose two saves to compare.";
            this._Filter = "";
            this._IsShown = new[] { true, true, true, true };
        }

        #region Properties
        public string PathA
        {
            get { return this._PathA; }
        }

        public string PathB
        {
            get { return this._PathB; }
        }

        public string Summary
        {
            get { return this._Summary; }
        }

        public ICollectionView Differences
        {
            get { return this._Differences; }
        }

        public bool ShowMetadata
        {
            get { return this.IsShown(SaveDifferenceCategory.Metadata); }
            set { this.SetShown(SaveDifferenceCategory.Metadata, value); }
        }

        public bool ShowProgression
        {
            get { return this.IsShown(SaveDifferenceCategory.Progression); }
            set { this.SetShown(SaveDifferenceCategory.Progression, value); }
        }

        public bool ShowInventory
        {
            get { return this.IsShown(SaveDifferenceCategory.Inventory); }
            set { this.SetShown(SaveDifferenceCategory.Inventory, value); }
        }

        public bool ShowPlotFlags
        {
            get { return this.IsShown(SaveDifferenceCategory.PlotFlag); }
            set { this.SetShown(SaveDifferenceCategory.PlotFlag, value); }
        }

        public string MetadataHeader
        {
            get { return this.GetHeader("Metadata", SaveDifferenceCategory.Metadata); }
        }

        public string ProgressionHeader
        {
            get { return this.GetHeader("Progression", SaveDifferenceCategory.Progression); }
        }

        public string InventoryHeader
        {
            get { return this.GetHeader("Inventory", SaveDifferenceCategory.Inventory); }
        }

        public string PlotFlagsHeader
        {
            get { return this.GetHeader("Plot flags", SaveDifferenceCategory.PlotFlag); }
        }

        public bool HideTime
        {
            get { return this._HideTime; }
            set
            {
                this._HideTime = value;
                this.RefreshDifferences();
            }
        }

        public bool HidePosition
        {
            get { return this._HidePosition; }
            set
            {
                this._HidePosition = value;
                this.RefreshDifferences();
            }
        }

        public string TimeHeader
        {
            get { return "Hide time" + this.GetCount(d => d.IsTime); }
        }

        public string PositionHeader
        {
            get { return "Hide position" + this.GetCount(d => d.IsPosition); }
        }

        private string GetCount(Func<SaveDifference, bool> predicate)
        {
            return this._Comparison == null ? "" : string.Format(" ({0})", this._Comparison.Differences.Count(predicate));
        }

        private List<SaveDifference> GetRows()
        {
            return this._Differences == null ? new List<SaveDifference>() : this._Differences.Cast<SaveDifference>().ToList();
        }

        public bool HasRows
        {
            get { return this._Differences != null && this._Differences.IsEmpty == false; }
        }

        public string ShownText
        {
            get
            {
                return this._Comparison == null
                           ? ""
                           : string.Format("{0} of {1} shown", this.GetRows().Count, this._Comparison.Differences.Count);
            }
        }

        public string Filter
        {
            get { return this._Filter; }
            set
            {
                this._Filter = value ?? "";
                this.NotifyOfPropertyChange(() => this.Filter);
                this.RefreshDifferences();
            }
        }
        #endregion

        private bool IsShown(SaveDifferenceCategory category)
        {
            return this._IsShown[(int)category];
        }

        private void SetShown(SaveDifferenceCategory category, bool value)
        {
            this._IsShown[(int)category] = value;
            this.RefreshDifferences();
        }

        private string GetHeader(string name, SaveDifferenceCategory category)
        {
            return this._Comparison == null ? name : string.Format("{0} ({1})", name, this._Comparison.Count(category));
        }

        private void RefreshDifferences()
        {
            if (this._Differences != null)
            {
                this._Differences.Refresh();
            }
            this.NotifyOfPropertyChange(() => this.HasRows);
            this.NotifyOfPropertyChange(() => this.ShownText);
        }

        private bool IsVisible(object item)
        {
            var difference = (SaveDifference)item;
            return this.IsShown(difference.Category) == true &&
                   (this._HideTime == false || difference.IsTime == false) &&
                   (this._HidePosition == false || difference.IsPosition == false) &&
                   (this._Filter.Trim().Length == 0 ||
                    difference.ToString().IndexOf(this._Filter.Trim(), StringComparison.OrdinalIgnoreCase) >= 0);
        }

        public IEnumerable<IResult> ExportList()
        {
            var rows = this.GetRows();
            if (rows.Count == 0)
            {
                yield break;
            }

            string fileName = null;
            yield return new MySaveFileResult()
                .WithTitle("Export the list")
                .WithDefaultExtension(".tsv")
                .PromptForOverwrite()
                .FilterFiles(ffc => ffc.AddFilter("*.tsv", true).WithDescription("Tab-separated Text"))
                .WithFileDo(s => fileName = s);
            if (fileName == null)
            {
                yield break;
            }

            string error = null;
            try
            {
                var lines = new[] { "Section\tType\tName\tID\tSave A\tSave B" }.Concat(rows.Select(r => r.ToString()));
                var bytes = new UTF8Encoding(true).GetPreamble()
                                                  .Concat(Encoding.UTF8.GetBytes(string.Join("\r\n", lines) + "\r\n"))
                                                  .ToArray();
                Editing.Safety.Backups.Write(fileName, bytes, "before it was overwritten", "List of differences");
            }
            catch (Exception e)
            {
                error = e.Message;
            }
            yield return error != null
                             ? new MyMessageBox("The list wasn't exported: " + error, "Error").WithIcon(MessageBoxImage.Error)
                             : new MyMessageBox(string.Format("{0} row(s) exported to:\n{1}", rows.Count, fileName), "Exported")
                                   .WithIcon(MessageBoxImage.Information);
        }

        public IEnumerable<IResult> BrowseA()
        {
            return this.Browse("A", (path, save) => this.SetSaves(path, save, this._PathB, this._SaveB));
        }

        public IEnumerable<IResult> BrowseB()
        {
            return this.Browse("B", (path, save) => this.SetSaves(this._PathA, this._SaveA, path, save));
        }

        private IEnumerable<IResult> Browse(string label, Action<string, SaveFile> action)
        {
            string fileName = null;
            var dialog = new MyOpenFileResult()
                .WithTitle("Choose save " + label)
                .FilterFiles(ffc => ffc.AddFilter("*", true)
                                       .WithDescription("PC or PS4 saves (Career*, DATA*)"))
                .WithFileDo(s => fileName = s);
            if (string.IsNullOrEmpty(this._Directory) == false && Directory.Exists(this._Directory) == true)
            {
                dialog = dialog.In(this._Directory);
            }
            yield return dialog;

            if (fileName == null)
            {
                yield break;
            }

            this._Directory = Path.GetDirectoryName(fileName);

            string error = null;
            try
            {
                SaveFile saveFile;
                using (var input = File.OpenRead(fileName))
                {
                    saveFile = SaveFile.ReadAny(input);
                }
                action(fileName, saveFile);
            }
            catch (Exception e)
            {
                error = e.Message;
            }

            if (error != null)
            {
                yield return new MyMessageBox(
                    string.Format("Can't compare this file:\n{0}\n\n{1}", fileName, error),
                    "Error")
                    .WithIcon(MessageBoxImage.Error);
            }
        }

        // Nothing is kept if the comparison fails, so the window never shows mismatched results.
        private void SetSaves(string pathA, SaveFile saveA, string pathB, SaveFile saveB)
        {
            var comparison = saveA == null || saveB == null ? null : SaveComparison.Compare(saveA, saveB);

            this._PathA = pathA;
            this._SaveA = saveA;
            this._PathB = pathB;
            this._SaveB = saveB;
            this._Comparison = comparison;

            if (comparison == null)
            {
                this._Differences = null;
                this._Summary = "Now choose the other save.";
            }
            else
            {
                this._Differences = new ListCollectionView(comparison.Differences) { Filter = this.IsVisible };
                this._Differences.GroupDescriptions.Add(new PropertyGroupDescription("CategoryText"));
                this._Summary = comparison.Differences.Count == 0
                                    ? "No differences found."
                                    : comparison.Differences.Count == 1
                                          ? "1 difference found."
                                          : string.Format("{0} differences found.", comparison.Differences.Count);
                foreach (var note in comparison.Notes)
                {
                    this._Summary += "\nNote: " + note;
                }
            }
            this.Refresh();
        }
    }
}
