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
using Caliburn.Micro;
using Gibbed.MassEffectAndromeda.SaveFormats.Items;

namespace Gibbed.MassEffectAndromeda.SaveEdit.Editing
{
    internal enum Risk
    {
        Low,
        Medium,
        High,
    }

    /// <summary>How risky an edit is, and why. High-risk edits are only possible in Advanced mode.</summary>
    internal class RiskInfo
    {
        private readonly Risk _Risk;
        private readonly string _Reason;

        private RiskInfo(Risk risk, string reason)
        {
            this._Risk = risk;
            this._Reason = reason;
        }

        public Risk Risk
        {
            get { return this._Risk; }
        }

        public string Reason
        {
            get { return this._Reason; }
        }

        public string Text
        {
            get { return this._Risk + " risk: " + this._Reason; }
        }

        public static readonly RiskInfo Simple = new RiskInfo(
            Risk.Low, "a simple value that the game changes all the time.");

        public static readonly RiskInfo Level = new RiskInfo(
            Risk.Medium, "enemies and loot depend on the level, and the game may add skill points when you load the save.");

        public static readonly RiskInfo NewItem = new RiskInfo(
            Risk.Medium, "new or changed equipment should be checked in the game before you continue with the save.");

        public static readonly RiskInfo Deleted = new RiskInfo(
            Risk.Medium, "a deleted item is gone, and it could be equipped or needed later.");

        public static readonly RiskInfo Customization = new RiskInfo(
            Risk.Medium, "the whole appearance is replaced. Check it in the game.");

        public static readonly RiskInfo UnknownValue = new RiskInfo(
            Risk.High, "nobody knows exactly what this value does.");

        public static readonly RiskInfo Protected = new RiskInfo(
            Risk.High, "plot items, research, powers and skills are tied to the story and to your skill points.");

        public static readonly RiskInfo BadQuantity = new RiskInfo(
            Risk.High, "an item with a quantity below 1 isn't normal.");

        public static readonly RiskInfo Difficulty = new RiskInfo(
            Risk.High, "may affect the Unwavering trophy. It is written to the settings file right away.");

        /// <summary>Items that Advanced mode protects.</summary>
        public static bool IsProtected(ItemData item)
        {
            return AddableItems.GetCategory(item.PartitionName, item.Definition) >= ItemCategory.Research;
        }

        public static RiskInfo ForNewItem(ItemData item)
        {
            return IsProtected(item) == true
                       ? Protected
                       : item.Quantity < 1 ? BadQuantity : item.GetType() == typeof(ItemData) ? Simple : NewItem;
        }

        public static RiskInfo ForDeletedItem(ItemData item)
        {
            return IsProtected(item) == true ? Protected : Deleted;
        }

        /// <summary>Field names are the ones EditorState uses.</summary>
        public static RiskInfo ForItemField(ItemData item, string field)
        {
            if (field.StartsWith("Unknown") == true)
            {
                return UnknownValue;
            }
            if (field == "marked as new")
            {
                return Simple;
            }
            if (IsProtected(item) == true)
            {
                return Protected;
            }
            switch (field)
            {
                case "quantity":
                {
                    return item.Quantity < 1 ? BadQuantity : item.GetType() == typeof(ItemData) ? Simple : NewItem;
                }

                case "custom name":
                {
                    return Simple;
                }
            }
            return NewItem; // item or rank, rarity
        }

        public static RiskInfo ForMember(string line)
        {
            return line == "Skill points" ? Simple : line == "Level" ? Level : UnknownValue;
        }
    }

    /// <summary>Whether high-risk edits are available. Always off when the editor starts.</summary>
    internal class AdvancedMode : PropertyChangedBase
    {
        private static readonly AdvancedMode _Instance = new AdvancedMode();
        private bool _IsOn;

        public static AdvancedMode Instance
        {
            get { return _Instance; }
        }

        public bool IsOn
        {
            get { return this._IsOn; }
            set
            {
                if (this._IsOn != value)
                {
                    this._IsOn = value;
                    this.Refresh();
                }
            }
        }

        public Visibility Visibility
        {
            get { return this._IsOn == true ? Visibility.Visible : Visibility.Collapsed; }
        }

        public Visibility HiddenNoteVisibility
        {
            get { return this._IsOn == true ? Visibility.Collapsed : Visibility.Visible; }
        }
    }
}
