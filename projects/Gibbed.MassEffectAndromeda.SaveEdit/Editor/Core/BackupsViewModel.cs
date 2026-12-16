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
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using Caliburn.Micro;
using Gibbed.MassEffectAndromeda.SaveEdit.Editing;
using Gibbed.MassEffectAndromeda.SaveFormats;

namespace Gibbed.MassEffectAndromeda.SaveEdit.Core
{
    /// <summary>The "Backups" window: puts a backup back, or saves a copy of it somewhere else.</summary>
    internal class BackupsViewModel : Screen
    {
        internal class Row
        {
            private readonly BackupStore.Backup _Backup;

            public Row(BackupStore.Backup backup)
            {
                this._Backup = backup;
            }

            public BackupStore.Backup Backup
            {
                get { return this._Backup; }
            }

            public string SizeText
            {
                get { return string.Format("{0:N0} KB", (this._Backup.Size + 1023) / 1024); }
            }

            public string Folder
            {
                get { return Path.GetDirectoryName(this._Backup.OriginalPath); }
            }
        }

        private List<Row> _Rows;
        private Row _SelectedRow;

        public BackupsViewModel()
        {
            this.DisplayName = "Backups";
            this.Reload();
        }

        public List<Row> Rows
        {
            get { return this._Rows; }
        }

        public Row SelectedRow
        {
            get { return this._SelectedRow; }
            set
            {
                this._SelectedRow = value;
                this.NotifyOfPropertyChange(() => this.SelectedRow);
                this.NotifyOfPropertyChange(() => this.HasSelection);
            }
        }

        public bool HasSelection
        {
            get { return this._SelectedRow != null; }
        }

        public string Summary
        {
            get
            {
                return string.Format("{0} backup(s), {1:N1} MB, in {2}. Backups are never deleted automatically.",
                                     this._Rows.Count,
                                     this._Rows.Sum(r => r.Backup.Size) / 1048576.0,
                                     Safety.Backups.Directory);
            }
        }

        private void Reload()
        {
            var selected = this._SelectedRow == null ? null : this._SelectedRow.Backup.FilePath;
            this._Rows = Safety.Backups.GetBackups().Select(b => new Row(b)).ToList();
            this._SelectedRow = this._Rows.FirstOrDefault(r => r.Backup.FilePath == selected);
            this.Refresh();
        }

        public IEnumerable<IResult> Restore()
        {
            var row = this._SelectedRow;
            if (row == null)
            {
                yield break;
            }
            var path = row.Backup.OriginalPath;

            if (Safety.IsGameRunning() == true)
            {
                yield return new MyMessageBox("Close the game first. It could overwrite the restored file.", "Backups")
                    .WithIcon(MessageBoxImage.Warning);
                yield break;
            }

            if (Directory.Exists(row.Folder) == false)
            {
                yield return new MyMessageBox("The original folder doesn't exist anymore:\n" + row.Folder + "\n\n" +
                                              "Use \"Save a copy...\" instead.",
                                              "Backups")
                    .WithIcon(MessageBoxImage.Warning);
                yield break;
            }

            var answer = MessageBoxResult.No;
            yield return new MyMessageBox(
                string.Format("Put back the backup from {0:g}?\n\n{1}\n\n{2}",
                              row.Backup.Time,
                              path,
                              File.Exists(path) == true
                                  ? "The file that is there now is replaced, but backed up first."
                                  : "There is no file with this name at the moment."),
                "Restore backup")
                .WithButton(MessageBoxButton.YesNo)
                .WithDefaultResult(MessageBoxResult.No)
                .WithResultDo(r => answer = r)
                .WithIcon(MessageBoxImage.Warning);
            if (answer != MessageBoxResult.Yes)
            {
                yield break;
            }

            string error = null;
            try
            {
                var bytes = Safety.Backups.Read(row.Backup);
                var description = File.Exists(path) == true ? Safety.Describe(File.ReadAllBytes(path)) : "";
                Safety.Backups.Write(path, bytes, "before restoring a backup", description);
            }
            catch (Exception e)
            {
                error = e.Message;
            }
            this.Reload();

            yield return error != null
                             ? new MyMessageBox("The backup wasn't restored: " + error, "Error").WithIcon(MessageBoxImage.Error)
                             : new MyMessageBox("The backup was restored and read back successfully.\n\n" +
                                                "If this file is open in the editor, open it again. " +
                                                "If the game asks about a cloud save conflict, choose the local files.",
                                                "Restored").WithIcon(MessageBoxImage.Information);
        }

        public IEnumerable<IResult> SaveCopy()
        {
            var row = this._SelectedRow;
            if (row == null)
            {
                yield break;
            }

            string fileName = null;
            yield return new MySaveFileResult()
                .WithTitle("Save a copy of " + row.Backup.FileName)
                .PromptForOverwrite()
                .FilterFiles(ffc => ffc.AddFilter("*", true).WithDescription("All Files"))
                .WithFileDo(s => fileName = s);
            if (fileName == null)
            {
                yield break;
            }

            string error = null;
            try
            {
                var bytes = Safety.Backups.Read(row.Backup);
                var description = File.Exists(fileName) == true ? Safety.Describe(File.ReadAllBytes(fileName)) : "";
                Safety.Backups.Write(fileName, bytes, "before it was overwritten", description);
            }
            catch (Exception e)
            {
                error = e.Message;
            }
            this.Reload();

            if (error != null)
            {
                yield return new MyMessageBox("The copy wasn't saved: " + error, "Error").WithIcon(MessageBoxImage.Error);
            }
        }

        public void OpenFolder()
        {
            if (Directory.Exists(Safety.Backups.Directory) == true)
            {
                Process.Start("explorer.exe", "\"" + Safety.Backups.Directory + "\"");
            }
        }
    }
}
