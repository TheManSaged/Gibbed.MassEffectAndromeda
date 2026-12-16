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

using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace Gibbed.MassEffectAndromeda.SaveEdit.Core
{
    public partial class OwnedItemsView
    {
        public OwnedItemsView()
        {
            this.InitializeComponent();
            this.Browser.ItemGrid.PreviewKeyDown += this.OnGridKeyDown;
            this.Browser.ItemGrid.SelectionChanged += this.OnSelectionChanged;
        }

        // Delete and Ctrl+D, but not while typing a quantity or choosing a rank.
        private void OnGridKeyDown(object sender, KeyEventArgs e)
        {
            var viewModel = this.DataContext as OwnedItemsViewModel;
            if (viewModel == null || viewModel.SelectedRow == null || e.OriginalSource is TextBoxBase ||
                e.OriginalSource is ComboBox || e.OriginalSource is ComboBoxItem)
            {
                return;
            }

            if (e.Key == Key.Delete && Keyboard.Modifiers == ModifierKeys.None)
            {
                viewModel.Remove(viewModel.Inventory.SelectedItem);
                e.Handled = true;
            }
            else if (e.Key == Key.D && Keyboard.Modifiers == ModifierKeys.Control)
            {
                viewModel.Duplicate(viewModel.Inventory.SelectedItem);
                e.Handled = true;
            }
        }

        private void OnSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            var row = this.Browser.ItemGrid.SelectedItem;
            if (row != null && e.OriginalSource == this.Browser.ItemGrid)
            {
                this.Browser.ItemGrid.ScrollIntoView(row);
            }
        }
    }
}
