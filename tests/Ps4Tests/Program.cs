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
 *   custom <DATA> <outDir>           export both customization slots, re-import them, test refusal and rollback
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
                    case "custom": return Custom(args[1], args[2]);
                    case "compare": return Compare(args[1], args[2], args.Length > 3 ? args[3] : null);
                    case "setqty": return SetQuantity(args[1], args[2], uint.Parse(args[3]), int.Parse(args[4]));
                    case "comparetest": return CompareTest(args[1], args[2]);
                    case "profopts": return ProfOpts(args[1], args[2], args.Skip(3).ToArray());
                    case "rewrite": return Rewrite(args.Skip(1).ToArray());
                    case "recipe": return RecipeTest();
                    case "face": return FaceTest(args[1], args[2]);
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
            var groups = AddableItems.GetGroups();
            var offered = groups.SelectMany(g => g.Variants).ToList();
            Action<string, bool> rule = (name, ok) => { if (!ok) fail++; Console.WriteLine("{0} {1}", ok ? "PASS" : "FAIL", name); };
            rule("every offered item is addable", offered.All(v => ItemCatalog.IsAddable(v.PartitionName, v.Definition)));
            rule("the only offered plot item is the key", offered.Count(v => v.PartitionName.Contains("/plotitems/")) == 1 && offered.Any(v => v.PartitionName == ItemCatalog.AllowedPlotItem));
            rule("no plot widget, plot material, plot or research type", offered.All(v => v.PartitionName.Contains("plotwidget") == false && v.PartitionName.Contains("plot_widget") == false && v.PartitionName.Contains("/plot/") == false && v.Definition.Type != ItemType.Plot && v.Definition.Type != ItemType.Research));
            rule("no powers or skills", offered.All(v => v.Definition.Type != ItemType.Power && v.Definition.Type != ItemType.PassiveSkill));
            rule("no multiplayer characters or kits", offered.All(v => v.PartitionName.Contains("/characters/") == false));
            rule("no item twice", offered.Select(v => v.PartitionName).Distinct().Count() == offered.Count);
            rule("every ranked entry has different ranks", groups.All(g => g.Variants.Select(v => v.Rank).Distinct().Count() == g.Variants.Count));
            // labels: what the editor shows must tell every two items apart
            var labels = InfoManager.Items.Items.ToDictionary(x => x.Key, x => ItemLabels.GetLabel(x.Key, x.Value));
            var same = labels.GroupBy(x => x.Value, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1).ToList();
            foreach (var s in same.Take(10)) Console.WriteLine("  same label: " + s.Key + ": " + string.Join(", ", s.Select(x => x.Key)));
            rule("no two of " + labels.Count + " items have the same label", same.Count == 0 && labels.Values.All(x => string.IsNullOrEmpty(x) == false));
            rule("no two entries have the same label", groups.Select(g => g.Label).Distinct(StringComparer.OrdinalIgnoreCase).Count() == groups.Count);
            Func<string, string> label = name => labels[name];
            rule("slot: " + label("game/items/gear/chest/gear_chest_andromeda_01"), label("game/items/gear/chest/gear_chest_andromeda_01") == "INITIATIVE ARMOR I (Chest)" && label("game/items/gear/arms/gear_arms_andromeda_01") == "INITIATIVE ARMOR I (Arms)" && label("game/items/gear/legs/gear_legs_andromeda_01") == "INITIATIVE ARMOR I (Legs)");
            rule("a helmet needs no slot: " + label("game/items/gear/head/gear_helmet_andromeda_10"), label("game/items/gear/head/gear_helmet_andromeda_10") == "INITIATIVE SPEARPOINT HELMET X");
            rule("without a rank: " + label("game/items/gear/chest/gear_chest_andromeda"), label("game/items/gear/chest/gear_chest_andromeda") == "INITIATIVE ARMOR (Chest, no rank)");
            rule("rank from the path, not the tier: " + label("dlc/dlc_deluxe/weapons/shotguns/gun_shotgun_mws_pathfinderelite_07"), label("dlc/dlc_deluxe/weapons/shotguns/gun_shotgun_mws_pathfinderelite_07").EndsWith(" VII"));
            rule("every armor piece has a slot", InfoManager.Items.Items.Where(x => x.Value.Type == ItemType.Gear && (AddableItems.IsOffered(x.Key, x.Value) || x.Key.Contains("helmet"))).All(x => ItemLabels.GetSlot(x.Key, x.Value) != ArmorSlot.None));
            rule("armor without a rank is listed", groups.Count(g => g.IsTemplate) == InfoManager.Items.Items.Count(x => x.Value.Type == ItemType.Gear && AddableItems.IsOffered(x.Key, x.Value) && ItemLabels.IsTemplate(x.Key, x.Value)) && groups.Any(g => g.IsTemplate) && groups.Where(g => g.IsTemplate).All(g => g.Badge == "No rank"));
            rule("all tier 100 entries are labelled", InfoManager.Items.Items.Where(x => x.Value.Tier == 100).All(x => labels[x.Key].Contains("no rank")));
            rule("every item has a group", InfoManager.Items.Items.All(x => AddableItems.GetGroup(x.Key, x.Value).Variants.Any(v => v.PartitionName == x.Key)));
            var armor = groups.Where(g => g.Category == ItemCategory.Armor).ToList();
            rule("armor is listed by set, then slot", armor.Select(g => g.SetName).Where((x, i) => i == 0 || x != armor[i - 1].SetName).Count() == armor.Select(g => g.SetName).Distinct().Count() && armor.Skip(1).Where((g, i) => g.SetName == armor[i].SetName).Count() > 20 && armor.Skip(1).Select((g, i) => g.SetName != armor[i].SetName || g.Slot >= armor[i].Slot).All(x => x));
            foreach (var g in groups.GroupBy(x => x.Category)) Console.WriteLine("  {0}: {1} entries, {2} items; kinds: {3}", g.Key, g.Count(), g.Sum(x => x.Variants.Count), string.Join(", ", g.GroupBy(x => x.Kind).Select(x => x.Key + " " + x.Count())));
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

        // A component type the save format doesn't know, so the save can't be re-read with it.
        private class BrokenParameter : Gibbed.MassEffectAndromeda.SaveFormats.CustomizedParameters.ICustomizedParameter
        {
            public string ComponentName { get { return "NotARealComponent"; } }
            public void Read(IBitReader reader, ushort version) { }
            public void Write(IBitWriter writer, ushort version) { writer.WriteUInt32(1); }
        }

        private static int Custom(string path, string outDir)
        {
            int fail = 0;
            Action<string, bool> check = (name, ok) => { if (!ok) fail++; Console.WriteLine("{0} {1}", ok ? "PASS" : "FAIL", name); };
            Func<SaveFile, byte[]> data = s => SaveFile.ParsePs4(s.SerializePs4()).DataPayload;
            Func<SaveFile, uint, byte[]> slotBytes = (s, n) => { int bits; return CustomizationFile.EncodeSlot(CustomizationFile.GetSlot(s.Data, n), out bits); };
            Func<Action, string> error = a => { try { a(); return null; } catch (Exception e) { return e.GetType().Name + ": " + e.Message; } };

            var orig = File.ReadAllBytes(path);
            var origData = SaveFile.ParsePs4(orig).DataPayload;
            var files = new Dictionary<uint, byte[]>();
            foreach (var slot in new uint[] { 1, 2 })
            {
                var file = Path.Combine(outDir, Path.GetFileName(path) + "_slot" + slot + CustomizationFile.Extension);
                File.WriteAllBytes(file, CustomizationFile.Export(Open(path), slot));
                files[slot] = File.ReadAllBytes(file);
                var parsed = CustomizationFile.Parse(files[slot]);
                Console.WriteLine("slot {0}: {1}", slot, parsed.Describe().Replace("\n", ", "));
                check("header says slot " + slot + ", PS4, save version 22", parsed.Slot == slot && parsed.Platform == CustomizationFile.SourcePlatform.PS4 && parsed.SaveVersion == 22);

                // the exported bits must be in the original save as they are (at some bit offset)
                check("slot " + slot + " data is found bit-for-bit in the original save", FindBits(origData, parsed.Data, parsed.DataBitLength));
            }

            // the test that was asked for: both slots back into a copy of the same save
            var copy = Open(path);
            foreach (var slot in new uint[] { 1, 2 }) CustomizationFile.ReplaceSlot(copy, slot, CustomizationFile.Parse(files[slot]).Container);
            check("save data byte-identical to the original after the round trip", data(copy).SequenceEqual(origData));
            check("whole PS4 file byte-identical to the original", copy.SerializePs4().SequenceEqual(orig));

            // the import really replaces: put slot 2 into slot 1, then restore it
            var swap = Open(path);
            var one = slotBytes(swap, 1); var two = slotBytes(swap, 2);
            check("the two slots differ", one.SequenceEqual(two) == false);
            CustomizationFile.ReplaceSlot(swap, 1, CustomizationFile.Parse(files[2]).Container);
            check("slot 1 replaced, slot 2 untouched", slotBytes(swap, 1).SequenceEqual(two) && slotBytes(swap, 2).SequenceEqual(two));
            check("save data changed", data(swap).SequenceEqual(origData) == false);
            CustomizationFile.ReplaceSlot(swap, 1, CustomizationFile.Parse(files[1]).Container);
            check("restoring slot 1 gives the original data again", data(swap).SequenceEqual(origData));

            // damaged files are refused
            Func<Action<byte[]>, byte[]> damage = a => { var b = (byte[])files[1].Clone(); a(b); return b; };
            Action<byte[]> fixCrc = b => BitConverter.GetBytes(Gibbed.Frostbite3.Common.Hashing.CRC32.Compute(b, 32, b.Length - 32, 0x12345678)).CopyTo(b, 24);
            var bad = new Dictionary<string, byte[]>
            {
                { "empty file", new byte[0] },
                { "a save instead of a .meacustom", orig },
                { "wrong magic", damage(b => b[0] ^= 1) },
                { "newer format version", damage(b => b[8] = 2) },
                { "newer save version", damage(b => b[16] = 23) },
                { "one flipped data bit", damage(b => b[500] ^= 1) },
                { "cut short", files[1].Take(files[1].Length - 10).ToArray() },
                { "extra bytes", files[1].Concat(new byte[4]).ToArray() },
                { "bad component count, CRC fixed", damage(b => { b[35] ^= 0x10; fixCrc(b); }) },
                { "unknown component, CRC fixed", damage(b => { b[41] ^= 0x10; fixCrc(b); }) },
                { "random data, CRC fixed", damage(b => { new Random(1).NextBytes(b); files[1].Take(32).ToArray().CopyTo(b, 0); fixCrc(b); }) },
            };
            foreach (var kv in bad)
            {
                var e = error(() => CustomizationFile.Parse(kv.Value));
                check("refused: " + kv.Key + " -> " + e, e != null);
            }

            // a failure after the slot was replaced is rolled back
            var roll = Open(path);
            var old = CustomizationFile.GetSlot(roll.Data, 1);
            var broken = CustomizationFile.Parse(files[1]).Container;
            broken.Components.Add(new BrokenParameter());
            var err = error(() => CustomizationFile.ReplaceSlot(roll, 1, broken));
            check("rolled back: " + err, err != null && ReferenceEquals(old, CustomizationFile.GetSlot(roll.Data, 1)));
            check("save data unchanged after the rollback", data(roll).SequenceEqual(origData));

            check("original file untouched", File.ReadAllBytes(path).SequenceEqual(orig));
            Console.WriteLine(fail == 0 ? "ALL CUSTOMIZATION CHECKS PASS" : fail + " FAILURES");
            return fail == 0 ? 0 : 1;
        }

        private static bool FindBits(byte[] haystack, byte[] needle, int bits)
        {
            Func<byte[], long, int> bit = (b, i) => (b[i >> 3] >> (int)(i & 7)) & 1;
            for (long start = 0; start + bits <= haystack.Length * 8L; start++)
            {
                int i = 0;
                while (i < bits && bit(haystack, start + i) == bit(needle, i)) i++;
                if (i == bits) return true;
            }
            return false;
        }

        // compare <A> <B> [out.tsv]
        private static int Compare(string pathA, string pathB, string outPath)
        {
            var result = SaveComparison.Compare(Open(pathA), Open(pathB));
            foreach (SaveDifferenceCategory category in Enum.GetValues(typeof(SaveDifferenceCategory)))
                Console.WriteLine("{0}: {1}", category, result.Count(category));
            foreach (var g in result.Differences.Where(d => d.Category == SaveDifferenceCategory.PlotFlag).GroupBy(d => d.Type))
                Console.WriteLine("  plot {0}: {1} changed, {2} only in A, {3} only in B", g.Key,
                    g.Count(d => d.ValueA != SaveDifference.NotPresent && d.ValueB != SaveDifference.NotPresent),
                    g.Count(d => d.ValueB == SaveDifference.NotPresent), g.Count(d => d.ValueA == SaveDifference.NotPresent));
            foreach (var note in result.Notes) Console.WriteLine("note: " + note);
            var lines = new[] { "Section\tType\tName\tID\tSave A\tSave B" }.Concat(result.Differences.Select(d => d.ToString())).ToArray();
            if (outPath != null) File.WriteAllLines(outPath, lines, new UTF8Encoding(true));
            else foreach (var line in lines) Console.WriteLine(line);
            return 0;
        }

        // setqty <in> <out> <itemId> <quantity>  (saved the same way as the editor does)
        private static int SetQuantity(string path, string outPath, uint id, int quantity)
        {
            var save = Open(path);
            EditorExport(save, null, (items, agent) =>
            {
                var item = items.Single(x => x.Key == id).Value;
                Console.WriteLine("{0} {1}: {2} -> {3}", id, item.PartitionName, item.Quantity, quantity);
                item.Quantity = quantity;
            });
            File.WriteAllBytes(outPath, save.SerializePs4());
            return 0;
        }

        // Compares a save with itself, its PC version, and copies with one known change each.
        private static int CompareTest(string path, string outDir)
        {
            int fail = 0;
            var tempPath = Path.Combine(outDir, "comparetest.tmp");
            Action<string, Action<SaveFile>, string[]> check = (name, edit, expected) =>
            {
                var save = Open(path);
                edit(save);
                File.WriteAllBytes(tempPath, save.SerializePs4());
                var copy = Open(tempPath);
                var actual = SaveComparison.Compare(Open(path), copy).Differences.Select(d => d.ToString()).ToArray();
                var back = SaveComparison.Compare(copy, Open(path)).Differences.Count;
                var ok = actual.SequenceEqual(expected) && back == expected.Length;
                if (!ok) fail++;
                Console.WriteLine("{0} {1}: {2} difference(s){3}", ok ? "PASS" : "FAIL", name, actual.Length,
                    string.Concat(actual.Take(5).Select(x => "\n       " + x.Replace("\t", " | "))));
                if (!ok) foreach (var x in expected) Console.WriteLine("  expected " + x.Replace("\t", " | "));
            };
            Action<Action<PartyMember>, SaveFile> ryder = (change, save) =>
                EditorExport(save, (i, snapshot, member) => { if (snapshot.CharacterId == 0) change(member); });
            Action<Action<List<KeyValuePair<uint, ItemData>>>, SaveFile> inventory = (change, save) =>
                EditorExport(save, null, (items, agent) => change(items));
            Func<string[], string> row = x => string.Join("\t", x);
            var none = new string[0];
            var np = SaveDifference.NotPresent;

            check("same save", s => { }, none);
            check("saved by the editor without changes", s => EditorExport(s, null), none);
            File.WriteAllBytes(tempPath, ToPc(File.ReadAllBytes(path)));
            var pc = Open(tempPath);
            var pcOk = pc.IsPs4 == false && SaveComparison.Compare(Open(path), pc).Differences.Count == 0;
            if (!pcOk) fail++;
            Console.WriteLine("{0} PS4 save against the same save as a PC file", pcOk ? "PASS" : "FAIL");

            foreach (var kv in RyderItems(Open(path)).GroupBy(x => x.Value.Definition.Type).Select(g => g.First()))
            {
                var id = kv.Key; var item = kv.Value;
                var name = string.IsNullOrEmpty(item.Definition.Name) ? item.PartitionName : item.Definition.Name + " (" + item.PartitionName + ")";
                var start = new[] { "Inventory", item.Definition.Type.ToString(), name, id.ToString() };
                check("quantity of one " + item.Definition.Type + " item",
                    s => inventory(l => l.Single(x => x.Key == id).Value.Quantity += 7, s),
                    new[] { row(start.Concat(new[] { item.Quantity.ToString(), (item.Quantity + 7).ToString() }).ToArray()) });
                check("one " + item.Definition.Type + " item removed",
                    s => inventory(l => l.RemoveAll(x => x.Key == id), s),
                    new[] { row(start.Concat(new[] { item.Quantity.ToString(), np }).ToArray()) });
            }

            var level = 0; ryder(m => level = m.Progression.Level, Open(path));
            check("level", s => ryder(m => m.Progression.Level++, s), new[] { row(new[] { "Progression", "", "Level (as in the game)", "Level", (level + 1).ToString(), (level + 2).ToString() }) });
            var rank = 0; ryder(m => rank = m.Progression.SkillGroups[0].SkillLines[0].SkillRanks[0], Open(path));
            check("one skill rank", s => ryder(m => m.Progression.SkillGroups[0].SkillLines[0].SkillRanks[0]++, s),
                new[] { row(new[] { "Progression", "", "Skill rank", "SkillGroups[0].SkillLines[0].SkillRanks[0]", rank.ToString(), (rank + 1).ToString() }) });

            var meta = SaveMetaEntry.GetEntries(Open(path).MetaHeader).First(e => e.DisplayValue == e.Value);
            check("one metadata value", s => { var v = s.MetaHeader.Values; var i = v.FindIndex(x => x.Key == meta.Hash); v[i] = new KeyValuePair<uint, string>(meta.Hash, "changed"); },
                new[] { row(new[] { "Metadata", "", meta.NameText, meta.HashText, meta.Value, "changed" }) });

            Func<SaveFile, Plot> plot = s => s.Data.GetAgent<Agents.PlotAgent>().Plot;
            var b = plot(Open(path)).Bools.First(x => x.Value == false).Key;
            var n = plot(Open(path)).Ints.First();
            var f = plot(Open(path)).Floats.First();
            check("one plot bool", s => plot(s).Bools[b] = true, new[] { row(new[] { "Plot flag", "Boolean", "", b.ToString(), "False", "True" }) });
            check("one plot bool missing", s => plot(s).Bools.Remove(b), new[] { row(new[] { "Plot flag", "Boolean", "", b.ToString(), "False", np }) });
            check("one plot int", s => plot(s).Ints[n.Key]++, new[] { row(new[] { "Plot flag", "Integer", "", n.Key.ToString(), n.Value.ToString(), (n.Value + 1).ToString() }) });
            check("one plot float", s => plot(s).Floats[f.Key] = 1234.5f, new[] { row(new[] { "Plot flag", "Float", "", f.Key.ToString(), f.Value.ToString("G9", CultureInfo.InvariantCulture), "1234.5" }) });

            File.Delete(tempPath);
            Console.WriteLine(fail == 0 ? "ALL COMPARE CHECKS PASS" : fail + " FAILURES");
            return fail == 0 ? 0 : 1;
        }

        // profopts <ProfOpts> <outDir> [<difficulty> <ProfOpts the game wrote with that difficulty for the active character>]...
        private static int ProfOpts(string path, string outDir, string[] known)
        {
            int fail = 0;
            Action<string, bool> check = (name, ok) => { if (!ok) fail++; Console.WriteLine("{0} {1}", ok ? "PASS" : "FAIL", name); };
            Func<Action, string> error = a => { try { a(); return null; } catch (Exception e) { return e.GetType().Name + ": " + e.Message; } };
            var orig = File.ReadAllBytes(path);
            var file = new ProfileOptionsFile(orig);
            for (int i = 0; i < file.Characters.Count; i++)
                Console.WriteLine("character {0}: {1}{2}", i + 1, ProfileOptionsFile.GetDifficultyName(file.Characters[i].Difficulty), file.Characters[i].IsActive ? ", played last" : "");
            var active = file.Characters.Single(c => c.IsActive);

            for (int i = 0; i + 1 < known.Length; i += 2)
                check("difficulty " + known[i] + " gives exactly the file the game wrote",
                    file.WithDifficulty(active.Id, int.Parse(known[i])).SequenceEqual(File.ReadAllBytes(known[i + 1])));
            var all = true;
            foreach (var c in file.Characters)
                for (int d = 0; d < 5; d++)
                {
                    var edited = file.WithDifficulty(c.Id, d);
                    var n = Enumerable.Range(30, orig.Length - 30).Count(i => orig[i] != edited[i]);
                    all &= edited.Length == orig.Length && edited.Take(26).SequenceEqual(orig.Take(26));
                    all &= n == (d == c.Difficulty ? 0 : c.IsActive ? 2 : 1);
                    all &= new ProfileOptionsFile(edited).WithDifficulty(c.Id, c.Difficulty).SequenceEqual(orig);
                }
            check("every character and difficulty: only the digits and the checksum change, and changing back gives the original", all);
            check("the opened file object is unchanged", file.GetBytes().SequenceEqual(orig));
            check("refused: difficulty 5", error(() => file.WithDifficulty(active.Id, 5)) != null);
            check("refused: unknown character", error(() => file.WithDifficulty(1, 2)) != null);

            var latin = Encoding.GetEncoding(28591);
            Func<Func<string, string>, byte[]> change = f =>
            {
                var b = latin.GetBytes(f(latin.GetString(orig)));
                BitConverter.GetBytes(Gibbed.Frostbite3.Common.Hashing.CRC32.Compute(b, 30, b.Length - 30, 0x12345678)).CopyTo(b, 26);
                return b;
            };
            var flipped = (byte[])orig.Clone(); flipped[700] ^= 1;
            var bad = new Dictionary<string, byte[]>
            {
                { "empty file", new byte[0] },
                { "cut short", orig.Take(5000).ToArray() },
                { "extra byte", orig.Concat(new byte[1]).ToArray() },
                { "one changed byte", flipped },
                { "extra comma in the character list", change(s => { var i = s.IndexOf(active.Id + ",") + active.Id.ToString().Length + 1; return s.Substring(0, i) + "," + s.Substring(i + 1); }) },
                { "active difficulty that doesn't match", change(s => { var i = s.IndexOf("\0\0\0GameDifficulty\0") + 22; return s.Substring(0, i) + "7" + s.Substring(i + 1); }) },
                { "missing character list", change(s => s.Replace("GameProfileIdList", "GameProfileIdXXXX")) },
            };
            foreach (var kv in bad)
            {
                var e = error(() => new ProfileOptionsFile(kv.Value));
                check("refused: " + kv.Key + " -> " + e, e != null && e.StartsWith("Save"));
            }

            // writing, on copies
            var copy = Path.Combine(outDir, "copy_" + Guid.NewGuid().ToString("N"));
            var backupDir = copy + "_backups";
            var backups = new BackupStore(backupDir);
            File.WriteAllBytes(copy, orig);
            var want = file.WithDifficulty(active.Id, active.Difficulty == 2 ? 3 : 2);
            var backup = ProfileOptionsFile.Replace(copy, orig, want, backups, "").FilePath;
            check("written, and the backup is the original", File.ReadAllBytes(copy).SequenceEqual(want) && File.ReadAllBytes(backup).SequenceEqual(orig));
            check("refused: the file changed since it was opened", error(() => ProfileOptionsFile.Replace(copy, orig, want, backups, "")) != null && File.ReadAllBytes(copy).SequenceEqual(want));
            check("refused: writing a damaged file", error(() => ProfileOptionsFile.Replace(copy, want, flipped, backups, "")) != null && File.ReadAllBytes(copy).SequenceEqual(want));
            check("no backup, no write", error(() => ProfileOptionsFile.Replace(copy, want, orig, new BackupStore(Path.Combine(copy, "x")), "")) != null && File.ReadAllBytes(copy).SequenceEqual(want));
            File.SetAttributes(copy, FileAttributes.ReadOnly);
            check("read-only file is refused and stays as it is", error(() => ProfileOptionsFile.Replace(copy, want, orig, backups, "")) != null && File.ReadAllBytes(copy).SequenceEqual(want));
            File.SetAttributes(copy, FileAttributes.Normal);
            File.Delete(copy);
            Directory.Delete(backupDir, true);
            check("input file untouched", File.ReadAllBytes(path).SequenceEqual(orig));
            Console.WriteLine(fail == 0 ? "ALL PROFOPTS CHECKS PASS" : fail + " FAILURES");
            return fail == 0 ? 0 : 1;
        }


        // rewrite <file or folder>...  (reads every save and writes it again in memory, plainly and the way the editor's Save
        // does it, with every squad member and item decoded; both must come out identical)
        private static int Rewrite(string[] paths)
        {
            int same = 0, fail = 0;
            foreach (var path in paths.SelectMany(p => Directory.Exists(p) ? Directory.GetFiles(p, "Career*").OrderBy(f => f, StringComparer.Ordinal).ToArray() : new[] { p }))
            {
                string error = null;
                try
                {
                    var bytes = File.ReadAllBytes(path);
                    var save = Open(path);
                    byte[] written;
                    if (save.IsPs4) written = save.SerializePs4();
                    else using (var output = new MemoryStream()) { save.Serialize(output); written = output.ToArray(); }
                    if (written.SequenceEqual(bytes) == false)
                        error = string.Format("different: {0} -> {1} bytes, first at {2}, save version {3}", bytes.Length, written.Length,
                            Enumerable.Range(0, Math.Min(bytes.Length, written.Length)).FirstOrDefault(i => bytes[i] != written[i]), save.Data.SaveVersion);
                    if (error == null)
                    {
                        EditorExport(save, null);
                        if (save.IsPs4) written = save.SerializePs4();
                        else using (var output = new MemoryStream()) { save.Serialize(output); written = output.ToArray(); }
                        if (written.SequenceEqual(bytes) == false)
                            error = string.Format("different after the editor's Save: {0} -> {1} bytes", bytes.Length, written.Length);
                    }
                }
                catch (Exception e) { error = e.GetType().Name + ": " + e.Message; }
                if (error == null) same++;
                else { fail++; Console.WriteLine("FAIL file {0}: {1}", same + fail, error); }
            }
            Console.WriteLine("{0} identical, {1} not", same, fail);
            return fail == 0 ? 0 : 1;
        }


        // recipe  (what a recipe file may and may not contain)
        private static int RecipeTest()
        {
            int fail = 0;
            const string lithium = "game/items/research/materials/mineral/rm_lithium_01", gun = "game/weapons/shotguns/disciple/gun_shotgun_mws_disciple_0";
            Func<string, string> file = edits => "{\"format\":\"mea-recipe\",\"version\":1,\"edits\":[" + edits + "]}";
            Func<string, string> error = text => { try { Recipe.Parse(Encoding.UTF8.GetBytes(text)); return null; } catch (SaveFormatException e) { return e.Message; } };
            Action<string, string, bool> check = (name, text, allowed) =>
            {
                var e = error(text);
                var ok = (e == null) == allowed;
                if (!ok) fail++;
                Console.WriteLine("{0} {1}: {2}", ok ? "PASS" : "FAIL", name, e == null ? "accepted" : "refused, " + (e.Length > 110 ? e.Substring(0, 110) + "..." : e));
            };
            var good = new Dictionary<string, string>
            {
                { "level", "{\"edit\":\"level\",\"member\":\"Ryder\",\"value\":55}" },
                { "skill points", "{\"edit\":\"skill_points\",\"member\":\"Ryder\",\"value\":0}" },
                { "quantity", "{\"edit\":\"quantity\",\"item\":\"" + lithium + "\",\"name\":\"x\",\"value\":100,\"at_least\":true}" },
                { "key", "{\"edit\":\"quantity\",\"item\":\"" + ItemCatalog.AllowedPlotItem + "\",\"value\":25}" },
                { "add", "{\"edit\":\"add\",\"item\":\"" + gun + "7\",\"value\":2,\"custom_name\":\"A\"}" },
                { "rank", "{\"edit\":\"change\",\"item\":\"" + gun + "1\",\"to\":\"" + gun + "7\"}" },
            };
            foreach (var kv in good) check(kv.Key, file(kv.Value), true);
            check("all together", file(string.Join(",", good.Values)), true);
            var bad = new Dictionary<string, string>
            {
                { "empty file", "" },
                { "not JSON", "hello" },
                { "another format", file(good["level"]).Replace("mea-recipe", "x") },
                { "newer version", file(good["level"]).Replace("\"version\":1", "\"version\":2") },
                { "no edits", file("") },
                { "extra text after it", file(good["level"]) + " {}" },
                { "unknown field", file(good["level"].Replace("\"value\"", "\"path\":\"x\",\"value\"")) },
                { "type information", file(good["level"].Replace("{\"edit\"", "{\"$type\":\"System.IO.FileInfo, mscorlib\",\"edit\"")) },
                { "unknown edit", file("{\"edit\":\"plot\",\"value\":1}") },
                { "unknown member", file(good["level"].Replace("Ryder", "Nobody")) },
                { "level 0", file(good["level"].Replace("55", "0")) },
                { "level as text", file(good["level"].Replace("55", "\"a\"")) },
                { "huge number", file(good["quantity"].Replace("100", "99999999999999")) },
                { "negative quantity", file(good["quantity"].Replace("100", "-5")) },
                { "unknown item", file(good["quantity"].Replace("lithium", "xxx")) },
                { "plot widget", file(good["quantity"].Replace(lithium, "game/items/plotitems/remnant_plot_widget")) },
                { "other plot widget", file(good["quantity"].Replace(lithium, "game/items/plotitems/rm_remnant_plotwidget")) },
                { "research project", file(good["quantity"].Replace(lithium, "game/items/research/projects/gear/head/researchproject_gear_helmet_heleuschampion")) },
                { "power", file(good["add"].Replace(gun + "7", "game/powers/throw/power_throw")) },
                { "quantity of a weapon", file(good["quantity"].Replace(lithium, gun + "7")) },
                { "material as copies", file(good["add"].Replace(gun + "7", lithium)) },
                { "51 copies", file(good["add"].Replace("\"value\":2", "\"value\":51")) },
                { "name with a line break", file(good["add"].Replace("\"A\"", "\"A\\nB\"")) },
                { "name too long", file(good["add"].Replace("\"A\"", "\"" + new string((char)65, 65) + "\"")) },
                { "rank of another weapon", file(good["rank"].Replace(gun + "7", "game/weapons/pistols/carnifex/gun_pistol_mws_carnifex_07")) },
                { "change without a change", file("{\"edit\":\"change\",\"item\":\"" + gun + "1\"}") },
                { "one bad edit among good ones", file(good["level"] + "," + good["level"].Replace("55", "0") + "," + good["add"]) },
                { "value that does not belong", file(good["level"].Replace("\"value\"", "\"item\":\"" + lithium + "\",\"value\"")) },
            };
            foreach (var kv in bad) check(kv.Key, kv.Value, false);
            check("too big", file(good["level"]) + new string((char)32, 1100000), false);
            Console.WriteLine(fail == 0 ? "ALL RECIPE CHECKS PASS" : fail + " FAILURES");
            return fail == 0 ? 0 : 1;
        }


        // face <save> <other save>  (face files: same save = identical file, other save, and what is refused)
        private static int FaceTest(string path, string otherPath)
        {
            int fail = 0;
            Action<string, bool> check = (name, ok) => { if (!ok) fail++; Console.WriteLine("{0} {1}", ok ? "PASS" : "FAIL", name); };
            Func<SaveFile, byte[]> write = s =>
            {
                if (s.IsPs4) return s.SerializePs4();
                using (var output = new MemoryStream()) { s.Serialize(output); return output.ToArray(); }
            };
            Func<uint, SaveFile, byte[]> slotBytes = (slot, s) => { int bits; return CustomizationFile.EncodeSlot(CustomizationFile.GetSlot(s.Data, slot), out bits); };
            var orig = File.ReadAllBytes(path);
            foreach (uint slot in new uint[] { 1, 2 })
            {
                var save = Open(path);
                var json = CustomizationJson.Export(save, slot);
                var text = Encoding.UTF8.GetString(json);
                CustomizationFile.ReplaceSlot(save, slot, CustomizationJson.Parse(json).Container);
                check("slot " + slot + ": export + import into the same save gives a byte-identical file (" + json.Length + " bytes of JSON)", write(save).SequenceEqual(orig));
                var meta = SaveMetaEntry.GetEntries(save.MetaHeader).Where(e => e.Name.StartsWith("Profile") && e.Value.Length > 2).Select(e => e.Value);
                check("slot " + slot + ": nothing from the save's details in the file", meta.All(v => text.Contains(v) == false) && text.Contains("Version=") == false);

                var other = Open(otherPath);
                var otherSlot = slot == 1 ? 2u : 1u;
                var untouched = slotBytes(otherSlot, other);
                CustomizationFile.ReplaceSlot(other, slot, CustomizationJson.Parse(json).Container);
                var copy = Path.GetTempFileName();
                File.WriteAllBytes(copy, write(other));
                var back = Open(copy);
                File.Delete(copy);
                check("slot " + slot + ": into the other save, read back the same, other slot untouched", slotBytes(slot, back).SequenceEqual(slotBytes(slot, save)) && slotBytes(otherSlot, back).SequenceEqual(untouched));
            }

            var good = Encoding.UTF8.GetString(CustomizationJson.Export(Open(path), 2));
            Func<string, string> error = s => { try { CustomizationJson.Parse(Encoding.UTF8.GetBytes(s)); return null; } catch (SaveFormatException e) { return e.Message; } };
            Func<string, string, string> swap = (a, b) => { var i = good.IndexOf(a); return i < 0 ? null : good.Substring(0, i) + b + good.Substring(i + a.Length); };
            check("the file itself is accepted", error(good) == null);
            var bad = new Dictionary<string, string>
            {
                { "empty", "" }, { "not JSON", "hello" }, { "a recipe", "{\"format\":\"mea-recipe\",\"version\":1,\"edits\":[]}" },
                { "cut short", good.Substring(0, good.Length / 2) }, { "text after the end", good + "{}" },
                { "newer version", swap("\"version\":1", "\"version\":2") },
                { "unknown part", swap("\"slot\"", "\"x\":1,\"slot\"") },
                { "unknown component", swap("CustomizedHairDesc", "CustomizedOtherDesc") },
                { "type information", swap("\"component\"", "\"$type\":\"System.IO.FileInfo, mscorlib\",\"component\"") },
                { "missing value", swap("\"hairstyle_index\"", "\"hairstyle\"") },
                { "text instead of a number", swap("\"hairstyle_index\":", "\"hairstyle_index\":\"a\",\"b\":") },
                { "short tattoo data", System.Text.RegularExpressions.Regex.Replace(good, "(CustomizedTattooDesc\"[^}]*\"unknown1\":\")[^\"]+", "$1AAAA") },
                { "short bone", System.Text.RegularExpressions.Regex.Replace(good, "(\"bones\":\\[\")[^\"]+", "$1AAAA") },
                { "no components", "{\"format\":\"mea-customization\",\"version\":1,\"slot\":1,\"unknown1\":false,\"unknown2\":null,\"components\":[]}" },
            };
            foreach (var kv in bad)
            {
                var e = kv.Value == null || kv.Value == good ? null : error(kv.Value);
                check("refused: " + kv.Key + " -> " + (e == null ? "ACCEPTED" : e.Length > 90 ? e.Substring(0, 90) : e), e != null);
            }
            check("input file untouched", File.ReadAllBytes(path).SequenceEqual(orig));
            Console.WriteLine(fail == 0 ? "ALL FACE CHECKS PASS" : fail + " FAILURES");
            return fail == 0 ? 0 : 1;
        }

        private static string Hex(byte[] b) { return BitConverter.ToString(b).Replace("-", ""); }
    }
}
