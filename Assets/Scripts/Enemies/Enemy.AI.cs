using System.Collections.Generic;
using UnityEngine;
using Game.Combat;
using Game.Core;

namespace Game.Enemies
{
    // State machine, spacing and attack choice (prototype Enemy.update / tryAttack / startActive /
    // endActive / finishAttack, spec 4-1, 4-4, 4-5).
    public partial class Enemy
    {
        static readonly List<EnemyAttack> opts = new();
        readonly Dictionary<string, float> attackReady = new();
        string previousAttack;
        Vector2 attackAim;
        bool aimLocked;
        float aimLockedAt; // World.Now when the aim locked (the landing marker grows in from here)
        Vector2 leapLanding;
        float leapVelocity;
        bool leapLandingValid;
        float observedSwing = -1, evadeAt;
        bool evadePending;

        bool ClearSight(Vector2 target) => !Physics2D.Linecast(Chest(), target, LayerMask.GetMask("Ground"));

        bool CanStep(int direction, float distance = 0.55f)
        {
            if (direction == 0 || !onGround) return false;
            float x = Feet.x + direction * distance;
            var bounds = Motor.XBounds ?? World.LevelBounds.AsVector;
            if (x < bounds.x + 0.3f || x > bounds.y - 0.3f || !Motor.HasSupportAt(x)) return false;
            var hit = Physics2D.BoxCast(Feet + new Vector2(0, Motor.height * 0.5f + 0.08f),
                new Vector2(Motor.width * 0.9f, Motor.height * 0.8f), 0, new Vector2(direction, 0),
                distance, LayerMask.GetMask("Ground"));
            return !hit;
        }

        bool AttackSpacingReady()
        {
            if (IsBoss) return true;
            foreach (var other in World.Enemies)
                if (other && other != this && other.Alive() && other.hasToken
                    && Mathf.Abs(other.Feet.y - Feet.y) < 0.9f
                    && (other.State == "wind" && other.St < Def.attackSpacing
                        || other.State == "act" && other.St < 0.12f)) return false;
            return true;
        }

        void ObserveEvade(float now, float distance, bool facing)
        {
            var p = World.Player;
            bool swing = p && p.State == "attack" && p.Atk != null;
            if (!swing) { observedSwing = -1; evadePending = false; return; }
            bool newSwing = observedSwing < 0 || p.St < observedSwing;
            observedSwing = p.St;
            bool threat = Mathf.Abs(p.Feet.y - Feet.y) < 0.9f && distance < 1.7f && facing && ClearSight(p.Chest());
            if (newSwing && threat && now >= evadeReadyAt && Def.evades && !IsBoss)
            {
                evadeReadyAt = now + 1.4f;
                evadePending = Rng.Value < 0.3f;
                evadeAt = now + (Elite ? Def.eliteReactionDelay : Def.reactionDelay);
            }
            if (evadePending && now >= evadeAt)
            {
                evadePending = false;
                if (threat && p.St < p.Atk.wind + p.Atk.act && CanStep(-Facing))
                { vx = -Facing * 3.8f; holdUntil = now + 0.22f; Tel("enemyEvade"); }
            }
        }

        bool Eligible(EnemyAttack attack, float distance, float dy)
        {
            bool height = attack.Thrown || Mathf.Abs(dy) < (attack.leap ? 2.6f : 0.9f);
            float gap = attack.Thrown ? Hypot(distance, dy) : distance;
            return (!attack.eliteOnly || Elite) && height && gap >= attack.range.x && gap <= attack.range.y && attack.minPhase <= Phase
                && (!attackReady.TryGetValue(attack.id, out float ready) || World.Now >= ready)
                && (!World.Player || ClearSight(World.Player.Chest()));
        }

        float AttackWeight(EnemyAttack attack, float distance)
        {
            float span = Mathf.Max(0.5f, attack.range.y - attack.range.x);
            float preference = Mathf.Lerp(1f, Mathf.Max(0.15f, 1f - Mathf.Abs(distance - attack.preferredDistance) / span), attack.distanceBias);
            return attack.weight * preference * (attack.id == previousAttack ? Def.repeatWeight : 1f)
                * (Elite && attack.red ? 2.5f : 1f);
        }

        void RememberAttack(EnemyAttack attack)
        {
            previousAttack = attack.id;
            attackReady[attack.id] = World.Now + Mathf.Max(0, attack.cooldown);
            evadePending = false;
        }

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
                    runT += dt; Anim("run", SilhouetteSprite.LoopF(Frames("run"), 12 * Rate("run"), runT));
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
                    bool facingPlayer = Mathf.Abs(dx) < 0.06f || Sgn(dx) == Facing;
                    // spacing goal re-rolled now and then; enemies waiting their turn hang back a step
                    if (now >= wantUntil)
                    {
                        want = Def.pref + (Rng.Value * 0.7f - 0.25f);
                        wantUntil = now + 1.2f + Rng.Value * 1.8f;
                        if (Rng.Value < 0.25f) holdUntil = now + 0.4f + Rng.Value * 0.6f; // watch for a moment
                    }
                    bool waiting = false;
                    if (!IsBoss) foreach (var o in World.Enemies) if (o != this && o && o.hasToken && Mathf.Abs(o.Feet.y - feet.y) < 0.9f) { waiting = true; break; }
                    float err = dist - (want + (waiting ? 0.9f : 0));
                    float mv = 0;
                    if (now >= holdUntil && Mathf.Abs(err) > 0.26f && sameFloor) mv = Sgn(err) * SgnOr(dx, Facing);
                    if (pl && Def.retreatRange > 0 && dist < Def.retreatRange && sameFloor && ClearSight(pl.Chest())) mv = -SgnOr(dx, Facing);
                    foreach (var o in World.Enemies)
                        if (o != this && o && o.Alive() && Mathf.Abs(o.Feet.y - feet.y) < 0.9f && Mathf.Abs(o.Feet.x - feet.x) < 0.8f) mv += Sgn(feet.x - o.Feet.x) * 0.6f;
                    if (mv != 0 && !CanStep(Sgn(mv))) mv = 0;
                    if (Kind == EnemyKind.Monk && mv * SgnOr(dx, Facing) < 0) mv = 0;
                    // walk when close, run when far
                    float pace = Mathf.Abs(err) > 1.8f ? 1f : 0.5f;
                    float target = mv * Def.speed * sm * pace;
                    if (onGround) vx += (target - vx) * Mathf.Min(1, dt * 6);
                    ObserveEvade(now, dist, facingPlayer);
                    if (!onGround) Anim(Motor.Vy > 0 ? "jump" : "fall", 0);
                    else if (Mathf.Abs(vx) > 0.25f)
                    {
                        bool back = Sgn(vx) != Facing;
                        runT += dt * Mathf.Abs(vx) / 2f * (back ? -1 : 1);
                        Anim("run", SilhouetteSprite.LoopF(Frames("run"), (pace < 1 ? 9 : 13) * Rate("run"), Mathf.Abs(runT)));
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
                    if (!aimLocked)
                    {
                        // Do not throw or leap backwards when the player crosses behind a committed windup.
                        if ((pf.x - feet.x) * Facing >= 0) attackAim = pf;
                        if (a.lockAim && wind - St <= a.aimLockLead)
                        {
                            aimLocked = true; aimLockedAt = World.Now;
                            vx = 0;
                            if (a.leap) PlanLanding();
                        }
                    }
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
                        // An unexpected collision must not hold the active attack/token forever.
                        if (St > 4f)
                        {
                            vx = 0; leapLandingValid = false;
                            World.ReleaseToken(this); Set("rec");
                        }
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
                    float rec = (a != null ? a.rec + (!AtkHitDone && !a.Thrown ? a.missRecovery : 0) : 0.5f) / sm;
                    if (a != null) AtkFrames(a, 'r', St, rec * 0.6f);
                    if (a != null && St > rec * 0.6f) Anim("idle", 0);
                    if (St >= rec)
                    {
                        string chain = a != null && Elite && !string.IsNullOrEmpty(a.eliteChain) ? a.eliteChain : a?.chain;
                        float chance = a == null ? 0 : Elite && !string.IsNullOrEmpty(a.eliteChain) ? a.eliteChainP : a.chainP + Phase * 0.2f;
                        if (!string.IsNullOrEmpty(chain) && Rng.Value < Mathf.Clamp01(chance) && hasToken)
                        {
                            var next = Def.Find(chain);
                            if (next != null && (!next.eliteOnly || Elite) && (!a.recheckChain || Eligible(next, dist, dy)))
                            { BeginAttack(next); break; }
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
                    // nothing to counter with (tutorial dummy, a resting partner): just stand back up
                    if (Def.attacks.Count == 0) { Set("idle"); break; }
                    var first = Def.attacks[0];
                    Anim(first.anim, first.wf.y);
                    if (now >= blockUntil)
                    {
                        // immediate counter: a short white attack the player has to read
                        EnemyAttack counter = null;
                        foreach (var a in Def.attacks) if (!a.red && a.proj == EnemyProj.None && !a.leap && a.weight > 0) { counter = a; break; }
                        counter ??= first;
                        if (AttackSpacingReady() && World.RequestToken(this))
                        {
                            var response = counter.Clone(); response.wind = Mathf.Max(0.28f, Mathf.Min(counter.wind, 0.34f));
                            BeginAttack(response);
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
                if (a.weight > 0 && Eligible(a, dist, dy)) opts.Add(a);
            }
            if (opts.Count == 0) return;
            if (!AttackSpacingReady() || !World.RequestToken(this)) return;
            float Wt(EnemyAttack a) => AttackWeight(a, dist);
            float sum = 0; foreach (var a in opts) sum += Wt(a);
            float r = Rng.Value * sum;
            var pick = opts[0];
            foreach (var a in opts) { r -= Wt(a); if (r <= 0) { pick = a; break; } }
            BeginAttack(pick);
        }

        void BeginAttack(EnemyAttack attack)
        {
            RememberAttack(attack);
            if (Elite && (attack.eliteWind > 0 || attack.eliteRecovery > 0))
            {
                attack = attack.Clone();
                if (attack.eliteWind > 0) attack.wind = Mathf.Max(0.28f, attack.eliteWind);
                if (attack.eliteRecovery > 0) attack.rec = attack.eliteRecovery;
            }
            Atk = attack; glinted = false; aimLocked = false;
            attackAim = World.Player ? World.Player.Feet : Feet + new Vector2(Facing, 0);
            Facing = SgnOr(attackAim.x - Feet.x, Facing);
            Set("wind");
            if (attack.red)
            {
                Sfx.Drum();
                FxFront?.RedWarn(Tip() + new Vector2(0, 0.1f), attack.wind / SpeedMul(), H / 1.4f);
                Tel("redWarn", $"\"atk\":\"{attack.id}\",\"lead\":{attack.wind / SpeedMul()}");
            }
            Tel("attackStart", $"\"atk\":\"{attack.id}\"");
        }

        void PlanLanding()
        {
            float gravity = Mathf.Max(1f, -Physics2D.gravity.y);
            float ground = LevelQuery.FloorBelow(attackAim + new Vector2(0, 0.2f)) ?? Feet.y;
            float height = ground - Feet.y;
            float flight = (10.2f + Mathf.Sqrt(Mathf.Max(0, 10.2f * 10.2f - 2 * gravity * height))) / gravity;
            var bounds = Motor.XBounds ?? World.LevelBounds.AsVector;
            float target = Mathf.Clamp(attackAim.x, bounds.x + 0.4f, bounds.y - 0.4f);
            leapVelocity = Mathf.Clamp((target - Feet.x) / Mathf.Max(0.2f, flight), -6.2f, 6.2f);
            leapLandingValid = PredictLeapLanding(leapVelocity, out leapLanding);
        }

        void StartActive()
        {
            var a = Atk;
            Set("act"); AtkHitDone = false;
            var pl = World.Player;
            var feet = Feet;
            Vector2 pf = a.lockAim ? attackAim : pl ? pl.Feet : feet + new Vector2(Facing, 0);
            if (a.leap)
            {
                if (a.lockAim && !aimLocked) { aimLocked = true; aimLockedAt = World.Now; PlanLanding(); }
                vx = a.lockAim ? leapVelocity : Mathf.Clamp((pf.x - feet.x) * 1.5f, -6.2f, 6.2f) * SpeedMul();
                Motor.Vy = 10.2f; onGround = false;
            }
            else if (a.lunge != 0) vx = Facing * a.lunge;
            // show the active frame at once: a hit's hitstop would otherwise hold the last windup frame
            // (and hide the slash art drawn on the active frame) until the next tick
            if (!a.leap) Anim(a.anim, a.af.x);
            Sfx.Swing(a.red, true);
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
                vx = 0;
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
            if (!IsBoss && Kind != EnemyKind.Monk && (Kind == EnemyKind.Swordsman || Rng.Value < 0.4f) && CanStep(-Facing))
            { vx = -Facing * 3f; holdUntil = World.Now + 0.3f; }
            var cd = Def.cooldown;
            Cd = (cd.x + Rng.Value * (cd.y - cd.x)) / SpeedMul();
        }

        static float Hypot(float a, float b) => Mathf.Sqrt(a * a + b * b);
    }
}
