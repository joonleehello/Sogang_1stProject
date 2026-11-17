using Game.Core;
using Game.UI;
using UnityEngine;

namespace Game.Story
{
    /// <summary>
    /// Starts a conversation when the player's feet walk into this box. Place it in a stage, set the
    /// dialogue id from <c>Resources/Dialogue/dialogue.csv</c> and size the box (drawn as a gizmo).
    /// With <see cref="once"/> the conversation plays once per session; otherwise it plays each time
    /// the player walks in again. With <see cref="grantUltimate"/> the conversation unlocks the player's
    /// ultimate when it closes (an NPC that teaches it).
    /// </summary>
    public class DialogueTrigger : MonoBehaviour
    {
        public string dialogueId;
        [Tooltip("Box size and offset in world units, centred on this object.")]
        public Vector2 size = new(2f, 3f), offset;
        public bool once = true;
        [Tooltip("Unlock the player's ultimate (RunState.UnlockUltimate) when this conversation closes.")]
        public bool grantUltimate;

        bool inside;

        void Update()
        {
            var p = World.Player;
            if (!p || p.Dead || string.IsNullOrEmpty(dialogueId)) return;
            var c = (Vector2)transform.position + offset;
            var f = p.Feet;
            bool now = Mathf.Abs(f.x - c.x) <= size.x * 0.5f && Mathf.Abs(f.y - c.y) <= size.y * 0.5f;
            bool entered = now && !inside;
            inside = now;
            if (!entered || DialogueBox.Active || GameClock.Paused) return;
            if (once) DialogueBox.PlayOnce(dialogueId, Done);
            else DialogueBox.Play(dialogueId, Done);
        }

        void Done() { if (grantUltimate) RunState.UnlockUltimate(); }

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.9f, 0.2f, 0.2f, 0.6f);
            Gizmos.DrawWireCube(transform.position + (Vector3)offset, size);
        }
    }
}
