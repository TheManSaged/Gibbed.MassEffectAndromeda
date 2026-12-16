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

namespace Gibbed.MassEffectAndromeda.SaveEdit.Core
{
    /// <summary>Ctrl+K: jump to a tab, start an action, or find an item, by typing a few letters.</summary>
    internal class PaletteViewModel : Screen
    {
        private const int _MaximumResults = 60;

        internal class Entry
        {
            public string Kind { get; set; }
            public string Title { get; set; }
            public string Detail { get; set; }
            public System.Action Run { get; set; }
        }

        private readonly List<Entry> _Entries;
        private List<Entry> _Results;
        private Entry _Selected;
        private string _Filter = "";

        public PaletteViewModel(IEnumerable<Entry> entries)
        {
            this._Entries = entries.ToList();
            this.DisplayName = "Find a tab, action or item";
            this.Update();
        }

        public string Filter
        {
            get { return this._Filter; }
            set
            {
                this._Filter = value ?? "";
                this.NotifyOfPropertyChange(() => this.Filter);
                this.Update();
            }
        }

        public List<Entry> Results
        {
            get { return this._Results; }
        }

        public Entry Selected
        {
            get { return this._Selected; }
            set
            {
                this._Selected = value;
                this.NotifyOfPropertyChange(() => this.Selected);
            }
        }

        public string ResultsText
        {
            get
            {
                return this._Results.Count == 0
                           ? "Nothing found."
                           : "Up and Down to choose, Enter to go there, Esc to close.";
            }
        }

        /// <summary>What was chosen, or null.</summary>
        public Entry Choice { get; private set; }

        private void Update()
        {
            var words = this._Filter.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            this._Results = this._Entries
                                .Where(e => words.Length > 0 || e.Kind == "Tab" || e.Kind == "Action")
                                .Where(e => words.All(w => IsMatch(e, w)))
                                .OrderBy(e => words.Length == 0 ||
                                              e.Title.StartsWith(words[0], StringComparison.OrdinalIgnoreCase) == true
                                                  ? 0
                                                  : 1) // stable, so tabs and actions stay before items
                                .Take(_MaximumResults)
                                .ToList();
            this._Selected = this._Results.FirstOrDefault();
            this.NotifyOfPropertyChange(() => this.Results);
            this.NotifyOfPropertyChange(() => this.ResultsText);
            this.NotifyOfPropertyChange(() => this.Selected);
        }

        private static bool IsMatch(Entry entry, string word)
        {
            return (entry.Title + " " + entry.Kind + " " + entry.Detail).IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public void Move(int offset)
        {
            if (this._Results.Count > 0)
            {
                var index = this._Results.IndexOf(this._Selected) + offset;
                this.Selected = this._Results[Math.Max(0, Math.Min(this._Results.Count - 1, index))];
            }
        }

        public void Accept()
        {
            if (this._Selected != null)
            {
                this.Choice = this._Selected;
                this.TryClose(true);
            }
        }

        public void Cancel()
        {
            this.TryClose(false);
        }
    }
}
