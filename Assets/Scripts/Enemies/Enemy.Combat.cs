using UnityEngine;
using Game.Combat;
using Game.Core;

namespace Game.Enemies
{
    // What the player's side calls on an enemy (spec 2-2, 2-3): talismans, sealing, health,
    // poise, parry, flinch, knockback, binding, and the enemy's own blade box.
    public partial class Enemy
    {
        /// <summary>Oath-duel elite: hp ×1.5, one more talisman, red attacks ×2.5 as likely.</summary>
        public void MakeElite()
        {
            Elite = true;
            Hp = MaxHp = Round(Def.hp * 1.5f);
        }

        /// <summary>Health: reaching 0 kills outright; the boss instead drops to its knees for a knot execution.</summary>
        public void Damage(int dmg)
        {
            if (!Alive() || State == "knot" || State == "enter" || Hp <= 0) return;
            Hp = Mathf.Max(0, Hp - dmg);
            Tel("dmg", $"\"dmg\":{dmg},\"hp\":{Hp}");
            if (Hp > 0) return;
            if (IsBoss)
            {
                if (State != "sealed") { while (Seals.Count < Req) Seals.Add(Element.Basic); SealNow(); }
                return;
            }
            // prototype angle is y-down: negate for Unity
            World.KillEnemy(this, -(Rng.Value * 0.5f + 0.35f) * (Rng.Value < 0.5f ? 1 : -1));
        }

        /// <summary>Blade hit: n thirds of a talisman; three make one.</summary>
        public void AddHit(int n = 1)
        {
            if (!Vulnerable()) return;
            int per = CombatTuning.I.hitsPerSeal;
            Partial += n; lastSealAt = World.Now;
            if (Partial >= per) { Partial -= per; AddSeal(Element.Basic); }
            else Sfx.SealPartial();
        }

        public void AddSeal(Element el, int n = 1)
        {
            if (!Vulnerable()) return;
            int cap = HoldSeal ? Req - 1 : Req;
            if (Seals.Count >= cap) { lastSealAt = World.Now; return; }
            for (int i = 0; i < n && Seals.Count < cap; i++) Seals.Add(el);
            lastSealAt = World.Now; nextBurnAt = 0;
            Sfx.Seal();
            var p = SealPos(Seals.Count - 1);
            FxBack?.Burst(p, 6, Palette.Talisman, 1.6f, PartKind.Paper, new PartOpts(size: 0.03f, grav: -3f, max: 0.5f));
            Tel("seal", $"\"n\":{Seals.Count},\"req\":{Req},\"el\":\"{el.ToString().ToLowerInvariant()}\"");
            if (Seals.Count >= Req) SealNow();
        }

        /// <summary>Kneel, executable (prototype seal()). Cancels the attack and returns the token.</summary>
        public void SealNow()
        {
            if (hasToken) World.ReleaseToken(this);
            Atk = null; Set("sealed"); vx = -Facing * 1.2f;
            SealedUntil = World.Now + CombatTuning.I.sealedTime * (World.Passives.Contains("longSeal") ? 1.45f : 1f) * (IsBoss ? 1.2f : 1f);
            Sfx.Sealed(); World.Shake(0.04f, 0.15f);
            var feet = Feet;
            FxFront?.Ring(new Vector2(feet.x, feet.y + H * 0.55f), 0.3f, H * 0.85f, Palette.Talisman, 0.45f, 0.08f);
            Tel("sealed");
        }

        /// <summary>Where talisman <paramref name="i"/> sits on the body (down the trunk, alternating sides).</summary>
        public Vector2 SealPos(int i)
        {
            int n = Mathf.Max(Req, 1);
            float t = n == 1 ? 0.5f : i / (float)(n - 1);
            float kneel = State == "sealed" ? 0.82f : 1f;
            float side = (i % 2 == 0 ? 1 : -1) * H * 0.045f;
            var p = Feet;
            return new Vector2(p.x - Facing * H * 0.03f + side, p.y + H * kneel * (0.72f - t * 0.34f));
        }

        /// <summary>Tied by a bind talisman for <paramref name="seconds"/> (prototype: 1.3, boss 0.6). Cancels the attack.</summary>
        public void Bind(float seconds)
        {
            if (State == "sealed" || !Alive()) return;
            BoundUntil = World.Now + seconds;
            if (hasToken) World.ReleaseToken(this);
            Atk = null; Set("bound");
        }

        /// <summary>Blade box is live (once per attack; never for throws and spikes; a leap from just before its apex).</summary>
        public bool AtkActive()
        {
            if (State != "act" || Atk == null || AtkHitDone) return false;
            if (Atk.proj == EnemyProj.Shuriken || Atk.proj == EnemyProj.Kunai3 || Atk.proj == EnemyProj.Spikes) return false;
            if (Atk.leap) return Motor.Vy < 2f;
            return true;
        }

        public Box AtkBox()
        {
            if (Atk == null) return new Box(Feet.x, Feet.y, 0, 0);
            var r = Atk.reach;
            // Movement carries the blade; padding only accounts for small sprite/contact tolerance.
            float x1 = r.y + Mathf.Clamp(Atk.hitboxPadding, 0f, 0.3f);
            return Box.FromFeet(Feet, Facing, r.x, x1, r.z, r.w);
        }

        public bool CanHit(Box target)
        {
            if (Atk == null) return false;
            var blade = AtkBox();
            if (!blade.Overlaps(target)) return false;
            if (Atk.ignoresTerrain) return true;
            float y = Mathf.Clamp(target.Center.y, blade.yMin + 0.01f, blade.yMax - 0.01f);
            return !Physics2D.Linecast(new Vector2(Feet.x, y), new Vector2(target.Center.x, y), LayerMask.GetMask("Ground"));
        }

        /// <summary>Hits do not interrupt: a committed attack (wind, act) always, the boss unless parried.</summary>
        public bool Armored()
        {
            if (Def.armorAll && State != "parried") return true;
            // once an attack is committed it is not interrupted: the answer is defense, not mashing
            return State == "wind" || State == "act";
        }

        /// <summary>Sekiro-style poise: after a few unanswered hits the enemy deflects and counters.</summary>
        public HitResult TakeHit()
        {
            float now = World.Now;
            if (State == "block") return HitResult.Blocked;
            if (now - lastHitAt > 0.9f) hitsInRow = 0;
            lastHitAt = now; hitsInRow++;
            int limit = IsBoss ? 4 : 3; // a full three-hit combo lands; the fourth unanswered hit is turned
            // an enemy with no attacks (tutorial dummy) has no counter, so it never turns the blade
            if (hitsInRow > limit && Def.attacks.Count > 0 && (State == "idle" || State == "move" || State == "flinch"))
            {
                hitsInRow = 0; Set("block"); blockUntil = now + 0.32f;
                Tel("enemyBlock");
                return HitResult.Blocked;
            }
            return HitResult.Hit;
        }

        public void Parried()
        {
            if (State == "sealed" || !Alive()) return;
            if (hasToken) World.ReleaseToken(this);
            Atk = null; Set("parried");
            vx = -Facing * 3f * Def.knockResist;
        }

        /// <summary>Pushed along the blade's direction (u/s); it then holds its ground for 0.4 s instead of walking back in.</summary>
        public void Knock(int dir, float speed)
        {
            if (State == "sealed" || State == "knot" || State == "bound" || !Alive()) return;
            KbV = dir * speed * Def.knockResist * (Armored() ? 0.5f : 1f);
            holdUntil = Mathf.Max(holdUntil, World.Now + 0.4f);
        }

        public void Flinch()
        {
            if (!Armored() && State != "parried" && State != "sealed" && State != "bound")
            {
                Atk = null;
                Set("flinch"); vx = -Facing * 1.1f * Def.knockResist;
            }
        }
    }
}
