using UnityEngine;
using Game.Core;

namespace Game.Player
{
    // Drawing (prototype Player.draw). Runs on real time, so it keeps going in hitstop and the execution cinematic.
    public partial class PlayerController
    {
        static readonly Color GuardRing = new(1f, 1f, 1f, 0.3f);

        public void RealTick(float dtR)
        {
            if (!Sprite) return;
            float gameNow = World.Now;
            // the cinematic stops game time, so hold the execution pose here too
            if (State == "execute") Sprite.Set("atk1", 5);

            bool blink = State != "dead" && gameNow < IframesUntil && State != "dodge" && State != "execute" && Mathf.FloorToInt(gameNow * 20) % 2 == 0;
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
            ribbonBatch.Flush();
        }
    }
}
