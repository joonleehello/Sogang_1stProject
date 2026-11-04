using System.Collections.Generic;
using UnityEngine;
using Ofuda.Combat;
using Ofuda.Core;

namespace Ofuda.Enemies
{
    // State machine, spacing and attack choice (prototype Enemy.update / tryAttack / startActive /
    // endActive / finishAttack, spec 4-1, 4-4, 4-5).
    public partial class Enemy
    {
        static readonly List<EnemyAttack> opts = new();

        void Think(float dt)
        {
            float now = World.Now;
            float sm = SpeedMul();
            St += dt;
            var pl = World.Player;
            var feet = Feet;
            Vector2 pf = pl ? pl.Feet : feet;
            float dx = pf.x - feet.x, dist = Mathf.Abs(dx), dy = pf.y - feet.y;
            bool sameFloor = Mathf.Abs(dy) < 0.9f;
            if (!Engaged && !Dormant && pl && Hypot(dx, dy * 1.4f) < Def.engageRange) { Engaged = true; Cd = Mathf.Max(Cd, 0.5f); }
            if (Engaged && !Dormant && !Pinned && Hypot(dx, dy) > 15f) Engaged = false;

            void Face() { if (Mathf.Abs(dx) > 0.06f) Facing = Sgn(dx); }
            void TurnToward()
            {
                int w = SgnOr(dx, Facing);
                if (w == Facing || Mathf.Abs(dx) < 0.06f) { turnT = 0; return; }
                turnT += dt;
                if (turnT >= react) { Facing = w; turnT = 0; react = 0.16f + Rng.Value * 0.14f; }
            }

            // talisman decay: unattended seals burn away one by one
            var T = CombatTuning.I;
            if (Seals.Count > 0 && State != "sealed" && Vulnerable())
            {
                float delay = T.decayDelay + (World.Passives.Contains("slowBurn") ? 1.5f : 0) + (Seals.Contains(Element.Fire) ? 0.8f : 0);
                if (now - lastSealAt > delay && now >= nextBurnAt)
                {
                    if (nextBurnAt > 0)
                    {
                        var p = SealPos(0);
                        Seals.RemoveAt(0); Sfx.Burn();
                        FxBack?.Burst(p, 10, Palette.Hex(0xff8a3a), 0.9f, PartKind.Ash, new PartOpts(size: 0.03f, grav: 1.6f, max: 0.8f));
                    }
                    nextBurnAt = now + T.burnInterval * (IsBoss ? 0.8f : 1f);
                }
            }
            if (Partial > 0 && now - lastSealAt > T.decayDelay) Partial = 0;

            switch (State)
            {
                case "enter":
                {
                    Face();
                    runT += dt; Anim("run", SilhouetteSprite.LoopF(Frames("run"), 12, runT));
                    vx = Facing * Def.speed * 1.4f;
                    var b = World.Bounds;
                    if ((feet.x > b.min + 0.6f && feet.x < b.max - 0.6f) || St > 0.5f) Set("idle");
                    break;
                }
                case "idle":
                case "move":
                {
                    if (!Engaged)
                    {
                        vx *= Mathf.Exp(-dt * 8);
                        Anim("idle", SilhouetteSprite.LoopF(Frames("idle"), Def.idleFps, World.Real + feet.x));
                        break;
                    }
                    TurnToward();
                    Cd -= dt * sm;
                    bool facingPlayer = Sgn(dx) == Facing;
                    // spacing goal re-rolled now and then; enemies waiting their turn hang back a step
                    if (now >= wantUntil)
                    {
                        want = Def.pref + (Rng.Value * 0.7f - 0.25f);
                        wantUntil = now + 1.2f + Rng.Value * 1.8f;
                        if (Rng.Value < 0.25f) holdUntil = now + 0.4f + Rng.Value * 0.6f; // watch for a moment
                    }
                    bool waiting = false;
                    if (!IsBoss) foreach (var o in World.Enemies) if (o != this && o && o.hasToken) { waiting = true; break; }
                    float err = dist - (want + (waiting ? 0.9f : 0));
                    float mv = 0;
                    if (now >= holdUntil && Mathf.Abs(err) > 0.26f && sameFloor) mv = Sgn(err) * SgnOr(dx, Facing);
                    if (Def.retreatRange > 0 && dist < Def.retreatRange) mv = -SgnOr(dx, Facing);
                    foreach (var o in World.Enemies)
                        if (o != this && o && o.Alive() && Mathf.Abs(o.Feet.x - feet.x) < 0.8f) mv += Sgn(feet.x - o.Feet.x) * 0.6f;
                    // walk when close, run when far
                    float pace = Mathf.Abs(err) > 1.8f ? 1f : 0.5f;
                    float target = mv * Def.speed * sm * pace;
                    if (onGround) vx += (target - vx) * Mathf.Min(1, dt * 6);
                    // read the player's swing: sometimes step out of it
                    if (pl && pl.State == "attack" && pl.Atk != null && pl.St < pl.Atk.wind && dist < 1.7f && facingPlayer
                        && now >= evadeReadyAt && !IsBoss && Def.evades)
                    {
                        evadeReadyAt = now + 1.4f;
                        if (Rng.Value < 0.3f) { vx = -Facing * 3.8f; Tel("enemyEvade"); }
                    }
                    if (!onGround) Anim(Motor.Vy > 0 ? "jump" : "fall", 0);
                    else if (Mathf.Abs(vx) > 0.25f)
                    {
                        bool back = Sgn(vx) != Facing;
                        runT += dt * Mathf.Abs(vx) / 2f * (back ? -1 : 1);
                        Anim("run", SilhouetteSprite.LoopF(Frames("run"), pace < 1 ? 9 : 13, Mathf.Abs(runT)));
                    }
                    else Anim("idle", SilhouetteSprite.LoopF(Frames("idle"), Def.idleFps, World.Real + feet.x));
                    if (Cd <= 0 && onGround && facingPlayer) TryAttack(dist, dy);
                    break;
                }
                case "wind":
                {
                    var a = Atk;
                    if (a == null) { Set("idle"); break; }
                    float wind = a.wind / sm;
                    if (St < 0.06f && Mathf.Abs(dx) > 0.6f) Face();
                    vx *= Mathf.Exp(-dt * 10);
                    AtkFrames(a, 'w', St, wind);
                    if (!a.red && !glinted && St >= wind - 0.22f)
                    {
                        glinted = true; Sfx.Glint();
                        FxFront?.Star(Tip(), 0.3f * H / 1.4f, Color.white, 0.24f);
                        Tel("glint", $"\"atk\":\"{a.id}\",\"lead\":0.22");
                    }
                    if (St >= wind) StartActive();
                    break;
                }
                case "act":
                {
                    var a = Atk;
                    if (a == null) { Set("idle"); break; }
                    if (a.leap)
                    {
                        if (Motor.Vy > 0) Anim("jump", 1); else AtkFrames(a, 'a', St, 0.35f);
                        if (onGround && St > 0.05f) { EndActive(); break; }
                    }
                    else
                    {
                        AtkFrames(a, 'a', St, a.act);
                        vx *= Mathf.Exp(-dt * 7);
                        if (St >= a.act) EndActive();
                    }
                    break;
                }
                case "rec":
                {
                    vx *= Mathf.Exp(-dt * 9);
                    var a = Atk;
                    float rec = (a != null ? a.rec : 0.5f) / sm;
                    if (a != null) AtkFrames(a, 'r', St, rec * 0.6f);
                    if (a != null && St > rec * 0.6f) Anim("idle", 0);
                    if (St >= rec)
                    {
                        if (a != null && !string.IsNullOrEmpty(a.chain) && Rng.Value < a.chainP + Phase * 0.2f && hasToken)
                        {
                            var next = Def.Find(a.chain);
                            if (next != null) { Atk = next; glinted = false; Set("wind"); break; }
                        }
                        FinishAttack();
                    }
                    break;
                }
                case "parried":
                {
                    Anim("hit", SilhouetteSprite.SpanF(0, Frames("hit") - 1, St, Def.parriedTime * 0.7f));
                    vx *= Mathf.Exp(-dt * 6);
                    if (St >= Def.parriedTime) { Set("idle"); Cd = 0.35f; }
                    break;
                }
                case "flinch":
                {
                    Anim("hit", 0); vx *= Mathf.Exp(-dt * 10);
                    if (St > 0.16f) Set("idle");
                    break;
                }
                case "bound":
                {
                    vx = 0;
                    if (now >= BoundUntil) Set("idle");
                    break;
                }
                case "block":
                {
                    Face(); vx *= Mathf.Exp(-dt * 10);
                    var first = Def.attacks[0];
                    Anim(first.anim, first.wf.y);
                    if (now >= blockUntil)
                    {
                        // immediate counter: a short white attack the player has to read
                        EnemyAttack counter = null;
                        foreach (var a in Def.attacks) if (!a.red && a.proj == EnemyProj.None && !a.leap && a.weight > 0) { counter = a; break; }
                        counter ??= first;
                        if (World.RequestToken(this))
                        {
                            Atk = counter.Clone(); Atk.wind = Mathf.Min(counter.wind, 0.34f);
                            glinted = false; Set("wind");
                        }
                        else Set("idle");
                    }
                    break;
                }
                case "sealed":
                {
                    Anim(Def.kneelAnim, SilhouetteSprite.SpanF(0, Def.kneelFrame, St, 0.25f));
                    vx *= Mathf.Exp(-dt * 6);
                    if (now >= SealedUntil)
                    {
                        for (int i = 0; i < Seals.Count; i++)
                            FxBack?.Burst(SealPos(i), 8, Palette.Hex(0xff7a30), 1.2f, PartKind.Ash, new PartOpts(size: 0.03f, grav: 2f, max: 0.8f));
                        Seals.Clear(); Partial = 0; Sfx.Burn();
                        Set("idle"); Cd = 0.2f;
                        Tel("sealExpired");
                    }
                    break;
                }
                case "knot":
                {
                    Anim(St < 0.9f ? "hit" : "idle", St < 0.9f ? 1 : 0); vx *= Mathf.Exp(-dt * 5);
                    if (St > 1.6f) { Set("idle"); Cd = 0.5f; }
                    break;
                }
                case "dying":
                    vx = 0;
                    break;
            }
        }

        /// <summary>Windup frames finish in the first 62% of the windup, then hold the readable anticipation pose.</summary>
        void AtkFrames(EnemyAttack a, char phase, float t, float dur)
        {
            var r = phase == 'w' ? a.wf : phase == 'a' ? a.af : a.rf;
            float tt = phase == 'w' ? Mathf.Min(dur, t * 1.6f) : t;
            Anim(a.anim, SilhouetteSprite.SpanF(r.x, r.y, tt, dur));
        }

        void TryAttack(float dist, float dy)
        {
            // melee only on the same floor; throwers aim across tiers
            opts.Clear();
            foreach (var a in Def.attacks)
            {
                bool ok = a.Thrown || (a.leap ? Mathf.Abs(dy) < 2.6f : Mathf.Abs(dy) < 0.9f);
                float d = a.Thrown ? Hypot(dist, dy) : dist;
                if (a.weight > 0 && ok && d >= a.range.x && d <= a.range.y && a.minPhase <= Phase) opts.Add(a);
            }
            if (opts.Count == 0) return;
            if (!World.RequestToken(this)) return;
            float Wt(EnemyAttack a) => a.weight * (Elite && a.red ? 2.5f : 1f);
            float sum = 0; foreach (var a in opts) sum += Wt(a);
            float r = Rng.Value * sum;
            var pick = opts[0];
            foreach (var a in opts) { r -= Wt(a); if (r <= 0) { pick = a; break; } }
            Atk = pick; glinted = false; Set("wind");
            if (pick.red)
            {
                Sfx.Drum();
                FxFront?.RedWarn(Tip() + new Vector2(0, 0.1f), pick.wind / SpeedMul(), H / 1.4f);
                Tel("redWarn", $"\"atk\":\"{pick.id}\",\"lead\":{pick.wind}");
            }
        }

        void StartActive()
        {
            var a = Atk;
            Set("act"); AtkHitDone = false;
            var pl = World.Player;
            var feet = Feet;
            Vector2 pf = pl ? pl.Feet : feet + new Vector2(Facing, 0);
            if (a.leap)
            {
                vx = Mathf.Clamp((pf.x - feet.x) * 1.5f, -6.2f, 6.2f) * SpeedMul();
                Motor.Vy = 10.2f; onGround = false;
            }
            else if (a.lunge != 0) vx = Facing * a.lunge;
            Sfx.Swing(a.red, true);
            if (a.red && !a.leap)
            {
                var c = Chest();
                FxBack?.Line(new Vector2(feet.x, c.y), new Vector2(feet.x + Facing * a.reach.y * 1.1f, c.y), Palette.Red, 0.1f, 0.25f);
            }
            var hand = new Vector2(feet.x + Facing * H * 0.2f, feet.y + H * 0.62f);
            var aim = new Vector2(pf.x, pf.y + 0.9f); // the player's chest
            if (a.proj == EnemyProj.Shuriken)
            {
                var d = aim - hand;
                var dir = d.sqrMagnitude > 1e-8f ? d.normalized : new Vector2(Facing, 0);
                World.SpawnProj(new Proj { pos = hand, vel = dir * 6.2f, owner = Proj.Owner.Enemy, kind = Proj.Kind.Shuriken, el = Element.Basic, dmg = a.dmg, red = false, from = this, life = 2f });
            }
            if (a.proj == EnemyProj.Kunai3)
            {
                float baseAng = Mathf.Atan2(aim.y - hand.y, aim.x - hand.x);
                foreach (float ang in new[] { -0.12f, 0f, 0.12f })
                {
                    float b = baseAng - ang; // prototype angles are y-down
                    World.SpawnProj(new Proj { pos = hand, vel = new Vector2(Mathf.Cos(b), Mathf.Sin(b)) * 7f, owner = Proj.Owner.Enemy, kind = Proj.Kind.Kunai, el = Element.Basic, dmg = a.dmg, red = false, from = this, life = 2f });
                }
            }
            if (a.proj == EnemyProj.Spikes)
            {
                int dir = SgnOr(pf.x - feet.x, Facing);
                for (int i = 0; i < 6; i++)
                {
                    // spikes rise from the attacker's floor (Proj.gy is the ground line)
                    World.SpawnProj(new Proj
                    {
                        pos = new Vector2(feet.x + dir * (1.5f + i * 1.15f), feet.y), vel = Vector2.zero, owner = Proj.Owner.Enemy, kind = Proj.Kind.Spike,
                        el = Element.Basic, dmg = a.dmg, red = true, from = this, life = 0.45f + i * 0.12f + 0.22f, warn = 0.45f + i * 0.12f, gy = feet.y,
                    });
                }
                World.Shake(0.05f, 0.3f);
            }
        }

        void EndActive()
        {
            var a = Atk;
            if (a.leap)
            {
                var feet = Feet;
                World.Shake(a.red ? 0.07f : 0.04f, 0.18f);
                FxBack?.Burst(feet, 16, Color.black, 2.6f, PartKind.Ink, new PartOpts(size: 0.05f, grav: -4f, max: 0.5f));
                if (a.proj == EnemyProj.Wave)
                    foreach (int d in new[] { -1, 1 })
                    {
                        // waves run along the attacker's floor (Proj.gy is the ground line)
                        World.SpawnProj(new Proj { pos = new Vector2(feet.x + d * 0.6f, feet.y + 0.2f), vel = new Vector2(d * 6.2f, 0), owner = Proj.Owner.Enemy, kind = Proj.Kind.Wave, el = Element.Basic, dmg = a.dmg, red = true, from = this, life = 0.9f, gy = feet.y });
                    }
            }
            Set("rec");
        }

        void FinishAttack()
        {
            World.ReleaseToken(this);
            Atk = null; Set("idle");
            if (!IsBoss && Rng.Value < 0.4f) { vx = -Facing * 3f; holdUntil = World.Now + 0.3f; }
            var cd = Def.cooldown;
            Cd = (cd.x + Rng.Value * (cd.y - cd.x)) / SpeedMul();
        }

        static float Hypot(float a, float b) => Mathf.Sqrt(a * a + b * b);
    }
}
