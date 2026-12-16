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

using System.Collections.Generic;
using System.Linq;
using Caliburn.Micro;
using Gibbed.MassEffectAndromeda.SaveEdit.Editing;

namespace Gibbed.MassEffectAndromeda.SaveEdit.Core
{
    /// <summary>The list of changes shown before saving. Unticked changes are left out of the saved file.</summary>
    internal class ReviewViewModel : Screen
    {
        internal class Line : PropertyChangedBase
        {
            private readonly ReviewViewModel _Owner;
            private readonly Change _Change;
            private bool _IsIncluded = true;

            public Line(ReviewViewModel owner, Change change)
            {
                this._Owner = owner;
                this._Change = change;
            }

            public Change Change
            {
                get { return this._Change; }
            }

            public bool IsIncluded
            {
                get { return this._IsIncluded; }
                set
                {
                    this._IsIncluded = value;
                    this.NotifyOfPropertyChange(() => this.IsIncluded);
                    this._Owner.NotifyOfPropertyChange(() => this._Owner.Summary);
                }
            }
        }

        private readonly List<Line> _Lines;

        public ReviewViewModel(IEnumerable<Change> changes)
        {
            this._Lines = changes.Select(c => new Line(this, c)).ToList();
            this.DisplayName = "Review changes";
        }

        public List<Line> Lines
        {
            get { return this._Lines; }
        }

        public string Summary
        {
            get
            {
                if (this._Lines.Count == 0)
                {
                    return "Nothing was changed. You can still save a copy.";
                }
                var high = this.GetHighRisk().Count;
                return string.Format("{0} of {1} change(s) will be saved{2}. Unticked changes are left out of the file, " +
                                     "but stay in the editor.",
                                     this._Lines.Count(l => l.IsIncluded),
                                     this._Lines.Count,
                                     high == 0 ? "" : string.Format(", {0} of them with HIGH RISK", high));
            }
        }

        public List<Change> GetHighRisk()
        {
            return this._Lines.Where(l => l.IsIncluded == true && l.Change.Risk.Risk == Risk.High).Select(l => l.Change).ToList();
        }

        public List<Change> GetExcluded()
        {
            return this._Lines.Where(l => l.IsIncluded == false).Select(l => l.Change).ToList();
        }

        public void SelectAll()
        {
            this._Lines.ForEach(l => l.IsIncluded = true);
        }

        public void SelectNone()
        {
            this._Lines.ForEach(l => l.IsIncluded = false);
        }

        public void Save()
        {
            this.TryClose(true);
        }

        public void Cancel()
        {
            this.TryClose(false);
        }
    }
}
