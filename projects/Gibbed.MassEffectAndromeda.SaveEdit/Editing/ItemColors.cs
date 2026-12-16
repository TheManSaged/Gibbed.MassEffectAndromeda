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
using System.Globalization;
using System.Linq;
using System.Windows.Data;
using System.Windows.Media;
using Caliburn.Micro;
using Gibbed.MassEffectAndromeda.SaveFormats.Items;

namespace Gibbed.MassEffectAndromeda.SaveEdit.Editing
{
    internal enum ItemColorMode
    {
        Rank,
        Off,
    }

    /// <summary>A small colored label. Text and background are chosen together, so it reads the same in both themes.</summary>
    internal class BadgeInfo
    {
        public string Text { get; set; }
        public string ToolTip { get; set; }
        public Brush Background { get; set; }
        public Brush Foreground { get; set; }

        /// <summary>All colors of a range of ranks, as a line under the text, or null.</summary>
        public Brush Stripe { get; set; }
    }

    /// <summary>The colors for ranks and rarities, for both inventory pages.</summary>
    internal class ItemColors : PropertyChangedBase
    {
        internal class Option
        {
            public ItemColorMode Mode { get; set; }
            public string Text { get; set; }

            public override string ToString()
            {
                return this.Text;
            }
        }

        internal class Level
        {
            public string RankText { get; set; }
            public int LastRank { get; set; }
            public Color Background { get; set; }
            public Color Foreground { get; set; }
        }

        private static readonly Color _Dark = Color.FromRgb(0x1A, 0x1A, 0x1A);

        internal static readonly Level[] Levels =
        {
            new Level() { RankText = "I - III", LastRank = 3, Background = Colors.White, Foreground = _Dark },
            new Level() { RankText = "IV - VI", LastRank = 6, Background = Color.FromRgb(0x1E, 0x7B, 0x34), Foreground = Colors.White },
            new Level() { RankText = "VII - VIII", LastRank = 8, Background = Color.FromRgb(0x1F, 0x5F, 0xBF), Foreground = Colors.White },
            new Level() { RankText = "IX", LastRank = 9, Background = Color.FromRgb(0x7B, 0x2F, 0xA8), Foreground = Colors.White },
            new Level() { RankText = "X", LastRank = int.MaxValue, Background = Color.FromRgb(0xF2, 0xB9, 0x0F), Foreground = _Dark },
        };

        internal static readonly Level Neutral =
            new Level() { Background = Color.FromRgb(0x5F, 0x6B, 0x7A), Foreground = Colors.White };

        private static readonly ItemColors _Instance = new ItemColors();
        private readonly List<Option> _Options;
        private ItemColorMode _Mode;

        public static ItemColors Instance
        {
            get { return _Instance; }
        }

        private ItemColors()
        {
            this._Options = new List<Option>()
            {
                new Option() { Mode = ItemColorMode.Rank, Text = "Rank" },
                new Option() { Mode = ItemColorMode.Off, Text = "Off" },
            };
            this.Load();
        }

        internal void Load()
        {
            ItemColorMode mode;
            this._Mode = Enum.TryParse(AppSettings.Load().ColorItemsBy, true, out mode) == true &&
                         this._Options.Any(o => o.Mode == mode) == true
                             ? mode
                             : ItemColorMode.Rank;
            this.NotifyAll();
        }

        /// <summary>Only what can be shown.</summary>
        public List<Option> Options
        {
            get { return this._Options; }
        }

        public Option SelectedOption
        {
            get { return this._Options.Single(o => o.Mode == this._Mode); }
            set
            {
                if (value == null || value.Mode == this._Mode)
                {
                    return;
                }
                this._Mode = value.Mode;
                var settings = AppSettings.Load();
                settings.ColorItemsBy = value.Mode.ToString();
                settings.Save();
                this.NotifyAll();
            }
        }

        public ItemColorMode Mode
        {
            get { return this._Mode; }
        }

        private void NotifyAll()
        {
            this.NotifyOfPropertyChange(() => this.Mode);
            this.NotifyOfPropertyChange(() => this.SelectedOption);
            this.NotifyOfPropertyChange(() => this.Legend);
            this.NotifyOfPropertyChange(() => this.LegendNote);
        }

        public List<BadgeInfo> Legend
        {
            get
            {
                return this._Mode == ItemColorMode.Off
                           ? new List<BadgeInfo>()
                           : Levels.Select(l => Create(l, l.RankText, "Rank " + l.RankText)).ToList();
            }
        }

        public string LegendNote
        {
            get { return this._Mode == ItemColorMode.Off ? "" : "Salvage: white common, blue rare, purple very rare"; }
        }

        private Level GetLevel(int rank)
        {
            return rank <= 0 || this._Mode == ItemColorMode.Off ? Neutral : Levels.First(l => rank <= l.LastRank);
        }

        /// <summary>One rank, with the number of copies if it isn't 0.</summary>
        public BadgeInfo ForRank(int rank, int copies)
        {
            var name = rank <= 0 ? "No rank" : ItemCatalog.ToRoman(rank);
            return Create(this.GetLevel(rank),
                          copies > 0 ? name + " ×" + copies : name,
                          (rank <= 0 ? name : "Rank " + name) +
                          (copies > 0 ? ": " + copies + (copies == 1 ? " copy" : " copies") : ""));
        }

        /// <summary>The ranks an item comes in, or the rarity where the path has one (salvage). Can be null.</summary>
        public BadgeInfo ForGroup(AddableItems.Group group)
        {
            if (string.IsNullOrEmpty(group.Badge) == true)
            {
                return null;
            }

            var first = group.Variants[0].Rank;
            var last = group.Variants[group.Variants.Count - 1].Rank;
            if (first > 0 && first == last)
            {
                return this.ForRank(first, 0);
            }

            var badge = Create(this.GetRarityLevel(group.Badge),
                               group.Badge,
                               first > 0 ? "Comes in ranks " + group.Badge : group.Badge);
            if (first > 0 && this._Mode != ItemColorMode.Off)
            {
                var stops = new GradientStopCollection();
                double count = group.Variants.Count;
                for (int i = 0; i < group.Variants.Count; i++)
                {
                    var color = this.GetLevel(group.Variants[i].Rank).Background;
                    stops.Add(new GradientStop(color, i / count));
                    stops.Add(new GradientStop(color, (i + 1) / count));
                }
                badge.Stripe = new LinearGradientBrush(stops, 0);
                badge.Stripe.Freeze();
            }
            return badge;
        }

        private Level GetRarityLevel(string rarity)
        {
            if (this._Mode != ItemColorMode.Off)
            {
                switch (rarity)
                {
                    case "Common":
                    {
                        return Levels[0];
                    }

                    case "Rare":
                    {
                        return Levels[2];
                    }

                    case "Very rare":
                    {
                        return Levels[3];
                    }
                }
            }
            return Neutral;
        }

        private static BadgeInfo Create(Level level, string text, string toolTip)
        {
            var background = new SolidColorBrush(level.Background);
            var foreground = new SolidColorBrush(level.Foreground);
            background.Freeze();
            foreground.Freeze();
            return new BadgeInfo() { Text = text, ToolTip = toolTip, Background = background, Foreground = foreground };
        }
    }

    /// <summary>Rank and color mode to a brush, for the small squares in the rank lists.</summary>
    internal class RankBrushConverter : IMultiValueConverter
    {
        public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
        {
            var rank = values[0] as int?;
            return rank == null ? null : ItemColors.Instance.ForRank(rank.Value, 0).Background;
        }

        public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }
}
