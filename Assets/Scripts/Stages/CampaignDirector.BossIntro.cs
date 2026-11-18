using Game.Core;
using Game.Enemies;
using Game.UI;
using UnityEngine;

namespace Game.Stages
{
    // Boss entrance: when a boss arena locks, the cinema bars slide in, the player is held, the camera
    // glides over to the boss and leans in a little, the boss's name is written across the lower bar,
    // then the camera comes back, the bars slide out and the fight starts. Runs on real time; game time
    // keeps going so the boss breathes (and the final boss rises out of its ink) while the camera looks.
    public partial class CampaignDirector
    {
        [Header("Boss entrance")]
        [Tooltip("Seconds the camera rests on the boss.")]
        public float introHold = 1.9f;
        [Tooltip("Seconds of each glide (to the boss and back).")]
        public float introGlide = 0.7f;
        [Tooltip("Camera lean-in while it looks at the boss (1 = none).")]
        public float introZoom = 1.12f;

        float introT = -1;
        Enemy introBoss;
        float introFromX;

        bool InBossIntro => introT >= 0;

        void StartBossIntro(Enemy b, string name, bool final)
        {
            var p = World.Player;
            if (!b || !p) return;
            introBoss = b; introT = 0;
            introFromX = World.Camera ? World.Camera.transform.position.x : p.Feet.x;
            float total = introGlide * 2 + introHold;
            Letterbox.HoldFor("boss", total + 0.1f);
            Letterbox.ShowTitle(name, GameText.Get(final ? "boss.caption.final" : "boss.caption", final ? "마지막 봉인" : "수문장"), introGlide + 0.25f, introHold);
            p.Held = true;
            Sfx.BossIntro(final);
            // the boss waits for the camera to come back before it moves
            b.Cd = Mathf.Max(b.Cd, total + 0.4f);
        }

        void TickBossIntro(float dtR)
        {
            if (introT < 0) return;
            introT += dtR;
            var cam = World.Camera;
            var p = World.Player;
            float total = introGlide * 2 + introHold;
            if (cam && introBoss)
            {
                float bx = introBoss.Feet.x - (p ? Mathf.Sign(introBoss.Feet.x - p.Feet.x) : 0) * 0.8f;
                float px = p ? p.Feet.x : introFromX;
                float k = introT < introGlide ? Ease(introT / introGlide)
                    : introT < introGlide + introHold ? 1f
                    : 1f - Ease((introT - introGlide - introHold) / introGlide);
                cam.FocusOverride = new Vector2(Mathf.Lerp(px, bx, k), introBoss.Feet.y);
                cam.Zoom = Mathf.Lerp(1f, introZoom, k);
            }
            if (introT >= total || !introBoss || (p && p.Dead))
            {
                introT = -1; introBoss = null;
                if (cam) { cam.FocusOverride = null; cam.Zoom = 1f; }
                if (p) p.Held = false;
            }
        }

        static float Ease(float x) { x = Mathf.Clamp01(x); return x * x * (3 - 2 * x); }

        // ---------------------------------------------------------------- music and place sounds
        // field above ground, cave below, the boss's own track while a boss arena is locked
        void TickMusic()
        {
            Music.CaveAmount = ZoneBackdrop.CaveLight;
            string track = Music.CaveAmount > 0.5f ? "cave" : "field";
            if (fighting && cur && cur.boss && boss && boss.Alive()) track = cur.finalBoss ? "boss_final" : "boss_mid";
            if (Over != null && Over.ending) track = null;
            Music.Want(track);
        }

        // waterfalls roar near their foot, the river runs along its whole bank
        void PlaceSounds()
        {
            Music.ClearEmitters();
            foreach (var w in FindObjectsByType<Waterfall>(FindObjectsSortMode.None))
                Music.AddEmitter("ambFall", new Vector2(w.x, w.bottom), new Vector2(w.x, w.top), 9f, 0.75f);
            foreach (var z in FindObjectsByType<WaterZone>(FindObjectsSortMode.None))
            {
                bool river = z.name.Contains("River") || z.x1 - z.x0 > 12f;
                Music.AddEmitter(river ? "ambRiver" : "ambFall", new Vector2(z.x0, z.top), new Vector2(z.x1, z.top), river ? 10f : 6f, river ? 0.6f : 0.25f);
            }
        }
    }
}
