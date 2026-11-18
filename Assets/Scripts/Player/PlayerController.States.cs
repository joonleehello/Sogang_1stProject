using UnityEngine;
using Game.Core;
using Game.Combat;

namespace Game.Player
{
    // The state machine (prototype Player.update). Runs on game time, before physics.
    // Poses on the hand-drawn sheet (Art/Characters/ronin): idle 48f, run 10f (feet down on 0 and 5),
    // jump 6f (played once while rising), fall 4f, atk1 6f overhead cut, atk2 4f sweep, atk3 5f
    // crouched draw and thrust, hit 5f (white flashes painted on 1 and 3), death 18f, dodge 5f.
    // Guard and parry hold the crouched draw (atk3 2); a successful parry answers with the sweep.
    public partial class PlayerController
    {
        static readonly Color Dust = Palette.Hex(0x2a241a);

        float now;
        int ax;
        PlayerTuning T;

        /// <summary>
        /// A scripted moment (the ferry ride) holds the player: no input is read, the body stands still in
        /// the idle pose and whoever set this moves it (<see cref="CharacterMotor2D.Teleport"/>).
        /// </summary>
        [System.NonSerialized] public bool Held;
        /// <summary>Not drawn at all (the death sequence: the soul flies to the shrine without its body).</summary>
        [System.NonSerialized] public bool Hidden;
        /// <summary>Scales walking speed (a lift ride slows the player to a careful shuffle). 1 = normal.</summary>
        [System.NonSerialized] public float MoveScale = 1f;

        public void GameTick(float dt)
        {
            T = Tuning;
            now = World.Now;
            St += dt;
            if (Held)
            {
                Motor.Vx = 0; Motor.Vy = 0; ax = 0;
                if (State != "idle") Set("idle");
                return;
            }
            ax = GameInput.Axis();
            // the motor's ground flag is from after last physics; a hit or bounce since then that sent us up counts as airborne
            onGround = Motor.OnGround && Motor.Vy <= 0.05f;

            if (onGround) { coyote = T.coyote; airDash = false; } else coyote -= dt;
            TickDashCharges(dt);
            // sprint: holding one direction on the ground; a change of direction or letting go resets it
            if (ax == 0 || ax != holdDir) { holdT = 0; holdDir = ax; }
            else if (onGround) holdT += dt;
            if (!GameInput.Held(Act.Jump) && Motor.Vy > 0 && jumpHeld) { Motor.Vy *= T.jumpCut; jumpHeld = false; }
            if (!GameInput.Held(Act.Jump)) jumpHeld = false;

            switch (State)
            {
                case "idle": case "free": TickFree(dt); break;
                case "attack": TickAttack(dt); break;
                case "parry": TickParry(dt); break;
                case "guard":
                    Sprite.Set("guard", 2);       // holding the block
                    RunAccel(dt, T.guardMove);
                    if (TryParry() || TryDodge() || TryExec()) break;
                    if (!GameInput.Held(Act.Parry)) Set("free");
                    break;
                case "dodge": TickDodge(dt); break;
                case "throw": TickThrow(dt); break;
                case "heal": TickHeal(); break;
                case "ultimate": TickUltimate(dt); break;
                case "hurt":
                    Sprite.Set("hit", SilhouetteSprite.SpanF(0, 4, St, T.hurtStun));
                    Motor.Vx *= Mathf.Exp(-dt * 6);
                    if (St > T.hurtStun) Set("free");
                    break;
                case "execute": Sprite.Set("atk1", 5); Motor.Vx = 0; break;
                case "dead":
                    Sprite.Set("death", SilhouetteSprite.SpanF(0, 17, St, T.deathTime));
                    Motor.Vx *= Mathf.Exp(-dt * 4);
                    break;
            }

            // apex hang: lighter gravity near the top while jump is held, heavier on the way down
            bool plunging = State == "attack" && Atk.plunge;
            Motor.gravityMultiplier = plunging ? 1f
                : !onGround && GameInput.Held(Act.Jump) && Mathf.Abs(Motor.Vy) < T.apexSpeed ? T.apexGravity
                : Motor.Vy < 0 ? T.fallGravity : 1f;
            Motor.edgeStop = false;
            Motor.XBounds = World.Bounds.AsVector;

            // remember the last spot with floor under both feet (position is still last physics step's)
            if (onGround && Motor.HasSupportAt(Feet.x - T.safeProbe) && Motor.HasSupportAt(Feet.x + T.safeProbe)) SafePos = Feet;
            Flash = Mathf.Max(0, Flash - dt * 7);
        }

        // ---------------------------------------------------------------- states
        void TickFree(float dt)
        {
            if (Dead) return;
            if (TryExec() || TryUltimate() || TryParry() || TryDodge() || TryJump() || TryAttack() || TryThrow() || TryHeal()) return;
            RunAccel(dt);
            if (ax != 0) Facing = ax;
            if (onGround) { airT = 0; fallT = 0; jumped = false; } else airT += dt;
            if (onGround)
            {
                float vx = Motor.Vx;
                if (Mathf.Abs(vx) > T.runAnimMin)
                {
                    int prev = (int)SilhouetteSprite.LoopF(10, RunFps, runT);
                    runT += dt * Mathf.Abs(vx) / T.runSpeed;
                    int cur = (int)SilhouetteSprite.LoopF(10, RunFps, runT);
                    Sprite.Set("run", cur);
                    // a footstep on each of the two frames where a foot plants (0 and 5)
                    if (cur != prev && cur % 5 == 0)
                    {
                        if (LevelQuery.InWater(Feet)) Sfx.Wade(); else Sfx.Step(LevelQuery.OnPlank(Feet));
                        if (Rng.Value < 0.35f)
                            Fx?.Directional(Feet + new Vector2(-Facing * 0.1f, 0.04f), 2, Dust, -Facing, 0.8f, 0.9f, PartKind.Ash, new PartOpts(size: 0.03f, grav: 0.3f, max: 0.45f));
                    }
                }
                // a jump's landing on the ground: the impact crouch (jump 4), then standing up (jump 5)
                else if (landPoseT > 0) Sprite.Set("jump", landPoseT > T.landRiseTime ? 4 : 5);
                else Sprite.Set("idle", SilhouetteSprite.LoopF(48, 24, World.Real));
            }
            else AirPose(dt);
            landT -= dt; landPoseT -= dt;
        }

        /// <summary>
        /// Jump and fall are separate animations. A jump shows only the jump sheet, in sheet order.
        /// In the air: takeoff (0) for jumpLeadTime, rising fast (1, legs hang), then 2 (knee up) from the
        /// slowing rise through the apex and the whole descent. 3 to 5 are the landing: the legs reach down
        /// (3) in the last landReachTime before the feet reach the floor below, and after touching down the
        /// impact crouch (4) for landCrouchTime and standing up (5) for landRiseTime (see TickFree).
        /// Keeping the landing frames at the contact stops a long jump from looking as if it lands early.
        /// The fall sheet loops only when dropping further: walking or dropping off a ledge, or sinking
        /// more than fallBelowJump below the height the jump started from.
        /// </summary>
        void AirPose(float dt)
        {
            if (jumped && Feet.y > jumpY - T.fallBelowJump)
            {
                float vy = Motor.Vy;
                int f = airT < T.jumpLeadTime ? 0
                    : vy > T.jumpRiseSpeed ? 1
                    : vy < 0 && FloorWithin(-vy * T.landReachTime + 0.05f) ? 3 : 2;
                Sprite.Set("jump", f);
                return;
            }
            jumped = false; // once the fall has taken over it stays until landing
            fallT += dt;
            Sprite.Set("fall", SilhouetteSprite.LoopF(4, T.fallFps, fallT));
        }

        /// <summary>Is there a floor (solid, or a platform unless dropping through) within <paramref name="dist"/> below the feet?</summary>
        bool FloorWithin(float dist)
        {
            int mask = Motor.groundMask | (Motor.Dropping ? 0 : (int)Motor.oneWayMask);
            var from = Feet + new Vector2(0, 0.02f);
            return Physics2D.Raycast(from, Vector2.down, dist + 0.02f, mask).collider != null;
        }

        void TickAttack(float dt)
        {
            var a = Atk;
            float t = St;
            if (a.plunge)
            {
                if (t < a.wind) { Motor.Vy = Mathf.Max(Motor.Vy, T.plungeHold); Motor.Vx *= Mathf.Exp(-dt * 10); Sprite.Set(a.anim, a.wf.x); }
                else
                {
                    if (!swung) { swung = true; Sfx.Swing(true); }
                    Motor.Vy = -T.plungeSpeed; Motor.Vx *= Mathf.Exp(-dt * 8); Sprite.Set(a.anim, a.af.x);
                    if (Mathf.Floor(St / 0.03f) != Mathf.Floor((St - dt) / 0.03f)) Sprite.Ghost(Palette.PlayerFx, 0.18f, 0.4f);
                }
                if ((onGround && t > a.wind) || t > a.wind + a.act)
                {
                    World.Shake(0.04f, 0.1f);
                    Fx?.Burst(Feet, 12, Color.black, 2.6f, PartKind.Ink, new PartOpts(size: 0.05f, grav: -5f, max: 0.4f));
                    Set("free");
                }
                return;
            }
            if (!AtkAir) Motor.Vx *= Mathf.Exp(-dt * 10); else RunAccel(dt, T.airAttackControl);
            if (t < a.wind * 0.8f && (TryDodge() || TryParry())) return;
            if (t < a.wind) Sprite.Set(a.anim, SilhouetteSprite.SpanF(a.wf.x, a.wf.y, t, a.wind));
            else if (t < a.wind + a.act) Sprite.Set(a.anim, SilhouetteSprite.SpanF(a.af.x, a.af.y, t - a.wind, a.act));
            else Sprite.Set(a.anim, SilhouetteSprite.SpanF(a.rf.x, a.rf.y, t - a.wind - a.act, a.rec));
            if (t >= a.wind && !swung)
            {
                swung = true; Sfx.Swing(a.heavy);
                ParryLockUntil = now + a.act + a.rec - (t - a.wind);
                var p = Feet;
                if (a.lunge > 0 && !Assisted)
                {
                    // stop the lunge in front of the target instead of running into it
                    float gap = 9999f;
                    foreach (var e in World.Enemies)
                        if (e && e.Alive() && Sgn(e.Feet.x - p.x) == Facing) gap = Mathf.Min(gap, Mathf.Abs(e.Feet.x - p.x));
                    float room = Mathf.Max(0, gap - H * T.lungeStopHeights);
                    Motor.Vx = Facing * Mathf.Min(a.lunge, room * T.lungeRoomGain);
                }
                if (a.heavy) Fx?.Slash(p + new Vector2(0, 0.7f), Facing, 0.96f, 130 * Mathf.Deg2Rad, -55 * Mathf.Deg2Rad, Palette.PlayerFx, 0.09f, 0.2f);
                else Fx?.Slash(p + new Vector2(Facing * 0.06f, 0.74f), Facing, 0.92f,
                    -(Combo == 1 ? 40 : -60) * Mathf.Deg2Rad, -(Combo == 1 ? -55 : 35) * Mathf.Deg2Rad, Color.white, 0.05f, 0.12f);
            }
            float after = a.wind + a.act;
            if (t >= after + a.cancel)
            {
                if (TryParry() || TryDodge() || TryJump() || TryAttack() || TryExec() || TryThrow()) return;
                // pressing the other way ends the recovery so the player can turn (parry stays locked)
                if (!AtkAir && ax != 0 && ax != Facing) { Set("free"); return; }
            }
            else if (t > after && (TryDodge() || TryExec())) return;
            if (t >= after + a.rec || (AtkAir && onGround && t > after)) Set("free");
        }

        void TickParry(float dt)
        {
            Motor.Vx *= Mathf.Exp(-dt * 14);
            if (ParrySucceeded)
            {
                // a clean parry reads as a block, not a swing: blade up (guard 1), then held (guard 2)
                Sprite.Set("guard", St < 0.1f ? 1 : 2);
                if (TryAttack() || TryDodge() || TryParry() || TryExec() || TryThrow()) return;
                if (St > T.parryFollowTime) Set("free");
                return;
            }
            // the parry: the blade is up from the first frame (guard 1), no brace frame before it
            Sprite.Set("guard", 1);
            if (St > ParryWin && TryDodge()) return;
            if (St > ParryWin && TryParry()) return;
            if (St > T.parryMissTime)
            {
                LastParryFail = now;
                if (GameInput.Held(Act.Parry)) Set("guard"); else Set("free");
            }
        }

        void TickDodge(float dt)
        {
            Sprite.Set("dodge", SilhouetteSprite.SpanF(0, 4, St, T.dodgeTime));
            float k = St / T.dodgeTime;
            Motor.Vx = Facing * T.dodgeSpeed * (1 - k * k * 0.8f);
            if (Mathf.Floor(St / 0.035f) != Mathf.Floor((St - dt) / 0.035f)) Sprite.Ghost(Palette.PlayerFx, 0.22f, 0.55f);
            if (St >= T.dodgeTime)
            {
                Motor.Vx *= T.dodgeExitKeep; Set("free");
                if (TryExec() || TryAttack()) return;
            }
        }

        void TickThrow(float dt)
        {
            Motor.Vx *= Mathf.Exp(-dt * 12);
            Sprite.Set("atk3", St < T.throwRelease ? 2 : 4);
            if (St >= T.throwRelease && !thrown)
            {
                thrown = true; Sfx.Throw();
                var c = Chest();
                World.SpawnProj(new Proj
                {
                    pos = c + new Vector2(Facing * T.throwOffset, 0),
                    vel = new Vector2(Facing * (ThrowEl == Element.Wind ? T.throwSpeedWind : T.throwSpeed), T.throwLift),
                    owner = Proj.Owner.Player, kind = Proj.Kind.Talisman, el = ThrowEl, dmg = 0, life = T.throwLife,
                });
            }
            if (St > T.throwCancel && (TryAttack() || TryParry() || TryDodge())) return;
            if (St > T.throwTime) Set("free");
        }

        void TickHeal()
        {
            // the whole drink plays over the heal time; the health lands at the end
            Sprite.Set("heal", SilhouetteSprite.SpanF(0, 6, St, T.healTime));
            if (St > T.healTime)
            {
                Potions--; Hp = Mathf.Min(MaxHp, Hp + T.healAmount + HealBonus); Sfx.Heal();
                Fx?.Burst(Feet + new Vector2(0, 0.7f), 20, Palette.PlayerFx, 1.4f, PartKind.Dot, new PartOpts(size: 0.03f, grav: 1.2f, max: 0.7f));
                Set("free");
            }
        }

        // ---------------------------------------------------------------- actions
        bool Sprinting => holdT >= T.sprintDelay;

        void RunAccel(float dt, float mult = 1f)
        {
            bool sprint = mult >= 1f && Sprinting;
            float target = ax * (sprint ? T.sprintSpeed : T.runSpeed) * mult * MoveScale;
            float acc = onGround ? T.accelGround : T.accelAir;
            float vx = Motor.Vx;
            // above run speed the sprint builds up gently instead of jumping straight to its top speed
            if (sprint && Mathf.Sign(vx) == ax && Mathf.Abs(vx) >= T.runSpeed * 0.98f && Mathf.Abs(target) > Mathf.Abs(vx)) acc = T.sprintAccel;
            if (Mathf.Abs(target - vx) < acc * dt) vx = target; else vx += Mathf.Sign(target - vx) * acc * dt;
            Motor.Vx = vx;
        }

        void TickDashCharges(float dt)
        {
            int max = Mathf.Max(1, T.dashCharges);
            if (DashCharges >= max) { DashCharges = max; dashRefillT = 0; return; }
            float need = T.dashRecharge * (World.Passives.Contains("swift") ? T.swiftCooldown : 1f);
            dashRefillT += dt;
            if (dashRefillT >= need) { dashRefillT -= need; DashCharges++; }
        }

        bool TryJump()
        {
            if (GameInput.Peek(Act.Jump, now, T.jumpBuffer) && onGround && GameInput.Held(Act.Down))
            {
                // down + jump drops through a bamboo platform
                GameInput.Take(Act.Jump, now, 1); Motor.DropThrough(T.dropTime); onGround = false; Motor.Vy = -T.dropSpeed; coyote = 0; Set("free");
                return true;
            }
            if (GameInput.Peek(Act.Jump, now, T.jumpBuffer) && (onGround || coyote > 0))
            {
                GameInput.Take(Act.Jump, now, 1); Motor.Vy = T.jumpVel; onGround = false; coyote = 0; jumpHeld = true; airT = 0;
                jumped = true; jumpY = Feet.y;
                Set("free"); Sfx.Jump();
                Fx?.Burst(Feet, 6, Color.black, 1.2f, PartKind.Ink, new PartOpts(size: 0.04f, grav: -2f, max: 0.35f));
                return true;
            }
            return false;
        }

        bool TryParry()
        {
            // a swing that has come out cannot be taken back with a parry until its recovery ends
            if (now < ParryLockUntil) return false;
            if (!GameInput.Take(Act.Parry, now, 0.12f)) return false;
            // the parry key wins over attack: an attack pressed with it (or just before) is dropped,
            // so a parry's counter needs a fresh press
            GameInput.Take(Act.Attack, now, 1f);
            bool spam = now - LastParryFail < T.parrySpamWindow;
            ParryWin = spam ? T.parryWindow * 0.5f : T.parryWindow;
            if (World.Passives.Contains("wideParryLowHp") && Hp < MaxHp * T.wideParryHpFrac) ParryWin *= T.wideParryMul;
            // a held direction turns the guard toward it, so a parry can answer an attack from behind if the player reacts
            if (ax != 0) Facing = ax;
            ParryAt = now; ParrySucceeded = false; Set("parry"); Motor.Vx *= 0.3f;
            Sprite.Set("guard", 1); // show the block this very frame, not on the next tick
            World.Telemetry("parryPress", spam ? "{\"spam\":true}" : "{\"spam\":false}");
            return true;
        }

        bool TryDodge()
        {
            if (World.DashLocked) return false; // not earned yet (GameMap: the giant tree)
            if (DashCharges > 0 && now >= DodgeCdUntil && !(airDash && !onGround) && GameInput.Take(Act.Dodge, now, 0.12f))
            {
                if (!onGround) airDash = true; // one dash per jump
                DashCharges--;
                int dir = ax != 0 ? ax : Facing;
                Facing = dir; Motor.Vx = T.dodgeSpeed * dir;
                if (!onGround) Motor.Vy = Mathf.Max(Motor.Vy, 0) * 0.3f; // rising keeps 30%, falling stops
                IframesUntil = now + T.dodgeIframes;
                DodgeCdUntil = now + T.dodgeCooldown * (World.Passives.Contains("swift") ? T.swiftCooldown : 1f);
                Set("dodge"); Sfx.Dodge();
                return true;
            }
            return false;
        }

        bool TryAttack()
        {
            if (!GameInput.Take(Act.Attack, now, T.attackBuffer)) return false;
            if (!onGround) { StartAtk(GameInput.Held(Act.Down) ? T.plunge : T.air, true); return true; }
            int next = State == "attack" ? (Combo + 1) % 3 : 0;
            Combo = next; StartAtk(T.Combo(next), false);
            return true;
        }

        bool TryThrow()
        {
            for (int i = 0; i < 2; i++)
            {
                var act = i == 0 ? Act.Throw1 : Act.Throw2;
                Element? el = i == 0 ? Element.Basic : Slot2;
                if (!el.HasValue || !GameInput.Peek(act, now, 0.1f)) continue;
                GameInput.Take(act, now, 1);
                if (Ammo <= 0) { FxTop?.Star(Feet + new Vector2(0, 1.6f), 0.1f, Palette.Hex(0x777777), 0.2f); continue; }
                Ammo--; Set("throw"); ThrowEl = el.Value; thrown = false;
                return true;
            }
            return false;
        }

        bool TryHeal()
        {
            if (onGround && Potions > 0 && Hp < MaxHp && GameInput.Take(Act.Heal, now, 0.1f)) { Set("heal"); Motor.Vx = 0; return true; }
            return false;
        }

        bool TryExec()
        {
            if (!GameInput.Peek(Act.Execute, now, 0.12f) || !World.TryExecute()) return false;
            GameInput.Take(Act.Execute, now, 1);
            return true;
        }

        void StartAtk(PlayerAttack a, bool air)
        {
            if (ax != 0) Facing = ax; // a swing goes the way the player is holding, so a combo can turn
            Atk = a; AtkAir = air; AtkHit.Clear(); swung = false; Set("attack"); Assisted = false;
            if (air || a.plunge) return;
            // step-in assist: a foe on this floor within reach of a step is closed to ~1.05u, so a
            // swing aimed at an enemy that keeps its spacing does not whiff at the tip of the blade
            var p = Feet;
            float gap = 9999f;
            foreach (var e in World.Enemies)
                if (e && e.Alive() && e.State != "enter" && Sgn(e.Feet.x - p.x) == Facing && Mathf.Abs(e.Feet.y - p.y) < T.assistSameFloor)
                    gap = Mathf.Min(gap, Mathf.Abs(e.Feet.x - p.x));
            if (gap > T.assistSearch) return;
            float step = Mathf.Max(0, Mathf.Min(a.heavy ? T.assistMaxStepHeavy : T.assistMaxStep, gap - T.assistGap));
            Motor.Vx = Facing * step * T.assistGain; Assisted = true;
        }
    }
}
