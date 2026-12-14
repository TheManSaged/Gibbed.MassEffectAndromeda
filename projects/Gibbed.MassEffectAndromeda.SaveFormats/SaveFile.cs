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

using System;
using System.Collections.Generic;
using System.IO;
using Gibbed.IO;
using Gibbed.MassEffectAndromeda.FileFormats;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Hashing = Gibbed.Frostbite3.Common.Hashing;

namespace Gibbed.MassEffectAndromeda.SaveFormats
{
    [JsonObject(MemberSerialization.OptIn)]
    public class SaveFile
    {
        public const ulong Signature = 0x534B4E5548434246; // 'FBCHUNKS'

        #region Fields
        private Endian _Endian;
        private readonly SaveMetaHeader _MetaHeader;
        private readonly SaveData _Data;
        #endregion

        public SaveFile()
        {
            this._Endian = Endian.Little;
            this._MetaHeader = new SaveMetaHeader();
            this._Data = new SaveData();
        }

        #region Properties
        [JsonProperty("endian")]
        [JsonConverter(typeof(StringEnumConverter))]
        public Endian Endian
        {
            get { return this._Endian; }
            set { this._Endian = value; }
        }

        [JsonProperty("meta_header")]
        public SaveMetaHeader MetaHeader
        {
            get { return this._MetaHeader; }
        }

        [JsonProperty("data")]
        public SaveData Data
        {
            get { return this._Data; }
        }
        #endregion

        // MODIFIED: PS4 support (not part of Gibbed's original).
        // Container layout of a decrypted PS4 DATA file (Save Wizard export):
        // [u32 length][12-byte id][payload] x3, then zero padding to EOF.
        // chunk 0 = metadata payload, chunk 1 = 1 byte (kept), chunk 2 = data payload.
        // Payloads are identical to the PC ones: [u32 CRC32(seed 0x12345678)][body].
        private Ps4Container _Ps4Template;

        public Ps4Container Ps4Template
        {
            get { return this._Ps4Template; }
        }

        public bool IsPs4
        {
            get { return this._Ps4Template != null; }
        }

        public class Ps4Container
        {
            public byte[][] ChunkIds = new byte[3][];
            public byte[] MiddlePayload;
            public byte[] Tail;
            public byte[] MetaPayload;
            public byte[] DataPayload;
        }

        private static readonly byte[] _FbHeader = { 0x46, 0x42, 0x48, 0x45, 0x41, 0x44, 0x45, 0x52 }; // "FBHEADER"
        private static readonly byte[] _FbSave = { 0x46, 0x42, 0x00, 0x53, 0x41, 0x56, 0x45, 0x0A }; // "FB\0SAVE\n"

        private static bool Matches(byte[] buffer, int offset, byte[] pattern)
        {
            if (offset < 0 || offset + pattern.Length > buffer.Length)
            {
                return false;
            }
            for (int i = 0; i < pattern.Length; i++)
            {
                if (buffer[offset + i] != pattern[i])
                {
                    return false;
                }
            }
            return true;
        }

        private static uint ReadU32LE(byte[] b, int o)
        {
            return (uint)(b[o] | (b[o + 1] << 8) | (b[o + 2] << 16) | (b[o + 3] << 24));
        }

        private static void WriteU32LE(Stream s, uint v)
        {
            s.WriteByte((byte)v);
            s.WriteByte((byte)(v >> 8));
            s.WriteByte((byte)(v >> 16));
            s.WriteByte((byte)(v >> 24));
        }

        private static bool PayloadCrcValid(byte[] payload)
        {
            if (payload.Length < 4)
            {
                return false;
            }
            var provided = ReadU32LE(payload, 0);
            var computed = Hashing.CRC32.Compute(payload, 4, payload.Length - 4, 0x12345678);
            return provided == computed;
        }

        /// <summary>Quick check: u32 length, 12-byte id, then u32 CRC and "FBHEADER" at offset 20.</summary>
        public static bool LooksLikePs4(byte[] bytes)
        {
            return bytes.Length >= 28 && Matches(bytes, 20, _FbHeader);
        }

        /// <summary>Parses and validates a decrypted PS4 DATA container (both CRCs checked).</summary>
        public static Ps4Container ParsePs4(byte[] d)
        {
            var payloads = new List<byte[]>();
            var ids = new List<byte[]>();
            int p = 0;
            while (p + 16 <= d.Length && payloads.Count < 3)
            {
                var n = ReadU32LE(d, p);
                if (n == 0 || (long)p + 16 + n > d.Length)
                {
                    break;
                }
                var id = new byte[12];
                Array.Copy(d, p + 4, id, 0, 12);
                var pay = new byte[n];
                Array.Copy(d, p + 16, pay, 0, (int)n);
                ids.Add(id);
                payloads.Add(pay);
                p += 16 + (int)n;
            }

            if (payloads.Count != 3)
            {
                throw new SaveFormatException(
                    string.Format("unexpected PS4 layout: {0} chunks (expected 3)", payloads.Count));
            }

            if (Matches(payloads[0], 4, _FbHeader) == false || Matches(payloads[2], 4, _FbSave) == false)
            {
                throw new SaveFormatException("PS4 chunks do not contain FBHEADER / FB\\0SAVE as expected");
            }

            if (PayloadCrcValid(payloads[0]) == false)
            {
                throw new SaveCorruptionException("PS4 save metadata CRC invalid -- corrupt or still encrypted?");
            }

            if (PayloadCrcValid(payloads[2]) == false)
            {
                throw new SaveCorruptionException("PS4 save data CRC invalid -- corrupt or still encrypted?");
            }

            var tail = new byte[d.Length - p];
            Array.Copy(d, p, tail, 0, tail.Length);

            var c = new Ps4Container();
            c.ChunkIds[0] = ids[0];
            c.ChunkIds[1] = ids[1];
            c.ChunkIds[2] = ids[2];
            c.MetaPayload = payloads[0];
            c.MiddlePayload = payloads[1];
            c.DataPayload = payloads[2];
            c.Tail = tail;
            return c;
        }

        /// <summary>Builds a PS4 container from a template and new metadata/data payloads.</summary>
        public static byte[] BuildPs4(Ps4Container template, byte[] metaPayload, byte[] dataPayload)
        {
            using (var output = new MemoryStream())
            {
                var pays = new[] { metaPayload, template.MiddlePayload, dataPayload };
                for (int i = 0; i < 3; i++)
                {
                    WriteU32LE(output, (uint)pays[i].Length);
                    output.Write(template.ChunkIds[i], 0, 12);
                    output.Write(pays[i], 0, pays[i].Length);
                }
                output.Write(template.Tail, 0, template.Tail.Length);
                return output.ToArray();
            }
        }

        /// <summary>Converts a PS4 container to the PC FBCHUNKS layout (payloads unchanged).</summary>
        public static byte[] BuildPc(byte[] metaPayload, byte[] dataPayload)
        {
            using (var output = new MemoryStream())
            {
                output.WriteValueU64(Signature, Endian.Little);
                output.WriteValueU16(1, Endian.Little);
                output.WriteValueS32(metaPayload.Length, Endian.Little);
                output.WriteValueS32(dataPayload.Length, Endian.Little);
                output.WriteBytes(metaPayload);
                output.WriteBytes(dataPayload);
                return output.ToArray();
            }
        }

        /// <summary>Splits a PC FBCHUNKS file into its metadata and data payloads.</summary>
        public static void SplitPc(byte[] d, out byte[] metaPayload, out byte[] dataPayload)
        {
            if (d.Length < 18 || BitConverter.ToUInt64(d, 0) != Signature)
            {
                throw new SaveFormatException("not a PC FBCHUNKS save");
            }
            var ml = (int)ReadU32LE(d, 10);
            var dl = (int)ReadU32LE(d, 14);
            if (18L + ml + dl > d.Length)
            {
                throw new SaveFormatException("bad PC header");
            }
            metaPayload = new byte[ml];
            dataPayload = new byte[dl];
            Array.Copy(d, 18, metaPayload, 0, ml);
            Array.Copy(d, 18 + ml, dataPayload, 0, dl);
        }

        /// <summary>Reads a PC or PS4 save, detecting the container automatically.</summary>
        public static SaveFile ReadAny(Stream input)
        {
            var bytes = input.ReadBytes((int)(input.Length - input.Position));
            if (LooksLikePs4(bytes) == true)
            {
                var container = ParsePs4(bytes);
                var pc = BuildPc(container.MetaPayload, container.DataPayload);
                SaveFile instance;
                using (var ms = new MemoryStream(pc, false))
                {
                    instance = Read(ms);
                }
                instance._Ps4Template = container;
                return instance;
            }
            using (var ms = new MemoryStream(bytes, false))
            {
                return Read(ms);
            }
        }

        /// <summary>Serializes as a PS4 DATA file using the opened PS4 file as template.</summary>
        public byte[] SerializePs4()
        {
            if (this._Ps4Template == null)
            {
                throw new InvalidOperationException("this save was not opened from a PS4 DATA file, so there is no PS4 template");
            }
            byte[] pc;
            using (var ms = new MemoryStream())
            {
                this.Serialize(ms);
                pc = ms.ToArray();
            }
            byte[] meta, data;
            SplitPc(pc, out meta, out data);
            var result = BuildPs4(this._Ps4Template, meta, data);
            ParsePs4(result); // re-validate before handing back
            return result;
        }

        public void Serialize(Stream output)
        {
            var endian = this._Endian;

            byte[] metaHeaderBytes;
            using (var data = new MemoryStream())
            {
                this._MetaHeader.Serialize(data, endian);
                data.Flush();
                metaHeaderBytes = data.ToArray();
            }

            byte[] dataBytes;
            {
                var writer = new BitWriter(0x10000);
                this._Data.Write(writer);
                dataBytes = writer.GetBytes();
            }

            output.WriteValueU64(Signature, endian);
            output.WriteValueU16(1, endian); // version

            output.WriteValueS32(4 + metaHeaderBytes.Length, endian);
            output.WriteValueS32(4 + dataBytes.Length, endian);

            var metaHeaderCRC = Hashing.CRC32.Compute(metaHeaderBytes, 0, metaHeaderBytes.Length, 0x12345678);
            output.WriteValueU32(metaHeaderCRC, endian);
            output.WriteBytes(metaHeaderBytes);

            var dataCRC = Hashing.CRC32.Compute(dataBytes, 0, dataBytes.Length, 0x12345678);
            output.WriteValueU32(dataCRC, endian);
            output.WriteBytes(dataBytes);
        }

        public void Deserialize(Stream input)
        {
            var basePosition = input.Position;

            if (basePosition + 18 > input.Length)
            {
                throw new EndOfStreamException("not enough data for save header");
            }

            var magic = input.ReadValueU64(Endian.Little);
            if (magic != Signature && magic.Swap() != Signature)
            {
                throw new SaveFormatException("invalid save file signature");
            }
            var endian = magic == Signature ? Endian.Little : Endian.Big;

            var version = input.ReadValueU16(endian);
            if (version != 1)
            {
                throw new SaveFormatException("unsupported save file version");
            }

            var metaHeaderLength = input.ReadValueU32(endian);
            var dataLength = input.ReadValueU32(endian);

            if (basePosition + 18 + metaHeaderLength + dataLength > input.Length)
            {
                throw new EndOfStreamException("incomplete save file");
            }

            if (metaHeaderLength > int.MaxValue)
            {
                throw new SaveFormatException("metadata length is too large");
            }

            if (dataLength > int.MaxValue)
            {
                throw new SaveFormatException("data length is too large");
            }

            var metaHeaderBytes = input.ReadBytes((int)metaHeaderLength);
            using (var data = new MemoryStream(metaHeaderBytes, false))
            {
                var providedCRC = data.ReadValueU32(endian);
                var computedCRC = Hashing.CRC32.Compute(metaHeaderBytes, 4, metaHeaderBytes.Length - 4, 0x12345678);
                if (providedCRC != computedCRC)
                {
                    throw new SaveCorruptionException("save metadata CRC invalid -- corrupt?");
                }
                this._MetaHeader.Deserialize(data, endian);
            }

            var dataBytes = input.ReadBytes((int)dataLength);
            using (var data = new MemoryStream(dataBytes, false))
            {
                var providedCRC = data.ReadValueU32(endian);
                var computedCRC = Hashing.CRC32.Compute(dataBytes, 4, dataBytes.Length - 4, 0x12345678);
                if (providedCRC != computedCRC)
                {
                    throw new SaveCorruptionException("save data CRC invalid -- corrupt?");
                }
                var reader = new BitReader(dataBytes, 4, dataBytes.Length - 4);
                this._Data.Read(reader);
            }

            this._Endian = endian;
        }

        public static SaveFile Read(Stream input)
        {
            var instance = new SaveFile();
            instance.Deserialize(input);
            return instance;
        }
    }
}
