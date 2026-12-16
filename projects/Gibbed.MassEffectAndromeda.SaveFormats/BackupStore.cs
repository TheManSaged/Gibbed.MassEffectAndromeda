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
using System.Security.Cryptography;
using Newtonsoft.Json;

namespace Gibbed.MassEffectAndromeda.SaveFormats
{
    /// <summary>
    /// Copies of save and settings files in one folder. Each backup is the plain file plus a small ".info"
    /// file that says where it came from, so a backup also works without the editor. Nothing is ever deleted.
    /// </summary>
    public class BackupStore
    {
        private const string _InfoExtension = ".info";

        [JsonObject(MemberSerialization.OptIn)]
        public class Backup
        {
            /// <summary>Full path of the copy. Not stored, so the folder can be moved.</summary>
            public string FilePath { get; internal set; }

            [JsonProperty("original_path")]
            public string OriginalPath { get; internal set; }

            [JsonProperty("time")]
            public DateTime Time { get; internal set; }

            [JsonProperty("reason")]
            public string Reason { get; internal set; }

            [JsonProperty("description")]
            public string Description { get; internal set; }

            [JsonProperty("size")]
            public long Size { get; internal set; }

            [JsonProperty("sha256")]
            public string Hash { get; internal set; }

            public string FileName
            {
                get { return Path.GetFileName(this.OriginalPath); }
            }
        }

        private readonly string _Directory;

        public BackupStore(string directory)
        {
            this._Directory = Path.GetFullPath(directory);
        }

        public string Directory
        {
            get { return this._Directory; }
        }

        /// <summary>
        /// Stores a copy and checks it. If the newest backup of this file already has the same content, that one
        /// is returned instead.
        /// </summary>
        public Backup Create(string originalPath, byte[] bytes, string reason, string description)
        {
            originalPath = Path.GetFullPath(originalPath);
            var hash = GetHash(bytes);

            var newest = this.GetBackups().FirstOrDefault(
                b => string.Equals(b.OriginalPath, originalPath, StringComparison.OrdinalIgnoreCase));
            if (newest != null && newest.Hash == hash && this.IsIntact(newest) == true)
            {
                return newest;
            }

            System.IO.Directory.CreateDirectory(this._Directory);
            var now = DateTime.Now;
            var baseName = now.ToString("yyyy-MM-dd_HH-mm-ss-fff", CultureInfo.InvariantCulture) + "_" +
                           Path.GetFileName(originalPath);
            var path = Path.Combine(this._Directory, baseName);
            for (int i = 2; File.Exists(path) == true || File.Exists(path + _InfoExtension) == true; i++)
            {
                path = Path.Combine(this._Directory, baseName + "_" + i.ToString(CultureInfo.InvariantCulture));
            }

            using (var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write))
            {
                output.Write(bytes, 0, bytes.Length);
            }
            if (File.ReadAllBytes(path).SequenceEqual(bytes) == false)
            {
                throw new IOException("the backup doesn't match the original");
            }

            var backup = new Backup()
            {
                FilePath = path,
                OriginalPath = originalPath,
                Time = now,
                Reason = reason,
                Description = description,
                Size = bytes.Length,
                Hash = hash,
            };
            File.WriteAllText(path + _InfoExtension, JsonConvert.SerializeObject(backup, Formatting.Indented));
            return backup;
        }

        /// <summary>All backups, newest first. Files without readable information are left out.</summary>
        public List<Backup> GetBackups()
        {
            var backups = new List<Backup>();
            if (System.IO.Directory.Exists(this._Directory) == false)
            {
                return backups;
            }

            foreach (var infoPath in System.IO.Directory.GetFiles(this._Directory, "*" + _InfoExtension))
            {
                try
                {
                    var backup = JsonConvert.DeserializeObject<Backup>(File.ReadAllText(infoPath));
                    var path = infoPath.Substring(0, infoPath.Length - _InfoExtension.Length);
                    if (backup == null || string.IsNullOrEmpty(backup.OriginalPath) == true || File.Exists(path) == false)
                    {
                        continue;
                    }
                    backup.FilePath = path;
                    backups.Add(backup);
                }
                catch (JsonException)
                {
                }
            }
            return backups.OrderByDescending(b => b.Time).ThenByDescending(b => b.FilePath, StringComparer.Ordinal).ToList();
        }

        private bool IsIntact(Backup backup)
        {
            return File.Exists(backup.FilePath) == true && GetHash(File.ReadAllBytes(backup.FilePath)) == backup.Hash;
        }

        /// <summary>The backed-up content. Throws if the copy was changed or damaged.</summary>
        public byte[] Read(Backup backup)
        {
            var bytes = File.ReadAllBytes(backup.FilePath);
            if (GetHash(bytes) != backup.Hash)
            {
                throw new IOException("this backup was changed or damaged");
            }
            return bytes;
        }

        /// <summary>
        /// Writes a file safely: an existing file is backed up first, and the result is read back. If that fails,
        /// the old content is put back. Returns the backup of the old file, or null if there was none.
        /// </summary>
        public Backup Write(string path, byte[] bytes, string reason, string description)
        {
            var old = File.Exists(path) == true ? File.ReadAllBytes(path) : null;
            var backup = old == null ? null : this.Create(path, old, reason, description);
            try
            {
                File.WriteAllBytes(path, bytes);
                if (File.ReadAllBytes(path).SequenceEqual(bytes) == false)
                {
                    throw new IOException("the written file doesn't match");
                }
            }
            catch (Exception)
            {
                if (old != null && File.ReadAllBytes(path).SequenceEqual(old) == false)
                {
                    File.WriteAllBytes(path, old);
                }
                throw;
            }
            return backup;
        }

        private static string GetHash(byte[] bytes)
        {
            using (var algorithm = SHA256.Create())
            {
                return BitConverter.ToString(algorithm.ComputeHash(bytes)).Replace("-", "");
            }
        }
    }
}
