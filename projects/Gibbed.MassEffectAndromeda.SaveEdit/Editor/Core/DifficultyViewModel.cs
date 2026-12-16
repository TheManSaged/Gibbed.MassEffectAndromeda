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
using System.Windows;
using Caliburn.Micro;
using Gibbed.MassEffectAndromeda.SaveEdit.Editing;
using Gibbed.MassEffectAndromeda.SaveFormats;

namespace Gibbed.MassEffectAndromeda.SaveEdit.Core
{
    /// <summary>
    /// Difficulty of every character, on the General tab. It is stored in the settings file (ProfOpts) next to
    /// the saves, not in the save itself, so it is written with its own button.
    /// </summary>
    internal class DifficultyViewModel : PropertyChangedBase
    {
        private const string _Warning =
            "Changing difficulty may affect the Unwavering trophy; no 'lowered' marker has been found, " +
            "but the game may check difficulty when missions or the story complete.";

        /// <summary>One of the five cards of a character.</summary>
        internal class Card
        {
            private readonly CharacterViewModel _Character;
            private readonly int _Difficulty;

            public Card(CharacterViewModel character, int difficulty)
            {
                this._Character = character;
                this._Difficulty = difficulty;
            }

            public CharacterViewModel Character
            {
                get { return this._Character; }
            }

            public int Difficulty
            {
                get { return this._Difficulty; }
            }

            public string Name
            {
                get { return ProfileOptionsFile.GetDifficultyName(this._Difficulty); }
            }

            public bool IsCurrent
            {
                get { return this._Character.Character.Difficulty == this._Difficulty; }
            }

            /// <summary>A cup on Insanity, the one the Unwavering trophy needs.</summary>
            public string Trophy
            {
                get { return this._Difficulty == ProfileOptionsFile.DifficultyNames.Count - 1 ? "\U0001F3C6" : ""; }
            }

            public string Hint
            {
                get
                {
                    return this._Character.Character.Name + ": " + this.Name +
                           (this.IsCurrent == true ? " (current)" : "") +
                           (this.Trophy.Length > 0 ? ". The Unwavering trophy needs this one." : "");
                }
            }
        }

        internal class CharacterViewModel : PropertyChangedBase
        {
            private List<Card> _Cards;

            public List<Card> Cards
            {
                get
                {
                    return this._Cards ??
                           (this._Cards = Enumerable.Range(0, ProfileOptionsFile.DifficultyNames.Count)
                                                    .Select(i => new Card(this, i))
                                                    .ToList());
                }
            }

            private readonly ProfileOptionsFile.Character _Character;
            private readonly string _Label;
            private int _Difficulty;

            public CharacterViewModel(ProfileOptionsFile.Character character, bool isThisSave)
            {
                this._Character = character;
                this._Difficulty = character.Difficulty;
                this._Label = character.Name;
                if (isThisSave == true)
                {
                    this._Label += " (this save)";
                }
                if (character.IsActive == true)
                {
                    this._Label += " (played last)";
                }
            }

            public ProfileOptionsFile.Character Character
            {
                get { return this._Character; }
            }

            public string Label
            {
                get { return this._Label; }
            }

            public IEnumerable<string> DifficultyNames
            {
                get { return ProfileOptionsFile.DifficultyNames; }
            }

            public int Difficulty
            {
                get { return this._Difficulty; }
                set
                {
                    this._Difficulty = value;
                    this.NotifyOfPropertyChange(() => this.Difficulty);
                    this.NotifyOfPropertyChange(() => this.IsChanged);
                }
            }

            public bool IsChanged
            {
                get { return this._Difficulty >= 0 && this._Difficulty != this._Character.Difficulty; }
            }
        }

        #region Fields
        private List<CharacterViewModel> _Characters = new List<CharacterViewModel>();
        private string _Path;
        private string _Status = "";
        private uint? _SaveCharacterId;
        private ProfileOptionsFile _File;
        #endregion

        #region Properties
        public List<CharacterViewModel> Characters
        {
            get { return this._Characters; }
        }

        /// <summary>Difficulty of the character of the opened save, or null if it isn't known.</summary>
        public string SaveDifficulty
        {
            get
            {
                var character = this._Characters.FirstOrDefault(c => c.Character.Id == this._SaveCharacterId);
                return character == null ? null : ProfileOptionsFile.GetDifficultyName(character.Character.Difficulty);
            }
        }

        public RiskInfo Risk
        {
            get { return RiskInfo.Difficulty; }
        }

        public string Status
        {
            get { return this._Status; }
        }
        #endregion

        public void ImportData(SaveFile saveFile, string savePath)
        {
            uint id;
            var entry = SaveMetaEntry.GetEntries(saveFile.MetaHeader).FirstOrDefault(e => e.Name == "ProfileId");
            this._SaveCharacterId = entry != null && uint.TryParse(entry.Value, out id) == true ? id : (uint?)null;

            if (saveFile.IsPs4 == true)
            {
                this.Clear("The difficulty isn't stored in a PS4 save file. PS4 settings files aren't supported yet.");
                return;
            }

            var path = savePath == null ? null : Path.Combine(Path.GetDirectoryName(savePath), ProfileOptionsFile.FileName);
            if (path == null || File.Exists(path) == false)
            {
                this.Clear("The difficulty isn't stored in the save, but in the settings file \"" +
                           ProfileOptionsFile.FileName + "\". There is none next to this save.");
                return;
            }
            this.Load(path);
        }

        private void Clear(string status)
        {
            this._Characters = new List<CharacterViewModel>();
            this._File = null;
            this._Path = null;
            this._Status = status;
            this.Refresh();
        }

        private void Load(string path)
        {
            try
            {
                var file = new ProfileOptionsFile(File.ReadAllBytes(path));
                this._Characters = file.Characters
                                       .Select(c => new CharacterViewModel(c, c.Id == this._SaveCharacterId))
                                       .OrderByDescending(c => c.Character.Id == this._SaveCharacterId)
                                       .ToList();
                this._File = file;
                this._Path = path;
                this._Status = file.Characters.Count == 0
                                   ? "The settings file has no characters."
                                   : "Stored in the settings file \"" + Path.GetFileName(path) + "\" next to the save, not in " +
                                     "the save. A click on another card changes it right away, after a question and with a backup. " +
                                     "The Save button doesn't affect it.";
                this.Refresh();
            }
            catch (Exception e)
            {
                this.Clear("The difficulty can't be shown: " + e.Message);
            }
        }

        /// <summary>A click on a card: asks, and writes the settings file after a Yes.</summary>
        public IEnumerable<IResult> Choose(Card card)
        {
            card.Character.Difficulty = card.Difficulty;
            foreach (var result in this.Apply(card.Character))
            {
                yield return result;
            }
            card.Character.Difficulty = card.Character.Character.Difficulty; // if it wasn't changed
        }

        public IEnumerable<IResult> Apply(CharacterViewModel character)
        {
            if (this._File == null || character == null || character.IsChanged == false || AdvancedMode.Instance.IsOn == false)
            {
                yield break;
            }

            if (Safety.IsGameRunning() == true)
            {
                yield return new MyMessageBox(
                    "Close the game first. While it is running, it could overwrite the change.",
                    "Difficulty")
                    .WithIcon(MessageBoxImage.Warning);
                yield break;
            }

            var answer = MessageBoxResult.No;
            yield return new MyMessageBox(
                string.Format("Change the difficulty of {0} from {1} to {2}?\n\n" +
                              "WARNING: {3}\n\n" +
                              "This applies to all saves of this character. A backup is made first.{4}",
                              character.Character.Name,
                              ProfileOptionsFile.GetDifficultyName(character.Character.Difficulty),
                              ProfileOptionsFile.GetDifficultyName(character.Difficulty),
                              _Warning,
                              character.Difficulty < 2
                                  ? "\n\nThe stored value for this difficulty is assumed and wasn't tested in-game."
                                  : ""),
                "Change difficulty")
                .WithButton(MessageBoxButton.YesNo)
                .WithDefaultResult(MessageBoxResult.No)
                .WithResultDo(r => answer = r)
                .WithIcon(MessageBoxImage.Error);
            if (answer != MessageBoxResult.Yes)
            {
                yield break;
            }

            var path = this._Path;
            string error = null, backupPath = null;
            try
            {
                if (Safety.IsGameRunning() == true)
                {
                    throw new IOException("the game was started in the meantime");
                }
                backupPath = ProfileOptionsFile.Replace(path,
                                                        this._File.GetBytes(),
                                                        this._File.WithDifficulty(character.Character.Id, character.Difficulty),
                                                        Safety.Backups,
                                                        Safety.Describe(this._File.GetBytes())).FilePath;
            }
            catch (Exception e)
            {
                error = e.Message;
            }

            this.Load(path);

            if (error != null)
            {
                yield return new MyMessageBox("The difficulty wasn't changed: " + error, "Error")
                    .WithIcon(MessageBoxImage.Error);
                yield break;
            }

            yield return new MyMessageBox(
                "Difficulty changed, and the file was read back successfully.\n\nBackup:\n" + backupPath + "\n\n" +
                "You can put it back with the Backups button. " +
                "If the game asks about a cloud save conflict, choose the local files, or the change is lost.",
                "Changed")
                .WithIcon(MessageBoxImage.Information);
        }
    }
}
