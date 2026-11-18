using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;
using Game.Core;
using Game.Combat;

namespace Game.Stages
{
    // The bag (inventory) and shrine menu: tabs, columns, equipping seals, the offering shop, the map.
    public partial class CampaignDirector
    {
        /// <summary>Open the bag. <paramref name="shrine"/>: "big" (seal, shop, bag, map), "small" (seal, bag, map) or null (map, bag, seal).</summary>
        public void OpenBag(string shrine)
        {
            if (Bag != null) return;
            if (shrine == null && (Over != null || !World.Player || World.Player.Dead || (World.Combat && World.Combat.Exec))) return;
            var tabs = shrine == "big" ? new List<string> { "seal", "shop", "bag", "map" }
                : shrine == "small" ? new List<string> { "seal", "bag", "map" }
                : new List<string> { "map", "bag", "seal" };
            Bag = new BagState { tabs = tabs, tab = shrine != null ? 0 : 1, col = 0, row = 0, shrine = shrine };
            GameClock.Paused = true; Sfx.Ui();
        }

        public void CloseBag()
        {
            if (Bag == null) return;
            Bag = null; GameClock.Paused = false; ApplySeals();
            GameInput.ClearPresses();
            Sfx.Ui();
        }

        /// <summary>Seal slots the equipped seals take.</summary>
        public int SlotUse()
        {
            int n = 0;
            foreach (var id in RunState.Equipped) { var s = Seals.ById(id); if (s != null) n += s.cost; }
            return n;
        }

        public List<BagColumn> BagColumns(string tab)
        {
            var p = World.Player;
            if (tab == "seal")
            {
                var items = new List<BagItem>();
                foreach (var s in Seals.All)
                    items.Add(RunState.Owned.Contains(s.id)
                        ? new BagItem { id = s.id, name = s.name, icon = s.Icon, state = RunState.Equipped.Contains(s.id) ? "equipped" : "owned", tag = GameText.Format("bag.slotCost", "칸 {0}", s.cost) }
                        : new BagItem { id = s.id, name = "?", icon = s.Icon, state = "locked", tag = GameText.Format("bag.slotCost", "칸 {0}", s.cost) });
                return new List<BagColumn>
                {
                    new() { items = items.GetRange(0, Mathf.Min(6, items.Count)) },
                    new() { items = items.Count > 6 ? items.GetRange(6, items.Count - 6) : new List<BagItem>() },
                };
            }
            if (tab == "shop")
            {
                var col = new BagColumn();
                foreach (var it in CampaignData.Shop)
                {
                    bool sold = it.id == "slot" ? RunState.SlotBuys >= it.max : it.id.StartsWith("seal_") ? RunState.Owned.Contains(it.id.Substring(5)) : RunState.Bought.Contains(it.id);
                    col.items.Add(new BagItem { id = it.id, name = it.name, icon = it.icon, cost = it.cost, state = sold ? "sold" : RunState.Souls >= it.cost ? "owned" : "locked", tag = sold ? GameText.Get("bag.offered", "바쳤음") : GameText.Format("bag.price", "魂 {0}", it.cost) });
                }
                return new List<BagColumn> { col };
            }
            if (tab == "bag")
            {
                var body = new BagColumn
                {
                    title = GameText.Get("bag.carried", "몸에 지닌 것"),
                    items =
                    {
                        new BagItem { id = "sword", name = GameText.Get("item.sword", "낡은 칼"), icon = "sword" },
                        new BagItem { id = "gourd", name = GameText.Get("item.gourd", "환약 호리병"), icon = "gourd", tag = p ? $"{p.Potions} / {p.MaxPotions}" : "" },
                        new BagItem { id = "pouch", name = GameText.Get("item.pouch", "부적 주머니"), icon = "pouch", tag = p ? GameText.Format("bag.ammoCount", "{0} / {1}장", p.Ammo, p.MaxAmmo) : "" },
                        new BagItem { id = "shard", name = GameText.Get("item.shard", "환약 조각"), icon = "shard", tag = $"{RunState.Shards % 3} / 3" },
                        new BagItem { id = "souls", name = GameText.Get("item.souls", "엽전"), icon = "souls", tag = $"{RunState.Souls}" },
                    },
                };
                var got = new BagColumn { title = GameText.Get("bag.found", "얻은 것") };
                foreach (var el in new[] { Element.Fire, Element.Bind, Element.Wind })
                {
                    string eid = CampaignData.ElId(el);
                    got.items.Add(RunState.Specials.Contains(el)
                        ? new BagItem { id = eid, name = Seals.ElementName(el), icon = "talisman_" + eid, state = RunState.Special == el ? "equipped" : "owned" }
                        : new BagItem { id = eid, name = "?", icon = "talisman_" + eid, state = "locked" });
                }
                foreach (var kv in CampaignData.Scrolls)
                    got.items.Add(RunState.Scrolls.Contains(kv.Key)
                        ? new BagItem { id = kv.Key, name = GameText.Get("scroll." + kv.Key, kv.Value), icon = "scroll", state = "owned" }
                        : new BagItem { id = kv.Key, name = "?", icon = "scroll", state = "locked" });
                return new List<BagColumn> { body, got };
            }
            // map: the stage list
            var map = new BagColumn();
            foreach (var s in CampaignData.Stages)
            {
                int found = RunState.Secrets.TryGetValue(s.id, out var l) ? l.Count : 0;
                bool here = id == s.id;
                string grade = null;
                foreach (var r in RunState.Results) if (r.id == s.id) { grade = r.grade; break; }
                map.items.Add(new BagItem
                {
                    id = s.id, name = s.name, icon = "map",
                    state = here ? "equipped" : grade != null ? "owned" : "locked",
                    tag = s.secrets > 0 ? $"{found}/{s.secrets}" : "",
                });
            }
            return new List<BagColumn> { map };
        }

        /// <summary>Enter on a bag row: equip or remove a seal, buy an offering, pick the O talisman.</summary>
        public void BagAct(BagItem item)
        {
            if (Bag == null || item == null) return;
            string tab = Bag.Tab;
            var p = World.Player;
            if (tab == "seal")
            {
                if (item.state == "locked") return;
                if (Bag.shrine == null) return;
                var s = Seals.ById(item.id);
                if (s == null) return;
                if (RunState.Equipped.Contains(s.id)) { RunState.Equipped.Remove(s.id); Sfx.Ui(); return; }
                if (SlotUse() + s.cost > RunState.Slots) { Sfx.Deny(); return; }
                RunState.Equipped.Add(s.id); Sfx.Seal();
            }
            else if (tab == "shop")
            {
                var it = CampaignData.ShopById(item.id);
                if (it == null || item.state == "sold") return;
                if (RunState.Souls < it.cost) { Sfx.Deny(); return; }
                RunState.Souls -= it.cost; Sfx.Reward();
                if (it.id == "slot") { RunState.Slots++; RunState.SlotBuys++; }
                else if (it.id == "heal") { RunState.HealBonus += 15; if (p) p.HealBonus = RunState.HealBonus; RunState.Bought.Add("heal"); }
                else if (it.id == "ammo") { RunState.Ammo++; if (p) { p.MaxAmmo++; p.Ammo = p.MaxAmmo; } RunState.Bought.Add("ammo"); }
                else if (it.id == "parryHeal") RunState.Bought.Add("parryHeal");
                else if (it.id.StartsWith("seal_")) RunState.Owned.Add(it.id.Substring(5));
            }
            else if (tab == "bag" && (item.id == "fire" || item.id == "bind" || item.id == "wind") && item.state != "locked")
            {
                RunState.Special = CampaignData.ParseEl(item.id);
                if (p) p.Slot2 = RunState.Special;
                Sfx.Ui();
            }
        }

        // ------------------------------------------------------------ map
        readonly List<Box> solidBoxes = new();

        /// <summary>The current level for the map tab (static terrain cached at Start, the rest live).</summary>
        public MapData Map
        {
            get
            {
                var m = new MapData { level = new Box(0, info ? info.Bottom : -7.2f, info ? info.Width : 12.8f, info ? -info.Bottom : 7.2f) };
                m.solids.AddRange(solidBoxes);
                foreach (var pl in plats) if (pl) m.plats.Add(pl.WorldBox);
                foreach (var b in blocks)
                {
                    if (!b) continue;
                    var box = b.WorldBox;
                    if (b.oneWay) box = new Box(box.xMin, box.yMax - OneWayPlatform.Thickness, box.Width, OneWayPlatform.Thickness);
                    m.blocks.Add(new MapBlock { box = box, on = b.On, oneWay = b.oneWay, gate = gate && gate.block == b });
                }
                foreach (var c in covers) if (c && !c.found) m.covers.Add(c.WorldBox);
                foreach (var c in checks) if (c) m.checks.Add(new MapCheck { pos = c.Pos, reached = c.reached });
                if (shrine) m.shrine = shrine.Pos;
                if (oath && oath.state != OathState.Won) m.oath = oath.FoePos;
                if (info && info.exitX < info.Width) m.exitX = info.exitX;
                if (World.Player) m.player = World.Player.Feet;
                return m;
            }
        }

        // the Ground tilemap as boxes: runs per row, merged down while they line up
        void CacheSolids()
        {
            solidBoxes.Clear();
            int ground = LayerMask.NameToLayer("Ground");
            foreach (var tm in FindObjectsByType<Tilemap>(FindObjectsSortMode.None))
            {
                if (tm.gameObject.layer != ground) continue;
                tm.CompressBounds();
                var bounds = tm.cellBounds;
                var cs = tm.layoutGrid ? tm.layoutGrid.cellSize : new Vector3(StageInfo.Tile, StageInfo.Tile);
                var open = new Dictionary<(int, int), int>(); // (x0, x1) -> index of the box growing downwards
                for (int y = bounds.yMax - 1; y >= bounds.yMin; y--)
                {
                    var next = new Dictionary<(int, int), int>();
                    int x = bounds.xMin;
                    while (x < bounds.xMax)
                    {
                        if (!tm.HasTile(new Vector3Int(x, y, 0))) { x++; continue; }
                        int x0 = x;
                        while (x < bounds.xMax && tm.HasTile(new Vector3Int(x, y, 0))) x++;
                        var w = tm.CellToWorld(new Vector3Int(x0, y, 0));
                        if (open.TryGetValue((x0, x), out int bi))
                        {
                            var b = solidBoxes[bi];
                            b.yMin = w.y; solidBoxes[bi] = b;
                            next[(x0, x)] = bi;
                        }
                        else
                        {
                            solidBoxes.Add(new Box(w.x, w.y, (x - x0) * cs.x, cs.y));
                            next[(x0, x)] = solidBoxes.Count - 1;
                        }
                    }
                    open = next;
                }
            }
        }
    }
}
