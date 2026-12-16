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
using System.IO;
using System.Linq;
using System.Text;
using Gibbed.MassEffectAndromeda.FileFormats;
using Gibbed.MassEffectAndromeda.SaveFormats.CustomizedParameters;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using CustomizationAgent = Gibbed.MassEffectAndromeda.SaveFormats.ComponentContainerAgents.CustomizationAgent;

namespace Gibbed.MassEffectAndromeda.SaveFormats
{
    /// <summary>
    /// One whole customization slot as JSON, with the JSON names the classes already have. Every component carries
    /// the game's name for its type. .NET type names are never written or accepted, so a shared file can't make the
    /// editor create other objects. Nothing in the file identifies the save it came from.
    /// </summary>
    public class CustomizationJson
    {
        public const string Extension = ".json";
        public const string FormatName = "mea-customization";

        private const int _Version = 1;
        private const int _MaximumLength = 64 * 1024 * 1024;

        // The game always stores a bone with this length.
        private const int _BoneLength = 12;

        private static readonly string[] _Parts = { "format", "version", "slot", "unknown1", "unknown2", "components" };

        private static readonly Dictionary<string, Type> _Types =
            typeof(CustomizedParameter).Assembly.GetTypes()
                                       .SelectMany(t => t.GetCustomAttributes(typeof(CustomizedParameterAttribute), false)
                                                         .Cast<CustomizedParameterAttribute>()
                                                         .Select(a => new KeyValuePair<string, Type>(a.Name, t)))
                                       .ToDictionary(kv => kv.Key, kv => kv.Value);

        public uint Slot { get; private set; }
        public CustomizationAgent.ComponentContainer Container { get; private set; }

        private CustomizationJson()
        {
        }

        private static JsonSerializer CreateSerializer()
        {
            return new JsonSerializer()
            {
                TypeNameHandling = TypeNameHandling.None,
                MetadataPropertyHandling = MetadataPropertyHandling.Ignore,
                MissingMemberHandling = MissingMemberHandling.Error,
            };
        }

        public static byte[] Export(SaveFile save, uint slot)
        {
            var container = CustomizationFile.GetSlot(save.Data, slot);
            if (container == null)
            {
                throw new SaveFormatException(string.Format("slot {0} customization data is missing from this save", slot));
            }

            var serializer = CreateSerializer();
            var components = new JArray();
            foreach (var component in container.Components)
            {
                var json = new JObject();
                json["component"] = component.ComponentName;
                json.Merge(JObject.FromObject(component, serializer));
                components.Add(json);
            }
            var root = new JObject();
            root["format"] = FormatName;
            root["version"] = _Version;
            root["slot"] = slot;
            root["unknown1"] = container.Unknown1;
            root["unknown2"] = container.Unknown2;
            root["components"] = components;

            var bytes = new UTF8Encoding(false).GetBytes(root.ToString(Formatting.None));
            if (IsSame(Parse(bytes).Container, container) == false)
            {
                throw new SaveFormatException("the exported file didn't read back the same");
            }
            return bytes;
        }

        public static CustomizationJson Parse(byte[] bytes)
        {
            if (bytes.Length > _MaximumLength)
            {
                throw new SaveFormatException("the file is too big for a face file");
            }

            try
            {
                return ParseRoot(ReadRoot(bytes));
            }
            catch (SaveFormatException)
            {
                throw;
            }
            catch (Exception e)
            {
                throw new SaveFormatException("this isn't a face file, or it is damaged: " + e.Message);
            }
        }

        private static JObject ReadRoot(byte[] bytes)
        {
            using (var textReader = new StreamReader(new MemoryStream(bytes, false), new UTF8Encoding(false, true)))
            using (var reader = new JsonTextReader(textReader) { MaxDepth = 16, DateParseHandling = DateParseHandling.None })
            {
                var root = JObject.Load(reader);
                if (reader.Read() == true)
                {
                    throw new SaveFormatException("there is something after the end of the data");
                }
                return root;
            }
        }

        private static CustomizationJson ParseRoot(JObject root)
        {
            if ((string)root["format"] != FormatName)
            {
                throw new SaveFormatException("this isn't a face file");
            }
            if ((int)root["version"] != _Version)
            {
                throw new SaveFormatException("this file was made by a newer version of the editor");
            }
            if (root.Properties().Any(p => _Parts.Contains(p.Name) == false) == true ||
                _Parts.Any(n => root[n] == null) == true)
            {
                throw new SaveFormatException("the file has missing or unknown parts");
            }

            var result = new CustomizationJson()
            {
                Slot = (uint)root["slot"],
                Container = new CustomizationAgent.ComponentContainer()
                {
                    Unknown1 = (bool)root["unknown1"],
                    Unknown2 = (string)root["unknown2"],
                },
            };
            var serializer = CreateSerializer();
            foreach (var token in (JArray)root["components"])
            {
                result.Container.Components.Add(ParseComponent((JObject)token, serializer));
            }
            if (result.Container.Components.Count == 0)
            {
                throw new SaveFormatException("the file has no customization components");
            }

            // It must survive being written the way the game stores it.
            int bitLength;
            var data = CustomizationFile.EncodeSlot(result.Container, out bitLength);
            var check = new BitReader(data);
            var copy = CustomizationAgent.ReadContainer(check, CustomizationAgent.ContainerWriteVersion);
            if (check.Position != bitLength || IsSame(copy, result.Container) == false)
            {
                throw new SaveFormatException("the data can't be stored in a save");
            }
            return result;
        }

        private static ICustomizedParameter ParseComponent(JObject json, JsonSerializer serializer)
        {
            var name = (string)json["component"];
            Type type;
            if (name == null || _Types.TryGetValue(name, out type) == false)
            {
                throw new SaveFormatException("unknown component \"" + name + "\"");
            }
            json = (JObject)json.DeepClone();
            json.Remove("component");

            var component = (ICustomizedParameter)Activator.CreateInstance(type);
            if (JObject.FromObject(component, serializer).Properties().Any(p => json[p.Name] == null) == true)
            {
                throw new SaveFormatException("a value is missing in \"" + name + "\"");
            }
            using (var reader = json.CreateReader())
            {
                serializer.Populate(reader, component);
            }

            var head = component as CustomizedHeadMorphParameter;
            if (head != null && head.Bones.Any(b => b == null || b.Length != _BoneLength) == true)
            {
                throw new SaveFormatException("the head data has the wrong length");
            }
            return component;
        }

        private static bool IsSame(CustomizationAgent.ComponentContainer a, CustomizationAgent.ComponentContainer b)
        {
            int lengthA, lengthB;
            var bytesA = CustomizationFile.EncodeSlot(a, out lengthA);
            var bytesB = CustomizationFile.EncodeSlot(b, out lengthB);
            return lengthA == lengthB && bytesA.SequenceEqual(bytesB);
        }
    }
}
