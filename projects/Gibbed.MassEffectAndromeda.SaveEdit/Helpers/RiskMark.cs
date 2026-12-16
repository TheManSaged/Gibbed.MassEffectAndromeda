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
using System.Windows.Automation;
using System.Windows.Media;
using Gibbed.MassEffectAndromeda.SaveEdit.Editing;

namespace Gibbed.MassEffectAndromeda.SaveEdit
{
    /// <summary>
    /// Small marker for the risk of an edit, with the reason as a tooltip. The shapes differ too, so it doesn't
    /// depend on seeing colors: green circle, amber triangle, red square.
    /// </summary>
    internal class RiskMark : FrameworkElement
    {
        private const double _Size = 11.0;

        private static readonly Brush _Low = new SolidColorBrush(Color.FromRgb(0x2E, 0x8B, 0x57));
        private static readonly Brush _Medium = new SolidColorBrush(Color.FromRgb(0xE6, 0x95, 0x00));
        private static readonly Brush _High = new SolidColorBrush(Color.FromRgb(0xCC, 0x00, 0x00));

        static RiskMark()
        {
            _Low.Freeze();
            _Medium.Freeze();
            _High.Freeze();
        }

        public static readonly DependencyProperty InfoProperty = DependencyProperty.Register(
            "Info",
            typeof(RiskInfo),
            typeof(RiskMark),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, OnInfoChanged));

        public RiskInfo Info
        {
            get { return (RiskInfo)this.GetValue(InfoProperty); }
            set { this.SetValue(InfoProperty, value); }
        }

        public RiskMark()
        {
            this.VerticalAlignment = VerticalAlignment.Center;
            this.Margin = new Thickness(4, 0, 4, 0);
        }

        private static void OnInfoChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var mark = (RiskMark)d;
            var text = e.NewValue == null ? null : ((RiskInfo)e.NewValue).Text;
            mark.ToolTip = text;
            AutomationProperties.SetName(mark, text ?? "");
        }

        protected override Size MeasureOverride(Size availableSize)
        {
            return new Size(_Size, _Size);
        }

        protected override void OnRender(DrawingContext context)
        {
            if (this.Info == null)
            {
                return;
            }

            switch (this.Info.Risk)
            {
                case Risk.Low:
                {
                    context.DrawEllipse(_Low, null, new Point(_Size / 2, _Size / 2), _Size / 2, _Size / 2);
                    break;
                }

                case Risk.Medium:
                {
                    var triangle = new StreamGeometry();
                    using (var geometry = triangle.Open())
                    {
                        geometry.BeginFigure(new Point(_Size / 2, 0), true, true);
                        geometry.LineTo(new Point(_Size, _Size), false, false);
                        geometry.LineTo(new Point(0, _Size), false, false);
                    }
                    context.DrawGeometry(_Medium, null, triangle);
                    break;
                }

                case Risk.High:
                {
                    context.DrawRectangle(_High, null, new Rect(0, 0, _Size, _Size));
                    break;
                }
            }
        }
    }
}
