using UnityEngine;
using Game.Core;

namespace Game.Player
{
    // Drawing (prototype Player.draw). Runs on real time, so it keeps going in hitstop and the execution cinematic.
    public partial class PlayerController
    {
        static readonly Color GuardRing = new(1f, 1f, 1f, 0.3f);
        // the backgrounds are bright, so the dots are ink: a filled dot per charge left, a thin ring per spent one
        static readonly Color DashFull = new(0.04f, 0.04f, 0.05f, 0.9f), DashEmpty = new(0.04f, 0.04f, 0.05f, 0.45f);

        public void RealTick(float dtR)
        {
            if (!Sprite) return;
            if (Hidden)
            {
                // the soul is flying back to the shrine: no body, no ribbon
                Sprite.Hide();
                if (ribbonBatch) { ribbonBatch.Clear(); ribbonBatch.Flush(); }
                return;
            }
            float gameNow = World.Now;
            // the cinematic stops game time, so hold the execution pose here too
            if (State == "execute") Sprite.Set("atk1", 5);

            bool blink = State != "dead" && gameNow < IframesUntil && State != "dodge" && State != "execute" && State != "ultimate" && Mathf.FloorToInt(gameNow * 20) % 2 == 0;
            float a = State == "dodge" ? 0.6f : blink ? 0.45f : 1f;
            var p = Feet;
            int side = Sgn(World.CamCenterX - p.x); if (side == 0) side = 1;
            Sprite.Draw(Facing, BodyColor(), World.Rim, side, a, Tuning.slashLayerTint);

            if (!ribbonBatch) return;
            PinBatch();
            ribbonBatch.Clear();
            // the old procedural headband; the drawn character wears a gat with red beads instead
            if (Tuning.headRibbon)
            {
                var anchor = new Vector2(p.x - Facing * 0.06f, p.y + H * 0.74f);
                float vx = Motor ? Motor.Vx : 0f;
                ribbon.Update(anchor, dtR, -vx * 0.9f - Facing * 0.6f);
                ribbon.Draw(ribbonBatch, Palette.Red, a);
            }
            if (State == "guard" || (State == "parry" && !ParrySucceeded))
            {
                var c = Chest();
                ribbonBatch.Arc(c + new Vector2(Facing * 0.3f, 0), 0.3f, 0, Mathf.PI * 2, 0.02f, GuardRing);
            }
            // dash charges: small dots over the gat, shown only while a charge is missing
            int max = Mathf.Max(1, Tuning.dashCharges);
            if (!Dead && DashCharges < max)
            {
                for (int i = 0; i < max; i++)
                {
                    var dc = new Vector2(p.x + (i - (max - 1) * 0.5f) * 0.11f, p.y + H * 1.1f);
                    bool full = i < DashCharges;
                    ribbonBatch.Arc(dc, full ? 0.022f : 0.026f, 0, Mathf.PI * 2, full ? 0.044f : 0.012f, full ? DashFull : DashEmpty);
                }
            }
            ribbonBatch.Flush();
        }
    }
}
