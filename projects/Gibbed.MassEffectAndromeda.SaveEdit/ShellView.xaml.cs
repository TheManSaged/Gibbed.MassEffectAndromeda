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

using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Caliburn.Micro;

namespace Gibbed.MassEffectAndromeda.SaveEdit
{
    public partial class ShellView
    {
        public ShellView()
        {
            this.InitializeComponent();
            this.AllowDrop = true;

            // MODIFIED: otherwise nothing has the focus at the start, and shortcuts don't work before the first click.
            this.Focusable = true;
            this.FocusVisualStyle = null;
            this.Loaded += (s, e) => this.Focus();
        }

        // MODIFIED: files can be dropped anywhere. Preview events, or text boxes would refuse them.
        private static string GetDroppedFile(DragEventArgs e)
        {
            var files = e.Data.GetDataPresent(DataFormats.FileDrop) == true
                            ? e.Data.GetData(DataFormats.FileDrop) as string[]
                            : null;
            return files != null && files.Length == 1 ? files[0] : null;
        }

        protected override void OnPreviewDragOver(DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop) == true)
            {
                e.Effects = GetDroppedFile(e) != null ? DragDropEffects.Copy : DragDropEffects.None;
                e.Handled = true;
            }
            base.OnPreviewDragOver(e);
        }

        protected override void OnPreviewDrop(DragEventArgs e)
        {
            var fileName = GetDroppedFile(e);
            var shell = this.DataContext as ShellViewModel;
            if (fileName != null && shell != null)
            {
                e.Handled = true;
                // Later, so the program the file comes from isn't blocked while a question is shown.
                this.Dispatcher.BeginInvoke(
                    new System.Action(() => Coroutine.BeginExecute(shell.OpenPath(fileName).GetEnumerator())));
            }
            base.OnPreviewDrop(e);
        }

        // MODIFIED: Ctrl+Z and Ctrl+Y undo edits of the save, also while a text box has the focus. Otherwise the
        // text box would handle them itself and only undo typing. Search boxes keep that.
        protected override void OnPreviewKeyDown(KeyEventArgs e)
        {
            var textBox = Keyboard.FocusedElement as TextBox;
            var shell = this.DataContext as ShellViewModel;
            if (shell != null && (textBox == null || (textBox.Tag as string) != "Search"))
            {
                var modifiers = Keyboard.Modifiers;
                if (e.Key == Key.Z && modifiers == ModifierKeys.Control)
                {
                    shell.Undo();
                    e.Handled = true;
                }
                else if ((e.Key == Key.Y && modifiers == ModifierKeys.Control) ||
                         (e.Key == Key.Z && modifiers == (ModifierKeys.Control | ModifierKeys.Shift)))
                {
                    shell.Redo();
                    e.Handled = true;
                }
            }
            base.OnPreviewKeyDown(e);
        }
    }
}
