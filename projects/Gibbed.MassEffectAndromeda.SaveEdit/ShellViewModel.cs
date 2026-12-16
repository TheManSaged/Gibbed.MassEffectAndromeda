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
using System.Collections.Generic;
using System.ComponentModel.Composition;
using System.IO;
using System.Linq;
using System.Windows;
using Caliburn.Micro;
using Gibbed.MassEffectAndromeda.SaveEdit.Core;
using Newtonsoft.Json;

namespace Gibbed.MassEffectAndromeda.SaveEdit
{
    [Export(typeof(ShellViewModel))]
    internal class ShellViewModel : PropertyChangedBase
    {
        #region Imports
        private GeneralViewModel _General;
        private CustomizationViewModel _Customization;
        private SquadViewModel _Squad;
        private InventoryViewModel _Inventory;
        private PlotViewModel _Plot;
        private AboutViewModel _About;

        [Import(typeof(GeneralViewModel))]
        public GeneralViewModel General
        {
            get { return this._General; }

            set
            {
                this._General = value;
                this.NotifyOfPropertyChange(() => this.General);
            }
        }

        [Import(typeof(CustomizationViewModel))]
        public CustomizationViewModel Customization
        {
            get { return this._Customization; }

            set
            {
                this._Customization = value;
                this.NotifyOfPropertyChange(() => this.Customization);
            }
        }

        [Import(typeof(SquadViewModel))]
        public SquadViewModel Squad
        {
            get { return this._Squad; }

            set
            {
                this._Squad = value;
                this.NotifyOfPropertyChange(() => this.Squad);
            }
        }

        [Import(typeof(InventoryViewModel))]
        public InventoryViewModel Inventory
        {
            get { return this._Inventory; }

            set
            {
                this._Inventory = value;
                this.NotifyOfPropertyChange(() => this.Inventory);
            }
        }

        [Import(typeof(PlotViewModel))]
        public PlotViewModel Plot
        {
            get { return this._Plot; }

            set
            {
                this._Plot = value;
                this.NotifyOfPropertyChange(() => this.Plot);
            }
        }

        [Import(typeof(AboutViewModel))]
        public AboutViewModel About
        {
            get { return this._About; }

            set
            {
                this._About = value;
                this.NotifyOfPropertyChange(() => this.About);
            }
        }
        #endregion

        #region Fields
        private SaveLoad _SaveLoad;
        private SaveFormats.SaveFile _SaveFile;
        #endregion

        #region Properties
        public SaveFormats.SaveFile SaveFile
        {
            get { return this._SaveFile; }
            private set
            {
                if (this._SaveFile != value)
                {
                    this._SaveFile = value;
                    this.NotifyOfPropertyChange(() => this.SaveFile);
                }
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

        [Import(typeof(IWindowManager))]
        public IWindowManager WindowManager { get; set; }
        #endregion

        [ImportingConstructor]
        public ShellViewModel()
        {
            this.ShowPaletteDialog = palette => this.WindowManager.ShowDialog(palette) == true;
            this.ShowReview = review => this.WindowManager.ShowDialog(review) == true;
        }

        private void MaybeSwitchToGeneral()
        {
            if (this.SelectedTab == HomeTab)
            {
                this.SelectedTab = GeneralTab;
            }
        }

        public IEnumerable<IResult> NewSave()
        {
            yield return new DelegateResult(
                () => { throw new NotSupportedException(); })
                .Rescue<SaveFormats.SaveFormatException>(
                    x => new MyMessageBox("Failed to create save: " + x.Message, "Error")
                             .WithIcon(MessageBoxImage.Error))
                .Rescue<SaveFormats.SaveCorruptionException>(
                    x => new MyMessageBox("Failed to create save: " + x.Message, "Error")
                             .WithIcon(MessageBoxImage.Error))
                .Rescue(
                    x => new MyMessageBox("An exception was thrown " +
                                          "(press Ctrl+C to copy):\n\n" + x.ToString(),
                                          "Error")
                             .WithIcon(MessageBoxImage.Error));
        }

        public IEnumerable<IResult> ReadSave()
        {
            if (this.ConfirmDiscard("Open another save and lose them?") == false)
            {
                yield break;
            }

            string fileName = null;
            int filterIndex = -1;

            foreach (var result in this.SaveLoad.OpenFile(fn => fileName = fn, fi => filterIndex = fi))
            {
                yield return result;
            }

            if (fileName == null)
            {
                yield break;
            }

            // MODIFIED: a .json is a raw save, whatever file type is chosen in the dialog.
            foreach (var result in this.OpenChecked(fileName, filterIndex == 2 || IsRawName(fileName)))
            {
                yield return result;
            }
        }

        // MODIFIED: opens a dropped or recent file.
        public IEnumerable<IResult> OpenPath(string fileName)
        {
            string problem = null;
            if (Directory.Exists(fileName) == true)
            {
                problem = "This is a folder. Choose a save file inside it.";
            }
            else if (File.Exists(fileName) == false)
            {
                problem = "This file doesn't exist anymore:\n" + fileName;
            }
            else if (Path.GetFileName(fileName).StartsWith(SaveFormats.ProfileOptionsFile.FileName, StringComparison.OrdinalIgnoreCase) == true)
            {
                problem = "This is the settings file, not a save. Open a save from the same folder: " +
                          "the difficulty from this file then shows on the General tab.";
            }

            if (problem != null)
            {
                yield return new MyMessageBox(problem, "Open").WithIcon(MessageBoxImage.Information);
                yield break;
            }

            if (string.Equals(Path.GetExtension(fileName), SaveFormats.Recipe.Extension, StringComparison.OrdinalIgnoreCase) == true)
            {
                foreach (var result in this.ApplyRecipe(fileName))
                {
                    yield return result;
                }
                yield break;
            }

            if (this.ConfirmDiscard("Open another save and lose them?") == false)
            {
                yield break;
            }

            foreach (var result in this.OpenChecked(fileName, IsRawName(fileName)))
            {
                yield return result;
            }
        }

        private static bool IsRawName(string fileName)
        {
            return string.Equals(Path.GetExtension(fileName), ".json", StringComparison.OrdinalIgnoreCase);
        }

        private IEnumerable<IResult> OpenChecked(string fileName, bool isRaw)
        {
            if (isRaw == true)
            {
                var result = MessageBoxResult.No;
                yield return
                    new MyMessageBox(
                        "There is no guarantee an import from a raw save file will work correctly.\n" +
                        "Are you sure you want to proceed?",
                        "Warning")
                        .WithButton(MessageBoxButton.YesNo)
                        .WithDefaultResult(MessageBoxResult.Yes)
                        .WithResultDo(r => result = r)
                        .WithIcon(MessageBoxImage.Warning);
                if (result == MessageBoxResult.No)
                {
                    yield break;
                }
            }

            // MODIFIED: reading moved to OpenFile, with a backup and checks.
            yield return new DelegateResult(() => this.OpenFile(fileName, isRaw))
                .Rescue<DllNotFoundException>(
                    x => new MyMessageBox("Failed to load save: " + x.Message, "Error")
                             .WithIcon(MessageBoxImage.Error))
                .Rescue<SaveFormats.SaveFormatException>(
                    x => new MyMessageBox("Failed to load save: " + x.Message, "Error")
                             .WithIcon(MessageBoxImage.Error))
                .Rescue<SaveFormats.SaveCorruptionException>(
                    x => new MyMessageBox("Failed to load save: " + x.Message, "Error")
                             .WithIcon(MessageBoxImage.Error))
                .Rescue(
                    x => new MyMessageBox("An exception was thrown " +
                                          "(press Ctrl+C to copy):\n\n" + x.ToString(),
                                          "Error")
                             .WithIcon(MessageBoxImage.Error));
        }

        // MODIFIED: new window, works without an open save.
        public void CompareSaves()
        {
            this.WindowManager.ShowWindow(new CompareViewModel(this.SaveLoad.SavePath));
        }

        #region Palette and theme (MODIFIED: not part of Gibbed's original)
        private int _SelectedTab;

        // Same order as in ShellView.xaml.
        internal const int HomeTab = 0;
        internal const int GeneralTab = 1;
        internal const int InventoryTab = 4;
        private const int _PlotTab = 5;
        private static readonly string[] _TabNames =
        {
            "Home", "General", "Customization", "Squad", "Inventory", "Plot", "About",
        };

        public int SelectedTab
        {
            get { return this._SelectedTab; }
            set
            {
                if (this._SelectedTab != value)
                {
                    this._SelectedTab = value;
                    this.NotifyOfPropertyChange(() => this.SelectedTab);
                }
            }
        }

        public bool IsDark
        {
            get { return Editing.Theme.IsDark; }
            set
            {
                if (Editing.Theme.IsDark != value)
                {
                    Editing.Theme.Apply(value);
                    var settings = Editing.AppSettings.Load();
                    settings.IsDark = value;
                    settings.Save();
                }
                this.NotifyOfPropertyChange(() => this.IsDark);
            }
        }

        // Replaceable, so tests don't have to click through the dialog.
        internal Func<PaletteViewModel, bool> ShowPaletteDialog;

        public void ShowPalette()
        {
            var palette = new PaletteViewModel(this.GetPaletteEntries());
            if (this.ShowPaletteDialog(palette) == true && palette.Choice != null)
            {
                palette.Choice.Run();
            }
        }

        private static void Execute(IEnumerable<IResult> results)
        {
            Coroutine.BeginExecute(results.GetEnumerator());
        }

        private IEnumerable<PaletteViewModel.Entry> GetPaletteEntries()
        {
            Func<string, string, string, System.Action, PaletteViewModel.Entry> create =
                (kind, title, detail, run) => new PaletteViewModel.Entry()
                {
                    Kind = kind,
                    Title = title,
                    Detail = detail,
                    Run = run,
                };

            for (int i = 0; i < _TabNames.Length; i++)
            {
                var index = i;
                if (index != _PlotTab)
                {
                    yield return create("Tab", _TabNames[index], "", () => this.SelectedTab = index);
                }
            }

            yield return create("Action", "Open a save", "Ctrl+O", () => Execute(this.ReadSave()));
            if (this.SaveFile != null)
            {
                yield return create("Action", "Review and save", "Ctrl+S", () => Execute(this.WriteSave()));
                yield return create("Action", "Apply a recipe", "", () => Execute(this.OpenRecipe()));
                yield return create("Action", "Copy a face from another save", "", () => Execute(this.Customization.CopyFromSave()));
            }
            if (this.Tracker.CanUndo == true)
            {
                yield return create("Action", "Undo", "Ctrl+Z", this.Undo);
            }
            if (this.Tracker.CanRedo == true)
            {
                yield return create("Action", "Redo", "Ctrl+Y", this.Redo);
            }
            if (this.Tracker.HasChanges == true)
            {
                yield return create("Action", "Save the changes as a recipe", "", () => Execute(this.SaveRecipe()));
            }
            yield return create("Action", "Backups", "", this.ShowBackups);
            yield return create("Action", "Compare saves", "", this.CompareSaves);
            yield return create("Action", this.IsDark == true ? "Light theme" : "Dark theme", "", () => this.IsDark = this.IsDark == false);

            if (this.SaveFile == null)
            {
                yield break;
            }
            foreach (var viewModel in this.Inventory.Items)
            {
                var item = viewModel;
                yield return create(
                    "Your item",
                    item.DisplayName,
                    item.Data.GetType() == typeof(SaveFormats.Items.ItemData) ? item.Quantity.ToString("N0") : "",
                    () =>
                    {
                        this.SelectedTab = InventoryTab;
                        this.Inventory.ShowItem(item);
                    });
            }
            foreach (var addable in this.Inventory.AddItems.GetAllRows())
            {
                var row = addable;
                yield return create(
                    "Add item",
                    row.Group.Name,
                    row.Group.Kind,
                    () =>
                    {
                        this.SelectedTab = InventoryTab;
                        this.Inventory.SelectedPage = 1;
                        this.Inventory.AddItems.ShowRow(row);
                    });
            }
        }
        #endregion

        #region Recipes (MODIFIED: not part of Gibbed's original)
        public IEnumerable<IResult> SaveRecipe()
        {
            if (this.SaveFile == null)
            {
                yield break;
            }

            this.Tracker.Flush();
            var leftOut = new List<string>();
            var recipe = Editing.EditorState.CreateRecipe(this.Tracker.Baseline, this.Tracker.Current, leftOut);
            if (recipe.Edits.Count == 0)
            {
                yield return new MyMessageBox(
                    this.Tracker.HasChanges == false
                        ? "There are no changes yet. Make some, then save them as a recipe."
                        : "None of these changes can go into a recipe:\n\n" + JoinLines(leftOut),
                    "Save recipe")
                    .WithIcon(MessageBoxImage.Information);
                yield break;
            }

            string fileName = null;
            var dialog = new MySaveFileResult()
                .WithTitle("Save the changes as a recipe")
                .WithDefaultExtension(SaveFormats.Recipe.Extension)
                .PromptForOverwrite()
                .FilterFiles(ffc => ffc.AddFilter("*" + SaveFormats.Recipe.Extension, true).WithDescription("Edit Recipes"))
                .WithFileDo(s => fileName = s);
            yield return dialog;
            if (fileName == null)
            {
                yield break;
            }

            string error = null;
            try
            {
                Editing.Safety.Backups.Write(fileName, recipe.GetBytes(), "before it was overwritten", "Recipe");
            }
            catch (Exception e)
            {
                error = e.Message;
            }
            if (error != null)
            {
                yield return new MyMessageBox("The recipe wasn't saved: " + error, "Error").WithIcon(MessageBoxImage.Error);
                yield break;
            }

            yield return new MyMessageBox(
                string.Format("The recipe has {0} edit(s):\n\n{1}{2}",
                              recipe.Edits.Count,
                              JoinLines(recipe.Edits.Select(Editing.RecipeApplier.Describe)),
                              leftOut.Count == 0 ? "" : "\n\nLeft out:\n" + JoinLines(leftOut)),
                "Recipe saved")
                .WithIcon(MessageBoxImage.Information);
        }

        public IEnumerable<IResult> OpenRecipe()
        {
            if (this.SaveFile == null)
            {
                yield break;
            }

            string fileName = null;
            yield return new MyOpenFileResult()
                .WithTitle("Apply a recipe to the open save")
                .FilterFiles(ffc => ffc.AddFilter("*" + SaveFormats.Recipe.Extension, true).WithDescription("Edit Recipes"))
                .WithFileDo(s => fileName = s);
            if (fileName == null)
            {
                yield break;
            }

            foreach (var result in this.ApplyRecipe(fileName))
            {
                yield return result;
            }
        }

        /// <summary>Checks the recipe, puts its edits into the list of changes, and shows the review.</summary>
        private IEnumerable<IResult> ApplyRecipe(string fileName)
        {
            if (this.SaveFile == null)
            {
                yield return new MyMessageBox("Open a save first, then apply the recipe to it.", "Apply recipe")
                    .WithIcon(MessageBoxImage.Information);
                yield break;
            }

            SaveFormats.Recipe recipe = null;
            string error = null;
            try
            {
                recipe = SaveFormats.Recipe.Parse(File.ReadAllBytes(fileName));
            }
            catch (Exception e)
            {
                error = e.Message;
            }
            if (error != null)
            {
                yield return new MyMessageBox("The recipe was refused, and nothing was changed: " + error, "Apply recipe")
                    .WithIcon(MessageBoxImage.Error);
                yield break;
            }

            var answer = MessageBoxResult.No;
            yield return new MyMessageBox(
                string.Format("Apply these {0} edit(s) to the open save?\n\n{1}\n\n" +
                              "They go into the list of changes. Nothing is written until you save.",
                              recipe.Edits.Count,
                              JoinLines(recipe.Edits.Select(Editing.RecipeApplier.Describe))),
                Path.GetFileName(fileName))
                .WithButton(MessageBoxButton.YesNo)
                .WithDefaultResult(MessageBoxResult.Yes)
                .WithResultDo(r => answer = r)
                .WithIcon(MessageBoxImage.Question);
            if (answer != MessageBoxResult.Yes)
            {
                yield break;
            }

            var applier = new Editing.RecipeApplier(this);
            applier.Apply(recipe);
            if (applier.Skipped.Count > 0)
            {
                yield return new MyMessageBox(
                    string.Format("{0} edit(s) applied. Skipped:\n\n{1}", applier.AppliedCount, JoinLines(applier.Skipped)),
                    "Apply recipe")
                    .WithIcon(MessageBoxImage.Information);
            }
            if (applier.AppliedCount == 0)
            {
                yield break;
            }

            foreach (var result in this.WriteSave())
            {
                yield return result;
            }
        }

        private static string JoinLines(IEnumerable<string> lines)
        {
            const int maximum = 15;
            var list = lines.ToList();
            return string.Join("\n", list.Take(maximum)) +
                   (list.Count > maximum ? string.Format("\n... and {0} more", list.Count - maximum) : "");
        }
        #endregion

        #region Safety (MODIFIED: not part of Gibbed's original)
        private Editing.ChangeTracker _Tracker;
        private string _BadgeText = "No save open";
        private string _BadgeColor = "Gray";
        private string _BadgeDetails = "Open a save to check it.";

        /// <summary>Undo, redo and the list of changes.</summary>
        public Editing.ChangeTracker Tracker
        {
            get { return this._Tracker ?? (this._Tracker = new Editing.ChangeTracker(this)); }
        }

        public string BadgeText
        {
            get { return this._BadgeText; }
        }

        public string BadgeColor
        {
            get { return this._BadgeColor; }
        }

        public string BadgeDetails
        {
            get { return this._BadgeDetails; }
        }

        private void SetBadge(string text, string color, params string[] details)
        {
            this._BadgeText = text;
            this._BadgeColor = color;
            this._BadgeDetails = string.Join("\n", details);
            this.NotifyOfPropertyChange(() => this.BadgeText);
            this.NotifyOfPropertyChange(() => this.BadgeColor);
            this.NotifyOfPropertyChange(() => this.BadgeDetails);
        }

        public void Undo()
        {
            this.Tracker.Undo();
        }

        public void Redo()
        {
            this.Tracker.Redo();
        }

        public void ShowBackups()
        {
            this.WindowManager.ShowWindow(new BackupsViewModel());
        }

        // Replaceable, so tests don't have to click through dialogs.
        internal Func<ReviewViewModel, bool> ShowReview;
        internal Func<string, bool> AskDiscard =
            text => MessageBox.Show(text, "Unsaved changes", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) ==
                    MessageBoxResult.Yes;

        /// <summary>False if there are unsaved changes and the user wants to keep them.</summary>
        internal bool ConfirmDiscard(string question)
        {
            this.Tracker.Flush();
            return this.Tracker.HasChanges == false ||
                   this.AskDiscard(string.Format("You have {0} change(s) that aren't saved. {1}",
                                                 this.Tracker.Changes.Count,
                                                 question));
        }

        internal Func<string, bool> AskRisk =
            text => MessageBox.Show(text, "High risk", MessageBoxButton.YesNo, MessageBoxImage.Error, MessageBoxResult.No) ==
                    MessageBoxResult.Yes;

        private SummaryViewModel _Summary;
        private HomeViewModel _Home;
        private string _OpenedPath;
        private string _LastSavedPath;

        public HomeViewModel Home
        {
            get { return this._Home ?? (this._Home = new HomeViewModel(this)); }
        }

        public string OpenedPath
        {
            get { return this._OpenedPath; }
            private set
            {
                this._OpenedPath = value;
                this.NotifyOfPropertyChange(() => this.OpenedPath);
            }
        }

        /// <summary>Where the open save was last written to, or null if it wasn't saved yet.</summary>
        public string LastSavedPath
        {
            get { return this._LastSavedPath; }
            private set
            {
                this._LastSavedPath = value;
                this.NotifyOfPropertyChange(() => this.LastSavedPath);
            }
        }

        public SummaryViewModel Summary
        {
            get { return this._Summary ?? (this._Summary = new SummaryViewModel(this)); }
        }

        /// <summary>High-risk edits. Off at every start, and turning it on needs a confirmation.</summary>
        public bool IsAdvanced
        {
            get { return Editing.AdvancedMode.Instance.IsOn; }
            set
            {
                if (value == false ||
                    this.AskRisk("Turn on Advanced?\n\n" +
                                 "It shows edits marked with a red square: the difficulty, values with an unknown effect, " +
                                 "and changes to plot items, research, powers and skills. They can break quests, trophies or " +
                                 "the whole save.\n\n" +
                                 "Keep a backup, and test the save in the game before you continue playing.") == true)
                {
                    Editing.AdvancedMode.Instance.IsOn = value;
                }
                this.NotifyOfPropertyChange(() => this.IsAdvanced);
            }
        }

        private static byte[] Serialize(SaveFormats.SaveFile saveFile, bool asPs4)
        {
            if (asPs4 == true)
            {
                return saveFile.SerializePs4();
            }
            using (var output = new MemoryStream())
            {
                saveFile.Serialize(output);
                return output.ToArray();
            }
        }

        /// <summary>A save that was written as .json. Anything else is refused before it replaces the open save.</summary>
        private static SaveFormats.SaveFile ReadRaw(byte[] bytes)
        {
            const string hint = "this .json file isn't a save, or it is damaged. Faces are imported on the Customization tab.";
            SaveFormats.SaveFile saveFile;
            try
            {
                using (var input = new MemoryStream(bytes, false))
                using (var textReader = new StreamReader(input))
                using (var reader = new JsonTextReader(textReader))
                {
                    var serializer = new JsonSerializer();
                    serializer.MissingMemberHandling = MissingMemberHandling.Error;
                    serializer.TypeNameHandling = TypeNameHandling.Auto;
                    saveFile = serializer.Deserialize<SaveFormats.SaveFile>(reader);
                }
            }
            catch (JsonException e)
            {
                throw new SaveFormats.SaveFormatException(hint + "\n\n" + e.Message, e);
            }
            if (saveFile == null || saveFile.Data == null ||
                saveFile.Data.Agents.Values.OfType<SaveFormats.Agents.PartyManagerAgent>().Any() == false)
            {
                throw new SaveFormats.SaveFormatException(hint);
            }
            return saveFile;
        }

        /// <summary>Reads, checks and backs up a save, and loads it into the tabs.</summary>
        internal void OpenFile(string fileName, bool isRaw)
        {
            SaveFormats.SaveFile saveFile;
            var bytes = File.ReadAllBytes(fileName);
            if (isRaw == false)
            {
                // Auto-detects PS4 DATA vs PC Career files, and checks both checksums.
                using (var input = new MemoryStream(bytes, false))
                {
                    saveFile = SaveFormats.SaveFile.ReadAny(input);
                }
                this.SaveLoad.SetFilterIndex(saveFile.IsPs4 == true ? 3 : 1);
            }
            else
            {
                saveFile = ReadRaw(bytes);
                this.SaveLoad.SetFilterIndex(2);
            }

            // Before anything touches the save: is it written back exactly as the game wrote it?
            var isIdentical = false;
            string writeError = null;
            try
            {
                isIdentical = isRaw == false && Serialize(saveFile, saveFile.IsPs4).SequenceEqual(bytes);
            }
            catch (Exception e)
            {
                writeError = e.Message;
            }

            string backupText;
            var hasBackup = false;
            try
            {
                var backup = Editing.Safety.Backups.Create(fileName, bytes, "opened", Editing.Safety.Describe(saveFile));
                backupText = "Backup: " + Path.GetFileName(backup.FilePath);
                hasBackup = true;
            }
            catch (Exception e)
            {
                backupText = "NO BACKUP: " + e.Message;
            }

            this.Tracker.Stop();
            try
            {
                this.Customization.ImportData(saveFile.Data);
                this.Squad.ImportData(saveFile.Data);
                this.General.ImportData(saveFile, fileName); // after Squad: shares Ryder's view model
                this.Plot.ImportData(saveFile.Data);
                this.SaveFile = saveFile;
                this.OpenedPath = Path.GetFullPath(fileName);
                this.LastSavedPath = null;
                this.Inventory.AddItems.ClearStatus();
                this.Home.ClearStatus();
                this.Tracker.Start();
                this.MaybeSwitchToGeneral();
            }
            catch (Exception)
            {
                this.Tracker.Stop();
                this.SaveFile = null;
                this.SetBadge("No save open", "Gray", "The last save couldn't be loaded.");
                throw;
            }

            this.SaveLoad.SetSavePath(Path.GetDirectoryName(this.OpenedPath));
            Editing.RecentFiles.Add(fileName, Editing.Safety.Describe(saveFile));

            if (writeError != null)
            {
                this.SetBadge("Can't be saved",
                              "Red",
                              "Both checksums are correct, and the whole save was read.",
                              "But this save has something the editor can't write, so saving will fail: " + writeError,
                              backupText);
            }
            else if (isRaw == true)
            {
                this.SetBadge("Raw save", "DarkOrange", "Raw saves have no checksums, so this one can't be checked.", backupText);
            }
            else
            {
                this.SetBadge(hasBackup == false ? "Valid, no backup" : isIdentical == true ? "Valid" : "Readable",
                              isIdentical == true && hasBackup == true ? "Green" : "DarkOrange",
                              "Both checksums are correct.",
                              "The whole save was read.",
                              isIdentical == true
                                  ? "Writing it again gives an identical file."
                                  : "Writing it again gives a different file, for example because it's from an older game version.",
                              backupText);
            }
        }

        /// <summary>
        /// Writes the save without the excluded changes. The new file is read back and compared with what it
        /// should contain before anything is written. Returns the backup of an overwritten file, or null.
        /// </summary>
        internal SaveFormats.BackupStore.Backup SaveTo(string fileName, int filterIndex, List<Editing.Change> excluded)
        {
            if (filterIndex > 3)
            {
                throw new NotSupportedException("unsupported save type");
            }

            this.Tracker.Flush();
            var saveFile = this.SaveFile;
            var current = this.Tracker.Current;
            var wanted = excluded.Count == 0 ? current : current.Without(excluded);

            byte[] bytes;
            try
            {
                if (excluded.Count > 0)
                {
                    this.Tracker.Restore(wanted);
                }
                this.Customization.ExportData(saveFile.Data);
                this.Squad.ExportData(saveFile.Data);
                this.Plot.ExportData(saveFile.Data);
                bytes = filterIndex == 2 ? SerializeRaw(saveFile) : Serialize(saveFile, filterIndex == 3);
            }
            finally
            {
                if (excluded.Count > 0)
                {
                    this.Tracker.Restore(current);
                }
            }

            if (filterIndex != 2)
            {
                SaveFormats.SaveFile check;
                using (var input = new MemoryStream(bytes, false))
                {
                    check = SaveFormats.SaveFile.ReadAny(input);
                }
                if (check.IsPs4 != (filterIndex == 3) || Editing.EditorState.Read(check.Data).IsSame(wanted) == false)
                {
                    throw new IOException("the new save didn't read back as expected, so nothing was written");
                }
            }

            var description = File.Exists(fileName) == true ? Editing.Safety.Describe(File.ReadAllBytes(fileName)) : "";
            var backup = Editing.Safety.Backups.Write(fileName, bytes, "before it was overwritten", description);
            var count = Editing.EditorState.Compare(this.Tracker.Baseline, wanted).Count;
            this.Tracker.SetSaved(wanted);
            this.LastSavedPath = Path.GetFullPath(fileName);
            Editing.RecentFiles.Add(fileName, Editing.Safety.Describe(saveFile));

            if (filterIndex == 2)
            {
                this.SetBadge("Raw save", "DarkOrange", "Saved as a raw save. Opening a raw save again loses some data, so it's only good for looking at.",
                              "Save a normal file too if you want to play with these changes.");
            }
            else
            {
                this.SetBadge("Saved, valid",
                              "Green",
                              "Both checksums are correct.",
                              string.Format("The new save was read back and contains exactly the {0} chosen change(s).", count),
                              "The file on disk matches.",
                              backup == null ? "No file was overwritten." : "Backup of the overwritten file: " + Path.GetFileName(backup.FilePath));
            }
            return backup;
        }

        private static byte[] SerializeRaw(SaveFormats.SaveFile saveFile)
        {
            using (var output = new MemoryStream())
            {
                using (var textWriter = new StreamWriter(output))
                using (var writer = new JsonTextWriter(textWriter))
                {
                    writer.Formatting = Formatting.Indented;
                    writer.IndentChar = ' ';
                    writer.Indentation = 2;
                    var serializer = new JsonSerializer();
                    serializer.TypeNameHandling = TypeNameHandling.Auto;
                    serializer.Serialize(writer, saveFile);
                }
                return output.ToArray();
            }
        }
        #endregion

        // MODIFIED: shows the changes first, and writing moved to SaveTo.
        public IEnumerable<IResult> WriteSave()
        {
            if (this.SaveFile == null)
            {
                yield break;
            }

            this.Tracker.Flush();
            var review = new ReviewViewModel(this.Tracker.Changes);
            if (this.ShowReview(review) == false)
            {
                yield break;
            }

            var highRisk = review.GetHighRisk();
            if (highRisk.Count > 0 &&
                this.AskRisk(string.Format("Save {0} change(s) with high risk?\n\n{1}{2}",
                                           highRisk.Count,
                                           string.Join("\n", highRisk.Take(8).Select(c => c.Name + ": " + c.Before + " -> " + c.After)),
                                           highRisk.Count > 8 ? "\n..." : "")) == false)
            {
                yield break;
            }

            string fileName = null;
            int filterIndex = -1;

            foreach (var result in this.SaveLoad.SaveFile(fn => fileName = fn, fi => filterIndex = fi))
            {
                yield return result;
            }

            if (fileName == null)
            {
                yield break;
            }

            var isSaved = false;
            SaveFormats.BackupStore.Backup backup = null;
            yield return new DelegateResult(
                () =>
                {
                    backup = this.SaveTo(fileName, filterIndex < 1 ? 1 : filterIndex, review.GetExcluded());
                    isSaved = true;
                }).Rescue(
                    x => new MyMessageBox("The save wasn't written.\n\nAn exception was thrown " +
                                          "(press Ctrl+C to copy):\n\n" + x.ToString(),
                                          "Error")
                             .WithIcon(MessageBoxImage.Error));

            if (isSaved == true)
            {
                yield return new MyMessageBox(
                    this.BadgeDetails + (filterIndex == 3 ? "\n\nImport it in Save Wizard Advanced Mode." : ""),
                    "Saved")
                    .WithIcon(MessageBoxImage.Information);
            }
        }
    }
}
