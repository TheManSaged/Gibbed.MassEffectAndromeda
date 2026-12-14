/* Test harness for the PS4 modifications to Gibbed's SaveEdit.
 * MODIFIED BUILD: not part of Rick Gibbed's original source.
 * Uses the editor's own SaveFormats / GameInfo libraries.
 *
 * Commands:
 *   container <DATA>                 PS4 -> PC -> PS4 wrapper round trip (must be byte-identical)
 *   topc <DATA> <outPC>              write the PC FBCHUNKS form (for comparing with the Python reference)
 *   roundtrip <DATA> <outDATA>       open -> editor-style export, no edits -> save PS4 -> compare
 *   info <DATA>                      dump squad progression + item stats
 *   setprog <DATA> <out> <idx> <level> <points> [<idx> <level> <points> ...]
 */

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Gibbed.MassEffectAndromeda.FileFormats;
using Gibbed.MassEffectAndromeda.GameInfo;
using Gibbed.MassEffectAndromeda.SaveFormats;
using Gibbed.MassEffectAndromeda.SaveFormats.Components;
using Gibbed.MassEffectAndromeda.SaveFormats.Data;
using Gibbed.MassEffectAndromeda.SaveFormats.Items;
using Newtonsoft.Json;
using Agents = Gibbed.MassEffectAndromeda.SaveFormats.Agents;

namespace Ps4Tests
{
    internal static class Program
    {
        private static int Main(string[] args)
        {
            try
            {
                switch (args.Length > 0 ? args[0] : "")
                {
                    case "container": return Container(args[1]);
                    case "topc": File.WriteAllBytes(args[2], ToPc(File.ReadAllBytes(args[1]))); Console.WriteLine("OK"); return 0;
                    case "roundtrip": return RoundTrip(args[1], args[2]);
                    case "info": return Info(args[1]);
                    case "setprog": return SetProg(args);
                    case "samples": return Samples(args[1]);
                    case "rules": return Rules();
                    case "additem": return AddItems(args);
                    case "rank": return Rank(args);
                    case "list": return List(args[1], args.Length > 2 ? args[2] : "");
                }
                Console.WriteLine("usage: container|topc|roundtrip|info|setprog ...");
                return 2;
            }
            catch (Exception e)
            {
                Console.WriteLine("EXCEPTION: " + e);
                return 1;
            }
        }

        private static byte[] ToPc(byte[] ps4)
        {
            var c = SaveFile.ParsePs4(ps4);
            return SaveFile.BuildPc(c.MetaPayload, c.DataPayload);
        }

        private static int Container(string path)
        {
            var orig = File.ReadAllBytes(path);
            var c = SaveFile.ParsePs4(orig);
            Console.WriteLine("chunks: meta={0} mid={1} data={2} tail={3} (tail all zero: {4})",
                c.MetaPayload.Length, c.MiddlePayload.Length, c.DataPayload.Length, c.Tail.Length,
                c.Tail.All(b => b == 0));
            Console.WriteLine("ids: {0} / {1} / {2}", Hex(c.ChunkIds[0]), Hex(c.ChunkIds[1]), Hex(c.ChunkIds[2]));
            Console.WriteLine("middle payload: {0}", Hex(c.MiddlePayload));
            var pc = SaveFile.BuildPc(c.MetaPayload, c.DataPayload);
            byte[] meta, data;
            SaveFile.SplitPc(pc, out meta, out data);
            var back = SaveFile.BuildPs4(c, meta, data);
            var same = back.SequenceEqual(orig);
            Console.WriteLine("PS4->PC->PS4 byte-identical: {0}", same);
            return same ? 0 : 1;
        }

        private static SaveFile Open(string path)
        {
            using (var input = File.OpenRead(path))
            {
                return SaveFile.ReadAny(input);
            }
        }

        // Mirrors SquadViewModel.ImportData/ExportData + MemberViewModel: parse every squad
        // member, decode Ryder's items into ItemData, then re-encode everything the same way
        // the editor does on save. 'edit' can change things in between.
        private static void EditorExport(SaveFile save, Action<int, PartyMemberSnapshot, PartyMember> edit)
        {
            EditorExport(save, edit, null);
        }

        private static void EditorExport(SaveFile save, Action<int, PartyMemberSnapshot, PartyMember> edit,
                                         Action<List<KeyValuePair<uint, ItemData>>, Agents.PartyManagerAgent> itemsEdit)
        {
            var agent = save.Data.GetAgent<Agents.PartyManagerAgent>();
            for (int i = 0; i < agent.Squad.MemberSnapshots.Count; i++)
            {
                var snapshot = agent.Squad.MemberSnapshots[i];
                if (snapshot.CharacterId == -1) continue;
                var raw = agent.Squad.MemberRawData[i];
                if (raw.DataBytes == null || raw.DataBytes.Length == 0) continue;
                PartyMemberDefinition def;
                if (InfoManager.PartyMembers.TryGetValue(snapshot.CharacterId.ToString(CultureInfo.InvariantCulture), out def) == false) continue;

                var member = new PartyMember(def.ExcludePresets, def.ExcludeProfiles);
                member.Read(new BitReader(raw.DataBytes));

                if (snapshot.CharacterId == 0 && member.Inventory != null)
                {
                    var rawItems = new List<InventoryComponent.RawItemData>();
                    var items = new List<KeyValuePair<uint, ItemData>>();
                    foreach (var ri in member.Inventory.Items)
                    {
                        if (ri.DataBytes == null || ri.DataLength == 0) { rawItems.Add(ri); continue; }
                        try
                        {
                            var it = InventoryComponent.ReadItemData(new BitReader(ri.DataBytes, ri.DataLength), member.Inventory.ReadVersion);
                            var t = it.GetType();
                            if (t == typeof(ItemData) || t == typeof(GearItemData) || t == typeof(RangedWeaponItemData) || t == typeof(PowerItemData))
                                items.Add(new KeyValuePair<uint, ItemData>(ri.Id, it));
                            else rawItems.Add(ri);
                        }
                        catch (Exception) { rawItems.Add(ri); }
                    }
                    if (itemsEdit != null) itemsEdit(items, agent);
                    member.Inventory.Items.Clear();
                    member.Inventory.Items.AddRange(rawItems);
                    foreach (var kv in items)
                    {
                        var bw = new BitWriter(0x1000);
                        InventoryComponent.WriteItemData(bw, kv.Value);
                        member.Inventory.Items.Add(new InventoryComponent.RawItemData { Id = kv.Key, DataBytes = bw.GetBytes(), DataLength = bw.Position });
                    }
                }

                if (edit != null) edit(i, snapshot, member);

                var w = new BitWriter(0x1000);
                member.Write(w);
                var nr = new PartyMemberRawData { Unknown1 = raw.Unknown1, Unknown2 = raw.Unknown2, DataBytes = w.GetBytes() };
                agent.Squad.MemberRawData[i] = nr;
            }
        }

        // A view of the save as the editor shows it: full JSON with squad raw bytes replaced by
        // the parsed member (progression + items decoded and sorted by id).
        private static string Describe(SaveFile save)
        {
            var sb = new StringBuilder();
            var agent = save.Data.GetAgent<Agents.PartyManagerAgent>();
            var savedRaw = agent.Squad.MemberRawData.ToList();
            var parsed = new List<string>();
            for (int i = 0; i < savedRaw.Count; i++)
            {
                var snapshot = agent.Squad.MemberSnapshots[i];
                var raw = savedRaw[i];
                PartyMemberDefinition def;
                if (snapshot.CharacterId == -1 || raw.DataBytes == null || raw.DataBytes.Length == 0 ||
                    InfoManager.PartyMembers.TryGetValue(snapshot.CharacterId.ToString(CultureInfo.InvariantCulture), out def) == false)
                {
                    parsed.Add("member " + i + ": raw " + (raw.DataBytes == null ? "null" : Convert.ToBase64String(raw.DataBytes)));
                    continue;
                }
                var m = new PartyMember(def.ExcludePresets, def.ExcludeProfiles);
                m.Read(new BitReader(raw.DataBytes));
                var items = new List<string>();
                if (m.Inventory != null)
                {
                    foreach (var ri in m.Inventory.Items.OrderBy(x => x.Id))
                    {
                        string body;
                        try { body = JsonConvert.SerializeObject(InventoryComponent.ReadItemData(new BitReader(ri.DataBytes, ri.DataLength), m.Inventory.ReadVersion)); }
                        catch (Exception) { body = "raw:" + Convert.ToBase64String(ri.DataBytes ?? new byte[0]) + "/" + ri.DataLength; }
                        items.Add(ri.Id + " " + body);
                    }
                }
                var inv = m.Inventory; m.Inventory = null;
                parsed.Add("member " + i + ": " + JsonConvert.SerializeObject(m, Formatting.Indented) + "\nitems:\n" + string.Join("\n", items));
                m.Inventory = inv;
                agent.Squad.MemberRawData[i] = new PartyMemberRawData { Unknown1 = raw.Unknown1, Unknown2 = raw.Unknown2, DataBytes = new byte[0] };
            }
            var settings = new JsonSerializerSettings { TypeNameHandling = TypeNameHandling.Auto, Formatting = Formatting.Indented };
            sb.AppendLine(JsonConvert.SerializeObject(save, settings));
            for (int i = 0; i < savedRaw.Count; i++) agent.Squad.MemberRawData[i] = savedRaw[i];
            foreach (var p in parsed) sb.AppendLine(p);
            return sb.ToString();
        }

        private static int RoundTrip(string path, string outPath)
        {
            var orig = File.ReadAllBytes(path);
            var a = Open(path);
            if (a.IsPs4 == false) throw new Exception("not detected as PS4");
            var before = Describe(a);

            var b = Open(path);
            EditorExport(b, null);
            var bytes = b.SerializePs4();
            File.WriteAllBytes(outPath, bytes);

            var c = Open(outPath);
            var after = Describe(c);
            Console.WriteLine("output size {0} (original {1})", bytes.Length, orig.Length);
            Console.WriteLine("editor view identical after save+reload: {0}", before == after);
            if (before != after) DiffLines(before, after);

            var oc = SaveFile.ParsePs4(orig);
            var nc = SaveFile.ParsePs4(bytes);
            Console.WriteLine("chunk ids kept: {0}, middle kept: {1}, tail kept: {2}",
                Enumerable.Range(0, 3).All(i => oc.ChunkIds[i].SequenceEqual(nc.ChunkIds[i])),
                oc.MiddlePayload.SequenceEqual(nc.MiddlePayload), oc.Tail.SequenceEqual(nc.Tail));
            Console.WriteLine("metadata payload identical: {0}", oc.MetaPayload.SequenceEqual(nc.MetaPayload));
            ReportDataDiff(oc.DataPayload, nc.DataPayload);
            return before == after ? 0 : 1;
        }

        private static void ReportDataDiff(byte[] a, byte[] b)
        {
            // compare bodies (skip CRC) from the front and from the back
            int n = Math.Min(a.Length, b.Length);
            int front = 4; while (front < n && a[front] == b[front]) front++;
            int back = 0; while (back < n - front && a[a.Length - 1 - back] == b[b.Length - 1 - back]) back++;
            Console.WriteLine("data block: original {0} bytes, new {1} bytes", a.Length, b.Length);
            if (front == a.Length && a.Length == b.Length) { Console.WriteLine("data block byte-identical (excluding nothing)"); return; }
            Console.WriteLine("  identical prefix: bytes 4..{0} (0x{0:X})", front);
            Console.WriteLine("  identical suffix: last {0} bytes", back);
            Console.WriteLine("  differing region: original 0x{0:X}..0x{1:X} ({2} bytes), new 0x{0:X}..0x{3:X} ({4} bytes)",
                front, a.Length - back, a.Length - back - front, b.Length - back, b.Length - back - front);
        }

        private static void DiffLines(string a, string b)
        {
            var la = a.Split('\n'); var lb = b.Split('\n');
            int shown = 0;
            for (int i = 0; i < Math.Max(la.Length, lb.Length) && shown < 20; i++)
            {
                var x = i < la.Length ? la[i] : "<none>"; var y = i < lb.Length ? lb[i] : "<none>";
                if (x != y) { Console.WriteLine("  line {0}:\n    - {1}\n    + {2}", i, Trunc(x), Trunc(y)); shown++; }
            }
        }

        private static string Trunc(string s) { s = s.TrimEnd('\r'); return s.Length > 200 ? s.Substring(0, 200) + "..." : s; }

        private static int Info(string path)
        {
            var save = Open(path);
            Console.WriteLine("PS4: {0}", save.IsPs4);
            var agent = save.Data.GetAgent<Agents.PartyManagerAgent>();
            Console.WriteLine("next item id: {0}", agent.NextItemId);
            for (int i = 0; i < agent.Squad.MemberSnapshots.Count; i++)
            {
                var s = agent.Squad.MemberSnapshots[i];
                var raw = agent.Squad.MemberRawData[i];
                PartyMemberDefinition def;
                if (s.CharacterId == -1 || raw.DataBytes == null || raw.DataBytes.Length == 0 ||
                    InfoManager.PartyMembers.TryGetValue(s.CharacterId.ToString(CultureInfo.InvariantCulture), out def) == false) continue;
                var m = new PartyMember(def.ExcludePresets, def.ExcludeProfiles);
                m.Read(new BitReader(raw.DataBytes));
                var p = m.Progression;
                Console.WriteLine("member {0} char {1} ({2}): snapshot L{3} SP{4} SPperLvl{5} | progression {6}",
                    i, s.CharacterId, def.Name, s.Level, s.SkillPointCount, s.SkillPointPerLevel,
                    p == null ? "none" : string.Format("L{0} frac{1} u2={2} u3={3}", p.Level, p.Unknown1, p.Unknown2, p.Unknown3));
                if (m.Inventory == null) continue;
                int parsed = 0, failed = 0, hashMatch = 0;
                var types = new Dictionary<string, int>();
                var samples = new List<string>();
                foreach (var ri in m.Inventory.Items)
                {
                    try
                    {
                        var it = InventoryComponent.ReadItemData(new BitReader(ri.DataBytes, ri.DataLength), m.Inventory.ReadVersion);
                        parsed++;
                        if (it.Unknown1 == it.Definition.ItemHash) hashMatch++;
                        else if (samples.Count < 5) samples.Add(string.Format("{0} unk1={1} hash={2}", it.PartitionName, it.Unknown1, it.Definition.ItemHash));
                        var k = it.Definition.Type + "/" + it.GetType().Name;
                        types[k] = types.ContainsKey(k) ? types[k] + 1 : 1;
                    }
                    catch (Exception) { failed++; }
                }
                Console.WriteLine("  items: {0} parsed, {1} unparsed, Unknown1==ItemHash for {2}; inventory version {3}", parsed, failed, hashMatch, m.Inventory.ReadVersion);
                foreach (var kv in types.OrderBy(x => x.Key)) Console.WriteLine("    {0}: {1}", kv.Key, kv.Value);
                foreach (var x in samples) Console.WriteLine("    mismatch: " + x);
            }
            return 0;
        }

        private static List<KeyValuePair<uint, ItemData>> RyderItems(SaveFile save)
        {
            var result = new List<KeyValuePair<uint, ItemData>>();
            var agent = save.Data.GetAgent<Agents.PartyManagerAgent>();
            for (int i = 0; i < agent.Squad.MemberSnapshots.Count; i++)
            {
                if (agent.Squad.MemberSnapshots[i].CharacterId != 0) continue;
                var def = InfoManager.PartyMembers["0"];
                var m = new PartyMember(def.ExcludePresets, def.ExcludeProfiles);
                m.Read(new BitReader(agent.Squad.MemberRawData[i].DataBytes));
                foreach (var ri in m.Inventory.Items)
                {
                    try { result.Add(new KeyValuePair<uint, ItemData>(ri.Id, InventoryComponent.ReadItemData(new BitReader(ri.DataBytes, ri.DataLength), m.Inventory.ReadVersion))); }
                    catch (Exception) { }
                }
            }
            return result;
        }

        private static int Samples(string path)
        {
            var items = RyderItems(Open(path));
            foreach (var g in items.GroupBy(x => x.Value.Definition.Type))
            {
                Console.WriteLine("== {0} ({1})", g.Key, g.Count());
                foreach (var kv in g.Take(g.Key == GameInfo_ItemType_Research ? 2 : 4))
                    Console.WriteLine("  id {0}: {1}", kv.Key, JsonConvert.SerializeObject(kv.Value));
            }
            return 0;
        }

        private const ItemType GameInfo_ItemType_Research = ItemType.Research;

        private static int Rules()
        {
            int fail = 0;
            Action<string, bool> check = (name, expect) =>
            {
                ItemDefinition d;
                var exists = InfoManager.Items.TryGetValue(name, out d);
                var got = exists && ItemCatalog.IsAddable(name, d);
                var ok = got == expect;
                if (!ok) fail++;
                Console.WriteLine("{0} {1} addable={2} (expected {3}){4}", ok ? "PASS" : "FAIL", name, got, expect, exists ? "" : " [not in GameInfo]");
            };
            check("game/items/plotitems/remdukoskip_item", true);
            check("game/items/plotitems/remnant_plot_widget", false);
            foreach (var kv in InfoManager.Items.Items.Where(x => x.Key.StartsWith("game/items/plotitems/") && x.Key != "game/items/plotitems/remdukoskip_item"))
                if (ItemCatalog.IsAddable(kv.Key, kv.Value)) { fail++; Console.WriteLine("FAIL plot item addable: " + kv.Key); }
            var all = ItemCatalog.GetAddableItems();
            Console.WriteLine("addable definitions: {0}; any plotitems besides key: {1}; any remnant_plot_widget: {2}",
                all.Count, all.Any(e => e.PartitionName.StartsWith("game/items/plotitems/") && !e.PartitionName.EndsWith("remdukoskip_item")),
                all.Any(e => e.PartitionName.Contains("remnant_plot_widget")));
            ItemDefinition dd;
            InfoManager.Items.TryGetValue("game/weapons/shotguns/disciple/gun_shotgun_mws_disciple_07", out dd);
            var ranks = ItemCatalog.GetRankOptions("game/weapons/shotguns/disciple/gun_shotgun_mws_disciple_07", dd);
            Console.WriteLine("disciple ranks: " + string.Join(", ", ranks.Select(r => r.Rank + "=" + r.PartitionName.Substring(r.PartitionName.LastIndexOf('/') + 1))));
            if (ranks.Count < 10) fail++;
            Console.WriteLine(fail == 0 ? "ALL RULES PASS" : fail + " FAILURES");
            return fail == 0 ? 0 : 1;
        }

        private static int List(string path, string filter)
        {
            foreach (var kv in RyderItems(Open(path)).Where(x => x.Value.PartitionName.Contains(filter)))
            {
                var r = ItemCatalog.GetRankOptions(kv.Value.PartitionName, kv.Value.Definition);
                Console.WriteLine("{0} {1} [{2}] qty {3}{4}", kv.Key, kv.Value.PartitionName, kv.Value.Definition.Type, kv.Value.Quantity,
                    r.Count > 0 ? " ranks " + r.First().Rank + ".." + r.Last().Rank : "");
            }
            return 0;
        }

        // additem <in> <out> <partition> [<partition> ...]  (same code path as InventoryViewModel.AddItem)
        private static int AddItems(string[] args)
        {
            var save = Open(args[1]);
            var names = args.Skip(3).Select(s => s.ToLowerInvariant()).ToList();
            EditorExport(save, null, (items, agent) =>
            {
                foreach (var name in names)
                {
                    ItemDefinition def;
                    if (InfoManager.Items.TryGetValue(name, out def) == false) throw new Exception("unknown item " + name);
                    var item = ItemCatalog.CreateItem(name, def, items.Select(x => x.Value));
                    var id = agent.NextItemId++;
                    items.Add(new KeyValuePair<uint, ItemData>(id, item));
                    Console.WriteLine("added id {0}: {1}", id, JsonConvert.SerializeObject(item));
                }
            });
            File.WriteAllBytes(args[2], save.SerializePs4());
            var check = RyderItems(Open(args[2]));
            foreach (var name in names)
                Console.WriteLine("re-read: {0} present: {1}", name, check.Any(x => x.Value.PartitionName == name));
            return 0;
        }

        // rank <in> <out> <itemId> <rank>  (same code path as ItemViewModel.SelectedRank)
        private static int Rank(string[] args)
        {
            var save = Open(args[1]);
            uint id = uint.Parse(args[3]); int rank = int.Parse(args[4]);
            string before = null, after = null;
            EditorExport(save, null, (items, agent) =>
            {
                var kv = items.First(x => x.Key == id);
                before = JsonConvert.SerializeObject(kv.Value);
                var option = ItemCatalog.GetRankOptions(kv.Value.PartitionName, kv.Value.Definition).First(o => o.Rank == rank);
                kv.Value.ChangeDefinition(option.PartitionName, option.Definition);
                after = JsonConvert.SerializeObject(kv.Value);
            });
            File.WriteAllBytes(args[2], save.SerializePs4());
            var reread = RyderItems(Open(args[2])).First(x => x.Key == id);
            Console.WriteLine("before:  " + before);
            Console.WriteLine("after:   " + after);
            Console.WriteLine("re-read: " + JsonConvert.SerializeObject(reread.Value));
            Console.WriteLine("re-read matches edit: {0}", JsonConvert.SerializeObject(reread.Value) == after);
            return 0;
        }

        private static int SetProg(string[] args)
        {
            var save = Open(args[1]);
            var edits = new Dictionary<int, int[]>();
            for (int k = 3; k + 2 < args.Length; k += 3)
                edits[int.Parse(args[k])] = new[] { int.Parse(args[k + 1]), int.Parse(args[k + 2]) };
            EditorExport(save, (i, snap, m) =>
            {
                int[] e;
                if (edits.TryGetValue(i, out e) == false || m.Progression == null) return;
                // same writes as MemberViewModel.Level / SkillPoints
                m.Progression.Level = e[0]; snap.Level = e[0];
                m.Progression.Unknown2 = (uint)e[1]; m.Progression.Unknown3 = (uint)e[1]; snap.SkillPointCount = e[1];
                Console.WriteLine("member {0}: level {1}, skill points {2}", i, e[0], e[1]);
            });
            var bytes = save.SerializePs4();
            File.WriteAllBytes(args[2], bytes);
            return Info(args[2]);
        }

        private static string Hex(byte[] b) { return BitConverter.ToString(b).Replace("-", ""); }
    }
}
