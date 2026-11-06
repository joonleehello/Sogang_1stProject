using UnityEngine;
using Game.Core;

namespace Game.Enemies
{
    public partial class Enemy
    {
        readonly RaycastHit2D[] leapHits = new RaycastHit2D[32];

        // Predict the committed flight, not just the floor below the target. Solid walls and
        // ceilings stop the corresponding velocity; one-way platforms only catch descending feet.
        // Nothing is moved/simulated in the scene. The marker stays fixed once aim is locked.
        bool PredictLeapLanding(float horizontal, out Vector2 landing)
        {
            const float step = 1f / 120f;
            var feet = Feet;
            var velocity = new Vector2(horizontal, 10.2f);
            var bounds = Motor.XBounds ?? World.LevelBounds.AsVector;
            var size = Motor.Collider.size;
            var offset = Motor.Collider.offset;
            int solid = Motor.groundMask.value, platforms = Motor.oneWayMask.value;
            var filter = new ContactFilter2D();
            filter.SetLayerMask(solid | platforms); filter.useTriggers = false;
            for (int i = 0; i < 480; i++)
            {
                velocity.y = Mathf.Max(velocity.y, -Motor.maxFall);
                velocity.y += Physics2D.gravity.y * Motor.gravityMultiplier * step;
                var delta = velocity * step;
                float distance = delta.magnitude;
                int count = distance > 0 ? Physics2D.BoxCast(feet + offset, size, 0, delta / distance,
                    filter, leapHits, distance) : 0;
                bool found = false; RaycastHit2D nearest = default;
                for (int h = 0; h < count; h++)
                {
                    var hit = leapHits[h];
                    bool oneWay = (platforms & (1 << hit.collider.gameObject.layer)) != 0;
                    if (oneWay && (velocity.y >= 0 || hit.normal.y < 0.5f
                        || feet.y < hit.collider.bounds.max.y - 0.04f)) continue;
                    // Touching a surface while moving away from it is not a future impact.
                    if (Vector2.Dot(velocity, hit.normal) >= -0.001f) continue;
                    if (!found || hit.distance < nearest.distance) { nearest = hit; found = true; }
                }
                if (found)
                {
                    feet += delta.normalized * nearest.distance;
                    if (nearest.normal.y > 0.5f && velocity.y <= 0)
                    {
                        landing = new Vector2(feet.x, nearest.point.y);
                        return true;
                    }
                    if (Mathf.Abs(nearest.normal.x) > 0.5f) velocity.x = 0;
                    if (nearest.normal.y < -0.5f) velocity.y = 0;
                    feet += nearest.normal * 0.002f;
                }
                else feet += delta;
                float x = Mathf.Clamp(feet.x, bounds.x + Motor.width * 0.25f, bounds.y - Motor.width * 0.25f);
                if (x != feet.x) { feet.x = x; velocity.x = 0; }
                if (feet.y < World.LevelBottom - 0.6f) break;
            }
            landing = feet;
            return false; // No supported landing: do not draw a misleading marker in empty space.
        }
    }
}
