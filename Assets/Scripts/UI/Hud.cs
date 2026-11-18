using System.Text;
using Game.Combat;
using Game.Core;
using Game.Enemies;
using Game.Player;
using Game.Stages;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// Nine Sols sized HUD (prototype hud.ts): a thin top-left cluster (ink wash, brush health
    /// bar with a trailing loss line, gourds, talisman slips, talisman names, souls), the mode
    /// label and controls legend top right, the low-health vignette, the
    /// boss bar, and the bag / result / ending screens. Reads <c>World.Player</c>,
    /// <c>World.Combat.HurtPulse</c> and whichever of <c>CampaignDirector.Instance</c> /
    /// <c>DuelDirector.Instance</c> exists. Every picture is an Image in the prefab; this only sets
    /// fill amounts, colours, visibility and the positions of pooled copies. Runs on real time.
    /// </summary>
    public class Hud : MonoBehaviour, IRealTick
    {
        [Header("Player cluster (top left)")]
        [Tooltip("Parent of the cluster; hidden while there is no player.")]
        public GameObject cluster;
        public Image wash;
        [Tooltip("Wash height with the souls line (stage) and without it (duel).")]
        public float washHeightStage = 240f, washHeightDuel = 190f;
        [Tooltip("Image Type Filled, Horizontal. Tinted dark.")]
        public Image hpBack;
        [Tooltip("Image Type Filled, Horizontal. Follows the health down slowly.")]
        public Image hpTrail;
        [Tooltip("Image Type Filled, Horizontal.")]
        public Image hpFill;
        public Color hpColor = UiUtil.Hex(0xf3ece2), hpLowColor = UiUtil.Hex(0xff9a9a), trailColor = UiUtil.Hex(0x8a1c26);
        [Range(0, 1)] public float lowHpFraction = 0.3f;
        public float trailSpeed = 2.5f;

        [Tooltip("Hidden template; one copy per potion slot.")]
        public Image gourdTemplate;
        public Sprite gourdFull, gourdEmpty;
        public Vector2 gourdStep = new(32, 0);

        [Tooltip("Hidden template; one paper slip per talisman.")]
        public Image talismanTemplate;
        public Sprite talismanFull, talismanEmpty;
        public Vector2 talismanStep = new(30, 0);
        [Tooltip("Every other slip sits this much lower (fanned).")]
        public float talismanFan = 3f;

        public TMP_Text slots, souls;
        [Tooltip("Gap after the last talisman before the slot names.")]
        public float slotsGap = 18f;

        [Header("Gourd and money (Hollow Knight layout)")]
        [Tooltip("The one healing gourd; when set it replaces the row of gourds.")]
        public HudVessel vessel;
        [Tooltip("엽전 and the gain popup at the top right; when set the souls line in the cluster stays hidden.")]
        public HudCoins coins;
        [Tooltip("Ultimate emblem under the talismans: hidden until unlocked, a ring fills while it cools down.")]
        public Image ultIcon;
        [Tooltip("Image Type Filled, Radial 360, over the ultimate emblem.")]
        public Image ultRing;
        public TMP_Text ultKey;
        [Tooltip("Gap between the last talisman and the ultimate emblem, which follows the talisman row.")]
        public float ultGap = 22f;

        [Header("Top right")]
        public TMP_Text modeLabel;
        public TMP_Text legend;
        [Tooltip("Stage mode: the legend shows this long, fading over the last legendFade seconds. Always on in the duel.")]
        public float legendTime = 14f, legendFade = 3f;

        [Header("Centre")]
        [Tooltip("hud_vignette: low-health pulse and the hurt flash.")]
        public Image vignette;
        [Tooltip("The prototype tints its vignette red, but its picture is black, so it shows as a dark edge. Black matches that; red gives a red edge.")]
        public Color vignetteColor = Color.black;

        [Header("Screens")]
        public BossBar bossBar;
        public BagScreen bag;
        public ResultScreen result;
        public EndingScreen ending;
        [Tooltip("Esc menu: dim, the sword that sticks in, the options.")]
        public PauseMenu pause;
        [Tooltip("Conversations: portraits, hanji bubble, choices. F6 plays the test conversation.")]
        public DialogueBox dialogue;

        [Header("Prompts and cinematics")]
        [Tooltip("Key cap and verb over whatever F would use, and the halo on it.")]
        public InteractPrompt prompt;
        [Tooltip("능력 획득 card for the dash and the ultimate.")]
        public AbilityScreen ability;
        [Tooltip("Cinema bars for conversations, the boss entrance and scene changes.")]
        public Letterbox letterbox;
        [Tooltip("What was just picked up: picture, name, description.")]
        public ItemCard itemCard;
        [Tooltip("Fades the player cluster in and out (the bars and the cards take the screen).")]
        public CanvasGroup clusterGroup;

        [Header("Debug (F1, shared with the hitbox view)")]
        public TMP_Text debugText;

        UiPool<Image> gourds, talismans;
        Vector2 gourd0, tal0;
        float[] talPunch = new float[12];
        int lastAmmo = -1;
        float trail = -1, legendT, clusterFade = 1;
        bool showLegend = true;
        readonly StringBuilder sb = new();

        public int TickOrder => Game.Core.TickOrder.Camera + 60;

        const string DefaultLegend =
            "이동 [이동]\n점프 [점프]   ([아래]+[점프] 발판 내려가기)\n베기 [베기]   (공중에서 [아래]+[베기] 내려찍기)\n" +
            "튕겨내기 [튕겨내기]   (방향키와 함께 누르면 그쪽으로, 누르고 있으면 막기)\n회피 [회피] / Shift\n" +
            "부적 던지기 [부적], 특수 부적 [특수부적]\n처형, 사당, 결투 받기 [처형]\n환약 [환약]\n궁극기 [궁극기] (해금 후)\n행낭 [행낭], 메뉴 [메뉴]";

        void Awake() => Init();

        void Init()
        {
            if (gourds != null) return;
            gourds = new UiPool<Image>(gourdTemplate);
            talismans = new UiPool<Image>(talismanTemplate);
            if (gourdTemplate) gourd0 = gourdTemplate.rectTransform.anchoredPosition;
            if (talismanTemplate) tal0 = talismanTemplate.rectTransform.anchoredPosition;
            // the controls list follows the layout picked on the title (keys as [베기] in the table)
            if (legend) legend.text = GameText.Get("hud.legend", DefaultLegend);
            if (bag) bag.Hide();
            if (result) result.Hide();
            if (ending) ending.Hide();
            if (bossBar) bossBar.Hide();
        }

        void OnEnable() => GameLoop.Register(this);
        void OnDisable() => GameLoop.Unregister(this);

        public void RealTick(float dt)
        {
            Init();
            var camp = CampaignDirector.Instance;
            var duel = camp ? null : DuelDirector.Instance;
            bool stage = camp;
            var p = World.Player;
            // the pause menu and conversations take the whole screen: the health cluster and the legend step aside
            bool talking = dialogue && dialogue.IsOpen;
            bool paused = (pause && pause.IsOpen) || talking;
            Letterbox.Hold("dialogue", talking);
            if (letterbox) letterbox.Tick(dt);
            bool carding = ability && ability.Tick(dt);
            // conversations, cards and cinema bars take the screen: the cluster fades out of their way
            bool clusterOn = p && !paused && !carding && Letterbox.Amount < 0.4f;
            if (clusterGroup)
            {
                clusterFade = Mathf.MoveTowards(clusterFade, clusterOn ? 1f : 0f, dt * 4f);
                clusterGroup.alpha = clusterFade;
                UiUtil.Show(cluster, p && clusterFade > 0.001f);
            }
            else UiUtil.Show(cluster, clusterOn);
            if (prompt) prompt.Tick(paused || carding || Letterbox.Any || (camp && camp.Bag != null), dt);
            if (itemCard) itemCard.Tick(paused || carding || (camp && camp.Bag != null), dt);
            if (!p) return;
            paused = paused || carding;

            if (carding) { }
            else if (pause && pause.IsOpen)
            {
                pause.Tick(dt);
                var pick = pause.HandleInput();
                if (pick.HasValue) OnPause(pick.Value, camp);
                // the rest of the HUD keeps drawing under the menu, but takes no keys
            }
            else if (talking)
            {
                dialogue.Tick(dt);
                dialogue.HandleInput();
            }
            else HandleKeys(camp, p);

            // legend: fades out in the stage mode, stays in the duel; Tab toggles it in the duel
            legendT += dt;
            if (legend)
            {
                bool on = showLegend && (legendT < legendTime || !stage) && !paused;
                UiUtil.Show(legend, on);
                UiUtil.Alpha(legend, legendT > legendTime - legendFade && stage ? Mathf.Max(0, legendTime - legendT) / legendFade : 1f);
            }

            DrawCluster(p, stage, camp);

            string label = stage ? camp.Label : duel ? duel.Label : "";
            UiUtil.Text(modeLabel, label + (CombatDirector.ShowHitboxes ? "  [디버그]" : ""));
            // the mode name is a debug aid now: the HUD itself stays pictures only
            UiUtil.Show(modeLabel, !paused && CombatDirector.ShowHitboxes);

            // low-health pulse and hurt flash
            if (vignette)
            {
                float low = p.Hp < p.MaxHp * lowHpFraction ? 0.35f + Mathf.Sin(GameClock.Real * 5) * 0.1f : 0f;
                float pulse = World.Combat ? World.Combat.HurtPulse : 0f;
                UiUtil.Tint(vignette, vignetteColor, Mathf.Max(low, pulse * 0.75f));
            }

            if (bossBar) bossBar.Tick(stage ? camp.BossForBar : DuelBoss());

            // result / ending
            var over = stage ? camp.Over : null;
            if (over != null)
            {
                bool end = over.ending && ending;
                var show = end ? (ResultScreen)ending : result;
                var other = end ? result : (ResultScreen)ending;
                if (show) show.Show(over.title, over.lines, over.hasNext);
                if (other) other.Hide();
            }
            else { if (result) result.Hide(); if (ending) ending.Hide(); }

            if (bag) { if (stage && camp.Bag != null) bag.Tick(camp); else bag.Hide(); }

            DrawDebug(p);
        }

        void HandleKeys(CampaignDirector camp, PlayerController p)
        {
            float now = GameClock.Now;
            // F6: the test conversation (re-reads the dialogue table, so edits show without a restart)
            if (dialogue && GameInput.DebugKeyDown(Key.F6) && !p.Dead)
            {
                Game.Story.DialogueDb.Reload();
                dialogue.Open("tutorial_intro");
                return;
            }
            if (!camp)
            {
                // duel: Tab shows or hides the legend, Esc opens the pause menu
                if (GameInput.DebugKeyDown(Key.Tab)) showLegend = !showLegend;
                if (pause && GameInput.Take(Act.Back, now) && !p.Dead && !(World.Combat && World.Combat.Exec))
                    pause.Open(new[] { PauseMenu.Choice.Resume, PauseMenu.Choice.Title, PauseMenu.Choice.Quit });
                return;
            }
            // Esc: closes the bag if it is open, otherwise opens the pause menu
            if (GameInput.Take(Act.Back, now))
            {
                if (camp.Bag != null) { camp.CloseBag(); GameInput.ClearPresses(); return; }
                if (pause && camp.Over == null && !p.Dead && !(World.Combat && World.Combat.Exec))
                {
                    pause.Open(new[] { PauseMenu.Choice.Resume, PauseMenu.Choice.Bag, PauseMenu.Choice.Title, PauseMenu.Choice.Quit });
                    return;
                }
            }
            if (GameInput.Take(Act.Bag, now))
            {
                if (camp.Bag != null) { camp.CloseBag(); GameInput.ClearPresses(); }
                else if (camp.Over == null && !p.Dead && !(World.Combat && World.Combat.Exec)) camp.OpenBag(null);
                return;
            }
            if (camp.Bag != null) { if (bag) bag.HandleInput(camp); return; }
            if (camp.Over != null && camp.Over.hasNext && GameInput.Take(Act.Confirm, now, 0.5f)) camp.Continue();
        }

        void DrawCluster(PlayerController p, bool stage, CampaignDirector camp)
        {
            if (wash)
            {
                var rt = wash.rectTransform;
                rt.sizeDelta = new Vector2(rt.sizeDelta.x, stage ? washHeightStage : washHeightDuel);
            }
            float max = Mathf.Max(1, p.MaxHp);
            if (trail < 0) trail = p.Hp;
            trail += (p.Hp - trail) * Mathf.Min(1, GameClock.RealDt * trailSpeed);
            if (hpTrail) { hpTrail.fillAmount = Mathf.Clamp01(Mathf.Max(0, trail) / max); hpTrail.color = trailColor; }
            if (hpFill)
            {
                hpFill.fillAmount = Mathf.Clamp01(Mathf.Max(0, p.Hp) / max);
                hpFill.color = p.Hp < p.MaxHp * lowHpFraction ? hpLowColor : hpColor;
            }

            if (vessel) vessel.Tick(p.Potions, p.MaxPotions, p.Motor ? p.Motor.Vx : 0f, GameClock.RealDt);
            for (int i = 0; i < (vessel ? 0 : p.MaxPotions); i++)
            {
                var g = gourds.Get(i);
                if (!g) break;
                g.rectTransform.anchoredPosition = gourd0 + gourdStep * i;
                var s = i < p.Potions ? gourdFull : gourdEmpty;
                if (g.sprite != s) g.sprite = s;
            }
            gourds.HideFrom(vessel ? 0 : Mathf.Max(0, p.MaxPotions));

            // a slip that is thrown or comes back gives a little jump
            if (lastAmmo >= 0 && p.Ammo != lastAmmo)
                for (int i = Mathf.Min(p.Ammo, lastAmmo); i < Mathf.Max(p.Ammo, lastAmmo) && i < talPunch.Length; i++) talPunch[i] = 1f;
            lastAmmo = p.Ammo;
            for (int i = 0; i < p.MaxAmmo; i++)
            {
                var g = talismans.Get(i);
                if (!g) break;
                float k = i < talPunch.Length ? talPunch[i] : 0;
                if (i < talPunch.Length) talPunch[i] = Mathf.MoveTowards(k, 0, GameClock.RealDt * 4f);
                float jump = Mathf.Sin(k * Mathf.PI) * 10f;
                g.rectTransform.anchoredPosition = tal0 + talismanStep * i + new Vector2(0, -(i % 2) * talismanFan + jump);
                g.rectTransform.localRotation = Quaternion.Euler(0, 0, ((i % 2) * 2 - 1) * 2.5f + Mathf.Sin(k * Mathf.PI * 2) * 6f);
                var s = i < p.Ammo ? talismanFull : talismanEmpty;
                if (g.sprite != s) g.sprite = s;
            }
            talismans.HideFrom(Mathf.Max(0, p.MaxAmmo));
            // the ultimate emblem rides at the end of the talisman row, so more talismans push it right
            if (ultIcon && ultIcon.transform.parent is RectTransform un && talismanTemplate)
            {
                var ts = talismanTemplate.rectTransform.sizeDelta;
                int n = Mathf.Max(1, p.MaxAmmo);
                float x = tal0.x + talismanStep.x * (n - 1) + ts.x + ultGap + un.sizeDelta.x * 0.5f;
                un.anchoredPosition = new Vector2(x, tal0.y - ts.y * 0.5f);
            }
            if (vessel && slots)
            {
                // the slot names follow the talisman row, however long it is
                var sp = tal0 + talismanStep * Mathf.Max(0, p.MaxAmmo - 1) + new Vector2(talismanTemplate ? talismanTemplate.rectTransform.sizeDelta.x : 0, 0);
                slots.rectTransform.anchoredPosition = new Vector2(sp.x + slotsGap, slots.rectTransform.anchoredPosition.y);
            }

            string s1, s2;
            if (stage) (s1, s2) = camp.SlotNames();
            else { s1 = Seals.ElementName(Element.Basic); s2 = p.Slot2.HasValue ? Seals.ElementName(p.Slot2.Value) : null; }
            string ult = "";
            if (ultIcon)
            {
                bool on = p.UltUnlocked;
                // the emblem, its ring and all: nothing shows before the ultimate is earned
                UiUtil.Show(ultIcon.transform.parent ? ultIcon.transform.parent.gameObject : ultIcon.gameObject, on);
                if (on && !ultIcon.gameObject.activeSelf) ultIcon.gameObject.SetActive(true);
                if (on)
                {
                    float cd = p.UltCooldownLeft, full = Mathf.Max(0.01f, PlayerTuning.I ? PlayerTuning.I.ultCooldown : 1f);
                    bool ready = cd <= 0;
                    ultIcon.color = ready ? Color.white : new Color(0.6f, 0.6f, 0.6f, 0.6f);
                    if (ultRing) { ultRing.fillAmount = ready ? 1f : 1f - cd / full; ultRing.color = ready ? hpColor : new Color(hpColor.r, hpColor.g, hpColor.b, 0.45f); }
                    if (ultKey) ultKey.text = ready ? GameInput.KeyName(Act.Ultimate) : Mathf.CeilToInt(cd).ToString();
                }
            }
            else if (p.UltUnlocked)
            {
                // the ultimate once it is unlocked: its key, then ready or the seconds left
                float cd = p.UltCooldownLeft;
                ult = $"    {GameInput.KeyName(Act.Ultimate)} 궁극기" + (cd > 0 ? $" {Mathf.CeilToInt(cd)}s" : "");
            }
            UiUtil.Text(slots, $"I {s1}" + (!string.IsNullOrEmpty(s2) ? $"    O {s2}" : "") + ult);

            UiUtil.Show(souls, stage && !coins);
            if (stage && !coins) UiUtil.Text(souls, $"魂 {RunState.Souls}");
            if (coins)
            {
                UiUtil.Show(coins.gameObject, stage);
                if (stage) coins.Tick(RunState.Souls, GameClock.RealDt);
                var cg = coins.GetComponent<CanvasGroup>();
                if (cg) cg.alpha = clusterGroup ? clusterFade : 1f;
            }
        }

        void OnPause(PauseMenu.Choice c, CampaignDirector camp)
        {
            switch (c)
            {
                case PauseMenu.Choice.Bag: if (camp) camp.OpenBag(null); break;
                case PauseMenu.Choice.Title: StageFlow.QuitToTitle(); break;
                case PauseMenu.Choice.Quit:
#if UNITY_EDITOR
                    UnityEditor.EditorApplication.isPlaying = false;
#else
                    Application.Quit();
#endif
                    break;
            }
        }

        // the duel director has no boss-bar property: show the living boss if one was summoned
        static Enemy DuelBoss()
        {
            foreach (var e in World.Enemies)
                if (e && e.IsBoss && !e.Removed && e.Alive()) return e;
            return null;
        }

        void DrawDebug(PlayerController p)
        {
            if (!debugText) return;
            bool on = CombatDirector.ShowHitboxes;
            UiUtil.Show(debugText, on);
            if (!on) return;
            sb.Clear();
            sb.Append("fps ").Append(Mathf.RoundToInt(1f / Mathf.Max(0.0001f, Time.unscaledDeltaTime)))
              .Append("  state ").Append(p.State).Append('\n');
            var log = World.Log;
            for (int i = Mathf.Max(0, log.Count - 8); i < log.Count; i++)
                sb.Append(log[i].t.ToString("0.00")).Append(' ').Append(log[i].ev).Append(' ').Append(log[i].data).Append('\n');
            debugText.text = sb.ToString();
        }
    }
}
