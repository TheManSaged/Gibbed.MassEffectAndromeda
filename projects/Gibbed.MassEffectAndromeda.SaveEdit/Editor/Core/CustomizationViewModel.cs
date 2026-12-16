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

// MODIFIED: this tab was empty in the original.

using System;
using System.Collections.Generic;
using System.ComponentModel.Composition;
using System.IO;
using System.Windows;
using Caliburn.Micro;
using Gibbed.MassEffectAndromeda.SaveEdit.Editing;
using Gibbed.MassEffectAndromeda.SaveFormats;
using CustomizationAgent = Gibbed.MassEffectAndromeda.SaveFormats.ComponentContainerAgents.CustomizationAgent;

namespace Gibbed.MassEffectAndromeda.SaveEdit.Core
{
    [Export(typeof(CustomizationViewModel))]
    internal class CustomizationViewModel : PropertyChangedBase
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

        private List<FaceCard> _Cards = new List<FaceCard>();

        // Replaceable, so tests don't have to click through the dialog.
        internal Func<CopyFaceViewModel, bool> ShowCopyFace;

        [ImportingConstructor]
        public CustomizationViewModel()
        {
            this.ShowCopyFace = viewModel => this.Shell.WindowManager.ShowDialog(viewModel) == true;
        }

        public List<FaceCard> Cards
        {
            get { return this._Cards; }
        }

        public void ImportData(SaveData saveData)
        {
            this._Cards = new List<FaceCard>() { new FaceCard(saveData, 1), new FaceCard(saveData, 2) };
            this.NotifyOfPropertyChange(() => this.Cards);
        }

        // Imports change the save directly, so there is nothing to write back.
        public void ExportData(SaveData saveData)
        {
        }

        public IEnumerable<IResult> ExportFace(FaceCard card)
        {
            byte[] bytes = null;
            var error = Try(() => bytes = CustomizationJson.Export(this.Shell.SaveFile, card.Slot));
            if (error != null)
            {
                yield return ErrorBox("Export failed: " + error);
                yield break;
            }

            string fileName = null;
            var dialog = new MySaveFileResult()
                .WithTitle("Export " + card.Title + "'s face")
                .WithDefaultExtension(CustomizationJson.Extension)
                .PromptForOverwrite()
                .FilterFiles(ffc => ffc.AddFilter("*" + CustomizationJson.Extension, true)
                                       .WithDescription("Face Files"))
                .WithFileDo(s => fileName = s);
            yield return this.HasSavePath == true ? dialog.In(this.SaveLoad.SavePath) : dialog;

            if (fileName == null)
            {
                yield break;
            }

            error = Try(() => Safety.Backups.Write(fileName, bytes, "before it was overwritten", "Face"));
            yield return error != null
                             ? ErrorBox("Export failed: " + error)
                             : new MyMessageBox(
                                   string.Format("{0}'s face was exported and read back:\n{1}", card.Title, fileName),
                                   "Exported").WithIcon(MessageBoxImage.Information);
        }

        public IEnumerable<IResult> ImportFace(FaceCard card)
        {
            string fileName = null;
            var dialog = new MyOpenFileResult()
                .WithTitle("Import a face for " + card.Title)
                .FilterFiles(ffc =>
                {
                    ffc.AddFilter("*" + CustomizationJson.Extension, true).WithDescription("Face Files");
                    ffc.AddFilter("*" + CustomizationFile.Extension).WithDescription("Older Face Files");
                })
                .WithFileDo(s => fileName = s);
            yield return this.HasSavePath == true ? dialog.In(this.SaveLoad.SavePath) : dialog;

            if (fileName == null)
            {
                yield break;
            }

            uint sourceSlot = 0;
            CustomizationAgent.ComponentContainer container = null;
            var error = Try(() =>
            {
                var bytes = File.ReadAllBytes(fileName);
                if (string.Equals(Path.GetExtension(fileName),
                                  CustomizationFile.Extension,
                                  StringComparison.OrdinalIgnoreCase) == true)
                {
                    var file = CustomizationFile.Parse(bytes);
                    sourceSlot = file.Slot;
                    container = file.Container;
                }
                else
                {
                    var file = CustomizationJson.Parse(bytes);
                    sourceSlot = file.Slot;
                    container = file.Container;
                }
            });
            if (error != null)
            {
                yield return ErrorBox("The file was refused, and nothing was changed: " + error);
                yield break;
            }

            foreach (var result in this.ReplaceFace(card.Slot, container, sourceSlot, Path.GetFileName(fileName)))
            {
                yield return result;
            }
        }

        public IEnumerable<IResult> CopyFromSave()
        {
            string fileName = null;
            var dialog = new MyOpenFileResult()
                .WithTitle("Choose the save to copy a face from")
                .FilterFiles(ffc => ffc.AddFilter("*", true).WithDescription("PC or PS4 Saves"))
                .WithFileDo(s => fileName = s);
            yield return this.HasSavePath == true ? dialog.In(this.SaveLoad.SavePath) : dialog;

            if (fileName == null)
            {
                yield break;
            }

            SaveFile source = null;
            var error = Try(() =>
            {
                using (var input = File.OpenRead(fileName))
                {
                    source = SaveFile.ReadAny(input);
                }
            });
            if (error != null)
            {
                yield return ErrorBox("Can't read this save: " + error);
                yield break;
            }

            var choice = new CopyFaceViewModel(source, Path.GetFileName(fileName));
            if (this.ShowCopyFace(choice) == false || choice.Choice == null)
            {
                yield break;
            }

            foreach (var result in this.ReplaceFace(choice.TargetSlot,
                                                    choice.Choice.Container,
                                                    choice.Choice.Slot,
                                                    choice.Choice.Title + " in " + choice.FileName))
            {
                yield return result;
            }
        }

        // Every way to bring in a face ends here: a question, a checked replacement, and the list of changes.
        private IEnumerable<IResult> ReplaceFace(uint slot,
                                                 CustomizationAgent.ComponentContainer container,
                                                 uint sourceSlot,
                                                 string sourceText)
        {
            var target = new FaceCard(this.Shell.SaveFile.Data, slot);
            if (target.HasData == false)
            {
                yield return ErrorBox("This save has no customization data for " + target.Title + ".");
                yield break;
            }

            var isOtherHead = FaceCard.IsOtherHead(container, target.Container);
            var text = string.Format("Replace {0}'s whole face ({1}) with {2} ({3} parts)?",
                                     target.Title,
                                     target.PartsText,
                                     sourceText,
                                     container.Components.Count);
            if (isOtherHead == true)
            {
                text += "\n\nWARNING: this face looks like it is for the other gender's head model. " +
                        "It could look broken, or not load at all.";
            }
            else if (sourceSlot != slot)
            {
                text += string.Format("\n\nThis face was {0}'s, not {1}'s.", FaceCard.GetName(sourceSlot), target.Title);
            }
            text += "\n\nIt goes into the list of changes. Nothing is written until you save.";

            var answer = MessageBoxResult.No;
            yield return new MyMessageBox(text, "Replace face")
                .WithButton(MessageBoxButton.YesNo)
                .WithDefaultResult(isOtherHead == true ? MessageBoxResult.No : MessageBoxResult.Yes)
                .WithResultDo(r => answer = r)
                .WithIcon(isOtherHead == true ? MessageBoxImage.Error : MessageBoxImage.Warning);
            if (answer != MessageBoxResult.Yes)
            {
                yield break;
            }

            this.Shell.Tracker.Flush();
            var error = Try(() => CustomizationFile.ReplaceSlot(this.Shell.SaveFile, slot, container));
            this.ImportData(this.Shell.SaveFile.Data);
            this.Shell.Tracker.Flush();
            yield return error != null
                             ? ErrorBox("The face was refused, and the old one was put back: " + error)
                             : new MyMessageBox(
                                   string.Format("{0}'s face was replaced and checked.\n\n" +
                                                 "It isn't saved yet: see Changes at the top. Ctrl+Z takes it back.",
                                                 target.Title),
                                   "Replace face").WithIcon(MessageBoxImage.Information);
        }

        private bool HasSavePath
        {
            get
            {
                return string.IsNullOrEmpty(this.SaveLoad.SavePath) == false &&
                       Directory.Exists(this.SaveLoad.SavePath) == true;
            }
        }

        // Returns the error text, or null on success.
        private static string Try(System.Action action)
        {
            try
            {
                action();
                return null;
            }
            catch (Exception e)
            {
                return e.Message;
            }
        }

        private static MyMessageBox ErrorBox(string text)
        {
            return new MyMessageBox(text, "Error").WithIcon(MessageBoxImage.Error);
        }
    }
}
