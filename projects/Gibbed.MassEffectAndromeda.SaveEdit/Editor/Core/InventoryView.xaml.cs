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
using System.Windows;
using System.Windows.Data;

namespace Gibbed.MassEffectAndromeda.SaveEdit.Core
{
    public partial class InventoryView
    {
        public InventoryView()
        {
            this.InitializeComponent();
            this.DataContextChanged += this.OnDataContextChanged;
        }

        // MODIFIED: search and categories.
        private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            var oldViewModel = e.OldValue as InventoryViewModel;
            if (oldViewModel != null)
            {
                oldViewModel.FilterChanged -= this.OnFilterChanged;
            }
            var newViewModel = e.NewValue as InventoryViewModel;
            if (newViewModel != null)
            {
                newViewModel.FilterChanged += this.OnFilterChanged;
            }
        }

        private void OnFilterChanged(object sender, EventArgs e)
        {
            var view = ((CollectionViewSource)this.Resources["ItemCollectionViewSource"]).View;
            if (view != null)
            {
                view.Refresh();
            }
        }

        private void OnFilter(object sender, FilterEventArgs e)
        {
            var viewModel = this.DataContext as InventoryViewModel;
            e.Accepted = viewModel == null || viewModel.IsShown((Items.ItemViewModel)e.Item);
        }
    }
}
