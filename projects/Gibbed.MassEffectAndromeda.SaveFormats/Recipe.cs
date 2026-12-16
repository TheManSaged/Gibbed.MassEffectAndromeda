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
using System.IO;
using System.Linq;
using System.Text;
using Gibbed.MassEffectAndromeda.GameInfo;
using Gibbed.MassEffectAndromeda.SaveFormats.Items;
using Newtonsoft.Json;

namespace Gibbed.MassEffectAndromeda.SaveFormats
{
    /// <summary>
    /// A list of edits that can be applied to any save (".mearecipe", JSON). It has only names from the game and
    /// simple values: no parts of a save, no character names, no file paths. Parse checks every edit, and refuses
    /// the whole file if one of them isn't allowed.
    /// </summary>
    [JsonObject(MemberSerialization.OptIn)]
    public class Recipe
    {
        public const string Extension = ".mearecipe";

        public const string LevelEdit = "level";
        public const string SkillPointsEdit = "skill_points";
        public const string QuantityEdit = "quantity";
        public const string AddEdit = "add";
        public const string ChangeEdit = "change";

        private const string _Format = "mea-recipe";
        private const int _Version = 1;
        private const int _MaximumLength = 1024 * 1024;
        private const int _MaximumEdits = 2000;
        private const int _MaximumValue = 100000000;
        private const int _MaximumLevel = 999;
        private const int _MaximumCopies = 50;
        private const int _MaximumNameLength = 64;

        [JsonObject(MemberSerialization.OptIn)]
        public class Edit
        {
            [JsonProperty("edit", Required = Required.Always)]
            public string Type { get; set; }

            /// <summary>Level and skill points: "Ryder" or a squad member.</summary>
            [JsonProperty("member", NullValueHandling = NullValueHandling.Ignore)]
            public string Member { get; set; }

            [JsonProperty("item", NullValueHandling = NullValueHandling.Ignore)]
            public string Item { get; set; }

            /// <summary>Only for people who read the file. Ignored when it is loaded.</summary>
            [JsonProperty("name", NullValueHandling = NullValueHandling.Ignore)]
            public string Name { get; set; }

            /// <summary>The new level, skill points or quantity, or the number of copies to add.</summary>
            [JsonProperty("value", NullValueHandling = NullValueHandling.Ignore)]
            public int? Value { get; set; }

            /// <summary>Quantity: true if a higher amount should stay as it is.</summary>
            [JsonProperty("at_least", NullValueHandling = NullValueHandling.Ignore)]
            public bool? AtLeast { get; set; }

            /// <summary>Change: the new rank of the item.</summary>
            [JsonProperty("to", NullValueHandling = NullValueHandling.Ignore)]
            public string To { get; set; }

            /// <summary>Add and change. Empty text removes a custom name.</summary>
            [JsonProperty("custom_name", NullValueHandling = NullValueHandling.Ignore)]
            public string CustomName { get; set; }

            [JsonProperty("rarity", NullValueHandling = NullValueHandling.Ignore)]
            public int? Rarity { get; set; }
        }

        [JsonProperty("format", Required = Required.Always)]
        private string _FormatName = _Format;

        [JsonProperty("version", Required = Required.Always)]
        private int _FormatVersion = _Version;

        [JsonProperty("edits", Required = Required.Always)]
        private readonly List<Edit> _Edits = new List<Edit>();

        public List<Edit> Edits
        {
            get { return this._Edits; }
        }

        public byte[] GetBytes()
        {
            var bytes = new UTF8Encoding(false).GetBytes(JsonConvert.SerializeObject(this, Formatting.Indented));
            Parse(bytes); // never write a recipe that can't be loaded
            return bytes;
        }

        public static Recipe Parse(byte[] bytes)
        {
            if (bytes.Length > _MaximumLength)
            {
                throw new SaveFormatException("the file is too big for a recipe");
            }

            Recipe recipe;
            try
            {
                var settings = new JsonSerializerSettings()
                {
                    MissingMemberHandling = MissingMemberHandling.Error,
                    TypeNameHandling = TypeNameHandling.None,
                    MetadataPropertyHandling = MetadataPropertyHandling.Ignore, // "$type" is then an unknown member
                    CheckAdditionalContent = true,
                    MaxDepth = 8,
                };
                recipe = JsonConvert.DeserializeObject<Recipe>(new UTF8Encoding(false, true).GetString(bytes), settings);
            }
            catch (Exception e)
            {
                if (e is JsonException || e is ArgumentException || e is OverflowException)
                {
                    throw new SaveFormatException("this isn't a recipe file, or it is damaged: " + e.Message);
                }
                throw;
            }

            if (recipe == null || recipe._FormatName != _Format)
            {
                throw new SaveFormatException("this isn't a recipe file");
            }
            if (recipe._FormatVersion != _Version)
            {
                throw new SaveFormatException("this recipe was made by a newer version of the editor");
            }
            if (recipe._Edits.Count == 0 || recipe._Edits.Count > _MaximumEdits)
            {
                throw new SaveFormatException("the recipe has no edits, or far too many");
            }
            for (int i = 0; i < recipe._Edits.Count; i++)
            {
                var problem = recipe._Edits[i] == null ? "it is empty" : GetProblem(recipe._Edits[i]);
                if (problem != null)
                {
                    throw new SaveFormatException(
                        string.Format(CultureInfo.InvariantCulture, "edit {0} isn't allowed: {1}", i + 1, problem));
                }
            }
            return recipe;
        }

        public static bool IsStackable(ItemDefinition definition)
        {
            return ItemDataFactory.Create(definition.Type).GetType() == typeof(ItemData);
        }

        /// <summary>Null if the edit is allowed.</summary>
        public static string GetProblem(Edit edit)
        {
            var unused = new List<string>();
            Action<bool, string> mayHave = (allowed, name) =>
            {
                if (allowed == false)
                {
                    unused.Add(name);
                }
            };
            var isMember = edit.Type == LevelEdit || edit.Type == SkillPointsEdit;
            var isEquipment = edit.Type == AddEdit || edit.Type == ChangeEdit;
            mayHave(isMember == true || edit.Member == null, "member");
            mayHave(isMember == false || edit.Item == null, "item");
            mayHave(edit.Type != ChangeEdit || edit.Value == null, "value");
            mayHave(edit.Type == QuantityEdit || edit.AtLeast == null, "at_least");
            mayHave(edit.Type == ChangeEdit || edit.To == null, "to");
            mayHave(isEquipment == true || edit.CustomName == null, "custom_name");
            mayHave(isEquipment == true || edit.Rarity == null, "rarity");
            if (unused.Count > 0)
            {
                return "it has values that don't belong there: " + string.Join(", ", unused);
            }

            if (isMember == true)
            {
                if (InfoManager.PartyMembers.Items.Any(m => m.Value.Name == edit.Member) == false)
                {
                    return "unknown squad member";
                }
                var minimum = edit.Type == LevelEdit ? 1 : 0;
                var maximum = edit.Type == LevelEdit ? _MaximumLevel : _MaximumValue;
                return edit.Value >= minimum && edit.Value <= maximum ? null : "the value is out of range";
            }

            if (edit.Type != QuantityEdit && isEquipment == false)
            {
                return "unknown kind of edit";
            }

            ItemDefinition definition;
            if (edit.Item == null || InfoManager.Items.TryGetValue(edit.Item, out definition) == false)
            {
                return "unknown item";
            }
            if (AddableItems.IsOffered(edit.Item, definition) == false)
            {
                return "this item can't be added or changed: " + edit.Item;
            }

            if (edit.Type == QuantityEdit)
            {
                return IsStackable(definition) == false
                           ? "this item has no quantity"
                           : edit.Value >= 1 && edit.Value <= _MaximumValue ? null : "the value is out of range";
            }

            if (IsStackable(definition) == true)
            {
                return "materials need a quantity";
            }
            if (edit.Rarity != null && (edit.Rarity < (int)ItemRarity.None || edit.Rarity > (int)ItemRarity.Crafted))
            {
                return "the rarity is out of range";
            }
            if (edit.CustomName != null &&
                (edit.CustomName.Length > _MaximumNameLength || edit.CustomName.Any(char.IsControl) == true))
            {
                return "the custom name is too long or has unusual characters";
            }
            if (edit.Type == AddEdit)
            {
                return edit.Value >= 1 && edit.Value <= _MaximumCopies ? null : "the number of copies is out of range";
            }

            if (edit.To == null && edit.CustomName == null && edit.Rarity == null)
            {
                return "it changes nothing";
            }
            return edit.To == null ||
                   ItemCatalog.GetRankOptions(edit.Item, definition).Any(o => o.PartitionName == edit.To) == true
                       ? null
                       : "the new rank doesn't belong to this item";
        }
    }
}
