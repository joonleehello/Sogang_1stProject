using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Game.Stages;

namespace Game.EditorTools
{
    /// <summary>
    /// The GameMap look: zone backdrop layers (bamboo forest above the ground line, glowing cave
    /// below), fog bands and light shafts, ambient particles per zone, and one post-processing volume
    /// per zone that <see cref="ZoneBackdrop"/> cross-fades by camera height. Art lives in
    /// Assets/Art/Backgrounds/GameMap (generated plates keyed into layers, procedural FX textures).
    /// </summary>
    public static class GameMapLook
    {
        const string Art = "Assets/Art/Backgrounds/GameMap";
        const string Gen = "Assets/Art/Generated";

        static readonly Color SurfFog = new(0.80f, 0.90f, 0.78f, 1f);
        static readonly Color CaveFog = new(0.10f, 0.30f, 0.38f, 1f);

        public static ZoneBackdrop Build(Transform parent, float surfaceY, Camera cam)
        {
            ImportSettings();
            var root = new GameObject("ZoneBackdrop");
            root.transform.SetParent(parent, false);
            var zb = root.AddComponent<ZoneBackdrop>();
            zb.surfaceY = surfaceY;
            zb.surfaceRefY = surfaceY + 1.6f;
            zb.caveRefY = surfaceY - 11f;
            var mat = BackdropMaterial();

            ZoneBackdrop.Layer L(string file, ZoneBackdrop.Zone zone, string sorting, int order, float scroll, float scrollY, float bottom, float height,
                Color tint, Color fog, float haze = 0, float bottomFog = 0, ZoneBackdrop.Kind kind = ZoneBackdrop.Kind.Tiled, bool add = false,
                float drift = 0, float pulse = 0, float bright = 1)
            {
                var go = new GameObject($"{zone} {file}");
                go.transform.SetParent(root.transform, false);
                var r = go.AddComponent<SpriteRenderer>();
                r.sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{Art}/{file}.png");
                if (!r.sprite) Debug.LogWarning("[Game] missing backdrop " + file);
                r.sharedMaterial = mat;
                r.drawMode = SpriteDrawMode.Tiled; r.tileMode = SpriteTileMode.Continuous;
                r.sortingLayerName = sorting; r.sortingOrder = order;
                var l = new ZoneBackdrop.Layer
                {
                    renderer = r, zone = zone, kind = kind, scroll = scroll, scrollY = scrollY, screenBottom = bottom, height = height,
                    tint = tint, fog = fog, haze = haze, bottomFog = bottomFog, additive = add, drift = drift, pulse = pulse, brightness = bright,
                    topFade = kind == ZoneBackdrop.Kind.Tiled && !file.Contains("_0_") && !file.Contains("near")
                        ? (file.StartsWith("gm_surf") ? 0.32f : 0.16f) : 0f, // the groves' tops are a half-keyed haze band: fade it right out
                };
                zb.layers.Add(l);
                return l;
            }
            var S = ZoneBackdrop.Zone.Surface; var C = ZoneBackdrop.Zone.Cave;
            var band = ZoneBackdrop.Kind.ScreenBand; var shafts = ZoneBackdrop.Kind.Shafts;

            // ---- bamboo forest: haze plate, far grove, fog, shafts, mid grove, fog, near occluders
            // (the groves are tall and the mid one follows the view up closely, so their tops never show
            // up on the tower or the canopy path)
            L("gm_surf_0_sky", S, "Sky", 0, 0.03f, 0.03f, -1.0f, 10f, Color.white, SurfFog);
            L("gm_fx_fog", S, "Far", 0, 0.06f, 0.05f, 0.4f, 3.2f, new Color(0.93f, 0.97f, 0.86f, 0.45f), SurfFog, kind: band, drift: 0.05f);
            L("gm_surf_1_far", S, "Far", 1, 0.22f, 0.1f, -5.4f, 15.5f, new Color(0.9f, 0.97f, 0.9f, 1f), SurfFog, haze: 0.3f);
            L("gm_fx_shafts", S, "Far", 5, 0.2f, 0.1f, -1.2f, 10.5f, new Color(1f, 0.9f, 0.62f, 0.42f), SurfFog, kind: shafts, add: true, pulse: 0.35f);
            L("gm_fx_fog", S, "Mid", -2, 0.25f, 0.15f, -0.3f, 2.6f, new Color(0.9f, 0.96f, 0.84f, 0.32f), SurfFog, kind: band, drift: 0.12f);
            L("gm_surf_2_mid", S, "Mid", 0, 0.5f, 0.12f, -5.6f, 16f, new Color(0.95f, 1f, 0.93f, 1f), SurfFog, haze: 0.08f);
            L("gm_fx_shafts", S, "Mid", 4, 0.5f, 0.2f, -1.5f, 9.5f, new Color(1f, 0.93f, 0.7f, 0.22f), SurfFog, kind: shafts, add: true, pulse: 0.5f);

            // ---- cave: glowing far wall, pale arches, teal fog, cold shafts, mid rocks and crystals, near stalactites
            L("gm_cave_0_far", C, "Sky", 1, 0.04f, 0.05f, -6.5f, 15.3f, new Color(1f, 1f, 1f, 1f), CaveFog, bright: 1.15f);
            L("gm_fx_fog", C, "Far", 0, 0.08f, 0.06f, 0.2f, 3.4f, new Color(0.35f, 0.85f, 0.9f, 0.28f), CaveFog, kind: band, drift: -0.04f);
            L("gm_cave_1_arches", C, "Far", 1, 0.22f, 0.1f, -4.0f, 11.1f, new Color(0.42f, 0.66f, 0.82f, 1f), CaveFog, haze: 0.3f);
            L("gm_fx_shafts", C, "Far", 5, 0.22f, 0.1f, -1.0f, 10f, new Color(0.5f, 1f, 0.9f, 0.48f), CaveFog, kind: shafts, add: true, pulse: 0.45f); // mint shafts: the caves' own light
            L("gm_fx_fog", C, "Mid", -2, 0.3f, 0.18f, -0.5f, 2.4f, new Color(0.3f, 0.75f, 0.85f, 0.22f), CaveFog, kind: band, drift: 0.09f);
            L("gm_cave_2_mid", C, "Mid", 0, 0.5f, 0.15f, -5.3f, 13.2f, new Color(0.88f, 0.97f, 1f, 1f), CaveFog, haze: 0.06f);

            // ---- post-processing per zone, cross-faded by ZoneBackdrop
            zb.surfaceVolume = MakeVolume(root.transform, "Post Surface", SurfaceProfile());
            zb.caveVolume = MakeVolume(root.transform, "Post Cave", CaveProfile());
            if (cam)
            {
                var data = cam.GetComponent<UniversalAdditionalCameraData>();
                if (!data) data = cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
                data.renderPostProcessing = true;
                data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                var pb = cam.GetComponent<Game.Rendering.PhaserBloom>();
                if (pb) Object.DestroyImmediate(pb); // URP bloom and grading replace the prototype bloom here
                cam.backgroundColor = new Color(0.04f, 0.06f, 0.06f);
            }

            // ---- ambient particles following the camera
            var fx = new GameObject("Ambient FX").transform;
            fx.SetParent(root.transform, false);
            zb.surfaceFx = new[]
            {
                Motes(fx, "Forest Motes Back", "Mid", 6, 16, new Color(0.85f, 1f, 0.55f), 0.03f, 0.07f, 0.85f, false),
                Motes(fx, "Forest Motes Front", "FX", 20, 4, new Color(1f, 0.95f, 0.6f), 0.05f, 0.1f, 0.9f, false),
                Leaves(fx),
                Motes(fx, "Forest Bokeh", "Foreground", 10, 1.0f, new Color(1f, 0.95f, 0.7f), 0.5f, 1.1f, 0.22f, false),
            };
            zb.caveFx = new[]
            {
                Motes(fx, "Cave Spores Back", "Mid", 6, 22, new Color(0.45f, 1f, 0.95f), 0.025f, 0.065f, 1.1f, true),
                Motes(fx, "Cave Spores Front", "FX", 20, 6, new Color(0.6f, 1f, 1f), 0.04f, 0.09f, 1.2f, true),
                Motes(fx, "Cave Bokeh", "Foreground", 10, 1.0f, new Color(0.5f, 1f, 1f), 0.45f, 1.0f, 0.25f, true),
            };
            return zb;
        }

        // ------------------------------------------------------------------ props
        struct PropArt { public string file, sorting; public int order; public float h, w, glowX, glowY, glowR, baseFrac, ox; public Color glow; }
        static readonly Dictionary<string, PropArt> Props = new()
        {
            ["무너진 산문"] = new PropArt { file = "gm_prop_gate", sorting = "Mid", order = 100, w = 10.8f },
            ["열쇠2 제단 (우듬지 시련)"] = new PropArt { file = "gm_prop_keyaltar", sorting = "Props", order = -5, h = 1.5f, glowY = 0.9f, glowR = 1.4f, glow = new Color(0.55f, 1f, 0.7f, 0.5f) },
            ["개울 다리"] = new PropArt { file = "gm_prop_bridge", sorting = "Mid", order = 150, w = 4.7f, baseFrac = 0.476f, glowY = 0.75f, glowR = 0.9f, glow = new Color(1f, 0.8f, 0.5f, 0.35f) },
            ["비밀 NPC"] = new PropArt { file = "gm_prop_hermit", sorting = "Props", order = -5, w = 3.2f, glowX = 0.4f, glowY = 0.35f, glowR = 1.6f, glow = new Color(1f, 0.65f, 0.35f, 0.5f) },
            ["최종보스 자리 (묵령)"] = new PropArt { file = "gm_prop_boss_altar", sorting = "Props", order = -5, h = 3.2f, glowY = 2.0f, glowR = 2.6f, glow = new Color(0.4f, 1f, 0.9f, 0.45f) },
        };

        /// <summary>Painted art for a named map prop in place of its grey box; false when the name has no art.</summary>
        public static bool PlaceProp(Transform at, string name)
        {
            if (name == "망루") return BuildTower(at, 2f, 8, 1.28f);
            if (name == "승강대 자리") return BuildLift(at);
            if (!Props.TryGetValue(name, out var a)) return false;
            return Place(at, a);
        }

        /// <summary>
        /// The watchtower assembled around its real platforms: three bamboo posts (x = -halfW, 0, +halfW
        /// from the anchor), X braces in every storey, so each one-way platform reads as one of its
        /// floors, and the painted roof above the top floor. Drawn behind the terrain and platforms.
        /// </summary>
        static bool BuildTower(Transform at, float halfW, int floors, float step)
        {
            var pole = AssetDatabase.LoadAssetAtPath<Sprite>($"{Art}/gm_plat_surf.png");
            var roof = AssetDatabase.LoadAssetAtPath<Sprite>($"{Art}/gm_prop_tower_roof.png");
            if (!pole) return false;
            var mat = BackdropMaterial();
            float topY = floors * step + 0.9f;
            var tint = new Color(0.72f, 0.74f, 0.66f);
            void Strip(string n, Vector2 a, Vector2 b, float thick, int order)
            {
                var go = new GameObject(n);
                go.transform.SetParent(at, false);
                var r = go.AddComponent<SpriteRenderer>();
                r.sprite = pole; r.sharedMaterial = mat; r.color = tint;
                r.drawMode = SpriteDrawMode.Tiled; r.tileMode = SpriteTileMode.Continuous;
                r.sortingLayerName = "Mid"; r.sortingOrder = order;
                float sc = thick / pole.bounds.size.y;
                float len = Vector2.Distance(a, b);
                r.size = new Vector2(len / sc, pole.bounds.size.y);
                go.transform.localScale = new Vector3(sc, sc, 1);
                go.transform.localPosition = (a + b) * 0.5f;
                go.transform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg);
            }
            foreach (float x in new[] { -halfW, 0f, halfW })
                Strip("Post", new Vector2(x, -0.4f), new Vector2(x, topY), 0.24f, 102);
            for (int i = 0; i < floors; i++)
            {
                float y0 = i * step, y1 = (i + 1) * step;
                // X braces in the storey, alternating bays like the platforms
                float xa = i % 2 == 0 ? -halfW : 0, xb = xa + halfW;
                Strip("Brace", new Vector2(xa, y0), new Vector2(xb, y1), 0.09f, 101);
                Strip("Brace", new Vector2(xb, y0), new Vector2(xa, y1), 0.09f, 101);
                Strip("Beam", new Vector2(-halfW, y1 - 0.02f), new Vector2(halfW, y1 - 0.02f), 0.08f, 100);
            }
            if (roof)
            {
                var go = new GameObject("Roof");
                go.transform.SetParent(at, false);
                var r = go.AddComponent<SpriteRenderer>();
                r.sprite = roof; r.sharedMaterial = mat; r.color = new Color(0.85f, 0.87f, 0.8f);
                r.sortingLayerName = "Mid"; r.sortingOrder = 103;
                float w = halfW * 2 + 1.3f, sc = w / roof.bounds.size.x;
                go.transform.localScale = new Vector3(sc, sc, 1);
                go.transform.localPosition = new Vector3(-roof.bounds.center.x * sc, topY - 0.25f - roof.bounds.min.y * sc, 0);
            }
            return true;
        }

        /// <summary>
        /// The lift's fixed parts at the top of the shaft (anchor = plank centre at the ground line):
        /// the crossbeam with its pulley, the counterweight on its own rope, and the two ropes that
        /// LiftRide stretches down to the moving plank. Dust and falling-earth particles for the ride.
        /// </summary>
        static bool BuildLift(Transform at)
        {
            var beam = AssetDatabase.LoadAssetAtPath<Sprite>($"{Art}/gm_lift_beam.png");
            var weight = AssetDatabase.LoadAssetAtPath<Sprite>($"{Art}/gm_lift_weight.png");
            if (!beam) return false;
            var mat = BackdropMaterial();
            const float artW = 2.93f;   // the whole lift picture's width in units (its plank spans the shaft)
            float sc = artW / beam.bounds.size.x;
            var bgo = new GameObject("Beam");
            bgo.transform.SetParent(at, false);
            var br = bgo.AddComponent<SpriteRenderer>();
            br.sprite = beam; br.sharedMaterial = mat; br.sortingLayerName = "Props"; br.sortingOrder = -4;
            bgo.transform.localScale = new Vector3(sc, sc, 1);
            float beamTop = 3.22f, beamH = beam.bounds.size.y * sc;
            bgo.transform.localPosition = new Vector3(0.18f - beam.bounds.center.x * sc, beamTop - beamH * 0.5f - beam.bounds.center.y * sc, 0);
            if (weight)
            {
                var wgo = new GameObject("Weight");
                wgo.transform.SetParent(at, false);
                var wr = wgo.AddComponent<SpriteRenderer>();
                wr.sprite = weight; wr.sharedMaterial = mat; wr.sortingLayerName = "Props"; wr.sortingOrder = -7;
                wgo.transform.localScale = new Vector3(sc, sc, 1);
                wgo.transform.localPosition = new Vector3(0.95f, 0.4f, 0);
                var wrope = Rope(at, "Weight Rope", -8);
                wrope.useWorldSpace = false;
                wrope.SetPosition(0, new Vector3(0.95f, beamTop - beamH + 0.1f, 0)); wrope.SetPosition(1, new Vector3(0.95f, 0.4f + 0.25f, 0));
                wgo.AddComponent<LiftRopeFollow>().rope = wrope;
            }
            Rope(at, "Rope A", -6); Rope(at, "Rope B", -6);
            var dust = Motes(at, "Lift Dust", "FX", 30, 0, new Color(0.75f, 0.7f, 0.6f), 0.18f, 0.45f, 0.35f, false);
            var dm = dust.main; dm.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.2f); dm.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.4f); dm.gravityModifier = 0.05f; dm.prewarm = false; dm.loop = false;
            var dsh = dust.shape; dsh.shapeType = ParticleSystemShapeType.Box; dsh.scale = new Vector3(2.4f, 0.1f, 0.1f);
            var dr = dust.GetComponent<ParticleSystemRenderer>(); dr.sharedMaterial = ParticleMaterial("gm_fx_glow", false, 0.6f);
            var debris = Motes(at, "Lift Debris", "FX", 29, 0, new Color(0.55f, 0.5f, 0.42f), 0.03f, 0.06f, 0.8f, false);
            var em = debris.main; em.startLifetime = 1.6f; em.gravityModifier = 0.6f; em.prewarm = false;
            var esh = debris.shape; esh.scale = new Vector3(2.2f, 0.1f, 0.1f); esh.position = new Vector3(0, beamTop - 0.6f, 0);
            var er = debris.GetComponent<ParticleSystemRenderer>(); er.sharedMaterial = ParticleMaterial("gm_fx_glow", false, 1f);
            return true;
        }

        static LineRenderer Rope(Transform parent, string name, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.positionCount = 2; lr.useWorldSpace = true;
            lr.widthMultiplier = 0.04f;
            lr.startColor = lr.endColor = new Color(0.42f, 0.36f, 0.26f, 1f);
            lr.sharedMaterial = ParticleMaterial("white", false, 1f);
            lr.sortingLayerName = "Props"; lr.sortingOrder = order;
            lr.numCapVertices = 2;
            return lr;
        }

        /// <summary>Hooks a LiftRide to the plank over the shaft and to the lift parts built by BuildLift.</summary>
        public static void WireLift(Transform liftProp, OneWayPlatform plank, float topY, float bottomY)
        {
            if (!liftProp || !plank) return;
            var ride = liftProp.gameObject.AddComponent<LiftRide>();
            ride.plank = plank; ride.topY = topY; ride.bottomY = bottomY;
            // the lift deck is solid: down + jump on it used to drop you into the slot under it (bottom) or down
            // the whole shaft (top)
            plank.solid = true; plank.Configure();
            float x = plank.transform.position.x;
            ride.ropeX0 = x - plank.width * 0.42f; ride.ropeX1 = x + plank.width * 0.42f;
            ride.beamY = topY + 2.3f;
            ride.ropeA = liftProp.Find("Rope A")?.GetComponent<LineRenderer>();
            ride.ropeB = liftProp.Find("Rope B")?.GetComponent<LineRenderer>();
            ride.counterweight = liftProp.Find("Weight");
            ride.dust = liftProp.Find("Lift Dust")?.GetComponent<ParticleSystem>();
            ride.debris = liftProp.Find("Lift Debris")?.GetComponent<ParticleSystem>();
            if (ride.ropeA) { ride.ropeA.SetPosition(0, new Vector3(ride.ropeX0, ride.beamY, 0)); ride.ropeA.SetPosition(1, new Vector3(ride.ropeX0, topY, 0)); }
            if (ride.ropeB) { ride.ropeB.SetPosition(0, new Vector3(ride.ropeX1, ride.beamY, 0)); ride.ropeB.SetPosition(1, new Vector3(ride.ropeX1, topY, 0)); }
        }

        /// <summary>Painted shrine (small checkpoint or big shrine), forest or cave look.</summary>
        public static bool PlaceShrine(Transform at, bool big, bool cave)
        {
            var a = big
                ? new PropArt { file = "gm_prop_cave_shrine_l", sorting = "Props", order = -5, h = 1.9f, glowY = 1.0f, glowR = 2.2f, glow = new Color(0.45f, 1f, 0.95f, 0.5f) }
                : cave ? new PropArt { file = "gm_prop_cave_shrine_s", sorting = "Props", order = -5, h = 1.15f, glowY = 0.7f, glowR = 1.5f, glow = new Color(0.4f, 1f, 0.95f, 0.45f) }
                : new PropArt { file = "gm_prop_shrine_s", sorting = "Props", order = -5, h = 1.15f, glowY = 0.7f, glowR = 1.5f, glow = new Color(1f, 0.8f, 0.45f, 0.45f) };
            if (!AssetDatabase.LoadAssetAtPath<Sprite>($"{Art}/{a.file}.png")) return false;
            var old = at.Find("Shrine");
            if (old) Object.DestroyImmediate(old.gameObject); // the old picture child, like GreyboxShrine
            return Place(at, a);
        }

        static bool Place(Transform at, PropArt a)
        {
            var spr = AssetDatabase.LoadAssetAtPath<Sprite>($"{Art}/{a.file}.png");
            if (!spr) return false;
            var go = new GameObject("Art");
            go.transform.SetParent(at, false);
            var r = go.AddComponent<SpriteRenderer>();
            r.sprite = spr; r.sharedMaterial = BackdropMaterial();
            r.sortingLayerName = a.sorting; r.sortingOrder = a.order;
            var b = spr.bounds;
            float s = a.h > 0 ? a.h / b.size.y : a.w / b.size.x;
            go.transform.localScale = new Vector3(s, s, 1);
            // bottom centre on the anchor, sunk a little into the ground
            go.transform.localPosition = new Vector3(-b.center.x * s + a.ox, -(b.min.y + b.size.y * a.baseFrac) * s - 0.06f, 0);
            if (a.glowR > 0)
            {
                var g = new GameObject("Glow").AddComponent<SpriteRenderer>();
                g.transform.SetParent(at, false);
                g.sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{Art}/gm_fx_glow.png");
                g.sharedMaterial = GlowMaterial();
                g.color = a.glow;
                float gs = a.glowR * 2 / Mathf.Max(0.01f, g.sprite ? g.sprite.bounds.size.x : 1);
                g.transform.localScale = new Vector3(gs, gs, 1);
                g.transform.localPosition = new Vector3(a.glowX, a.glowY, 0);
                g.sortingLayerName = "FX"; g.sortingOrder = -20;
            }
            return true;
        }

        /// <summary>Painted planks for every one-way platform and plank block: bamboo above the ground line, mossy beam in the caves.</summary>
        public static void SkinPlatforms(float surfaceY)
        {
            var surf = AssetDatabase.LoadAssetAtPath<Sprite>($"{Art}/gm_plat_surf.png");
            var cave = AssetDatabase.LoadAssetAtPath<Sprite>($"{Art}/gm_plat_cave.png");
            if (!surf || !cave) return;
            var mat = BackdropMaterial();
            void Skin(SpriteRenderer art, float width, float topY)
            {
                if (!art) return;
                bool c = topY < surfaceY - 0.6f;
                var spr = c ? cave : surf;
                float dispH = c ? 0.72f : 0.42f;
                float sc = dispH / spr.bounds.size.y;
                art.sprite = spr; art.sharedMaterial = mat;
                art.drawMode = SpriteDrawMode.Tiled; art.tileMode = SpriteTileMode.Continuous;
                art.transform.localScale = new Vector3(sc, sc, 1);
                art.size = new Vector2((width + 0.12f) / sc, spr.bounds.size.y);
                art.color = c ? new Color(0.9f, 0.95f, 1f) : new Color(0.82f, 0.86f, 0.78f);
                // the walking surface is the top of the picture; centre pivot, so drop by half the height
                var t = art.transform; var lp = t.localPosition;
                t.localPosition = new Vector3(0, -dispH * 0.5f + 0.05f, lp.z);
                art.sortingLayerName = "Terrain"; art.sortingOrder = 3;
            }
            foreach (var p in Object.FindObjectsByType<OneWayPlatform>(FindObjectsSortMode.None))
                Skin(p.art, p.width, p.transform.position.y);
            foreach (var b in Object.FindObjectsByType<SwitchBlock>(FindObjectsSortMode.None))
            {
                if (!b.oneWay) continue;
                var art = b.transform.Find("Art") ? b.transform.Find("Art").GetComponent<SpriteRenderer>() : null;
                if (art) Skin(art, b.size.x, b.transform.position.y + b.size.y * 0.5f);
            }
        }

        /// <summary>
        /// A pool from x0 to x1 (world units) whose front lip sits at <paramref name="top"/> and whose body
        /// reaches down to <paramref name="bottom"/>: Game/WaterBody drawn by the WaterFeature (refraction,
        /// a receding mirrored surface, ripples), masked out of the terrain, with ring and splash particles.
        /// </summary>
        public static WaterZone AddWater(Transform parent, string name, float x0, float x1, float top, float bottom, float band = 0.2f, float deepA = 0.93f)
        {
            EnsureWaterFeature();
            var root = parent ? parent.Find("ZoneBackdrop") : null;
            var go = new GameObject("Water " + name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(root ? root : parent, false);
            var mr = go.GetComponent<MeshRenderer>();
            mr.sortingLayerName = "FX"; mr.sortingOrder = -30;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var zone = go.AddComponent<WaterZone>();
            zone.top = top; zone.x0 = x0; zone.x1 = x1; zone.body = mr;
            zone.bottom = bottom; zone.band = band; zone.deepA = deepA;

            // ripple rings flattened on the surface
            var rgo = new GameObject("Rings");
            rgo.transform.SetParent(go.transform, false);
            var rings = rgo.AddComponent<ParticleSystem>();
            var rm = rings.main; rm.loop = false; rm.playOnAwake = true; rm.simulationSpace = ParticleSystemSimulationSpace.World;
            rm.startLifetime = 1.1f; rm.startSpeed = 0; rm.startSize3D = true; rm.startSizeX = 0.5f; rm.startSizeY = 0.1f; rm.startSizeZ = 1;
            rm.startColor = new Color(0.7f, 1f, 1f, 0.8f); rm.maxParticles = 40;
            var re = rings.emission; re.rateOverTime = 0;
            var rsh = rings.shape; rsh.enabled = false;
            var rsz = rings.sizeOverLifetime; rsz.enabled = true; rsz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 0.4f), new Keyframe(1, 3.2f)));
            var rcol = rings.colorOverLifetime; rcol.enabled = true;
            var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0.9f, 0), new GradientAlphaKey(0, 1) });
            rcol.color = g;
            var rr = rgo.GetComponent<ParticleSystemRenderer>();
            rr.sharedMaterial = ParticleMaterial("gm_fx_ring", true, 1.4f); rr.sortingLayerName = "FX"; rr.sortingOrder = 40;
            zone.rings = rings;

            // splash droplets
            var sgo = new GameObject("Splash");
            sgo.transform.SetParent(go.transform, false);
            var sp = sgo.AddComponent<ParticleSystem>();
            var sm = sp.main; sm.loop = false; sm.playOnAwake = true; sm.simulationSpace = ParticleSystemSimulationSpace.World;
            sm.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.8f); sm.startSpeed = new ParticleSystem.MinMaxCurve(1.6f, 3.4f);
            sm.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.08f); sm.gravityModifier = 0.9f; sm.maxParticles = 80;
            sm.startColor = new Color(0.75f, 1f, 1f, 0.95f);
            var se = sp.emission; se.rateOverTime = 0;
            var ssh = sp.shape; ssh.shapeType = ParticleSystemShapeType.Cone; ssh.angle = 32; ssh.radius = 0.12f; ssh.rotation = new Vector3(-90, 0, 0);
            var sr = sgo.GetComponent<ParticleSystemRenderer>();
            sr.sharedMaterial = ParticleMaterial("gm_fx_glow", true, 1.2f); sr.sortingLayerName = "FX"; sr.sortingOrder = 41;
            zone.splash = sp;

            // glints drifting on the surface
            var ps = Motes(go.transform, "Glints", "FX", 39, (x1 - x0) * 0.5f, new Color(0.6f, 1f, 1f), 0.025f, 0.06f, 1.4f, true);
            var main = ps.main; main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.6f);
            var sh = ps.shape; sh.scale = new Vector3(x1 - x0, 0.05f, 0.1f);
            ps.transform.position = new Vector3((x0 + x1) * 0.5f, top + 0.03f, 0);
            var noise = ps.noise; noise.strength = 0.04f;
            var vel = ps.velocityOverLifetime; vel.y = new ParticleSystem.MinMaxCurve(0f, 0.03f); vel.x = new ParticleSystem.MinMaxCurve(-0.05f, 0.05f);
            RefreshWater(zone);
            return zone;
        }

        /// <summary>Rebuilds a pool's mesh, material and surface glints from its WaterZone ranges (editable in the scene).</summary>
        public static void RefreshWater(WaterZone zone)
        {
            EnsureWaterFeature();
            float x0 = zone.x0, x1 = zone.x1, top = zone.top, bottom = zone.bottom, band = zone.band;
            if (bottom >= top) bottom = top - 0.5f;
            string name = zone.name.StartsWith("Water ") ? zone.name.Substring(6) : zone.name;
            zone.transform.position = Vector3.zero; zone.transform.rotation = Quaternion.identity; zone.transform.localScale = Vector3.one;
            var m = new Mesh();
            m.vertices = new[] { new Vector3(x0, bottom - 0.3f), new Vector3(x1, bottom - 0.3f), new Vector3(x0, top + band + 0.1f), new Vector3(x1, top + band + 0.1f) };
            m.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            m.RecalculateBounds();
            var mf = zone.GetComponent<MeshFilter>();
            if (mf) mf.sharedMesh = SaveAsset(m, $"GameMap_Water_{name}_Mesh.asset");
            string mp = $"{Gen}/GameMap_Water_{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(mp);
            if (!mat) { mat = new Material(Shader.Find("Game/WaterBody")); AssetDatabase.CreateAsset(mat, mp); }
            mat.shader = Shader.Find("Game/WaterBody");
            mat.SetFloat("_Top", top); mat.SetFloat("_Band", band); mat.SetFloat("_Depth", Mathf.Max(0.5f, top - bottom));
            mat.SetColor("_Shallow", new Color(0.2f, 0.72f, 0.78f, 0.3f));
            mat.SetColor("_Deep", new Color(0.01f, 0.06f, 0.14f, zone.deepA)); // a shallow stream stays clear enough to show its bed
            mat.SetColor("_Refl", new Color(0.6f, 0.9f, 1f, 0.8f));
            mat.SetFloat("_X0", x0); mat.SetFloat("_X1", x1);
            var skin = AssetDatabase.LoadAssetAtPath<Material>($"{Gen}/GameMap_TerrainSkin.mat");
            if (skin) { mat.SetTexture("_SDF", skin.GetTexture("_SDF")); mat.SetVector("_SDFRect", skin.GetVector("_Rect")); }
            EditorUtility.SetDirty(mat);
            if (zone.body) zone.body.sharedMaterial = mat;
            var gl = zone.transform.Find("Glints");
            if (gl)
            {
                gl.position = new Vector3((x0 + x1) * 0.5f, top + 0.03f, 0);
                var gps = gl.GetComponent<ParticleSystem>();
                if (gps) { var sh = gps.shape; sh.scale = new Vector3(x1 - x0, 0.05f, 0.1f); }
            }
            EditorUtility.SetDirty(zone);
        }

        /// <summary>
        /// A waterfall: a Game/Waterfall sheet from where it leaves the rock down into a pool, mist and
        /// spray at its foot, a soft glow where it lands. The Waterfall component holds the editable ranges.
        /// </summary>
        public static Waterfall AddWaterfall(Transform parent, string name, float x, float width, float top, float bottom, WaterZone pool)
        {
            var root = parent ? parent.Find("ZoneBackdrop") : null;
            var go = new GameObject("Waterfall " + name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(root ? root : parent, false);
            var wf = go.AddComponent<Waterfall>();
            wf.x = x; wf.width = width; wf.top = top; wf.bottom = bottom; wf.pool = pool;
            var mr = go.GetComponent<MeshRenderer>();
            // drawn by the water feature (GameWater pass) so it can bend the rock behind; after the pool (FX -30)
            // so the foam at its foot covers the pool's waterline instead of being covered by it
            mr.sortingLayerName = "FX"; mr.sortingOrder = -20;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // (the mist is drawn by the waterfall shader itself: glow-dot particles drifting up read as dandelion seeds)
            // spray droplets thrown up and out
            var sgo = new GameObject("Spray");
            sgo.transform.SetParent(go.transform, false);
            var sp = sgo.AddComponent<ParticleSystem>();
            var sm = sp.main; sm.loop = true; sm.prewarm = true; sm.simulationSpace = ParticleSystemSimulationSpace.World;
            sm.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.8f); sm.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 2.8f);
            sm.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.06f); sm.gravityModifier = 0.75f; sm.maxParticles = 200;
            sm.startColor = new Color(0.8f, 1f, 1f, 0.9f);
            var se = sp.emission; se.rateOverTime = 34;
            var ssh = sp.shape; ssh.shapeType = ParticleSystemShapeType.Cone; ssh.angle = 38; ssh.radius = 0.35f; ssh.rotation = new Vector3(-90, 0, 0);
            var sr = sgo.GetComponent<ParticleSystemRenderer>();
            sr.sharedMaterial = ParticleMaterial("gm_fx_glow", true, 1.2f); sr.sortingLayerName = "FX"; sr.sortingOrder = 42;
            // glow where it lands
            var g = new GameObject("Foot Glow").AddComponent<SpriteRenderer>();
            g.transform.SetParent(go.transform, false);
            g.sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{Art}/gm_fx_glow.png");
            g.sharedMaterial = GlowMaterial();
            g.color = new Color(0.45f, 1f, 1f, 0.28f);
            g.sortingLayerName = "Mid"; g.sortingOrder = 61;
            RefreshWaterfall(wf);
            return wf;
        }

        /// <summary>Rebuilds a waterfall's sheet and moves its mist, spray and glow to its (edited) ranges.</summary>
        public static void RefreshWaterfall(Waterfall wf)
        {
            float x0 = wf.x - wf.width * 0.5f, x1 = wf.x + wf.width * 0.5f;
            float top = wf.top, bottom = Mathf.Min(wf.bottom, wf.top - 0.5f);
            string name = wf.name.StartsWith("Waterfall ") ? wf.name.Substring(10) : wf.name;
            wf.transform.position = Vector3.zero; wf.transform.rotation = Quaternion.identity; wf.transform.localScale = Vector3.one;
            var m = new Mesh();
            float mx = Mathf.Max(0.6f, wf.width * 0.95f); // room for the wobbling edges, the churn and the mist
            m.vertices = new[] { new Vector3(x0 - mx, bottom - 0.55f), new Vector3(x1 + mx, bottom - 0.55f), new Vector3(x0 - mx, top + 0.45f), new Vector3(x1 + mx, top + 0.45f) }; // the lip foam swells above the top // room for the wobbling rims and spray
            m.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            m.RecalculateBounds();
            wf.GetComponent<MeshFilter>().sharedMesh = SaveAsset(m, $"GameMap_Waterfall_{name}_Mesh.asset");
            string mp = $"{Gen}/GameMap_Waterfall_{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(mp);
            if (!mat) { mat = new Material(Shader.Find("Game/Waterfall")); AssetDatabase.CreateAsset(mat, mp); }
            mat.shader = Shader.Find("Game/Waterfall");
            mat.SetFloat("_Top", top); mat.SetFloat("_Bottom", bottom); mat.SetFloat("_X0", x0); mat.SetFloat("_X1", x1);
            // the pool's own water colours, so the fall and the pool read as one body of water
            mat.SetColor("_Shallow", new Color(0.2f, 0.72f, 0.78f, 0.32f)); mat.SetColor("_Deep", new Color(0.05f, 0.3f, 0.42f, 0.55f));
            mat.SetColor("_Line", new Color(0.7f, 1.3f, 1.3f, 1f)); mat.SetColor("_Shadow", new Color(0.05f, 0.2f, 0.3f, 1f));
            mat.SetFloat("_Speed", 2.4f); mat.SetFloat("_Distort", 0.022f); mat.SetFloat("_Soft", 0.14f);
            EditorUtility.SetDirty(mat);
            var wmr = wf.GetComponent<MeshRenderer>();
            wmr.sharedMaterial = mat; wmr.sortingLayerName = "FX"; wmr.sortingOrder = -20;
            var mist = wf.transform.Find("Mist");
            if (mist) Object.DestroyImmediate(mist.gameObject);
            var spray = wf.transform.Find("Spray");
            if (spray)
            {
                spray.position = new Vector3(wf.x, bottom + 0.05f, 0);
                var ps = spray.GetComponent<ParticleSystem>(); var sh = ps.shape; sh.radius = wf.width * 0.35f;
                // droplets that leap and drop straight back, never drifting about
                var sm = ps.main; sm.startLifetime = new ParticleSystem.MinMaxCurve(0.22f, 0.5f); sm.gravityModifier = 1.5f;
                sm.startSpeed = new ParticleSystem.MinMaxCurve(1.6f, 3.4f); sm.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.045f);
                var se = ps.emission; se.rateOverTime = 18;
            }
            var flecks = wf.transform.Find("Flecks");
            if (!flecks)
            {
                var fgo = new GameObject("Flecks");
                fgo.transform.SetParent(wf.transform, false);
                var fp = fgo.AddComponent<ParticleSystem>();
                var fm = fp.main; fm.loop = true; fm.prewarm = true; fm.simulationSpace = ParticleSystemSimulationSpace.World;
                fm.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 3.2f); fm.startSpeed = 0f;
                fm.startSize3D = true; fm.startSizeX = new ParticleSystem.MinMaxCurve(0.06f, 0.2f); fm.startSizeY = new ParticleSystem.MinMaxCurve(0.025f, 0.05f); fm.startSizeZ = 1f;
                fm.startColor = new Color(0.9f, 1f, 1f, 0.85f); fm.maxParticles = 120; fm.gravityModifier = 0f;
                var fe = fp.emission; fe.rateOverTime = 16;
                var fs = fp.shape; fs.shapeType = ParticleSystemShapeType.Box; fs.scale = new Vector3(0.8f, 0.02f, 0.1f);
                var fv = fp.velocityOverLifetime; fv.enabled = true; fv.space = ParticleSystemSimulationSpace.World;
                fv.x = new ParticleSystem.MinMaxCurve(-0.9f, 0.9f); fv.y = new ParticleSystem.MinMaxCurve(0f, 0f); fv.z = new ParticleSystem.MinMaxCurve(0f, 0f);
                var fl = fp.limitVelocityOverLifetime; fl.enabled = true; fl.dampen = 0.08f; fl.limit = 0.2f;
                var fc = fp.colorOverLifetime; fc.enabled = true;
                var fg = new Gradient();
                fg.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                    new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.1f), new GradientAlphaKey(0.8f, 0.6f), new GradientAlphaKey(0, 1) });
                fc.color = fg;
                var fz = fp.sizeOverLifetime; fz.enabled = true; fz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 1f), new Keyframe(1, 0.4f)));
                var fr = fgo.GetComponent<ParticleSystemRenderer>();
                fr.sharedMaterial = ParticleMaterial("white", false, 1f); fr.sortingLayerName = "FX"; fr.sortingOrder = 41;
                flecks = fgo.transform;
            }
            flecks.position = new Vector3(wf.x, bottom + 0.03f, 0);
            var glow = wf.transform.Find("Foot Glow");
            if (glow)
            {
                var gs = glow.GetComponent<SpriteRenderer>();
                var b = gs.sprite ? gs.sprite.bounds.size : Vector3.one;
                glow.position = new Vector3(wf.x, bottom + 0.6f, 0);
                glow.localScale = new Vector3(wf.width * 4f / b.x, 3.2f / b.y, 1);
            }
            EditorUtility.SetDirty(wf);
        }

        /// <summary>Adds the water renderer feature to the PC URP renderer once.</summary>
        public static void EnsureWaterFeature()
        {
            var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>("Assets/Settings/PC_Renderer.asset");
            if (!data) return;
            foreach (var f in data.rendererFeatures) if (f is Game.Rendering.WaterFeature) return;
            var feat = ScriptableObject.CreateInstance<Game.Rendering.WaterFeature>();
            feat.name = "Water";
            AssetDatabase.AddObjectToAsset(feat, data);
            data.rendererFeatures.Add(feat);
            data.SetDirty();
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssets();
        }

        /// <summary>A soft column of daylight falling down an opening in the ground.</summary>
        public static void AddShaftLight(Transform parent, string name, float x, float topY, float width, float length, Color col)
        {
            var root = parent ? parent.Find("ZoneBackdrop") : null;
            var g = new GameObject("Shaft Light " + name).AddComponent<SpriteRenderer>();
            g.transform.SetParent(root ? root : parent, false);
            g.sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{Art}/gm_fx_glow.png");
            g.sharedMaterial = GlowMaterial();
            g.color = col;
            var b = g.sprite.bounds.size;
            g.transform.localScale = new Vector3(width * 1.6f / b.x, length * 2f / b.y, 1);
            g.transform.position = new Vector3(x, topY, 0);
            g.sortingLayerName = "Mid"; g.sortingOrder = 60;
        }

        static T SaveAsset<T>(T obj, string file) where T : Object
        {
            string p = $"{Gen}/{file}";
            obj.name = System.IO.Path.GetFileNameWithoutExtension(file);
            var old = AssetDatabase.LoadAssetAtPath<T>(p);
            if (old)
            {
                if (obj is Mesh nm && old is Mesh om) TerrainSkinBuilder.CopyMesh(nm, om);
                else EditorUtility.CopySerialized(obj, old);
                return old;
            }
            AssetDatabase.CreateAsset(obj, p);
            return obj;
        }

        static Material GlowMaterial()
        {
            string p = $"{Gen}/GameMap_Glow.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (!m) { m = new Material(Shader.Find("Game/BackdropLayer")); AssetDatabase.CreateAsset(m, p); }
            m.shader = Shader.Find("Game/BackdropLayer");
            m.SetFloat("_Additive", 1);
            EditorUtility.SetDirty(m);
            return m;
        }

        // ------------------------------------------------------------------ foreground occluders
        /// <summary>
        /// Places foreground pieces in the world like Ori does: fern clumps on forest ground edges and
        /// leaf clusters above them, stalactite clusters under cave ceilings and boulder clumps on cave
        /// floors. Each moves 1.35x as fast as the terrain on both axes (ZoneBackdrop.foreground).
        /// </summary>
        public static void PlaceForeground(ZoneBackdrop zb, UnityEngine.Tilemaps.Tilemap tm, int wTiles, int hTiles, float T, float surfaceY)
        {
            if (!zb || !tm) return;
            var mat = BackdropMaterial();
            var root = new GameObject("Foreground").transform;
            root.SetParent(zb.transform, false);
            var rnd = new System.Random(1234);
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            // hidden rooms count as rock: dressing inside one would give the secret away
            var covers = new List<Rect>();
            foreach (var cv in Object.FindObjectsByType<SecretCover>(FindObjectsSortMode.None))
            {
                if (cv.style != CoverStyle.Rock) continue;
                var cb = cv.WorldBox;
                covers.Add(new Rect(cb.xMin / T, -cb.yMax / T, cb.Width / T, cb.Height / T));
            }
            bool Covered(int tx, int ty) { foreach (var c in covers) if (c.Contains(new Vector2(tx + 0.5f, ty + 0.5f))) return true; return false; }
            bool Solid(int tx, int ty) => ty >= 0 && (tx < 0 || tx >= wTiles || ty >= hTiles || tm.HasTile(new Vector3Int(tx, -(ty + 1), 0)) || Covered(tx, ty));

            void Put(string file, Vector2 anchor, float width, bool hangs, Color tint, float depth)
            {
                var spr = AssetDatabase.LoadAssetAtPath<Sprite>($"{Art}/{file}.png");
                if (!spr) return;
                var go = new GameObject(file);
                go.transform.SetParent(root, false);
                var r = go.AddComponent<SpriteRenderer>();
                r.sprite = spr; r.sharedMaterial = mat; r.color = tint;
                r.sortingLayerName = "Foreground"; r.sortingOrder = 2;
                r.flipX = rnd.NextDouble() < 0.5;
                float sc = width / spr.bounds.size.x;
                go.transform.localScale = new Vector3(sc, sc, 1);
                // pieces pivot at their centre: shift so the anchor is the top edge (hanging) or the bottom edge
                var b = spr.bounds;
                float oy = hangs ? -b.max.y * sc : -b.min.y * sc;
                var a2 = anchor + new Vector2(-b.center.x * sc, oy);
                zb.foreground.Add(new ZoneBackdrop.Foreground { renderer = r, anchor = a2, depth = depth, depthY = depth * 0.55f });
                go.transform.position = a2;
            }

            // walk the level in steps of 7-12 units and dress exposed floors and ceilings in that column
            for (float x = 2; x < wTiles - 2; x += R(4.5f, 8f) / T)
            {
                int tx = Mathf.RoundToInt(x);
                for (int ty = 1; ty < hTiles - 1; ty++)
                {
                    bool floor = Solid(tx, ty) && !Solid(tx, ty - 1) && !Solid(tx, ty - 2) && !Solid(tx, ty - 3);
                    bool ceil = Solid(tx, ty) && !Solid(tx, ty + 1) && !Solid(tx, ty + 2) && !Solid(tx, ty + 3) && !Solid(tx, ty + 4);
                    float wy = -ty * T, wyb = -(ty + 1) * T;
                    bool cave = wy < surfaceY - 0.6f;
                    if (floor && rnd.NextDouble() < 0.8)
                    {
                        // (no dark fern clumps hung in front of the forest soil: with parallax they read as black grass
                        // dropping off the ledges)
                        // (no boulder clumps on cave floors either: on thin ledges and bridges their parallax carried them
                        // off the floor into open air below it, as a floating black rock)
                        // (no hanging leaf canopies: the picture's top is cut straight, and with parallax it drifted down
                        // into view on high ground as a floating dark clump with a hard blurred top edge)
                    }
                    // (no hanging stalactite clusters in the caves: with their parallax they drifted about under the
                    // ceilings as dark blobs in the middle of the play space)
                }
            }
        }

        // ------------------------------------------------------------------ hero dressing
        /// <summary>
        /// Big painted pieces that make the terrain read as places, not blocks: root masses and crystal
        /// outcrops grown into the corners where a floor meets a wall (drawn over the rock, half inside
        /// the wall, never over the walkable floor), and fallen logs lying behind the play plane on long
        /// forest floors.
        /// </summary>
        public static void PlaceHeroes(Transform parent, UnityEngine.Tilemaps.Tilemap tm, int wTiles, int hTiles, float T, float surfaceY)
        {
            var mat = BackdropMaterial();
            var root = new GameObject("Hero Dressing").transform;
            root.SetParent(parent, false);
            var rnd = new System.Random(77);
            bool Solid(int tx, int ty) => ty >= 0 && (tx < 0 || tx >= wTiles || ty >= hTiles || tm.HasTile(new Vector3Int(tx, -(ty + 1), 0)));
            void Put(string file, Vector2 bottomCentre, float width, string layer, int order, Color tint, bool flip)
            {
                var spr = AssetDatabase.LoadAssetAtPath<Sprite>($"{Art}/{file}.png");
                if (!spr) return;
                var go = new GameObject(file);
                go.transform.SetParent(root, false);
                var r = go.AddComponent<SpriteRenderer>();
                r.sprite = spr; r.sharedMaterial = mat; r.color = tint; r.flipX = flip;
                r.sortingLayerName = layer; r.sortingOrder = order;
                float sc = width / spr.bounds.size.x;
                go.transform.localScale = new Vector3(sc, sc, 1);
                go.transform.position = bottomCentre + new Vector2(-spr.bounds.center.x * sc, -spr.bounds.min.y * sc);
            }
            float lastCorner = -99, lastLog = -99;
            for (int ty = 1; ty < hTiles - 3; ty++)
                for (int tx = 1; tx < wTiles - 1; tx++)
                {
                    // floor cell with open air above
                    if (!Solid(tx, ty) || Solid(tx, ty - 1)) continue;
                    float wy = -ty * T;
                    bool cave = wy < surfaceY - 0.6f;
                    foreach (int dx in new[] { -1, 1 })
                    {
                        // a wall rising at least three tiles beside this floor cell, a real floor (four flat cells
                        // with open air above) running away from it, and headroom: not the top of a wall bulge
                        if (!(Solid(tx + dx, ty - 1) && Solid(tx + dx, ty - 2) && Solid(tx + dx, ty - 3))) continue;
                        bool floorRun = true;
                        for (int k = 0; k < 4 && floorRun; k++) floorRun = Solid(tx - dx * k, ty) && !Solid(tx - dx * k, ty - 1) && !Solid(tx - dx * k, ty - 4);
                        if (!floorRun) continue;
                        float cx = (tx + 0.5f + dx * 0.5f) * T;
                        if (Mathf.Abs(cx - lastCorner) < 3f || rnd.NextDouble() > 0.7) continue;
                        lastCorner = cx;
                        float width = cave ? 3.0f : 3.6f;
                        // centred on the wall face, pushed a third into the wall so the floor stays clear
                        var at = new Vector2(cx + dx * width * 0.45f, wy - 0.35f);
                        if (cave) Put("gm_hero_crystal", at, width, "Terrain", 6, new Color(0.85f, 0.92f, 1f), dx > 0);
                        else Put("gm_hero_roots", at, width, "Terrain", 6, new Color(0.8f, 0.84f, 0.76f), dx > 0);
                    }
                    // long open forest floor: a fallen log behind the play plane
                    if (!cave && tx * T - lastLog > 18f && rnd.NextDouble() < 0.08)
                    {
                        bool flat = true;
                        for (int k = -6; k <= 6 && flat; k++) flat = Solid(tx + k, ty) && !Solid(tx + k, ty - 1) && !Solid(tx + k, ty - 4);
                        if (flat) { Put("gm_hero_log", new Vector2((tx + 0.5f) * T, wy - 0.12f), 5.2f, "Mid", 110, new Color(0.62f, 0.66f, 0.58f), rnd.NextDouble() < 0.5); lastLog = tx * T; }
                    }
                }
        }

        // ------------------------------------------------------------------ particles
        static ParticleSystem Motes(Transform parent, string name, string sorting, int order, float rate, Color col, float sMin, float sMax, float intensity, bool rise)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true; main.playOnAwake = true; main.prewarm = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 11f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.12f);
            main.startSize = new ParticleSystem.MinMaxCurve(sMin, sMax);
            main.startColor = col;
            main.maxParticles = 400;
            main.gravityModifier = rise ? -0.006f : 0.002f;
            var em = ps.emission; em.rateOverTime = rate;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(17f, 10f, 0.1f);
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.25f; noise.frequency = 0.25f; noise.scrollSpeed = 0.15f; noise.damping = true;
            var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(rise ? -0.02f : -0.1f, rise ? 0.02f : -0.02f);
            vel.y = new ParticleSystem.MinMaxCurve(rise ? 0.03f : -0.03f, rise ? 0.1f : 0.02f);
            vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
            var colLife = ps.colorOverLifetime; colLife.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.2f), new GradientAlphaKey(0.6f, 0.5f), new GradientAlphaKey(1, 0.75f), new GradientAlphaKey(0, 1) });
            colLife.color = g;
            var sizeLife = ps.sizeOverLifetime; sizeLife.enabled = true;
            sizeLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 0.6f), new Keyframe(0.5f, 1f), new Keyframe(1, 0.7f)));
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = ParticleMaterial("gm_fx_glow", true, intensity);
            r.sortingLayerName = sorting; r.sortingOrder = order;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            return ps;
        }

        static ParticleSystem Leaves(Transform parent)
        {
            var go = new GameObject("Forest Leaves");
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true; main.prewarm = true; main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(7f, 11f);
            main.startSpeed = 0f;
            main.startSize3D = true;
            main.startSizeX = new ParticleSystem.MinMaxCurve(0.16f, 0.26f);
            main.startSizeY = new ParticleSystem.MinMaxCurve(0.05f, 0.08f);
            main.startSizeZ = 1f;
            main.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.42f, 0.55f, 0.22f), new Color(0.72f, 0.7f, 0.32f));
            main.maxParticles = 60;
            var em = ps.emission; em.rateOverTime = 1.6f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(18f, 0.5f, 0.1f); sh.position = new Vector3(2f, 5.2f, 0);
            var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.5f, -0.15f); vel.y = new ParticleSystem.MinMaxCurve(-0.55f, -0.3f); vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.6f; noise.frequency = 0.35f; noise.scrollSpeed = 0.3f;
            var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-1.6f, 1.6f);
            var colLife = ps.colorOverLifetime; colLife.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.1f), new GradientAlphaKey(1, 0.85f), new GradientAlphaKey(0, 1) });
            colLife.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = ParticleMaterial("gm_fx_leaf", false, 1f);
            r.sortingLayerName = "FX"; r.sortingOrder = 18;
            return ps;
        }

        static Material ParticleMaterial(string tex, bool additive, float intensity)
        {
            string p = $"{Gen}/GameMap_{tex}_{(additive ? "add" : "alpha")}_{intensity:0.00}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (!m) { m = new Material(Shader.Find("Game/ParticleSoft")); AssetDatabase.CreateAsset(m, p); }
            m.shader = Shader.Find("Game/ParticleSoft");
            m.mainTexture = tex == "white" ? Texture2D.whiteTexture : AssetDatabase.LoadAssetAtPath<Texture2D>($"{Art}/{tex}.png");
            m.SetFloat("_Additive", additive ? 1 : 0);
            m.SetFloat("_Intensity", intensity);
            EditorUtility.SetDirty(m);
            return m;
        }

        // ------------------------------------------------------------------ post
        static Volume MakeVolume(Transform parent, string name, VolumeProfile profile)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var v = go.AddComponent<Volume>();
            v.isGlobal = true; v.priority = 10; v.sharedProfile = profile;
            return v;
        }

        static VolumeProfile Profile(string name)
        {
            string p = $"{Gen}/{name}.asset";
            var prof = AssetDatabase.LoadAssetAtPath<VolumeProfile>(p);
            if (prof)
            {
                foreach (var c in prof.components.ToArray()) { prof.Remove(c.GetType()); Object.DestroyImmediate(c, true); }
            }
            else { prof = ScriptableObject.CreateInstance<VolumeProfile>(); AssetDatabase.CreateAsset(prof, p); }
            return prof;
        }

        static T Add<T>(VolumeProfile prof) where T : VolumeComponent
        {
            var c = prof.Add<T>(true);
            c.name = typeof(T).Name;
            AssetDatabase.AddObjectToAsset(c, prof);
            return c;
        }

        static VolumeProfile SurfaceProfile()
        {
            var prof = Profile("GameMap_PostSurface");
            var bloom = Add<Bloom>(prof);
            bloom.threshold.value = 0.82f; bloom.intensity.value = 0.55f; bloom.scatter.value = 0.72f; bloom.tint.value = new Color(1f, 0.95f, 0.82f);
            var tm = Add<Tonemapping>(prof); tm.mode.value = TonemappingMode.Neutral;
            var ca = Add<ColorAdjustments>(prof);
            ca.postExposure.value = 0.05f; ca.contrast.value = 12f; ca.saturation.value = 6f; ca.colorFilter.value = new Color(1f, 0.99f, 0.95f);
            var smh = Add<ShadowsMidtonesHighlights>(prof);
            smh.shadows.value = new Vector4(0.92f, 1.0f, 0.95f, -0.02f);
            smh.highlights.value = new Vector4(1.05f, 1.0f, 0.9f, 0.0f);
            var vig = Add<Vignette>(prof); vig.intensity.value = 0.26f; vig.smoothness.value = 0.45f; vig.color.value = new Color(0.04f, 0.07f, 0.03f);
            EditorUtility.SetDirty(prof);
            return prof;
        }

        static VolumeProfile CaveProfile()
        {
            var prof = Profile("GameMap_PostCave");
            var bloom = Add<Bloom>(prof);
            bloom.threshold.value = 0.7f; bloom.intensity.value = 0.9f; bloom.scatter.value = 0.75f; bloom.tint.value = new Color(0.7f, 1f, 1f);
            var tm = Add<Tonemapping>(prof); tm.mode.value = TonemappingMode.Neutral;
            var ca = Add<ColorAdjustments>(prof);
            ca.postExposure.value = 0.1f; ca.contrast.value = 14f; ca.saturation.value = 10f; ca.colorFilter.value = new Color(0.95f, 1f, 1f);
            var smh = Add<ShadowsMidtonesHighlights>(prof);
            smh.shadows.value = new Vector4(0.88f, 0.95f, 1.08f, -0.03f);
            smh.highlights.value = new Vector4(0.95f, 1.05f, 1.05f, 0.0f);
            var vig = Add<Vignette>(prof); vig.intensity.value = 0.34f; vig.smoothness.value = 0.5f; vig.color.value = new Color(0.01f, 0.03f, 0.06f);
            EditorUtility.SetDirty(prof);
            return prof;
        }

        // ------------------------------------------------------------------ assets
        static Material BackdropMaterial()
        {
            string p = $"{Gen}/GameMap_Backdrop.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (!m) { m = new Material(Shader.Find("Game/BackdropLayer")); AssetDatabase.CreateAsset(m, p); }
            m.shader = Shader.Find("Game/BackdropLayer");
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Sprite import for the backdrop pictures: full-rect mesh (needed for tiling), no mips, high quality.</summary>
        public static void ImportSettings()
        {
            if (!AssetDatabase.IsValidFolder(Gen)) AssetDatabase.CreateFolder("Assets/Art", "Generated");
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Art }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var imp = AssetImporter.GetAtPath(path) as TextureImporter;
                if (!imp || path.Contains("gm_kit_")) continue; // terrain strips are plain textures (TerrainSkinBuilder)
                bool fx = path.Contains("gm_fx_");
                bool particle = path.Contains("gm_fx_glow") || path.Contains("gm_fx_leaf");
                var s = new TextureImporterSettings();
                imp.ReadTextureSettings(s);
                bool dirty = imp.textureType != TextureImporterType.Sprite || s.spriteMeshType != SpriteMeshType.FullRect || imp.mipmapEnabled != particle;
                if (!dirty) continue;
                imp.textureType = TextureImporterType.Sprite;
                imp.spriteImportMode = SpriteImportMode.Single;
                imp.ReadTextureSettings(s); // re-read after the type change, then set the sprite mesh
                s.spriteMeshType = SpriteMeshType.FullRect;
                s.spriteAlignment = (int)SpriteAlignment.Center;
                s.spriteExtrude = 0;
                imp.SetTextureSettings(s);
                imp.spritePixelsPerUnit = 100;
                imp.mipmapEnabled = particle;
                imp.alphaIsTransparency = true;
                imp.wrapMode = fx && !particle ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                imp.filterMode = FilterMode.Bilinear;
                imp.maxTextureSize = 4096;
                imp.textureCompression = TextureImporterCompression.CompressedHQ;
                imp.SaveAndReimport();
            }
        }
    }
}
