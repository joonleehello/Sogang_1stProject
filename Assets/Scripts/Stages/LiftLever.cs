using Game.Core;
using Game.UI;
using UnityEngine;

namespace Game.Stages
{
    /// <summary>
    /// What works a <see cref="LiftRide"/>. On a landing (<see cref="Mode.CallTop"/> / <see cref="Mode.CallBottom"/>)
    /// it is a signal bell on a post: ring it and the plank comes to this landing. On the plank
    /// (<see cref="Mode.Ride"/>) it is the pull rope hanging from the crossbeam: pull it and the lift
    /// carries the player to the other end. Walking up offers "F 종 울리기" / "F 밧줄 당기기" with the
    /// picture lit; ringing swings the bell (a damped swing about its hook). While the lift is locked
    /// (the mid boss is still alive) the bell only clanks dully and the rope does not give.
    /// </summary>
    public class LiftLever : MonoBehaviour
    {
        public enum Mode { Ride, CallTop, CallBottom }

        public LiftRide lift;
        public Mode mode = Mode.CallTop;
        [Tooltip("What swings when it is used (the bell, about its hook; the rope, about the beam).")]
        public Transform handle;
        public SpriteRenderer[] highlight = new SpriteRenderer[0];
        public Vector2 reach = new(1.3f, 1.8f);
        [Tooltip("How far above the landing floor this object (the bell's hook) is.")]
        public float hangHeight = 1.75f;
        public Vector2 promptOffset = new(0f, 2.1f);
        [Tooltip("Swing size (degrees) and how fast it dies down.")]
        public float swingAngle = 24f, swingDamp = 2.4f, swingRate = 9f;
        public string labelKey = "prompt.bell";
        public string labelText = "종 울리기";

        float swingT = -1, swingAmp;

        bool InReach(Game.Player.PlayerController p)
        {
            if (!p || p.Dead) return false;
            if (mode == Mode.Ride) return lift && lift.OnPlank(p, 0.3f);
            // the bell hangs over the landing: measure from the floor under it
            var d = p.Feet - ((Vector2)transform.position - new Vector2(0, hangHeight));
            return Mathf.Abs(d.x) <= reach.x && d.y > -0.6f && d.y < reach.y;
        }

        void Update()
        {
            var p = World.Player;
            bool idle = lift && !lift.Busy && !lift.Hidden;
            // a bell has nothing to do while the plank is already at its landing
            bool useful = idle && (mode == Mode.Ride || lift.AtTop != (mode == Mode.CallTop));
            bool near = useful && InReach(p) && !DialogueBox.Active && !GameClock.Paused;
            if (near)
            {
                InteractPrompt.Offer(this, (Vector2)transform.position + promptOffset, GameText.Get(labelKey, labelText), highlight);
                if (!(CampaignDirector.Instance && CampaignDirector.Instance.Fighting) && CampaignDirector.TakeInteract()) Use();
            }
            Animate();
        }

        void Use()
        {
            bool locked = lift.Locked;
            swingT = 0; swingAmp = locked ? 0.35f : 1f;
            if (mode == Mode.Ride)
            {
                Sfx.RopePull();
                if (!locked) lift.Ride(); else Sfx.Deny();
                return;
            }
            Sfx.Bell(locked);
            if (!locked) lift.Call(mode == Mode.CallTop);
        }

        void Animate()
        {
            if (!handle || swingT < 0) return;
            swingT += Time.deltaTime;
            float a = swingAngle * swingAmp * Mathf.Exp(-swingDamp * swingT) * Mathf.Sin(swingT * swingRate);
            if (mode == Mode.Ride)
            {
                // the rope is tugged down and springs back
                float k = Mathf.Exp(-6f * swingT) * Mathf.Sin(Mathf.Min(swingT * 10f, Mathf.PI));
                handle.localPosition = new Vector3(0, -0.12f * k * swingAmp, 0);
            }
            else handle.localRotation = Quaternion.Euler(0, 0, a);
            if (swingT > 3f) { swingT = -1; handle.localRotation = Quaternion.identity; }
        }

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.8f, 0.3f, 0.7f);
            Gizmos.DrawWireCube(transform.position + new Vector3(0, reach.y * 0.5f - 0.3f), new Vector3(reach.x * 2, reach.y + 0.6f));
        }
    }
}
