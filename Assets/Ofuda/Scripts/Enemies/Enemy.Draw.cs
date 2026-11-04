using System.Collections.Generic;
using UnityEngine;
using Ofuda.Core;

namespace Ofuda.Enemies
{
    // Drawing (prototype Enemy.draw / drawGauge): silhouette with telegraph outline glow, the
    // monk's shield, the elite cord, boss knots, talismans on the body and the head gauge.
    // Runs on real time so it keeps drawing through hitstop.
    public partial class Enemy
    {
        static readonly List<Vector2> pts = new();

        public void RealTick(float realDt)
        {
            if (!inited || !Sprite) return;
            if (Deco) { Deco.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); Deco.Clear(); }
            if (State == "dead" || Removed || State == "dying")
            {
                Sprite.Hide();
                if (Deco) Deco.Flush();
                return;
            }
            var feet = Feet;
            float alpha = State == "enter" ? Mathf.Min(1, St * 4) : 1;
            int side = SgnOr(World.CamCenterX - feet.x, 1);
            bool showFx = (State == "act" || State == "rec") && Atk != null && !Atk.noFx;
            Color? glow = null; float glowA = 0;
            if (State == "wind" && Atk != null)
            {
                float left = Atk.wind / SpeedMul() - St;
                if (Atk.red) { glow = Palette.Red; glowA = 0.55f + Mathf.Sin(World.Now * 30) * 0.25f; }
                else if (left <= 0.24f) { glow = Color.white; glowA = 0.9f; }
            }
            var body = BodyColor();
            Sprite.Draw(Facing, body, World.Rim, side, alpha, showFx ? (Atk.red ? Palette.Red : Color.white) : (Color?)null, glow, glowA);
            if (Deco) { DrawDeco(Deco, side, body); Deco.Flush(); }
            // World.WorldUi is cleared at order 790 and flushed at 850 by CombatDirector
            if (World.WorldUi) DrawGauge(World.WorldUi);
        }

        void DrawDeco(ShapeBatch g, int side, Color body)
        {
            float s = H / 1.4f, real = World.Real;
            // knight stand-in carries a drawn shield until it burns
            if (Def.shield && ShieldUp && State != "sealed")
            {
                var c = Chest();
                float x = c.x + Facing * 0.26f * s, y = c.y - 0.08f * s;
                var rim = World.Rim;
                RoundRect(g, x - 0.15f * s - side * 0.02f, y - 0.30f * s + 0.02f, 0.30f * s, 0.64f * s, 0.06f, new Color(rim.r, rim.g, rim.b, 0.7f));
                RoundRect(g, x - 0.15f * s, y - 0.30f * s, 0.30f * s, 0.64f * s, 0.06f, body);
            }
            if (Elite && State != "sealed")
            {
                // red knot cord: the oath-duel elite
                var h = Hip(); float wave = Mathf.Sin(real * 6) * 0.04f * s, w = 0.04f * s;
                var k = new Vector2(h.x - Facing * 0.08f * s, h.y);
                g.Arc(k, 0.05f * s, 0, Mathf.PI * 2, w, Palette.Red);
                g.Line(new Vector2(k.x, h.y - 0.04f * s), new Vector2(h.x - Facing * 0.26f * s + wave, h.y - 0.30f * s), w, Palette.Red);
                g.Line(new Vector2(k.x, h.y - 0.04f * s), new Vector2(h.x - Facing * 0.34f * s - wave, h.y - 0.20f * s), w, Palette.Red);
            }
            if (IsBoss)
            {
                var h = Hip(); float w = 0.04f * s;
                for (int i = 0; i < Knots; i++)
                {
                    float kx = h.x - Facing * (0.08f + i * 0.12f) * s;
                    g.Arc(new Vector2(kx, h.y), 0.05f * s, 0, Mathf.PI * 2, w, Palette.Red);
                    g.Line(new Vector2(kx, h.y - 0.04f * s), new Vector2(kx - Facing * 0.08f * s, h.y - (0.30f + i * 0.06f) * s), w, Palette.Red);
                }
            }
            bool sealedNow = State == "sealed";
            for (int i = 0; i < Seals.Count; i++)
            {
                var p = SealPos(i);
                var el = Seals[i];
                float wob = -Mathf.Sin(real * 9 + i) * 0.12f; // prototype rotation is y-down
                Color col = el switch
                {
                    Element.Fire => Palette.Hex(0xff5a1f),
                    Element.Bind => Palette.Hex(0xb02090),
                    Element.Wind => Palette.Hex(0xe0e8ff),
                    Element.Shadow => Palette.Hex(0x3a1a4a),
                    _ => Palette.Talisman,
                };
                float gl = sealedNow ? 0.5f + Mathf.Sin(real * 12) * 0.3f : 0;
                bool burning = nextBurnAt > 0 && i == 0 && !sealedNow;
                float w = 0.06f * s, hh = 0.11f * s, cs = Mathf.Cos(wob), sn = Mathf.Sin(wob);
                if (gl > 0) g.Circle(p, 0.16f * s, new Color(Palette.Red.r, Palette.Red.g, Palette.Red.b, gl * 0.5f));
                pts.Clear();
                foreach (var (cx, cy) in new[] { (-w, -hh), (w, -hh), (w, hh), (-w, hh) })
                    pts.Add(new Vector2(p.x + cx * cs - cy * sn, p.y + cx * sn + cy * cs));
                g.Poly(pts, burning ? Palette.Hex(0xff8a3a) : col);
                var ink = Palette.TalismanInk; ink.a = 0.9f;
                g.Line(new Vector2(p.x, p.y - hh * 0.6f), new Vector2(p.x, p.y + hh * 0.6f), 0.015f * s, ink);
            }
        }

        /// <summary>Nine Sols style arc gauge over the head: one segment per required talisman, hp bar under it.</summary>
        public void DrawGauge(ShapeBatch g)
        {
            if (!Alive() || IsBoss || State == "enter" || (!Engaged && Seals.Count == 0)) return;
            var hc = Head();
            var c = new Vector2(hc.x, hc.y + 0.3f);
            float real = World.Real;
            int n = Req;
            // angles worked out as in the prototype (y-down), negated when drawn
            float span = Mathf.PI * 0.62f, start = -Mathf.PI / 2 - span / 2;
            const float segGap = 0.06f, r = 0.26f;
            int per = CombatTuning.I.hitsPerSeal;
            for (int i = 0; i < n; i++)
            {
                float a0 = start + span / n * i + segGap / 2, a1 = start + span / n * (i + 1) - segGap / 2;
                g.Arc(c, r, -a0, -a1, 0.05f, new Color(0, 0, 0, 0.45f));
                float fill = 0;
                if (i < Seals.Count) fill = 1; else if (i == Seals.Count) fill = Partial / (float)per;
                if (fill > 0)
                {
                    bool burning = i == 0 && nextBurnAt > 0 && State != "sealed";
                    Color col = State == "sealed" ? (Mathf.FloorToInt(real * 10) % 2 != 0 ? Color.white : Palette.Red) : burning ? Palette.Hex(0xff9a50) : Palette.Red;
                    col.a = fill < 1 ? 0.55f : 1f;
                    g.Arc(c, r, -a0, -(a0 + (a1 - a0) * fill), fill < 1 ? 0.03f : 0.05f, col);
                }
            }
            if (Hp < MaxHp)
            {
                const float w = 0.46f;
                float x = c.x - w / 2, yTop = c.y - 0.1f;
                g.Rect(x - 0.01f, yTop - 0.04f, w + 0.02f, 0.05f, new Color(0, 0, 0, 0.55f));
                g.Rect(x, yTop - 0.03f, w * Hp / MaxHp, 0.03f, Palette.Hex(0xf3ece2, 0.9f));
            }
            if (State == "sealed")
            {
                float left = Mathf.Max(0, SealedUntil - World.Now);
                g.Star(new Vector2(c.x, c.y + 0.06f), 0.09f, 0.02f, new Color(1, 1, 1, Mathf.Clamp01(0.7f + Mathf.Sin(real * 14) * 0.3f)));
                float k = Mathf.Min(1, left / CombatTuning.I.sealedTime);
                g.Arc(c, r + 0.07f, Mathf.PI / 2, Mathf.PI / 2 - Mathf.PI * 2 * k, 0.02f, new Color(1, 1, 1, 0.6f));
            }
        }

        // filled rect with round corners (prototype fillRoundedRect); x, y is the bottom-left
        static void RoundRect(ShapeBatch g, float x, float y, float w, float h, float rad, Color col)
        {
            rad = Mathf.Min(rad, w / 2, h / 2);
            pts.Clear();
            void Corner(float cx, float cy, float a0)
            {
                for (int i = 0; i <= 3; i++) { float a = a0 + i * (Mathf.PI / 2) / 3; pts.Add(new Vector2(cx + Mathf.Cos(a) * rad, cy + Mathf.Sin(a) * rad)); }
            }
            Corner(x + w - rad, y + rad, -Mathf.PI / 2);
            Corner(x + w - rad, y + h - rad, 0);
            Corner(x + rad, y + h - rad, Mathf.PI / 2);
            Corner(x + rad, y + rad, Mathf.PI);
            g.Poly(pts, col);
        }
    }
}
