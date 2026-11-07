using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Game.Core;
using Game.Combat;
using Game.Enemies;
using Game.Player;
using Object = UnityEngine.Object;

namespace Game.EditorTools
{
    /// <summary>
    /// Deterministic integration checks using real Unity physics and Resources assets.
    /// Run in a DISPOSABLE project copy: -batchmode -executeMethod
    /// Game.EditorTools.EnemyCombatValidation.RunBatch (do not pass -quit).
    /// Creates an unsaved empty scene and enters Play Mode; never saves scenes or assets.
    /// </summary>
    [InitializeOnLoad]
    public static class EnemyCombatValidation
    {
        const string Pending = "EnemyCombatValidation.Pending";
        const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        static readonly List<string> results = new();
        static int failures;
        static EnemyCombatValidation() => EditorApplication.update += Update;

        public static void RunBatch()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Use a disposable batch project copy.");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SessionState.SetBool(Pending, true);
            EditorApplication.EnterPlaymode();
        }

        static void Update()
        {
            if (!SessionState.GetBool(Pending, false) || !EditorApplication.isPlaying || EditorApplication.isCompiling) return;
            SessionState.SetBool(Pending, false);
            try { Run(); }
            catch (Exception e) { failures++; results.Add("FAIL harness: " + e); }
            finally
            {
                Rng.Fixed = null;
                Directory.CreateDirectory("Logs");
                File.WriteAllLines("Logs/enemy-validation.txt", results);
                Debug.Log($"Enemy validation: {results.Count - failures} PASS, {failures} FAIL");
                EditorApplication.Exit(failures == 0 ? 0 : 1);
            }
        }

        static object Call(object obj, string name, params object[] args) => obj.GetType().GetMethod(name, Private).Invoke(obj, args);
        static T Get<T>(object obj, string name) => (T)obj.GetType().GetField(name, Private).GetValue(obj);
        static void Check(bool ok, string why) { if (!ok) throw new Exception(why); }
        static void Near(float a, float b, string why, float tolerance = 0.0001f) => Check(Mathf.Abs(a - b) <= tolerance, $"{why}: {a} != {b}");
        static void Test(string name, Action action)
        {
            try { Reset(); action(); results.Add("PASS " + name); }
            catch (Exception e) { failures++; results.Add("FAIL " + name + ": " + (e.InnerException ?? e)); }
        }

        static void Reset()
        {
            foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects()) Object.DestroyImmediate(go);
            World.Reset(); GameClock.Reset(); Rng.Fixed = 0;
            CombatDirector.OnProj = null; CombatDirector.OnBlade = null;
            Physics2D.simulationMode = SimulationMode2D.Script;
            World.Bounds = World.LevelBounds = new Range1(-20, 20);
        }

        static BoxCollider2D Ground(Vector2 center, Vector2 size, string layer = "Ground")
        {
            var go = new GameObject("TestTerrain"); go.layer = LayerMask.NameToLayer(layer);
            go.transform.position = center;
            var c = go.AddComponent<BoxCollider2D>(); c.size = size;
            Physics2D.SyncTransforms(); return c;
        }

        static PlayerController Player(float x = 1)
        {
            var go = new GameObject("TestPlayer"); go.layer = LayerMask.NameToLayer("Player");
            var p = go.AddComponent<PlayerController>(); p.Motor.Teleport(new Vector2(x, 0));
            p.Set("free"); p.IframesUntil = -1; return p;
        }

        static Enemy Spawn(EnemyKind kind = EnemyKind.Swordsman, float x = 0, float y = 0)
        {
            var e = EnemyFactory.Build(EnemyFactory.Definition(kind), new Vector2(x, y));
            e.Set("idle"); e.Cd = 0; e.Motor.GameTick(0);
            return e;
        }

        static void Combat() => new GameObject("TestCombat").AddComponent<CombatDirector>();
        static Proj Shot(float x = -2, bool red = false) => new()
        {
            pos = new Vector2(x, 0.7f), vel = new Vector2(100, 0), dmg = 10,
            life = 2, red = red, kind = Proj.Kind.Shuriken, owner = Proj.Owner.Enemy,
        };
        static void Fire(Proj shot) { World.Projectiles.Spawn(shot); World.Projectiles.GameTick(0.06f); }

        static void StepEnemy(Enemy enemy, float dt = 1f / 60f)
        {
            GameClock.Advance(dt); enemy.GameTick(dt);
            Call(enemy.Motor, "Before", dt); Physics2D.SyncTransforms(); Physics2D.Simulate(dt);
            enemy.Motor.GameTick(dt); Call(enemy, "PostPhysics", dt);
        }

        static BoxCollider2D Platform(Vector2 center, Vector2 size)
        {
            var c = Ground(center, size, "OneWay");
            var eff = c.gameObject.AddComponent<PlatformEffector2D>();
            eff.useOneWay = true; eff.surfaceArc = 180; c.usedByEffector = true;
            return c;
        }

        static void Run()
        {
            Test("recovery interruptions release both tokens and allow another attack", () =>
            {
                Ground(new Vector2(0,-.5f),new Vector2(16,1)); Player(1);
                var a=Spawn(EnemyKind.Swordsman,5); var b=Spawn(EnemyKind.Swordsman,7);
                Check(World.RequestToken(a) && World.RequestToken(b),"setup tokens");
                foreach(var e in new[]{a,b})
                {
                    e.Atk=e.Def.Find("slash"); e.Set("rec"); e.Flinch();
                    Check(!e.hasToken && e.Atk==null && e.State=="flinch","recovery token leaked");
                }
                var next=Spawn(); next.GameTick(.01f);
                Check(next.State=="wind" && next.hasToken,"other enemy cannot attack after interruption");
            });
            Test("overlapping player does not prevent facing/attack", () =>
            {
                Ground(new Vector2(0,-.5f),new Vector2(12,1)); Player(0); var e=Spawn();
                e.GameTick(.01f); Check(e.State=="wind","zero horizontal gap prevents attack");
            });
            Test("leap telegraph catches intervening one-way platform", () =>
            {
                Ground(new Vector2(0,-.5f),new Vector2(16,1));
                Platform(new Vector2(2.7f,1.14f),new Vector2(1.4f,.12f));
                Player(3); var e=Spawn(EnemyKind.Leaper);
                Call(e,"BeginAttack",e.Def.Find("dive")); e.GameTick(.22f);
                Check(Get<bool>(e,"leapLandingValid"),"missing prediction");
                var marker=Get<Vector2>(e,"leapLanding"); Near(marker.y,1.2f,"marker missed upper platform",.02f);
                Call(e,"StartActive");
                for(int i=0;i<150 && e.State=="act";i++) StepEnemy(e);
                Check(e.State=="rec","did not recover on upper platform");
                Near(e.Feet.y,marker.y,"upper platform landing height",.08f);
                Near(e.Feet.x,marker.x,"upper platform landing x",.2f);
            });
            foreach(string layer in new[]{"Ground","OneWay"}) Test("ledge corner contact finishes leap: "+layer, () =>
            {
                if(layer=="OneWay") Platform(new Vector2(0,-.06f),new Vector2(2,.12f));
                else Ground(new Vector2(0,-.5f),new Vector2(2,1));
                Player(8); var e=Spawn(EnemyKind.Leaper); e.Motor.Teleport(new Vector2(1+e.Motor.width*.5f-.006f,.05f));
                e.Atk=e.Def.Find("dive"); e.Set("act"); e.Vx=0; e.Motor.Vy=-1; World.RequestToken(e);
                for(int i=0;i<60 && e.State=="act";i++) StepEnemy(e);
                Check(e.Motor.OnGround && e.State=="rec","corner resting without landing: "+e.State+" at "+e.Feet);
                for(int i=0;i<90 && e.State=="rec";i++) StepEnemy(e);
                Check(!e.hasToken,"corner landing kept token");
            });
            Test("leap watchdog releases token without spawning a false landing wave", () =>
            {
                Player(8); Combat(); var e=Spawn(EnemyKind.Boss,0,5);
                e.Atk=e.Def.Find("slam"); e.Set("act"); World.RequestToken(e);
                e.GameTick(4.1f);
                Check(e.State=="rec" && !e.hasToken && !e.AtkActive(),"stuck leap not recovered");
                Check(World.Projectiles.All.Count==0,"watchdog fabricated a ground impact");
            });
            Test("shared motor: player corner support and platform drop-through", () =>
            {
                Platform(new Vector2(0,-.06f),new Vector2(2,.12f)); var p=Player();
                p.Motor.Teleport(new Vector2(1+p.Motor.width*.5f-.006f,.05f)); p.Motor.Vy=-1;
                for(int i=0;i<30;i++)
                {
                    Call(p.Motor,"Before",1f/60); Physics2D.SyncTransforms(); Physics2D.Simulate(1f/60); p.Motor.GameTick(1f/60);
                }
                Check(p.Motor.OnGround && p.Motor.OnOneWay,"player corner unsupported");
                p.Motor.DropThrough(1);
                for(int i=0;i<15;i++)
                {
                    Call(p.Motor,"Before",1f/60); Physics2D.Simulate(1f/60); p.Motor.GameTick(1f/60);
                }
                Check(!p.Motor.OnGround && p.Feet.y<-.2f,"contact fallback prevents drop-through");
            });
            Test("wall side contact is not ground support", () =>
            {
                Ground(new Vector2(.4f,0),new Vector2(.2f,10)); var p=Player(0);
                p.Motor.Teleport(new Vector2(.3f-p.Motor.width*.5f,2));
                for(int i=0;i<10;i++)
                {
                    p.Motor.Vx=1; Call(p.Motor,"Before",1f/60);
                    Physics2D.SyncTransforms(); Physics2D.Simulate(1f/60); p.Motor.GameTick(1f/60);
                    Check(!p.Motor.OnGround,"wall produced false grounded state");
                }
            });
            Test("leap prediction accounts for solid wall and ceiling", () =>
            {
                Ground(new Vector2(0,-.5f),new Vector2(16,1));
                Ground(new Vector2(1.5f,2),new Vector2(.2f,4));
                Ground(new Vector2(0,2.5f),new Vector2(2,.2f));
                Player(3); var e=Spawn(EnemyKind.Leaper);
                Call(e,"BeginAttack",e.Def.Find("dive")); e.GameTick(.22f);
                var marker=Get<Vector2>(e,"leapLanding"); Check(Get<bool>(e,"leapLandingValid"),"no solid prediction");
                Call(e,"StartActive");
                for(int i=0;i<180 && e.State=="act";i++) StepEnemy(e);
                Check(e.State=="rec","solid collision stuck");
                Near(e.Feet.y,marker.y,"solid landing y",.1f); Near(e.Feet.x,marker.x,"solid landing x",.2f);
            });
            Test("sweep: tunnelling, reverse, parallel miss, stationary overlap, endpoint, behind", () =>
            {
                var box = new Box(1, 0, 1, 1); var half = Vector2.one * 0.1f;
                Check(box.Sweep(new Vector2(0, .5f), new Vector2(4, .5f), half, out float t), "crossing missed");
                Near(t, .225f, "first contact");
                Check(box.Sweep(new Vector2(4, .5f), new Vector2(0, .5f), half, out t), "reverse missed");
                Near(t, .475f, "reverse first contact");
                Check(!box.Sweep(new Vector2(0, 2), new Vector2(4, 2), half, out _), "parallel false hit");
                Check(box.Sweep(new Vector2(1.5f,.5f), new Vector2(1.5f,.5f), half, out t) && t == 0, "stationary overlap");
                Check(box.Sweep(new Vector2(0,.5f), new Vector2(.9f,.5f), half, out _), "endpoint missed");
                Check(!box.Sweep(new Vector2(3,.5f), new Vector2(4,.5f), half, out _), "behind false hit");
            });

            foreach (EnemyKind kind in Enum.GetValues(typeof(EnemyKind))) Test("Resources/default parity + art: " + kind, () =>
            {
                var loaded = Resources.Load<EnemyDefinition>("Enemies/" + kind);
                Check(loaded && loaded.sheet, "missing asset/sheet");
                Check(EnemyFactory.Definition(kind) == loaded, "factory used fallback");
                var fallback = EnemyTable.Create(kind);
                try
                {
                    Check(loaded.attacks.Count == fallback.attacks.Count, "attack count");
                    foreach (var a in fallback.attacks)
                    {
                        var b = loaded.Find(a.id); Check(b != null, "missing " + a.id);
                        foreach (var field in typeof(EnemyAttack).GetFields())
                        {
                            object av = field.GetValue(a), bv = field.GetValue(b);
                            if (av is float f) Near(f, (float)bv, a.id + "." + field.Name);
                            else if (av is Vector2 v) Check(Vector2.Distance(v, (Vector2)bv) < .0001f, a.id + "." + field.Name);
                            else if (av is Vector4 v4) Check(Vector4.Distance(v4, (Vector4)bv) < .0001f, a.id + "." + field.Name);
                            else if (field.FieldType == typeof(string)) Check((string)av == (string)bv || string.IsNullOrEmpty((string)av) && string.IsNullOrEmpty((string)bv), a.id + "." + field.Name);
                            else Check(Equals(av, bv), a.id + "." + field.Name);
                        }
                        Check(loaded.sheet.Get(a.anim) != null, "missing animation " + a.anim);
                        Check(string.IsNullOrEmpty(a.chain) || loaded.Find(a.chain) != null, "broken chain");
                        Check(string.IsNullOrEmpty(a.eliteChain) || loaded.Find(a.eliteChain) != null, "broken elite chain");
                    }
                    Near(loaded.reactionDelay, fallback.reactionDelay, "reaction delay");
                    Near(loaded.eliteReactionDelay, fallback.eliteReactionDelay, "elite reaction");
                }
                finally { Object.DestroyImmediate(fallback); }
            });

            Test("melee: padding independent of dash; Ground blocks; OneWay does not", () =>
            {
                var e = Spawn(); e.Atk = e.Def.Find("thrust").Clone(); e.Facing = 1;
                float reach = e.AtkBox().xMax; e.Atk.lunge = 100; Near(e.AtkBox().xMax, reach, "lunge expanded box");
                var target = new Box(1, 0, .4f, 1.2f); Check(e.CanHit(target), "open melee blocked");
                var wall = Ground(new Vector2(.6f,.8f), new Vector2(.2f,2)); Check(!e.CanHit(target), "wall penetrated");
                wall.gameObject.layer = LayerMask.NameToLayer("OneWay"); Physics2D.SyncTransforms();
                Check(e.CanHit(target), "one-way treated as wall");
            });

            Test("attack phases and recovery FX", () =>
            {
                Ground(new Vector2(0,-.5f), new Vector2(12,1)); Player(); var e = Spawn();
                Call(e, "BeginAttack", e.Def.Find("slash")); Check(e.State == "wind" && !e.AtkActive(), "wind active");
                e.GameTick(.51f); Check(e.State == "act" && e.AtkActive(), "no active phase");
                e.RealTick(.01f); Check(e.Sprite.transform.Find("Fx").GetComponent<SpriteRenderer>().enabled, "active FX hidden");
                e.GameTick(.11f); e.RealTick(.01f);
                Check(e.State == "rec" && !e.AtkActive(), "recovery active");
                Check(!e.Sprite.transform.Find("Fx").GetComponent<SpriteRenderer>().enabled, "recovery FX remains");
                e.GameTick(.5f); Check(e.State == "rec", "miss recovery lost");
            });

            Test("swordsman visible FX pixels match blade reach in both directions", () =>
            {
                var e = Spawn();
                foreach (var id in new[] { "slash", "slash2", "thrust", "eliteDelayed", "eliteThrust" })
                foreach (int facing in new[] { -1, 1 })
                {
                    e.Atk = e.Def.Find(id); e.Facing = facing; e.Set("act");
                    e.Sprite.Set(e.Atk.anim, e.Atk.af.x); e.RealTick(.01f);
                    var fx = e.Sprite.transform.Find("Fx").GetComponent<SpriteRenderer>();
                    var sprite = fx.sprite;
                    var image = new Texture2D(2, 2);
                    try
                    {
                        Check(image.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(sprite))), "FX PNG unreadable");
                        var pixels = image.GetPixels32(); var rect = sprite.rect;
                        Vector2 min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
                        Vector2 max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
                        for (int y = 0; y < (int)rect.height; y++)
                        for (int x = 0; x < (int)rect.width; x++)
                        {
                            if (pixels[((int)rect.y + y) * image.width + (int)rect.x + x].a <= 40) continue;
                            Vector2 local = (new Vector2(x, y) - sprite.pivot) / sprite.pixelsPerUnit;
                            local.x *= facing;
                            Vector2 world = fx.transform.TransformPoint(local);
                            min = Vector2.Min(min, world); max = Vector2.Max(max, world);
                        }
                        var blade = e.AtkBox();
                        Near(min.x, blade.xMin, id + " FX left", .08f);
                        Near(max.x, blade.xMax, id + " FX right", .08f);
                        Near(min.y, blade.yMin, id + " FX bottom", .02f);
                        Near(max.y, blade.yMax, id + " FX top", .02f);
                    }
                    finally { Object.DestroyImmediate(image); }
                }
            });

            Test("red attack line follows active state and leaves no recovery trail", () =>
            {
                Player(); Combat(); var e = Spawn(); e.Atk = e.Def.Find("thrust");
                Call(e, "StartActive"); e.RealTick(.01f);
                Check(e.Deco.GetComponent<MeshFilter>().sharedMesh.vertexCount > 0, "active red line missing");
                Check(World.Fx.Count == 0, "timed red trail can outlive the attack");
                e.Set("rec"); e.RealTick(.01f);
                Check(e.Deco.GetComponent<MeshFilter>().sharedMesh.vertexCount == 0, "red line remains in recovery");
                Check(!e.Sprite.transform.Find("Fx").GetComponent<SpriteRenderer>().enabled, "red slash remains in recovery");
            });

            Test("selection: repeat penalty, preferred range, cooldown, elite gating", () =>
            {
                Player(); var e = Spawn(); var a = e.Def.Find("thrust");
                float first = (float)Call(e,"AttackWeight",a,2.4f);
                Check(first > (float)Call(e,"AttackWeight",a,.9f), "distance preference");
                Call(e,"RememberAttack",a);
                Near((float)Call(e,"AttackWeight",a,2.4f), first * e.Def.repeatWeight, "repeat penalty");
                Check(!(bool)Call(e,"Eligible",a,2.4f,0f), "cooldown ignored");
                for (int i=0;i<75;i++) GameClock.Advance(1f/30);
                Check((bool)Call(e,"Eligible",a,2.4f,0f), "cooldown never expires");
                Check(!(bool)Call(e,"Eligible",e.Def.Find("eliteDelayed"),1f,0f), "normal uses elite chain");
            });

            Test("elite mixed chain rechecks range and emits red warning", () =>
            {
                Ground(new Vector2(0,-.5f), new Vector2(12,1)); var p=Player(); var e=Spawn(); e.MakeElite(); World.RequestToken(e);
                Call(e,"BeginAttack",e.Def.Find("slash")); Near(e.Atk.wind,.38f,"elite first wind");
                e.Set("rec"); e.GameTick(1); Check(e.Atk.id=="eliteDelayed" && e.State=="wind", "second slash missing");
                e.Set("rec"); e.GameTick(1); Check(e.Atk.id=="eliteThrust" && e.Atk.red && e.State=="wind", "red chain missing");
                Check(World.Log.Any(l=>l.ev=="redWarn" && l.data.Contains("eliteThrust")), "red warning absent");
                e.Atk=e.Def.Find("slash"); e.Set("rec"); p.Motor.Teleport(new Vector2(10,0)); e.GameTick(1);
                Check(e.State=="idle" && !e.hasToken,"out of range chain continues");
            });

            Test("evade perception delay; committed windup stays committed", () =>
            {
                Ground(new Vector2(0,-.5f), new Vector2(12,1)); var p=Player();
                var e=Spawn(); e.Cd=100; e.GameTick(0); e.Vx=0; p.Set("attack"); p.Atk=p.Tuning.light1;
                Call(e,"ObserveEvade",World.Now,1f,true); Near(e.Vx,0,"instant evade");
                for(int i=0;i<4;i++) GameClock.Advance(1f/30);
                Call(e,"ObserveEvade",World.Now,1f,true); Check(e.Vx<0,"delayed evade absent");
                Call(e,"BeginAttack",e.Def.Find("slash")); e.GameTick(.05f); Check(e.State=="wind","wind cancelled by evade");
            });

            Test("safe movement, ledges, wall, height separation, tokens", () =>
            {
                Ground(new Vector2(0,-.5f),new Vector2(4,1)); Player(); var e=Spawn(); e.Cd=100; e.GameTick(0);
                Check((bool)Call(e,"CanStep",-1,.55f),"safe retreat blocked");
                e.Motor.Teleport(new Vector2(-1.8f,0)); Check(!(bool)Call(e,"CanStep",-1,.55f),"ledge retreat allowed");
                e.Motor.Teleport(Vector2.zero); Ground(new Vector2(-.5f,.6f),new Vector2(.2f,1.2f));
                Check(!(bool)Call(e,"CanStep",-1,.55f),"wall retreat allowed");
                var other=Spawn(EnemyKind.Swordsman,2,0); World.RequestToken(other); other.Set("wind");
                Check(!(bool)Call(e,"AttackSpacingReady"),"simultaneous windup allowed");
                other.Motor.Teleport(new Vector2(2,3)); Check((bool)Call(e,"AttackSpacingReady"),"different floor interferes");
                Check(World.RequestToken(e),"second token denied"); var third=Spawn(EnemyKind.Thrower,3);
                Check(!World.RequestToken(third),"token budget exceeded"); World.ReleaseToken(e); Check(World.RequestToken(third),"token leak");
            });

            Test("throw aim locks; blocked sight; corner melee fallback", () =>
            {
                Ground(new Vector2(0,-.5f),new Vector2(12,1)); var p=Player(3); var e=Spawn(EnemyKind.Thrower); Combat();
                Call(e,"BeginAttack",e.Def.Find("shuriken")); e.GameTick(.22f); Check(Get<bool>(e,"aimLocked"),"aim not locked");
                var aim=Get<Vector2>(e,"attackAim"); p.Motor.Teleport(new Vector2(5,0)); e.GameTick(.3f);
                Check(Get<Vector2>(e,"attackAim")==aim && World.Projectiles.All.Count==1,"throw retargeted");
                var wall=Ground(new Vector2(2,1),new Vector2(.2f,2)); Check(!(bool)Call(e,"Eligible",e.Def.Find("shuriken"),5f,0f),"shoots through wall");
                Object.DestroyImmediate(wall.gameObject); p.Motor.Teleport(new Vector2(.8f,0)); e.Set("idle"); e.Cd=0; e.GameTick(.01f);
                Check(e.Atk.id=="jab" && e.State=="wind","close melee fallback missing");
            });

            Test("projectile sweep: crosses player in one frame", () =>
            {
                var p=Player(0); Combat(); int hp=p.Hp; var s=Shot(); Fire(s); Check(p.Hp==hp-10 && s.life<=0,"tunnelling");
            });
            Test("projectile ordering: wall before player", () =>
            {
                var p=Player(1); Combat(); Ground(new Vector2(0,1),new Vector2(.2f,2)); int hp=p.Hp; var s=Shot(); Fire(s);
                Check(p.Hp==hp && s.life<=0 && s.pos.x<0,"hit behind wall");
            });
            Test("projectile ordering: player before wall", () =>
            {
                var p=Player(0); Combat(); Ground(new Vector2(2,1),new Vector2(.2f,2)); int hp=p.Hp; Fire(Shot()); Check(p.Hp==hp-10,"wall erased earlier hit");
            });
            Test("white projectile parry + reflected return", () =>
            {
                var p=Player(0); Combat(); p.Facing=-1; p.Set("parry"); p.ParryAt=World.Now; p.ParryWin=.3f;
                var enemy=Spawn(EnemyKind.Thrower,-2); int hp=enemy.Hp; var s=Shot(); Fire(s);
                Check(s.owner==Proj.Owner.Player && p.Stats.parries==1 && s.vel.x<0,"reflection lost");
                World.Projectiles.GameTick(.03f); Check(enemy.Hp==hp-6,"return missed enemy");
            });
            Test("red cannot parry; dodge iframe still avoids", () =>
            {
                var p=Player(0); Combat(); p.Facing=-1; p.Set("parry"); p.ParryAt=World.Now; p.ParryWin=.3f; int hp=p.Hp;
                Fire(Shot(-2,true)); Check(p.Hp==hp-10 && p.Stats.parries==0,"red was parried");
                p.Set("dodge"); p.IframesUntil=World.Now+1; hp=p.Hp; Fire(Shot()); Check(p.Hp==hp,"dodge damaged");
            });
            Test("player projectile orders multiple enemies by path", () =>
            {
                Player(-5); Combat(); var farther=Spawn(EnemyKind.Swordsman,2); var near=Spawn(EnemyKind.Swordsman,0);
                int farHp=farther.Hp, nearHp=near.Hp; var s=Shot(); s.owner=Proj.Owner.Player;
                Fire(s); Check(near.Hp==nearHp-6 && farther.Hp==farHp,"list order used instead of contact time");
            });
            Test("leap locked target, physics landing, recovery", () =>
            {
                Ground(new Vector2(0,-.5f),new Vector2(16,1)); var p=Player(3); var e=Spawn(EnemyKind.Leaper);
                Call(e,"BeginAttack",e.Def.Find("dive")); e.GameTick(.22f); var landing=Get<Vector2>(e,"leapLanding");
                p.Motor.Teleport(new Vector2(6,0)); e.GameTick(.3f); Check(e.State=="act" && e.Motor.Vy>0,"no leap");
                for(int i=0;i<120 && e.State=="act";i++)
                {
                    Call(e.Motor,"Before",1f/60); Physics2D.Simulate(1f/60); e.Motor.GameTick(1f/60);
                    Call(e,"PostPhysics",1f/60); e.GameTick(1f/60);
                }
                Check(e.State=="rec","did not land/recover"); Near(e.Feet.x,landing.x,"landing marker error",.2f);
                Check(!e.AtkActive(),"landing recovery deals damage");
            });
            Test("Monk shield preserved and smash recovery authored", () =>
            {
                var e=Spawn(EnemyKind.Monk); Check(e.ShieldUp && e.Def.shield,"shield missing");
                Check(e.Def.Find("smash").rec>=1,"recovery too short");
            });
            Test("ground wave sweep and wall ordering", () =>
            {
                Ground(new Vector2(0,-.5f),new Vector2(12,1)); var p=Player(0); Combat();
                var s=Shot(-2,true); s.kind=Proj.Kind.Wave; s.gy=0; s.pos.y=.2f;
                int hp=p.Hp; Fire(s); Check(p.Hp==hp-10,"wave tunnelled or hit floor");
                p.IframesUntil=-1; hp=p.Hp; Ground(new Vector2(-1,1),new Vector2(.2f,2));
                s=Shot(-2,true); s.kind=Proj.Kind.Wave; s.gy=0; s.pos.y=.2f; Fire(s);
                Check(p.Hp==hp && s.life<=0,"wave penetrated wall");
            });
            Test("one-way support and retreat preserved", () =>
            {
                Ground(new Vector2(0,-.1f),new Vector2(4,.2f),"OneWay"); Player(); var e=Spawn(); e.Cd=100; e.GameTick(0);
                Check(e.Motor.OnGround && e.Motor.OnOneWay,"platform not grounded");
                Check((bool)Call(e,"CanStep",-1,.55f),"platform retreat blocked");
                e.Motor.Teleport(new Vector2(-1.8f,0)); Check(!(bool)Call(e,"CanStep",-1,.55f),"platform ledge ignored");
            });
        }
    }
}
