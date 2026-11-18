using Game.Combat;
using Game.Core;
using Game.Enemies;
using Game.UI;
using TMPro;
using UnityEngine;

namespace Game.Stages
{
    /// <summary>
    /// The wraith in the hidden valley (기획: 우하단 NPC 존). It hovers by its lantern; walk up and press
    /// interact to talk. The conversation ends on a choice line: the right answer (<see cref="correctChoice"/>)
    /// and it hands over the ultimate and fades; a wrong one and it attacks (a leaper in its own coloured
    /// art, <see cref="definitionPath"/>), and once beaten its remains can be inspected for the ultimate.
    /// Dying in the fight puts it back by the lantern, ready to talk again. The fight is off by default
    /// (<see cref="fightOnWrongChoice"/>): the conversation simply ends in the gift.
    /// </summary>
    public class WraithEncounter : MonoBehaviour
    {
        public enum State { Idle, Talking, Fight, Won, Peace }

        [Header("Conversation (dialogue.csv ids)")]
        public string talkId = "wraith_talk";
        public string peaceId = "wraith_peace";
        public string fightId = "wraith_fight";
        [Tooltip("Index of the right answer on the conversation's (last) choice line.")]
        public int correctChoice = 1;
        [Tooltip("Off (the current design): every conversation ends in peace and the ultimate. On: a wrong answer starts the fight.")]
        public bool fightOnWrongChoice;

        [Header("Fight")]
        [Tooltip("Resources path of the wraith's EnemyDefinition (a leaper with the coloured sheet).")]
        public string definitionPath = "Enemies/Wraith";
        public string foeNameKey = "wraith.name";
        public string foeName = "떠도는 망령";
        [Tooltip("The camera and walls hold the fight between these x.")]
        public float min, max;
        [Tooltip("The remains (an InspectSpot with reward Ultimate), hidden until the fight is won.")]
        public InspectSpot remains;

        [Header("Look")]
        [Tooltip("The hovering figure shown while it is not fighting.")]
        public SpriteRenderer figure;
        public Sprite[] idleFrames;
        public float fps = 7f;
        [Tooltip("Hover and breathe in the air (the old ghost art). Off: stand on the floor (the NPC art).")]
        public bool hover;
        [Tooltip("The idle frames face left: flip the other way to face the player.")]
        public bool artFacesLeft = true;
        [Tooltip("Empty pixels under the feet in the idle frames, so the feet (not the frame) rest on the floor.")]
        public float feetPaddingPx = 15f;
        [Tooltip("Warm glow behind the figure.")]
        public SpriteRenderer aura;
        public Vector2 reach = new(2.4f, 2f);
        public string labelKey = "wraith.talk";
        public string labelText = "[처형] 말 걸기";

        [System.NonSerialized] public State state;
        [System.NonSerialized] public Enemy foe;
        int picked = -1;
        float fade = 1f, labelA;
        Vector2 last;
        TextMeshPro label;
        Vector3 figureRest;

        void Start()
        {
            if (figure) figureRest = figure.transform.localPosition;
            if (figure && !hover) StandOnFloor();
            if (remains) remains.hidden = true;
            label = MakeLabel();
        }

        // put the figure's feet on the floor under it (the art was placed for a hovering ghost)
        void StandOnFloor()
        {
            if (idleFrames != null && idleFrames.Length > 0) figure.sprite = idleFrames[0];
            var s = figure.sprite;
            if (!s) return;
            Vector2 at = figure.transform.position;
            float? floor = LevelQuery.FloorBelow(at + Vector2.up * 0.5f);
            if (!floor.HasValue) return;
            float pad = feetPaddingPx / s.pixelsPerUnit * Mathf.Abs(figure.transform.lossyScale.y);
            float dy = floor.Value - (figure.bounds.min.y + pad);
            figure.transform.position += new Vector3(0, dy, 0);
            figureRest = figure.transform.localPosition;
            if (aura) aura.transform.position += new Vector3(0, dy, 0);
        }

        TextMeshPro MakeLabel()
        {
            var go = new GameObject("Label", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            var t = go.AddComponent<TextMeshPro>();
            t.font = UiFonts.Serif;
            t.fontSize = 2.4f;
            t.alignment = TextAlignmentOptions.Center;
            t.color = new Color(1f, 0.94f, 0.8f, 0f);
            // no outline: game text carries a soft drop shadow from its material instead
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.rectTransform.sizeDelta = new Vector2(3f, 0.5f);
            t.rectTransform.localPosition = new Vector3(0, 2.0f, 0);
            var mr = go.GetComponent<MeshRenderer>();
            mr.sortingLayerName = "Foreground"; mr.sortingOrder = 60;
            return t;
        }

        bool InReach()
        {
            var p = World.Player;
            if (!p || p.Dead) return false;
            var d = p.Feet - (Vector2)transform.position;
            return Mathf.Abs(d.x) <= reach.x * 0.5f && Mathf.Abs(d.y) <= reach.y * 0.5f;
        }

        void Update()
        {
            float t = Time.time;
            DrawFigure(t);
            bool canTalk = state == State.Idle && InReach();
            labelA = Mathf.MoveTowards(labelA, canTalk && !DialogueBox.Active ? 1f : 0f, Time.unscaledDeltaTime * 5f);
            if (label)
            {
                label.text = GameText.Get(labelKey, labelText);
                var c = label.color; c.a = labelA; label.color = c;
                label.enabled = false; // the HUD's InteractPrompt shows the key and the verb now
            }
            if (canTalk && !DialogueBox.Active)
                InteractPrompt.Offer(this, (figure ? (Vector2)figure.transform.position : (Vector2)transform.position) + new Vector2(0, 1.9f), GameText.Get(labelKey, labelText), figure);

            switch (state)
            {
                case State.Idle:
                    if (!canTalk || DialogueBox.Active || GameClock.Paused) return;
                    if (CampaignDirector.Instance && CampaignDirector.Instance.Fighting) return;
                    if (!CampaignDirector.TakeInteract()) return;
                    picked = -1;
                    state = State.Talking;
                    if (!DialogueBox.Play(talkId, AfterTalk, (line, choice) => picked = choice)) AfterTalk();
                    break;
                case State.Fight:
                    UpdateFight();
                    break;
            }
        }

        void AfterTalk()
        {
            if (!fightOnWrongChoice || picked == correctChoice)
            {
                state = State.Peace;
                if (!DialogueBox.Play(peaceId, GiveInPeace)) GiveInPeace();
            }
            else if (!DialogueBox.Play(fightId, BeginFight)) BeginFight();
        }

        void GiveInPeace()
        {
            RunState.UnlockUltimate();
            Sfx.Reward();
            if (World.Fx && figure) World.Fx.Burst(figure.transform.position + Vector3.up * 0.7f, 30, new Color(1f, 0.85f, 0.5f), 2.2f, PartKind.Spark, new PartOpts(size: 0.05f, grav: -0.3f, max: 1f));
            World.Telemetry("wraith", "{\"end\":\"peace\"}");
        }

        void BeginFight()
        {
            var def = Resources.Load<EnemyDefinition>(definitionPath);
            if (!def) def = EnemyFactory.Definition(EnemyKind.Leaper);
            Vector2 at = figure ? (Vector2)figure.transform.position : (Vector2)transform.position;
            float y = LevelQuery.FloorBelow(at + Vector2.up * 0.5f) ?? transform.position.y;
            foe = EnemyFactory.Build(def, new Vector2(at.x, y));
            foe.name = "Wraith";
            foe.MakeElite();
            var p = World.Player;
            foe.Facing = p && p.Feet.x > at.x ? 1 : -1;
            foe.Engaged = true; foe.Cd = 0.8f;
            foe.Set("idle");
            last = foe.Feet;
            state = State.Fight;
            if (max > min) World.Bounds = new Range1(min, max);
            CampaignDirector.SideBoss = foe;
            CampaignDirector.SideBossName = GameText.Get(foeNameKey, foeName);
            if (World.Fx) World.Fx.Burst(new Vector2(at.x, y + 0.7f), 24, new Color(1f, 0.8f, 0.45f), 2f, PartKind.Spark, new PartOpts(size: 0.06f, grav: 0.2f, max: 0.8f));
            Sfx.Drum();
            World.Telemetry("wraith", "{\"end\":\"fight\"}");
        }

        void UpdateFight()
        {
            var p = World.Player;
            bool gone = !foe || foe.State == "dead" || (foe.Removed && foe.State != "dying");
            if (foe) last = foe.Feet; // a dying body still stands where it fell
            if (p && p.Dead)
            {
                // lost: the wraith goes back to its lantern and can be talked to again
                if (foe) { if (foe.hasToken) World.ReleaseToken(foe); foe.Removed = true; World.Enemies.Remove(foe); Destroy(foe.gameObject); }
                foe = null; state = State.Idle;
                CampaignDirector.SideBoss = null;
                return;
            }
            if (!gone) return;
            state = State.Won;
            CampaignDirector.SideBoss = null;
            World.Bounds = World.LevelBounds;
            if (remains)
            {
                float y = LevelQuery.FloorBelow(last + Vector2.up * 0.5f) ?? last.y;
                remains.transform.position = new Vector3(last.x, y, remains.transform.position.z);
                remains.hidden = false;
            }
            else { RunState.UnlockUltimate(); Sfx.Reward(); }
        }

        // the figure: hovers and breathes while idle or talking, dissolves upward after peace, hidden in the fight
        void DrawFigure(float t)
        {
            float target = state is State.Idle or State.Talking ? 1f : 0f;
            float speed = state == State.Peace ? 0.6f : 3f;
            fade = Mathf.MoveTowards(fade, target, Time.deltaTime * speed);
            if (figure)
            {
                if (idleFrames != null && idleFrames.Length > 0)
                    figure.sprite = idleFrames[(int)(t * fps) % idleFrames.Length];
                float rise = state == State.Peace ? (1 - fade) * 0.8f : 0f;
                float bob = hover ? Mathf.Sin(t * 1.4f) * 0.05f : 0f;
                figure.transform.localPosition = figureRest + new Vector3(0, bob + rise, 0);
                var p = World.Player;
                if (p && state is State.Idle or State.Talking)
                {
                    bool playerLeft = p.Feet.x < figure.transform.position.x;
                    figure.flipX = artFacesLeft ? !playerLeft : playerLeft;
                }
                figure.color = new Color(1f, 1f, 1f, fade * (0.88f + 0.06f * Mathf.Sin(t * 2.3f)));
                figure.enabled = fade > 0.01f;
            }
            if (aura)
            {
                aura.color = new Color(1f, 0.82f, 0.45f, fade * (0.32f + 0.08f * Mathf.Sin(t * 1.7f)));
                aura.enabled = fade > 0.01f;
            }
        }

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.75f, 0.3f, 0.7f);
            Gizmos.DrawWireCube(transform.position, reach);
            if (max > min)
            {
                Gizmos.color = new Color(1f, 0.5f, 0.2f, 0.5f);
                Gizmos.DrawLine(new Vector3(min, transform.position.y - 1, 0), new Vector3(min, transform.position.y + 3, 0));
                Gizmos.DrawLine(new Vector3(max, transform.position.y - 1, 0), new Vector3(max, transform.position.y + 3, 0));
            }
        }
    }
}
