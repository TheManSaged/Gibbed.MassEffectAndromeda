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
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using Gibbed.Frostbite3.Dynamic;
using Gibbed.Frostbite3.ResourceFormats;
using Gibbed.Frostbite3.Unbundling;
using Newtonsoft.Json;
using Superbundle = Gibbed.Frostbite3.VfsFormats.Superbundle;

namespace Gibbed.MassEffectAndromeda.DumpItemIcons
{
    /// <summary>
    /// Makes small pictures of the item icons from the user's own game, for the save editor. The game folder is only
    /// read. The pictures belong to the game: they stay in a local cache, and must never be shared or bundled.
    /// </summary>
    public class Program
    {
        private const int _TextureType = 0x6BDE20BA; // DJB hash of "texture"
        private const int _IconSize = 96;
        private const string _IndexName = "icons.json";
        private const string _InfoName = "iteminfo.json";

        // One of these is needed for nearly every research project, and says where the technology comes from.
        private static readonly Dictionary<string, string> _Techs = new Dictionary<string, string>()
        {
            { "game/items/research/materials/faction/rm_milkyway_01", "Milky Way" },
            { "game/items/research/materials/faction/rm_angara_01", "Heleus" },
            { "game/items/research/materials/faction/rm_kett_01", "Heleus" },
            { "game/items/research/materials/faction/rm_remnant_01", "Remnant" },
        };

        private class ItemInfo
        {
            [JsonProperty("rarity")]
            public int Rarity;

            [JsonProperty("tech", NullValueHandling = NullValueHandling.Ignore)]
            public SortedSet<string> Tech;
        }

        public static int Main(string[] args)
        {
            if (args.Length != 2)
            {
                Console.WriteLine("Usage: {0} game_dir output_dir", AppDomain.CurrentDomain.FriendlyName);
                Console.WriteLine();
                Console.WriteLine("Reads the icons, rarity and tech type of the items from the game, and writes small PNG files,");
                Console.WriteLine(_IndexName + " and " + _InfoName + ".");
                Console.WriteLine("The output directory must exist, and can't be inside the game directory.");
                return 1;
            }

            string error;
            var indexPath = OutputPathGuard.Check(args[0], Path.Combine(args[1], _IndexName), out error);
            var infoPath = OutputPathGuard.Check(args[0], Path.Combine(args[1], _InfoName), out error) == null ? null : _InfoName;
            if (indexPath == null || infoPath == null)
            {
                Console.WriteLine("Refusing to run: {0}", error);
                return 1;
            }

            try
            {
                return Run(args[0], indexPath);
            }
            catch (Exception e)
            {
                Console.WriteLine("Failed: {0}", e.Message);
                return 2;
            }
        }

        private static int Run(string gamePath, string indexPath)
        {
            var dataManager = DataManager.Initialize(gamePath, false);
            if (dataManager == null)
            {
                Console.WriteLine("This isn't a Mass Effect: Andromeda folder.");
                return 1;
            }

            using (dataManager)
            {
                var partitions = new Dictionary<string, Superbundle.EbxInfo>();
                var textures = new Dictionary<string, Superbundle.ResourceInfo>();
                foreach (var name in dataManager.Superbundles.ToList())
                {
                    var superbundle = dataManager.MountSuperbundle(name);
                    if (superbundle == null || superbundle.Bundles == null)
                    {
                        continue;
                    }
                    foreach (var bundle in superbundle.Bundles)
                    {
                        foreach (var info in bundle.Ebx ?? Enumerable.Empty<Superbundle.EbxInfo>())
                        {
                            if (partitions.ContainsKey(info.Name) == false)
                            {
                                partitions.Add(info.Name, info);
                            }
                        }
                        foreach (var info in bundle.Resources ?? Enumerable.Empty<Superbundle.ResourceInfo>())
                        {
                            if (info.ResourceType == _TextureType && textures.ContainsKey(info.Name) == false)
                            {
                                textures.Add(info.Name, info);
                            }
                        }
                    }
                }

                // Items refer to a texture by the GUID of its partition, which has the same name as the texture.
                var names = new Dictionary<Guid, string>();
                foreach (var name in textures.Keys.Where(n => n.Contains("/ui/") == true && partitions.ContainsKey(n) == true))
                {
                    names[Load(dataManager, partitions[name]).Guid] = name;
                }

                var directory = Path.GetDirectoryName(indexPath);
                var files = new Dictionary<string, string>(); // texture -> file, or null if it can't be used
                var index = new SortedDictionary<string, string>(StringComparer.Ordinal);
                var items = new SortedDictionary<string, ItemInfo>(StringComparer.Ordinal);
                var itemNames = new Dictionary<Guid, string>();
                var projects = new List<KeyValuePair<Guid, List<Guid>>>(); // the item it makes, and its materials
                foreach (var item in GameInfo.InfoManager.Items.Items.Select(kv => kv.Key))
                {
                    Superbundle.EbxInfo info;
                    string texture;
                    if (partitions.TryGetValue(item, out info) == false)
                    {
                        continue;
                    }
                    var partition = Load(dataManager, info);
                    itemNames[partition.Guid] = item;
                    items[item] = new ItemInfo() { Rarity = GetRarity(partition) };
                    ReadProject(partition, projects);
                    if (names.TryGetValue(GetTexture(partition), out texture) == false)
                    {
                        continue;
                    }

                    string file;
                    if (files.TryGetValue(texture, out file) == false)
                    {
                        file = string.Format("{0:D4}.png", files.Count + 1);
                        if (WriteIcon(dataManager, textures[texture], Path.Combine(directory, file)) == false)
                        {
                            file = null;
                        }
                        files.Add(texture, file);
                    }
                    if (file != null)
                    {
                        index[item] = file;
                    }
                }

                foreach (var project in projects)
                {
                    string item;
                    if (itemNames.TryGetValue(project.Key, out item) == false)
                    {
                        continue;
                    }
                    foreach (var material in project.Value.Where(itemNames.ContainsKey).Select(m => itemNames[m]).Where(_Techs.ContainsKey))
                    {
                        items[item].Tech = items[item].Tech ?? new SortedSet<string>(StringComparer.Ordinal);
                        items[item].Tech.Add(_Techs[material]);
                    }
                }

                if (index.Count == 0)
                {
                    Console.WriteLine("No icons were found.");
                    return 1;
                }
                File.WriteAllText(indexPath, JsonConvert.SerializeObject(index, Formatting.Indented), new UTF8Encoding(false));
                File.WriteAllText(Path.Combine(directory, _InfoName),
                                  JsonConvert.SerializeObject(items, Formatting.Indented),
                                  new UTF8Encoding(false));
                Console.WriteLine("{0} icons for {1} items, rarity for {2}, tech type for {3}.",
                                  files.Values.Count(f => f != null),
                                  index.Count,
                                  items.Values.Count(i => i.Rarity >= 0),
                                  items.Values.Count(i => i.Tech != null));
                return 0;
            }
        }

        private static PartitionFile Load(DataManager dataManager, Superbundle.EbxInfo info)
        {
            var partition = new PartitionFile();
            using (var data = new MemoryStream())
            {
                dataManager.LoadData(info, data);
                data.Position = 0;
                partition.Deserialize(data);
            }
            return partition;
        }

        /// <summary>0 = common, 1 = uncommon, 2 = rare, 3 = ultra rare, 5 = neutral, 6 = special. -1 if there is none.</summary>
        private static int GetRarity(PartitionFile partition)
        {
            using (var reader = new PartitionReader(partition))
            {
                var item = reader.GetObjects().First();
                return item.HasMember("UIRarity") == true ? Convert.ToInt32((object)item.UIRarity) : -1;
            }
        }

        private static void ReadProject(PartitionFile partition, List<KeyValuePair<Guid, List<Guid>>> projects)
        {
            using (var reader = new PartitionReader(partition))
            {
                var project = reader.GetObjects().First();
                if (project.HasMember("CraftedItem") == false || (object)project.CraftedItem == null ||
                    (object)project.ResearchMaterials == null)
                {
                    return;
                }
                var materials = new List<Guid>();
                foreach (var material in project.ResearchMaterials)
                {
                    if ((object)material.ResearchMaterial != null)
                    {
                        materials.Add(material.ResearchMaterial.PartitionId);
                    }
                }
                projects.Add(new KeyValuePair<Guid, List<Guid>>((Guid)project.CraftedItem.PartitionId, materials));
            }
        }

        /// <summary>The item's own picture, or the one for its type.</summary>
        private static Guid GetTexture(PartitionFile partition)
        {
            using (var reader = new PartitionReader(partition))
            {
                var item = reader.GetObjects().First();
                foreach (var name in new[] { "DisplayTexture", "UITypeIcon" })
                {
                    object reference = item.HasMember(name) == false
                                           ? null
                                           : name == "DisplayTexture" ? (object)item.DisplayTexture : (object)item.UITypeIcon;
                    if (reference != null)
                    {
                        return ((dynamic)reference).PartitionId;
                    }
                }
            }
            return Guid.Empty;
        }

        private static bool WriteIcon(DataManager dataManager, Superbundle.ResourceInfo info, string path)
        {
            TextureHeader header;
            using (var data = new MemoryStream())
            {
                dataManager.LoadData(info, data);
                data.Position = 0;
                header = TextureHeader.Read(data);
            }
            if (header.Type != TextureType._2d || header.FirstMipIndex != 0 ||
                (header.Format != TextureFormat.BC3_UNORM && header.Format != TextureFormat.BC3_SRGB))
            {
                Console.WriteLine("Skipped a texture with another format: {0}", header.Format);
                return false;
            }

            Frostbite3.Common.SHA1Hash chunkId;
            long size;
            byte[] blocks;
            if (dataManager.GetChunkId(header.DataChunkId, out chunkId, out size) == false)
            {
                return false;
            }
            using (var data = new MemoryStream())
            {
                if (dataManager.LoadChunk(chunkId, size, header.TotalSize, data) == false)
                {
                    return false;
                }
                blocks = data.ToArray();
            }

            var pixels = DecodeBC3(blocks, header.Width, header.Height);
            using (var source = new Bitmap(header.Width, header.Height, PixelFormat.Format32bppArgb))
            {
                var area = new Rectangle(0, 0, source.Width, source.Height);
                var bits = source.LockBits(area, ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
                Marshal.Copy(pixels, 0, bits.Scan0, pixels.Length);
                source.UnlockBits(bits);

                var scale = Math.Min(1.0, (double)_IconSize / Math.Max(source.Width, source.Height));
                using (var icon = new Bitmap(Math.Max(1, (int)(source.Width * scale)),
                                             Math.Max(1, (int)(source.Height * scale)),
                                             PixelFormat.Format32bppArgb))
                {
                    using (var graphics = Graphics.FromImage(icon))
                    {
                        graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        graphics.DrawImage(source, new Rectangle(0, 0, icon.Width, icon.Height), area, GraphicsUnit.Pixel);
                    }
                    icon.Save(path, ImageFormat.Png);
                }
            }
            return true;
        }

        /// <summary>BC3 (DXT5): 4x4 blocks of 16 bytes, alpha then color. Returns BGRA pixels of the largest image.</summary>
        private static byte[] DecodeBC3(byte[] blocks, int width, int height)
        {
            var pixels = new byte[width * height * 4];
            var alpha = new int[8];
            var colors = new int[4, 3];
            int offset = 0;
            for (int blockY = 0; blockY < height; blockY += 4)
            {
                for (int blockX = 0; blockX < width; blockX += 4, offset += 16)
                {
                    alpha[0] = blocks[offset];
                    alpha[1] = blocks[offset + 1];
                    for (int i = 2; i < 8; i++)
                    {
                        alpha[i] = alpha[0] > alpha[1]
                                       ? ((8 - i) * alpha[0] + (i - 1) * alpha[1]) / 7
                                       : i < 6 ? ((6 - i) * alpha[0] + (i - 1) * alpha[1]) / 5 : i == 6 ? 0 : 255;
                    }
                    var alphaBits = BitConverter.ToUInt64(blocks, offset) >> 16;

                    for (int i = 0; i < 2; i++)
                    {
                        int color = BitConverter.ToUInt16(blocks, offset + 8 + i * 2);
                        colors[i, 0] = (color & 31) * 255 / 31;
                        colors[i, 1] = ((color >> 5) & 63) * 255 / 63;
                        colors[i, 2] = (color >> 11) * 255 / 31;
                    }
                    for (int c = 0; c < 3; c++)
                    {
                        colors[2, c] = (2 * colors[0, c] + colors[1, c]) / 3;
                        colors[3, c] = (colors[0, c] + 2 * colors[1, c]) / 3;
                    }
                    var colorBits = BitConverter.ToUInt32(blocks, offset + 12);

                    for (int i = 0; i < 16; i++)
                    {
                        int x = blockX + i % 4, y = blockY + i / 4;
                        if (x >= width || y >= height)
                        {
                            continue;
                        }
                        var target = (y * width + x) * 4;
                        var color = (int)((colorBits >> (i * 2)) & 3);
                        for (int c = 0; c < 3; c++)
                        {
                            pixels[target + c] = (byte)colors[color, c];
                        }
                        pixels[target + 3] = (byte)alpha[(int)((alphaBits >> (i * 3)) & 7)];
                    }
                }
            }
            return pixels;
        }
    }
}
