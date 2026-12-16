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

using System.Windows.Input;

namespace Gibbed.MassEffectAndromeda.SaveEdit.Core
{
    public partial class PaletteView
    {
        public PaletteView()
        {
            this.InitializeComponent();
            this.Loaded += (s, e) => this.FilterBox.Focus();
            this.ResultList.MouseDoubleClick += (s, e) => this.Accept();
            this.ResultList.SelectionChanged += (s, e) => this.ResultList.ScrollIntoView(this.ResultList.SelectedItem);
        }

        private void Accept()
        {
            var viewModel = this.DataContext as PaletteViewModel;
            if (viewModel != null)
            {
                viewModel.Accept();
            }
        }

        // The text box keeps the focus, so typing and choosing work at the same time.
        protected override void OnPreviewKeyDown(KeyEventArgs e)
        {
            var viewModel = this.DataContext as PaletteViewModel;
            if (viewModel != null)
            {
                e.Handled = true;
                switch (e.Key)
                {
                    case Key.Down:
                    {
                        viewModel.Move(1);
                        break;
                    }

                    case Key.Up:
                    {
                        viewModel.Move(-1);
                        break;
                    }

                    case Key.PageDown:
                    {
                        viewModel.Move(10);
                        break;
                    }

                    case Key.PageUp:
                    {
                        viewModel.Move(-10);
                        break;
                    }

                    case Key.Enter:
                    {
                        viewModel.Accept();
                        break;
                    }

                    case Key.Escape:
                    {
                        viewModel.Cancel();
                        break;
                    }

                    default:
                    {
                        e.Handled = false;
                        break;
                    }
                }
            }
            base.OnPreviewKeyDown(e);
        }
    }
}
