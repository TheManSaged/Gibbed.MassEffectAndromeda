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
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Caliburn.Micro;
using Microsoft.Win32;
using Newtonsoft.Json;

namespace Gibbed.MassEffectAndromeda.SaveEdit.Editing
{
    /// <summary>
    /// Optional item pictures. They come from the user's own game: a separate tool in the "IconTool" folder reads them
    /// and puts small copies into a local cache. The editor is never shipped with any, and works without them.
    /// </summary>
    internal class ItemIcons : PropertyChangedBase
    {
        private const string _ToolName = "Gibbed.MassEffectAndromeda.DumpItemIcons.exe";
        private const string _IndexName = "icons.json";

        private static readonly ItemIcons _Instance = new ItemIcons();

        internal static string CacheDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MEA SaveEdit", "icons");

        internal static string ToolPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "IconTool", _ToolName);

        private Dictionary<string, string> _Index;
        private readonly Dictionary<string, ImageSource> _Images = new Dictionary<string, ImageSource>();
        private bool _IsRunning;
        private string _Status = "";

        public static ItemIcons Instance
        {
            get { return _Instance; }
        }

        private Dictionary<string, string> Index
        {
            get
            {
                if (this._Index == null)
                {
                    try
                    {
                        this._Index = JsonConvert.DeserializeObject<Dictionary<string, string>>(
                            File.ReadAllText(Path.Combine(CacheDirectory, _IndexName)));
                    }
                    catch (Exception)
                    {
                    }
                    this._Index = this._Index ?? new Dictionary<string, string>();
                }
                return this._Index;
            }
        }

        public bool HasIcons
        {
            get { return this.Index.Count > 0; }
        }

        /// <summary>Space for the pictures in lists, only if there are any.</summary>
        public Visibility Visibility
        {
            get { return this.HasIcons == true ? Visibility.Visible : Visibility.Collapsed; }
        }

        public bool CanImport
        {
            get { return this._IsRunning == false && File.Exists(ToolPath) == true; }
        }

        /// <summary>The button is only there if the tool is.</summary>
        public Visibility ToolVisibility
        {
            get { return File.Exists(ToolPath) == true ? Visibility.Visible : Visibility.Collapsed; }
        }

        public string Status
        {
            get { return this._Status; }
        }

        /// <summary>The picture of an item, or null.</summary>
        public ImageSource Get(string partitionName)
        {
            string file;
            if (this.Index.TryGetValue(partitionName, out file) == false || file != Path.GetFileName(file))
            {
                return null;
            }

            ImageSource image;
            if (this._Images.TryGetValue(file, out image) == false)
            {
                try
                {
                    var bitmap = new BitmapImage();
                    bitmap.BeginInit();
                    bitmap.CacheOption = BitmapCacheOption.OnLoad;
                    bitmap.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
                    bitmap.UriSource = new Uri(Path.Combine(CacheDirectory, file));
                    bitmap.EndInit();
                    bitmap.Freeze();
                    image = bitmap;
                }
                catch (Exception)
                {
                    image = null;
                }
                this._Images.Add(file, image);
            }
            return image;
        }

        /// <summary>Reads the cache again.</summary>
        public void Reload()
        {
            this._Index = null;
            this._Images.Clear();
            this.Refresh();
            GameItemInfo.Instance.Reload();
        }

        public static string FindGame()
        {
            foreach (var key in new[]
            {
                @"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\BioWare\Mass Effect Andromeda",
                @"HKEY_LOCAL_MACHINE\SOFTWARE\BioWare\Mass Effect Andromeda",
            })
            {
                var path = Registry.GetValue(key, "Install Dir", null) as string;
                if (string.IsNullOrEmpty(path) == false && Directory.Exists(path) == true)
                {
                    return path;
                }
            }
            return null;
        }

        /// <summary>Runs the tool in the background. It only reads the game folder.</summary>
        public void Import(string gameDirectory)
        {
            if (this.CanImport == false)
            {
                return;
            }
            this.SetStatus(true, "Reading pictures, rarity and tech from your game. This takes a minute or two; you can keep working.");
            Task.Factory.StartNew(() => RunTool(gameDirectory))
                .ContinueWith(
                    t =>
                    {
                        this.Reload();
                        this.SetStatus(false, t.IsFaulted == true ? "Your game couldn't be read: " + t.Exception.InnerException.Message : t.Result);
                    },
                    TaskScheduler.FromCurrentSynchronizationContext());
        }

        private static string RunTool(string gameDirectory)
        {
            Directory.CreateDirectory(CacheDirectory);
            var start = new ProcessStartInfo(
                ToolPath,
                string.Format("\"{0}\" \"{1}\"", gameDirectory.TrimEnd('\\'), CacheDirectory.TrimEnd('\\')))
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
            };
            using (var process = Process.Start(start))
            {
                string last = "";
                string line;
                while ((line = process.StandardOutput.ReadLine()) != null)
                {
                    last = line.Trim().Length > 0 ? line.Trim() : last;
                }
                process.WaitForExit();
                return process.ExitCode == 0 ? "Done: " + last : "Your game couldn't be read: " + last;
            }
        }

        private void SetStatus(bool isRunning, string status)
        {
            this._IsRunning = isRunning;
            this._Status = status;
            this.Refresh();
        }
    }
}
