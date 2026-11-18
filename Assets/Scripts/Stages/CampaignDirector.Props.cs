using System.Collections.Generic;
using UnityEngine;
using Game.Core;
using Game.Combat;

namespace Game.Stages
{
    // Pickups, jars, thickets, the felling bamboo, secret covers and the per-frame prop drawing.
    public partial class CampaignDirector
    {
        void UpdatePickups()
        {
            var pf = World.Player.Feet;
            for (int i = 0; i < pickups.Count; i++)
            {
                var it = pickups[i];
                if (!it || !it.Available) continue;
                if (Mathf.Abs(pf.x - it.Pos.x) < 0.46f && Mathf.Abs((pf.y + 0.5f) - (it.Pos.y + 0.4f)) < 0.7f) Collect(it);
            }
        }

        void Collect(Pickup it)
        {
            var p = World.Player;
            it.taken = true; Sfx.Reward();
            if (World.FxTop) World.FxTop.Ring(it.Pos + new Vector2(0, 0.4f), 0.1f, 0.8f, Color.white, 0.4f, 0.04f);
            switch (it.kind)
            {
                case PickupKind.Seal:
                {
                    var s = Seals.ById(it.refId);
                    if (s == null) { Debug.LogWarning($"[Game] unknown seal '{it.refId}' on pickup {it.name}"); break; }
                    RunState.Owned.Add(s.id);
                    Card(s.Icon, GameText.Get("seal." + s.id, s.name), "desc." + s.id);
                    break;
                }
                case PickupKind.Shard:
                    RunState.Shards++;
                    if (RunState.Shards % 3 == 0)
                    {
                        RunState.Potions++; p.MaxPotions++; p.Potions = p.MaxPotions;
                        Card("gourd", GameText.Get("item.gourdUp", "호리병이 커졌습니다"), "desc.gourdUp", "조각이 다 모여 호리병에 한 모금이 더 들어갑니다.");
                    }
                    else Card("shard", GameText.Get("item.shard", "환약 조각") + $"  {RunState.Shards % 3} / 3", "desc.shard");
                    break;
                case PickupKind.Bundle:
                    RunState.Ammo++; p.MaxAmmo++; p.Ammo = p.MaxAmmo;
                    Card("pouch", GameText.Get("item.bundle", "부적 묶음"), "desc.ammo");
                    break;
                case PickupKind.Scroll:
                    RunState.Scrolls.Add(it.id);
                    Card("scroll", GameText.Get("scroll." + it.id, CampaignData.Scrolls.TryGetValue(it.id, out var sn) ? sn : it.id), "desc." + it.id);
                    break;
                case PickupKind.Special:
                {
                    var el = CampaignData.ParseEl(it.refId);
                    if (!RunState.Specials.Contains(el)) RunState.Specials.Add(el);
                    RunState.Special = el; p.Slot2 = el;
                    string eid = CampaignData.ElId(el);
                    Card("talisman_" + eid, Seals.ElementName(el), "desc." + eid);
                    break;
                }
                case PickupKind.Ultimate:
                    RunState.UnlockUltimate();
                    break;
                case PickupKind.Potion:
                    // not in the prototype: one gourd refilled
                    p.Potions = Mathf.Min(p.MaxPotions, p.Potions + 1);
                    Card("gourd", GameText.Get("item.potion", "환약 한 모금"), "desc.potion", "호리병에 환약이 한 모금 찼습니다.");
                    break;
            }
        }

        /// <summary>The 획득 card: the item's picture, its name and its description (game_text desc.* row).</summary>
        static void Card(string icon, string name, string descKey, string fallback = "")
        {
            Game.UI.ItemCard.Show(Game.UI.UiUtil.Icon(icon, false), name, GameText.Get(descKey, fallback));
        }

        // ------------------------------------------------------------ Combat hooks
        void OnBlade(Box box, HashSet<object> hit)
        {
            var p = World.Player;
            foreach (var j in jars)
            {
                if (!j || j.broken || hit.Contains(j)) continue;
                if (!box.Overlaps(j.HitBox)) continue;
                hit.Add(j); j.broken = true; RunState.Souls += j.souls;
                // now and then a talisman tucked in the jar, when the pouch is not full
                if (p && p.Ammo < p.MaxAmmo && Random.value < 0.3f) p.Ammo++;
                Sfx.Shatter(); World.Shake(0.02f, 0.06f);
                var c = j.Pos + new Vector2(0, 0.26f);
                if (World.Fx)
                {
                    // painted clay shards thrown out and falling, a puff of dust, a few coin glints
                    World.Fx.Burst(c, 9, Color.white, 3.4f, PartKind.Shard, new PartOpts(size: 0.06f, grav: -11f, max: 0.9f, drag: 1f));
                    World.Fx.Burst(c, 6, new Color(0.35f, 0.3f, 0.26f, 0.5f), 1.2f, PartKind.Ink, new PartOpts(size: 0.12f, grav: 0.4f, max: 0.5f));
                    World.Fx.Burst(c, 8, Palette.Hex(0xfff2d0), 2.2f, PartKind.Dot, new PartOpts(size: 0.03f, grav: 1.6f, max: 0.9f));
                }
            }
            foreach (var t in thickets)
            {
                if (!t) continue;
                var b = t.Block;
                if (!b || !b.On || hit.Contains(t)) continue;
                var bb = b.WorldBox;
                if (!box.Overlaps(bb)) continue;
                hit.Add(t); t.hits++;
                Sfx.Chop(); World.Shake(0.02f, 0.06f);
                float dx = p ? p.Feet.x - bb.xMin : 0;
                if (World.Fx) World.Fx.Directional(new Vector2(bb.Center.x, (p ? p.Feet.y : bb.yMin) + 0.6f), 10, Palette.Hex(0x1a1a0e), dx > 0 ? -1 : dx < 0 ? 1 : 0, 1.2f, 4.2f, PartKind.Ink, new PartOpts(size: 0.04f, grav: -6f, max: 0.6f));
                if (t.Hp <= 0)
                {
                    b.On = false; Sfx.Burn(); World.Shake(0.04f, 0.15f);
                    if (World.Fx) World.Fx.Burst(bb.Center, 30, Palette.Ink, 3.2f, PartKind.Ink, new PartOpts(size: 0.06f, grav: -7f, max: 0.9f));
                }
            }
            if (bamboo && bamboo.Standing && box.Overlaps(bamboo.BladeBox)) Fell();
        }

        bool OnProj(Proj pr)
        {
            if (pr.owner != Proj.Owner.Player) return false;
            if (bamboo && bamboo.Standing && bamboo.ProjBox.Contains(pr.pos)) { Fell(); return true; }
            foreach (var t in thickets)
            {
                if (!t) continue;
                var b = t.Block;
                if (b && b.On && b.WorldBox.Contains(pr.pos))
                {
                    if (World.Fx) World.Fx.Burst(pr.pos, 6, Palette.Talisman, 1.2f, PartKind.Paper, new PartOpts(size: 0.025f, grav: -3f, max: 0.4f));
                    return true;
                }
            }
            return false;
        }

        // ------------------------------------------------------------ felling bamboo
        void Fell()
        {
            bamboo.state = BambooState.Fall; bamboo.av = 0.3f; Sfx.Timber(); World.Shake(0.03f, 0.1f);
            if (World.Fx) World.Fx.Burst(bamboo.Base + new Vector2(0, 0.2f), 16, Palette.Ink, 2.6f, PartKind.Ink, new PartOpts(size: 0.04f, grav: -6f, max: 0.5f));
            World.Telemetry("bambooCut");
        }

        void UpdateBamboo(float dt)
        {
            if (!bamboo || bamboo.state != BambooState.Fall) return;
            bamboo.av += 3.2f * dt; bamboo.ang += bamboo.av * dt;
            if (bamboo.ang < Mathf.PI / 2) return;
            bamboo.ang = Mathf.PI / 2; bamboo.state = BambooState.Down;
            if (bamboo.bridge) bamboo.bridge.On = true;
            Sfx.Drum(); World.Shake(0.1f, 0.35f);
            if (World.Fx)
                for (int i = 0; i < 8; i++)
                    World.Fx.Burst(bamboo.Base - new Vector2(bamboo.length * (i / 8f), 0), 6, Palette.Ink, 2f, PartKind.Ink, new PartOpts(size: 0.05f, grav: -5f, max: 0.6f));
        }

        // ------------------------------------------------------------ secret covers
        void UpdateCovers(float dt)
        {
            var pf = World.Player.Feet;
            foreach (var c in covers)
            {
                if (!c) continue;
                var b = c.WorldBox;
                bool inside = InBox(b, pf + new Vector2(0, 0.6f));
                if (inside && !c.found)
                {
                    c.found = true;
                    if (c.secret)
                    {
                        var arr = RunState.SecretsOf(id);
                        if (!arr.Contains(c.secretId)) arr.Add(c.secretId);
                        Sfx.Reward();
                    }
                }
                // a rock room stays dim inside so it still reads as a cave; a leaf canopy thins out
                // while the player fights underneath it, so it never blacks out the top of the screen
                bool rock = c.style == CoverStyle.Rock;
                bool under = !rock && pf.x > b.xMin - 1.2f && pf.x < b.xMax + 1.2f && pf.y < b.yMin;
                float shut = rock ? 1f : under ? 0.5f : 0.85f;
                float target = inside ? (rock ? 0.3f : 0f) : c.found ? Mathf.Min(shut, 0.35f) : shut;
                c.a += (target - c.a) * Mathf.Min(1, dt * 5);
            }
        }

        // ------------------------------------------------------------ drawing (real time)
        void DrawProps()
        {
            float now = GameClock.Real;
            foreach (var j in jars) if (j) j.Draw(now);
            foreach (var pk in pickups) if (pk) pk.Draw(now);
            foreach (var c in checks) if (c) c.Draw(now);
            foreach (var t in thickets) if (t) t.Draw();
            foreach (var c in covers) if (c) c.Draw(now);
            if (bamboo) bamboo.Draw(now);
            DrawRopes();
        }

        // red arena ropes at the locked walls (a cue, drawn as shapes)
        void DrawRopes()
        {
            if (!ropes) return;
            ropes.Clear();
            bool arena = fighting && cur, duel = oath && oath.state == OathState.Fight;
            if (arena || duel)
            {
                float fy = arena ? cur.floor : oath.FoePos.y;
                float a = arena ? cur.min : oath.min, b = arena ? cur.max : oath.max;
                var red = Palette.Red; red.a = 0.85f;
                foreach (float x in new[] { a, b })
                {
                    for (int i = 0; i < 5; i++)
                    {
                        float y = fy + 4.2f - i * 0.8f;
                        ropes.Line(new Vector2(x - 0.08f, y), new Vector2(x + 0.08f, y - 0.4f), 0.04f, red);
                    }
                    ropes.Line(new Vector2(x, fy + 4.6f), new Vector2(x, fy), 0.02f, new Color(0, 0, 0, 0.6f));
                }
            }
            ropes.Flush();
        }
    }
}
