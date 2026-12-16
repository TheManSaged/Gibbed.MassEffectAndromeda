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
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using Caliburn.Micro;
using Gibbed.MassEffectAndromeda.SaveFormats.Items;

namespace Gibbed.MassEffectAndromeda.SaveEdit.Editing
{
    internal enum ItemColorMode
    {
        Rank,
        GameRarity,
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

        // Like Levels, so that gold stays the highest rank: the game has no items with a fifth rarity.
        private static readonly Dictionary<ItemRarity, Level> _Rarities = new Dictionary<ItemRarity, Level>()
        {
            { ItemRarity.Common, Levels[0] },
            { ItemRarity.Uncommon, Levels[1] },
            { ItemRarity.Rare, Levels[2] },
            { ItemRarity.UltraRare, Levels[3] },
        };

        private static readonly ItemColors _Instance = new ItemColors();
        private readonly List<Option> _AllOptions;
        private ItemColorMode _Mode;

        public static ItemColors Instance
        {
            get { return _Instance; }
        }

        private ItemColors()
        {
            this._AllOptions = new List<Option>()
            {
                new Option() { Mode = ItemColorMode.Rank, Text = "Rank" },
                new Option() { Mode = ItemColorMode.GameRarity, Text = "Game rarity" },
                new Option() { Mode = ItemColorMode.Off, Text = "Off" },
            };
            this.Load();
            GameItemInfo.Instance.PropertyChanged += (s, e) => this.Load();
        }

        /// <summary>The saved choice, or by rank if it can't be shown right now.</summary>
        internal void Load()
        {
            ItemColorMode mode;
            this._Mode = Enum.TryParse(AppSettings.Load().ColorItemsBy, true, out mode) == true &&
                         this.Options.Any(o => o.Mode == mode) == true
                             ? mode
                             : ItemColorMode.Rank;
            this.NotifyAll();
        }

        /// <summary>Only what can be shown: the rarity needs to be read from the user's game first.</summary>
        public List<Option> Options
        {
            get
            {
                return this._AllOptions.Where(o => o.Mode != ItemColorMode.GameRarity || GameItemInfo.Instance.HasData == true)
                           .ToList();
            }
        }

        public Option SelectedOption
        {
            get { return this._AllOptions.Single(o => o.Mode == this._Mode); }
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

        /// <summary>The colored squares in the rank lists, only if the colors stand for ranks.</summary>
        public Visibility RankVisibility
        {
            get { return this._Mode == ItemColorMode.Rank ? Visibility.Visible : Visibility.Collapsed; }
        }

        private void NotifyAll()
        {
            this.NotifyOfPropertyChange(() => this.RankVisibility);
            this.NotifyOfPropertyChange(() => this.Mode);
            this.NotifyOfPropertyChange(() => this.Options);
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
                           : this._Mode == ItemColorMode.GameRarity
                                 ? _Rarities.Select(r => Create(r.Value,
                                                                GameItemInfo.GetRarityName(r.Key),
                                                                GameItemInfo.GetRarityName(r.Key)))
                                            .ToList()
                                 : Levels.Select(l => Create(l, l.RankText, "Rank " + l.RankText)).ToList();
            }
        }

        public string LegendNote
        {
            get
            {
                return this._Mode == ItemColorMode.Off ? "" : "Salvage: white common, blue rare, purple very rare";
            }
        }

        private Level GetLevel(int rank)
        {
            return rank <= 0 || this._Mode != ItemColorMode.Rank ? Neutral : Levels.First(l => rank <= l.LastRank);
        }

        /// <summary>One rank of an item, with the number of copies if it isn't 0. Without an item, only the rank counts.</summary>
        public BadgeInfo ForRank(AddableItems.Group group, int rank, int copies)
        {
            var rarity = this.GetRarity(group);
            var name = rank <= 0 ? "No rank" : ItemCatalog.ToRoman(rank);
            return Create(rarity == ItemRarity.None ? this.GetLevel(rank) : _Rarities[rarity],
                          copies > 0 ? name + " ×" + copies : name,
                          (rarity == ItemRarity.None ? "" : GameItemInfo.GetRarityName(rarity) + ", ") +
                          (rank <= 0 ? name : "Rank " + name) +
                          (copies > 0 ? ": " + copies + (copies == 1 ? " copy" : " copies") : ""));
        }

        /// <summary>None unless items are colored by it.</summary>
        private ItemRarity GetRarity(AddableItems.Group group)
        {
            return group == null || this._Mode != ItemColorMode.GameRarity
                       ? ItemRarity.None
                       : GameItemInfo.Instance.GetRarity(group);
        }

        /// <summary>The ranks an item comes in, or its rarity. Can be null.</summary>
        public BadgeInfo ForGroup(AddableItems.Group group)
        {
            var rarity = this.GetRarity(group);
            if (rarity != ItemRarity.None)
            {
                var name = GameItemInfo.GetRarityName(rarity);
                var hasRanks = group.Variants[0].Rank > 0;
                return Create(_Rarities[rarity],
                              string.IsNullOrEmpty(group.Badge) == true ? name : group.Badge,
                              hasRanks == true ? name + ", comes in ranks " + group.Badge : name);
            }
            if (string.IsNullOrEmpty(group.Badge) == true)
            {
                return null;
            }

            var first = group.Variants[0].Rank;
            var last = group.Variants[group.Variants.Count - 1].Rank;
            if (first > 0 && first == last)
            {
                return this.ForRank(group, first, 0);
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
            return rank == null ? null : ItemColors.Instance.ForRank(null, rank.Value, 0).Background;
        }

        public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }
}
