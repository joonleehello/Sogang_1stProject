using System.Collections.Generic;
using UnityEngine;
using Game.Core;

namespace Game.Enemies
{
    /// <summary>
    /// Builds enemies at runtime (prototype GameScene.spawnEnemy). Definitions come from
    /// Resources/Enemies/&lt;Kind&gt;; if one is missing the prototype table is used instead.
    /// </summary>
    public static class EnemyFactory
    {
        static readonly Dictionary<EnemyKind, EnemyDefinition> defs = new();

        public static EnemyDefinition Definition(EnemyKind kind)
        {
            if (defs.TryGetValue(kind, out var d) && d) return d;
            d = Resources.Load<EnemyDefinition>("Enemies/" + kind);
            if (!d)
            {
                Debug.LogWarning($"Resources/Enemies/{kind} not found; using prototype defaults (run Tools/Game/Build Enemy Definitions).");
                d = EnemyTable.Create(kind);
                d.sheet = Resources.Load<CharacterSheet>("Characters/" + d.sheetName);
            }
            defs[kind] = d;
            return d;
        }

        /// <summary>
        /// Spawn at <paramref name="x"/>, feet on the floor below (searched from 2u above the player),
        /// facing the player. Default: runs in ("enter"); <c>drop</c> falls from 7.2u up; <c>idle</c> stands.
        /// </summary>
        public static Enemy Spawn(EnemyKind kind, float x, SpawnOpts opts = default)
        {
            var def = Definition(kind);
            var pl = World.Player;
            float py = pl ? pl.Feet.y : 0f;
            float y = opts.y ?? LevelQuery.FloorBelow(new Vector2(x, py + 2f)) ?? py;
            var e = Build(def, new Vector2(x, y));
            e.Facing = pl ? (pl.Feet.x - x > 0 ? 1 : pl.Feet.x - x < 0 ? -1 : 1) : 1;
            if (opts.drop)
            {
                e.Motor.Teleport(new Vector2(x, y + 7.2f)); e.Motor.Vy = -2f; e.Set("idle");
                // fall through any bamboo plank on the way so it lands on the arena floor, not on a ledge above it
                // (a leaper perched on the gate steps never came down and the arena never ended)
                e.Motor.DropThrough(0.62f);
            }
            else if (opts.idle) e.Set("idle");
            else e.Set("enter");
            return e;
        }

        /// <summary>The GameObject: Rigidbody2D + BoxCollider2D + CharacterMotor2D + Enemy, Sprite and Deco children, layer Enemy.</summary>
        public static Enemy Build(EnemyDefinition def, Vector2 feet)
        {
            var go = new GameObject("Enemy_" + def.kind);
            int layer = LayerMask.NameToLayer("Enemy");
            if (layer >= 0) go.layer = layer;
            go.transform.position = feet;
            go.AddComponent<Rigidbody2D>();
            go.AddComponent<BoxCollider2D>();
            go.AddComponent<CharacterMotor2D>();
            var e = go.AddComponent<Enemy>();
            e.Init(def, feet);
            return e;
        }

        /// <summary>Forget cached definitions (after rebuilding the assets in the editor).</summary>
        public static void ClearCache() => defs.Clear();
    }
}
