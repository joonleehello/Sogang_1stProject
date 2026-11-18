using System.Collections.Generic;
using UnityEngine;

namespace Game.Enemies
{
    /// <summary>
    /// The prototype KINDS table (actors.ts), typed in prototype pixels exactly as written there
    /// and converted to units on the way in (1u = 100px, +y up). Used by the editor builder to
    /// write the assets, and at runtime as a fallback when an asset is missing.
    /// </summary>
    public static class EnemyTable
    {
        const float U = 0.01f;

        public static EnemyDefinition Create(EnemyKind kind)
        {
            var d = ScriptableObject.CreateInstance<EnemyDefinition>();
            d.name = kind.ToString();
            d.kind = kind;
            switch (kind)
            {
                case EnemyKind.Swordsman:
                    // hand-drawn swordsman sheet (Tools/Game/Build Swordsman Sheet): kneel on death frame 3,
                    // idle 56 frames at 12 fps; atk1 7 frames (blade comes down on 5), atk2 8 frames (on 4)
                    Body(d, "swordsman", 140, 90, 170, new[] { 3 }, 120, 0.5f, 1.3f, 0.55f, 1f, "death", 3, 12, souls: 30);
                    d.attacks = new List<EnemyAttack>
                    {
                        A("slash", false, 0.5f, 0.1f, 0.5f, R(-6, 150, -150, -10), 14, "atk1", F(0, 4), F(5, 5), F(6, 6), G(0, 170), lunge: 240, weight: 3, chain: "slash2", chainP: 0.4f),
                        A("slash2", false, 0.28f, 0.1f, 0.55f, R(-6, 150, -160, -10), 14, "atk2", F(0, 3), F(4, 4), F(5, 7), G(0, 0), lunge: 200, weight: 0),
                        A("thrust", true, 0.7f, 0.16f, 0.75f, R(0, 175, -120, -40), 22, "atk2", F(0, 3), F(4, 4), F(5, 7), G(90, 300), lunge: 780, weight: 1),
                    };
                    break;
                case EnemyKind.Thrower:
                    // same hand-drawn swordsman sheet: the throw releases on atk1 frame 1 (arm flung out, no slash arc)
                    Body(d, "swordsman", 120, 50, 200, new[] { 2 }, 360, 0.9f, 1.7f, 0.6f, 1f, "death", 3, 12, souls: 25, engagePx: 760, retreatPx: 170);
                    d.attacks = new List<EnemyAttack>
                    {
                        A("shuriken", false, 0.45f, 0.05f, 0.5f, R(0, 0, 0, 0), 10, "atk1", F(0, 0), F(1, 1), F(1, 1), G(180, 700), weight: 3, proj: EnemyProj.Shuriken, noFx: true),
                        // shares the swordsman sheet, so the jab shows the swordsman's atk1 slash art too
                        A("jab", false, 0.38f, 0.08f, 0.45f, R(0, 120, -130, -30), 10, "atk1", F(0, 4), F(5, 5), F(6, 6), G(0, 140), lunge: 260, weight: 2),
                    };
                    break;
                case EnemyKind.Leaper:
                    Body(d, "assassin", 128, 65, 240, new[] { 2 }, 230, 0.8f, 1.6f, 0.6f, 1f, "death", 6, 10, souls: 30);
                    d.attacks = new List<EnemyAttack>
                    {
                        A("dive", false, 0.36f, 0.5f, 0.55f, R(-30, 120, -150, 10), 14, "air", F(0, 1), F(2, 5), F(6, 6), G(120, 520), weight: 2, leap: true),
                        A("diveRed", true, 0.5f, 0.5f, 0.65f, R(-40, 130, -150, 10), 20, "air", F(0, 1), F(2, 5), F(6, 6), G(120, 520), weight: 1, leap: true),
                        A("cut", false, 0.36f, 0.12f, 0.42f, R(-6, 130, -140, -10), 12, "atk1", F(7, 7), F(0, 3), F(4, 7), G(0, 140), lunge: 260, weight: 2),
                    };
                    break;
                case EnemyKind.Monk:
                    // hand-drawn shield soldier sheet (Tools/Game/Build Shieldman Sheet): the jab is attack1 (8 frames, white
                    // slash on 2-4), the red smash attack2 (6 frames, wide slash on 2-4); reach ends where the slash art does
                    Body(d, "shieldman", 150, 130, 105, new[] { 4 }, 140, 0.8f, 1.5f, 0.5f, 0.5f, "death", 2, 10, souls: 45, shield: true, evades: false);
                    d.attacks = new List<EnemyAttack>
                    {
                        A("jab", false, 0.48f, 0.1f, 0.5f, R(0, 160, -170, -20), 15, "atk1", F(0, 1), F(2, 4), F(5, 7), G(0, 180), lunge: 160, weight: 2),
                        A("smash", true, 0.75f, 0.14f, 0.8f, R(-20, 205, -200, 10), 26, "atk2", F(0, 1), F(2, 4), F(5, 5), G(0, 210), lunge: 120, weight: 1),
                    };
                    break;
                case EnemyKind.Boss:
                    // hand-drawn ronin sheet (Tools/Game/Build Mid Boss Art): 7-frame attacks, wind-up 0-3, the painted
                    // slash on 4-5 (the effect layer lies over it), clean recovery pose on 6; atk3 is the attack2 strip.
                    // 160 px tall so the painted slash ends where the blade boxes do. Frames: MidBossArtBuilder.Remap.
                    Body(d, "lonin", 160, 200, 150, new[] { 6, 7, 8 }, 200, 0.35f, 0.9f, 0.42f, 0.35f, "death", 3, 10, souls: 0, armorAll: true, evades: false);
                    d.attacks = new List<EnemyAttack>
                    {
                        A("sweep", false, 0.5f, 0.14f, 0.5f, R(-20, 260, -170, 0), 16, "atk1", F(0, 3), F(4, 5), F(6, 6), G(0, 260), lunge: 260, weight: 3, chain: "sweep2", chainP: 0.5f),
                        A("sweep2", false, 0.3f, 0.12f, 0.6f, R(-20, 260, -190, 0), 16, "atk2", F(0, 3), F(4, 5), F(6, 6), G(0, 0), lunge: 220, weight: 0, chain: "sweep3", chainP: 0f),
                        A("sweep3", false, 0.22f, 0.12f, 0.7f, R(-20, 260, -170, 0), 16, "atk1", F(2, 3), F(4, 5), F(6, 6), G(0, 0), lunge: 260, weight: 0),
                        A("thrust", true, 0.62f, 0.22f, 0.8f, R(0, 250, -150, -50), 26, "atk3", F(0, 3), F(4, 5), F(6, 6), G(150, 520), lunge: 980, weight: 2),
                        A("slam", true, 0.5f, 0.6f, 0.9f, R(-60, 160, -210, 10), 22, "atk2", F(0, 3), F(4, 5), F(6, 6), G(200, 700), weight: 1.5f, leap: true, proj: EnemyProj.Wave),
                        A("kunai", false, 0.45f, 0.05f, 0.6f, R(0, 0, 0, 0), 12, "atk3", F(0, 3), F(6, 6), F(6, 6), G(260, 800), weight: 1.2f, proj: EnemyProj.Kunai3, noFx: true),
                        A("feint", false, 0.85f, 0.14f, 0.5f, R(-20, 270, -170, 0), 18, "atk1", F(0, 3), F(4, 5), F(6, 6), G(0, 280), lunge: 320, weight: 1.2f, minPhase: 1),
                        A("spikes", true, 0.55f, 0.1f, 1.0f, R(0, 0, 0, 0), 20, "atk3", F(0, 3), F(6, 6), F(6, 6), G(0, 900), weight: 1.4f, minPhase: 2, proj: EnemyProj.Spikes, noFx: true),
                    };
                    break;
            }
            ApplyBehavior(d);
            return d;
        }

        // Keep these authored defaults in sync with Resources/Enemies. Does not run on loaded assets.
        static void ApplyBehavior(EnemyDefinition d)
        {
            d.reactionDelay = 0.1f; d.eliteReactionDelay = 0.07f;
            d.repeatWeight = 0.35f; d.attackSpacing = 0.18f;
            foreach (var a in d.attacks)
            {
                a.hitboxPadding = a.Thrown || a.leap ? 0 : 0.06f;
                a.cooldown = a.red ? 1.8f : a.Thrown ? 1.2f : 0;
                a.preferredDistance = (a.range.x + a.range.y) * 0.5f;
                a.distanceBias = a.weight > 0 ? 0.65f : 0;
                a.missRecovery = a.Thrown ? 0 : 0.12f;
                a.lockAim = a.Thrown || a.leap; a.aimLockLead = a.leap ? 0.3f : 0.25f;
            }
            if (d.kind == EnemyKind.Swordsman)
            {
                var slash = d.Find("slash");
                slash.preferredDistance = 0.9f; slash.recheckChain = true;
                slash.eliteWind = 0.38f; slash.eliteRecovery = 0.18f;
                slash.eliteChain = "eliteDelayed"; slash.eliteChainP = 0.8f;
                d.Find("slash2").range = new Vector2(0, 2.2f);
                var thrust = d.Find("thrust");
                thrust.preferredDistance = 2.4f; thrust.cooldown = 2.2f; thrust.missRecovery = 0.2f;
                var delayed = d.Find("slash2").Clone();
                delayed.id = "eliteDelayed"; delayed.eliteOnly = true; delayed.wind = 0.5f; delayed.rec = 0.28f;
                delayed.chain = "eliteThrust"; delayed.chainP = 0.45f; delayed.recheckChain = true;
                var follow = thrust.Clone(); follow.id = "eliteThrust"; follow.eliteOnly = true; follow.weight = 0;
                follow.wind = 0.65f; follow.rec = 0.85f; follow.range = new Vector2(0.65f, 3f);
                d.attacks.Add(delayed); d.attacks.Add(follow);
                // The hand-drawn sheet carries its own slash art (Art/Characters/swordsman/fx), drawn on the
                // same cells as the body: shown as painted, not stretched to the blade box (fxBounds left at 0).
            }
            if (d.kind == EnemyKind.Monk) d.Find("smash").rec = 1.05f;
            if (d.kind == EnemyKind.Leaper)
            {
                d.Find("dive").wind = 0.5f; d.Find("dive").rec = 0.7f;
                d.Find("diveRed").wind = 0.65f; d.Find("diveRed").rec = 0.85f;
            }
        }

        static void Body(EnemyDefinition d, string sheet, float heightPx, int hp, float speedPx, int[] req, float prefPx,
            float cdMin, float cdMax, float parriedTime, float knockResist, string kneelAnim, int kneelFrame, int idleFps,
            int souls, bool shield = false, bool armorAll = false, float engagePx = 620, float retreatPx = 0, bool evades = true)
        {
            d.sheetName = sheet; d.height = heightPx * U; d.hp = hp; d.speed = speedPx * U;
            d.req = new List<int>(req); d.pref = prefPx * U; d.cooldown = new Vector2(cdMin, cdMax);
            d.parriedTime = parriedTime; d.knockResist = knockResist; d.kneelAnim = kneelAnim; d.kneelFrame = kneelFrame;
            d.idleFps = idleFps; d.souls = souls; d.shield = shield; d.armorAll = armorAll;
            d.engageRange = engagePx * U; d.retreatRange = retreatPx * U; d.evades = evades;
        }

        // prototype [rx0, rx1, ry0, ry1] (px, y negative = up) -> units x0, x1, y0, y1 (+y up)
        static Vector4 R(float x0, float x1, float y0, float y1) => new(x0 * U, x1 * U, -y1 * U, -y0 * U);
        static Vector2Int F(int a, int b) => new(a, b);
        static Vector2 G(float a, float b) => new(a * U, b * U);

        static EnemyAttack A(string id, bool red, float wind, float act, float rec, Vector4 reach, int dmg, string anim,
            Vector2Int wf, Vector2Int af, Vector2Int rf, Vector2 range, float lunge = 0, float weight = 1, int minPhase = 0,
            string chain = null, float chainP = 0, EnemyProj proj = EnemyProj.None, bool leap = false, bool noFx = false) => new()
        {
            id = id, red = red, wind = wind, act = act, rec = rec, reach = reach, dmg = dmg, lunge = lunge * U, anim = anim,
            wf = wf, af = af, rf = rf, range = range, weight = weight, minPhase = minPhase, chain = chain, chainP = chainP,
            proj = proj, leap = leap, noFx = noFx,
        };
    }
}
