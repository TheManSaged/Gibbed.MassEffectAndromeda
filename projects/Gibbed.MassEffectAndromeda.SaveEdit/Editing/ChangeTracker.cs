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
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using System.Windows.Threading;
using Caliburn.Micro;

namespace Gibbed.MassEffectAndromeda.SaveEdit.Editing
{
    /// <summary>
    /// Undo, redo, and the list of changes since the save was opened or last saved. Tabs only signal that
    /// something may have changed; what changed is found by comparing states. Edits made within a short time,
    /// such as typing a number, are one undo step.
    /// </summary>
    internal class ChangeTracker : PropertyChangedBase
    {
        private const int _MaximumSteps = 200;

        #region Fields
        private readonly ShellViewModel _Shell;
        private readonly DispatcherTimer _Timer;
        private readonly List<EditorState> _States = new List<EditorState>();
        private readonly HashSet<INotifyPropertyChanged> _Watched = new HashSet<INotifyPropertyChanged>();
        private int _Index = -1;
        private EditorState _Baseline;
        private bool _IsRestoring;
        private List<Change> _Changes = new List<Change>();
        private string _UndoText;
        private string _RedoText;
        #endregion

        public ChangeTracker(ShellViewModel shell)
        {
            this._Shell = shell;
            this._Timer = new DispatcherTimer() { Interval = TimeSpan.FromMilliseconds(400) };
            this._Timer.Tick += (s, e) => this.Flush();
        }

        #region Properties
        public bool IsActive
        {
            get { return this._Index >= 0; }
        }

        public bool CanUndo
        {
            get { return this._Index > 0; }
        }

        public bool CanRedo
        {
            get { return this._Index >= 0 && this._Index < this._States.Count - 1; }
        }

        public string UndoText
        {
            get { return this._UndoText; }
        }

        public string RedoText
        {
            get { return this._RedoText; }
        }

        /// <summary>Changes since the save was opened or last saved.</summary>
        public List<Change> Changes
        {
            get { return this._Changes; }
        }

        public bool HasChanges
        {
            get { return this._Changes.Count > 0; }
        }

        public string ChangesText
        {
            get { return string.Format("Changes ({0})", this._Changes.Count); }
        }

        public EditorState Baseline
        {
            get { return this._Baseline; }
        }

        public EditorState Current
        {
            get { return this.IsActive == true ? this._States[this._Index] : null; }
        }
        #endregion

        /// <summary>Call after a save was loaded into the tabs.</summary>
        public void Start()
        {
            this.Stop();
            this._Baseline = EditorState.Capture(this._Shell, null);
            this._States.Add(this._Baseline);
            this._Index = 0;

            foreach (var member in this._Shell.Squad.Members)
            {
                this.Watch(member);
                this.Watch(member.Snapshot);
            }
            foreach (var item in this._Shell.Inventory.Items)
            {
                this.Watch(item);
            }
            this._Shell.Inventory.Items.CollectionChanged += this.OnItemsChanged;
            this.Update();
        }

        public void Stop()
        {
            this._Timer.Stop();
            this._Shell.Inventory.Items.CollectionChanged -= this.OnItemsChanged;
            foreach (var watched in this._Watched)
            {
                watched.PropertyChanged -= this.OnPropertyChanged;
            }
            this._Watched.Clear();
            this._States.Clear();
            this._Index = -1;
            this._Baseline = null;
            this.Update();
        }

        private void Watch(INotifyPropertyChanged source)
        {
            if (source != null && this._Watched.Add(source) == true)
            {
                source.PropertyChanged += this.OnPropertyChanged;
            }
        }

        private void OnPropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            this.Signal();
        }

        private void OnItemsChanged(object sender, NotifyCollectionChangedEventArgs e)
        {
            if (e.NewItems != null)
            {
                foreach (var item in e.NewItems.Cast<INotifyPropertyChanged>())
                {
                    this.Watch(item);
                }
            }
            this.Signal();
        }

        /// <summary>Something may have changed.</summary>
        public void Signal()
        {
            if (this.IsActive == true && this._IsRestoring == false)
            {
                this._Timer.Stop();
                this._Timer.Start();
            }
        }

        /// <summary>Takes in edits that were just made, without waiting.</summary>
        public void Flush()
        {
            this._Timer.Stop();
            if (this.IsActive == false)
            {
                return;
            }

            var state = EditorState.Capture(this._Shell, this.Current);
            if (state.IsSame(this.Current) == true)
            {
                return;
            }

            this._States.RemoveRange(this._Index + 1, this._States.Count - this._Index - 1);
            this._States.Add(state);
            if (this._States.Count > _MaximumSteps)
            {
                this._States.RemoveAt(0);
            }
            this._Index = this._States.Count - 1;
            this.Update();
        }

        public void Undo()
        {
            this.Flush();
            if (this.CanUndo == true)
            {
                this._Index--;
                this.Restore(this.Current);
                this.Update();
            }
        }

        public void Redo()
        {
            this.Flush();
            if (this.CanRedo == true)
            {
                this._Index++;
                this.Restore(this.Current);
                this.Update();
            }
        }

        /// <summary>Puts a state into the tabs without making an undo step.</summary>
        public void Restore(EditorState state)
        {
            this._IsRestoring = true;
            try
            {
                state.Restore(this._Shell);
            }
            finally
            {
                this._IsRestoring = false;
            }
        }

        /// <summary>From now on, changes are counted from this state. Undo still works.</summary>
        public void SetSaved(EditorState state)
        {
            this._Baseline = state;
            this.Update();
        }

        private void Update()
        {
            this._Changes = this.IsActive == true
                                ? EditorState.Compare(this._Baseline, this.Current)
                                : new List<Change>();
            this._UndoText = this.CanUndo == true ? "Undo (Ctrl+Z)\n" + this.Describe(this._Index - 1) : "Undo (Ctrl+Z)";
            this._RedoText = this.CanRedo == true ? "Redo (Ctrl+Y)\n" + this.Describe(this._Index) : "Redo (Ctrl+Y)";
            this.Refresh();
            this._Shell.Inventory.AddItems.UpdateOwned();
        }

        // The step from one state to the next.
        private string Describe(int index)
        {
            var changes = EditorState.Compare(this._States[index], this._States[index + 1]);
            if (changes.Count == 0)
            {
                return "";
            }
            return changes[0] + (changes.Count > 1 ? string.Format("\nand {0} more", changes.Count - 1) : "");
        }
    }
}
