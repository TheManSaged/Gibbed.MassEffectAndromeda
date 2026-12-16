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
using System.Diagnostics;
using System.IO;
using System.Linq;
using Gibbed.MassEffectAndromeda.SaveFormats;

namespace Gibbed.MassEffectAndromeda.SaveEdit.Editing
{
    /// <summary>Things every tab and window that touches files needs.</summary>
    internal static class Safety
    {
        /// <summary>Never inside the game's own folder.</summary>
        public static BackupStore Backups = new BackupStore(
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "MEA SaveEdit Backups"));

        public static Func<bool> IsGameRunning =
            () => Process.GetProcessesByName("MassEffectAndromeda").Length > 0 ||
                  Process.GetProcessesByName("MassEffectAndromedaTrial").Length > 0;

        /// <summary>One line about a save or settings file, for the list of backups. Never throws.</summary>
        public static string Describe(byte[] bytes)
        {
            try
            {
                using (var input = new MemoryStream(bytes, false))
                {
                    return Describe(SaveFile.ReadAny(input));
                }
            }
            catch (Exception)
            {
            }

            try
            {
                var file = new ProfileOptionsFile(bytes);
                return "Settings: " + string.Join(
                    ", ",
                    file.Characters.Select(c => c.Name + " " + ProfileOptionsFile.GetDifficultyName(c.Difficulty)));
            }
            catch (Exception)
            {
            }
            return "";
        }

        public static string Describe(SaveFile saveFile)
        {
            var entries = SaveMetaEntry.GetEntries(saveFile.MetaHeader);
            Func<string, string> get = name => entries.Where(e => e.Name == name).Select(e => e.DisplayValue).FirstOrDefault() ?? "?";
            return string.Format("{0}: {1}, {2} played, saved {3}",
                                 saveFile.IsPs4 == true ? "PS4" : "PC",
                                 get("ProfileName"),
                                 get("TotalPlaytime"),
                                 get("DateTime"));
        }
    }
}
