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
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Gibbed.MassEffectAndromeda.FileFormats;
using CustomizationAgent = Gibbed.MassEffectAndromeda.SaveFormats.ComponentContainerAgents.CustomizationAgent;
using Hashing = Gibbed.Frostbite3.Common.Hashing;

namespace Gibbed.MassEffectAndromeda.SaveFormats
{
    /// <summary>
    /// A .meacustom file: one customization slot. Little-endian, 32-byte header:
    ///   0  8 bytes  magic "MEACUSTM"
    ///   8  u16      format version (1)
    ///  10  u16      source platform (1 = PC, 2 = PS4)
    ///  12  u32      source slot number
    ///  16  u16      source save version (22 for game 1.10)
    ///  18  u16      component container version the data is encoded with
    ///  20  u32      data length in bits
    ///  24  u32      CRC32 of the data bytes (seed 0x12345678, as in the saves)
    ///  28  u32      reserved, 0
    ///  32           data: the slot's bitstream, padded with 0 bits to a whole byte
    /// </summary>
    public class CustomizationFile
    {
        public const string Extension = ".meacustom";
        public const ushort FormatVersion = 1;

        private const int _HeaderSize = 32;
        private const uint _CrcSeed = 0x12345678;
        private static readonly byte[] _Magic = Encoding.ASCII.GetBytes("MEACUSTM");

        public enum SourcePlatform : ushort
        {
            PC = 1,
            PS4 = 2,
        }

        public SourcePlatform Platform { get; private set; }
        public uint Slot { get; private set; }
        public ushort SaveVersion { get; private set; }
        public ushort ContainerVersion { get; private set; }
        public int DataBitLength { get; private set; }
        public byte[] Data { get; private set; }

        /// <summary>The parsed slot. Always valid: Parse refuses the file otherwise.</summary>
        public CustomizationAgent.ComponentContainer Container { get; private set; }

        private CustomizationFile()
        {
        }

        public string Describe()
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "Format version: {0}\nSource platform: {1}\nSource slot: {2}\nSave version: {3}\nComponents: {4} ({5} bytes)",
                FormatVersion,
                this.Platform,
                this.Slot,
                this.SaveVersion,
                this.Container.Components.Count,
                this.Data.Length);
        }

        /// <summary>Returns the slot, or null if the save doesn't have it.</summary>
        public static CustomizationAgent.ComponentContainer GetSlot(SaveData data, uint slot)
        {
            var agent = data.GetComponentContainerAgent<CustomizationAgent>();
            CustomizationAgent.ComponentContainer container;
            return agent != null && agent.ComponentContainers.TryGetValue(slot, out container) == true
                       ? container
                       : null;
        }

        public static byte[] EncodeSlot(CustomizationAgent.ComponentContainer container, out int bitLength)
        {
            var writer = new BitWriter(0x1000);
            CustomizationAgent.WriteContainer(writer, container);
            bitLength = writer.Position;
            return writer.GetBytes();
        }

        /// <summary>Builds the .meacustom bytes for a slot, and checks that they read back.</summary>
        public static byte[] Export(SaveFile save, uint slot)
        {
            var container = GetSlot(save.Data, slot);
            if (container == null)
            {
                throw MissingSlot(slot);
            }

            int bitLength;
            var data = EncodeSlot(container, out bitLength);

            byte[] bytes;
            using (var output = new MemoryStream())
            using (var writer = new BinaryWriter(output))
            {
                writer.Write(_Magic);
                writer.Write(FormatVersion);
                writer.Write((ushort)(save.IsPs4 == true ? SourcePlatform.PS4 : SourcePlatform.PC));
                writer.Write(slot);
                writer.Write(save.Data.SaveVersion);
                writer.Write(CustomizationAgent.ContainerWriteVersion);
                writer.Write((uint)bitLength);
                writer.Write(Hashing.CRC32.Compute(data, 0, data.Length, _CrcSeed));
                writer.Write(0u);
                writer.Write(data);
                writer.Flush();
                bytes = output.ToArray();
            }

            Parse(bytes);
            return bytes;
        }

        /// <summary>Reads and fully validates a .meacustom file.</summary>
        public static CustomizationFile Parse(byte[] bytes)
        {
            if (bytes.Length < _HeaderSize || bytes.Take(_Magic.Length).SequenceEqual(_Magic) == false)
            {
                throw new SaveFormatException("this is not a .meacustom file");
            }

            var formatVersion = BitConverter.ToUInt16(bytes, 8);
            if (formatVersion != FormatVersion)
            {
                throw new SaveFormatException("unsupported .meacustom format version " + formatVersion);
            }

            var file = new CustomizationFile();
            file.Platform = (SourcePlatform)BitConverter.ToUInt16(bytes, 10);
            file.Slot = BitConverter.ToUInt32(bytes, 12);
            file.SaveVersion = BitConverter.ToUInt16(bytes, 16);
            file.ContainerVersion = BitConverter.ToUInt16(bytes, 18);
            var bitLength = BitConverter.ToUInt32(bytes, 20);
            var crc = BitConverter.ToUInt32(bytes, 24);

            if (Enum.IsDefined(typeof(SourcePlatform), file.Platform) == false)
            {
                throw new SaveFormatException("unknown source platform in .meacustom file");
            }

            if (file.SaveVersion < 20 || file.SaveVersion > SaveData.CurrentSaveVersion)
            {
                throw new SaveFormatException("unsupported save version " + file.SaveVersion);
            }

            if (file.ContainerVersion != CustomizationAgent.ContainerWriteVersion)
            {
                throw new SaveFormatException("unsupported component version " + file.ContainerVersion);
            }

            var dataLength = bytes.Length - _HeaderSize;
            if (((long)bitLength + 7) / 8 != dataLength)
            {
                throw new SaveCorruptionException("the .meacustom file is cut short or has the wrong length");
            }

            file.DataBitLength = (int)bitLength;
            file.Data = new byte[dataLength];
            Array.Copy(bytes, _HeaderSize, file.Data, 0, dataLength);

            if (Hashing.CRC32.Compute(file.Data, 0, dataLength, _CrcSeed) != crc)
            {
                throw new SaveCorruptionException("the .meacustom file is corrupt (CRC mismatch)");
            }

            try
            {
                var reader = new BitReader(file.Data);
                file.Container = CustomizationAgent.ReadContainer(reader, file.ContainerVersion);
                if (reader.Position != file.DataBitLength || reader.FrameCount != 0)
                {
                    throw new SaveFormatException("not all of the data was read");
                }
            }
            catch (Exception e)
            {
                throw new SaveCorruptionException("the customization data doesn't parse: " + e.Message);
            }

            if (file.Container.Components.Count == 0)
            {
                throw new SaveFormatException("the .meacustom file has no customization components");
            }

            if (Matches(file.Container, file.Data, file.DataBitLength) == false)
            {
                throw new SaveCorruptionException("the customization data doesn't re-encode to the same bytes");
            }

            return file;
        }

        /// <summary>
        /// Replaces a whole slot, then writes the save to memory, reads it back and checks the slot.
        /// If anything fails, the old slot is put back and the exception is thrown on.
        /// </summary>
        public static void ReplaceSlot(SaveFile save, uint slot, CustomizationAgent.ComponentContainer container)
        {
            if (container == null)
            {
                throw new ArgumentNullException("container");
            }

            var oldContainer = GetSlot(save.Data, slot);
            if (oldContainer == null)
            {
                throw MissingSlot(slot);
            }

            var containers = save.Data.GetComponentContainerAgent<CustomizationAgent>().ComponentContainers;
            var verified = false;
            try
            {
                containers[slot] = container;

                int bitLength;
                var expected = EncodeSlot(container, out bitLength);

                SaveFile check;
                using (var stream = new MemoryStream())
                {
                    save.Serialize(stream);
                    stream.Position = 0;
                    check = SaveFile.Read(stream);
                }

                var actual = GetSlot(check.Data, slot);
                if (actual == null || Matches(actual, expected, bitLength) == false)
                {
                    throw new SaveCorruptionException("the slot was different after re-reading it");
                }
                verified = true;
            }
            finally
            {
                if (verified == false)
                {
                    containers[slot] = oldContainer;
                }
            }
        }

        private static bool Matches(CustomizationAgent.ComponentContainer container, byte[] data, int bitLength)
        {
            int otherBitLength;
            var otherData = EncodeSlot(container, out otherBitLength);
            return otherBitLength == bitLength && otherData.SequenceEqual(data);
        }

        private static SaveFormatException MissingSlot(uint slot)
        {
            return new SaveFormatException(string.Format("slot {0} customization data is missing from this save", slot));
        }
    }
}