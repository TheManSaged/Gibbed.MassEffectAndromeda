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

using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Xceed.Wpf.Toolkit;

namespace Gibbed.MassEffectAndromeda.SaveEdit.Core
{
    /// <summary>The shared page of the Inventory tab. Its data context is an ItemListViewModel.</summary>
    public partial class ItemBrowser
    {
        public ItemBrowser()
        {
            this.InitializeComponent();
        }

        #region What the two pages set
        /// <summary>Below the categories.</summary>
        public object Side
        {
            get { return this.SideHost.Content; }
            set { this.SideHost.Content = value; }
        }

        /// <summary>Below the list.</summary>
        public object Footer
        {
            get { return this.FooterHost.Content; }
            set { this.FooterHost.Content = value; }
        }

        public string Note
        {
            get { return this.NoteText.Text; }
            set { this.NoteText.Text = value; }
        }

        public DataTemplate RanksTemplate
        {
            get { return this.RanksColumn.CellTemplate; }
            set { this.RanksColumn.CellTemplate = value; }
        }

        public DataTemplate YoursTemplate
        {
            get { return this.YoursColumn.CellTemplate; }
            set { this.YoursColumn.CellTemplate = value; }
        }

        /// <summary>Buttons at the end of a row.</summary>
        public DataTemplate ActionTemplate
        {
            get { return this.ActionColumn.CellTemplate; }
            set
            {
                this.ActionColumn.CellTemplate = value;
                this.ActionColumn.Visibility = value == null ? Visibility.Collapsed : Visibility.Visible;
            }
        }

        /// <summary>Shown below a row when it is expanded.</summary>
        public DataTemplate DetailsTemplate
        {
            get { return this.Grid.RowDetailsTemplate; }
            set
            {
                this.Grid.RowDetailsTemplate = value;
                this.ExpandColumn.Visibility = value == null ? Visibility.Collapsed : Visibility.Visible;
            }
        }
        #endregion

        public DataGrid ItemGrid
        {
            get { return this.Grid; }
        }

        // The wheel scrolls the list. Without this it would change a rank or a quantity that has the focus.
        private void OnGridMouseWheel(object sender, MouseWheelEventArgs e)
        {
            var source = e.OriginalSource as DependencyObject;
            while (source != null && source != this.Grid)
            {
                var comboBox = source as ComboBox;
                if ((comboBox != null && comboBox.IsDropDownOpen == false) || source is IntegerUpDown)
                {
                    e.Handled = true;
                    ((UIElement)VisualTreeHelper.GetParent(source)).RaiseEvent(
                        new MouseWheelEventArgs(e.MouseDevice, e.Timestamp, e.Delta) { RoutedEvent = MouseWheelEvent });
                    return;
                }
                source = source is Visual ? VisualTreeHelper.GetParent(source) : LogicalTreeHelper.GetParent(source);
            }
        }
    }
}
