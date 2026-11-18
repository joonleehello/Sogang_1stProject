using UnityEngine;
using TMPro;
using Game.Core;
using Game.Enemies;
using Game.UI;

namespace Game.Stages
{
    public enum OathState { Wait, Fight, Won }

    /// <summary>
    /// Oath duel (spec 4-8): an elite waits dormant at <see cref="foeSpot"/>. Inside the trigger box,
    /// F accepts: the bounds lock to min..max for a one-on-one. Winning drops the reward seal and
    /// gives <see cref="souls"/>. Dying mid-duel puts a fresh elite back.
    /// </summary>
    public class OathDuel : StageBox
    {
        public EnemyKind kind = EnemyKind.Swordsman;
        [Tooltip("Where the elite stands (feet). Defaults to this object.")]
        public Transform foeSpot;
        [Tooltip("Locked bounds, world x.")]
        public float min, max;
        [Tooltip("Seal id dropped on a win.")]
        public string reward = "thirdCut";
        public int souls = 150;
        public string foeName = "붉은 매듭의 검객";

        [System.NonSerialized] public OathState state;
        [System.NonSerialized] public Enemy enemy;

        public Vector2 FoePos => foeSpot ? (Vector2)foeSpot.position : (Vector2)transform.position;

        [Tooltip("Shown over the waiting elite while the player is in the box (game_text key, fallback).")]
        public string labelKey = "oath.prompt";
        public string labelText = "[처형] 맹세 결투 받기";

        TextMeshPro label;
        float labelA;

        // the elite only waits; without a word over it nobody knew it was a duel to accept
        void Update()
        {
            if (!Application.isPlaying) return;
            if (!label)
            {
                var go = new GameObject("Oath Label", typeof(RectTransform));
                go.transform.SetParent(transform, false);
                label = go.AddComponent<TextMeshPro>();
                label.font = UiFonts.Serif; label.fontSize = 2.4f; label.alignment = TextAlignmentOptions.Center;
                label.color = new Color(1f, 0.9f, 0.86f, 0f);
                // no outline: game text carries a soft drop shadow from its material instead
                label.textWrappingMode = TextWrappingModes.NoWrap;
                label.rectTransform.sizeDelta = new Vector2(4f, 0.5f);
                var mr = go.GetComponent<MeshRenderer>(); mr.sortingLayerName = "Foreground"; mr.sortingOrder = 60;
            }
            var p = World.Player;
            bool show = state == OathState.Wait && p && !p.Dead && WorldBox.Contains(p.Feet + new Vector2(0, 0.4f))
                && !(CampaignDirector.Instance && CampaignDirector.Instance.Fighting) && !DialogueBox.Active;
            labelA = Mathf.MoveTowards(labelA, show ? 1f : 0f, Time.unscaledDeltaTime * 5f);
            label.transform.position = (Vector3)(FoePos + new Vector2(0, 2.1f));
            label.text = GameText.Get(labelKey, labelText);
            var c = label.color; c.a = labelA; label.color = c;
            label.enabled = false; // the HUD's InteractPrompt shows the key and the verb now
            if (show) InteractPrompt.Offer(this, FoePos + new Vector2(0, 2.3f), GameText.Get(labelKey, labelText));
        }

        protected override Color GizmoColor => new(0.85f, 0.14f, 0.23f, 0.8f);

        protected override void OnDrawGizmos()
        {
            base.OnDrawGizmos();
            var c = new Color(0.85f, 0.14f, 0.23f, 0.9f);
            var f = FoePos;
            StageGizmos.Wall(min, f.y, c);
            StageGizmos.Wall(max, f.y, c);
            Gizmos.color = c;
            Gizmos.DrawWireCube(f + new Vector2(0, 0.7f), new Vector2(0.5f, 1.4f));
            StageGizmos.Label(f + new Vector2(-0.3f, 1.7f), "oath " + kind);
        }
    }
}
