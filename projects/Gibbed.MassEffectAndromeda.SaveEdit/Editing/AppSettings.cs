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
using System.IO;
using System.Linq;
using System.Windows;
using Newtonsoft.Json;

namespace Gibbed.MassEffectAndromeda.SaveEdit.Editing
{
    /// <summary>The editor's own options, in the user's local application data. Never anything from a save.</summary>
    [JsonObject(MemberSerialization.OptIn)]
    internal class AppSettings
    {
        internal static string FilePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MEA SaveEdit", "settings.json");

        [JsonProperty("dark")]
        public bool IsDark { get; set; }

        /// <summary>The name of an ItemColorMode, or null for the normal one.</summary>
        [JsonProperty("color_items_by", NullValueHandling = NullValueHandling.Ignore)]
        public string ColorItemsBy { get; set; }

        /// <summary>Defaults if there is no file, or if it can't be read.</summary>
        public static AppSettings Load()
        {
            try
            {
                return JsonConvert.DeserializeObject<AppSettings>(File.ReadAllText(FilePath)) ?? new AppSettings();
            }
            catch (Exception)
            {
                return new AppSettings();
            }
        }

        /// <summary>Only a convenience, so a problem with the file is ignored.</summary>
        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                File.WriteAllText(FilePath, JsonConvert.SerializeObject(this, Formatting.Indented));
            }
            catch (Exception)
            {
            }
        }
    }

    /// <summary>Switches between Themes\Light.xaml and Themes\Dark.xaml while the editor runs.</summary>
    internal static class Theme
    {
        private const string _Folder = "/Gibbed.MassEffectAndromeda.SaveEdit;component/Themes/";

        public static bool IsDark { get; private set; }

        public static void Apply(bool isDark)
        {
            var dictionaries = Application.Current.Resources.MergedDictionaries;
            var old = dictionaries.Where(d => d.Contains("Theme.Window") == true).ToList();
            dictionaries.Add(new ResourceDictionary()
            {
                Source = new Uri(_Folder + (isDark == true ? "Dark.xaml" : "Light.xaml"), UriKind.Relative),
            });
            foreach (var dictionary in old)
            {
                dictionaries.Remove(dictionary);
            }
            IsDark = isDark;
        }
    }
}
