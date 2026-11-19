using System.Collections;
using System.Collections.Generic;
using Game.Core;
using Game.Enemies;
using Game.Stages;
using Game.UI;
using TMPro;
using UnityEngine;

namespace Game.Story
{
    /// <summary>
    /// The training ground in front of the inn (기획: 다이얼로그와 온보딩 기획 5-2). The hero is no
    /// beginner, so 까치 only checks that his body remembers: each step is one action, done once or a
    /// few times, with no penalty for failing. Steps finish on the game's own telemetry
    /// (<see cref="World.OnTelemetry"/>) or player state, then 까치 says the next line (dialogue ids
    /// tut_*) and the hint at the top changes. The straw dummy and the sparring partner are runtime
    /// copies of the Swordsman: the dummy never moves, attacks or dies; the partner only uses the attack
    /// the current step teaches and cannot be cut down (only executed). When the last step is done the
    /// exit gate opens, and walking out goes on to stage 1. Choosing to skip at the start goes there at once.
    /// </summary>
    public class TutorialDirector : MonoBehaviour
    {
        public enum Step { Intro, Move, Dash, Slash, Parry, Red, Talisman, Seal, Heal, Done }

        [Header("Places (world x)")]
        [Tooltip("Walking past this x (beyond the log) finishes the first step.")]
        public float moveGoalX = 7f;
        public float dummyX = 12.4f;
        public float partnerX = 17.2f;
        public ExitGate gate;
        [Tooltip("Stage the skip choice goes to.")]
        public string nextStage = "s1";

        [Header("Goals")]
        public int dashes = 2, combo = 3, parries = 3, redDodges = 2;
        [Tooltip("Seconds allowed between two cuts for them to count as one combo.")]
        public float comboGap = 1.4f;

        [Header("Sparring partner")]
        public int slashDamage = 4, thrustDamage = 6;
        public Vector2 partnerCooldown = new(1.1f, 1.9f);
        [Tooltip("Seconds before a partner that died too early comes back.")]
        public float partnerReturn = 1.5f;

        public Step Current => step;

        Step step = Step.Intro;
        bool talking, executed;
        int count, potions;
        float lastCut, goneAt;
        string lastState;
        Enemy dummy, partner;
        // red step: one red attack from windup to recovery, whether the player dashed in time and got hit
        bool redLive, redDashed, redHurt;
        [Tooltip("A dash this many seconds before the red blade comes out (or while it is out) counts as dodging it.")]
        public float redDodgeWindow = 0.45f;

        void OnEnable() => World.OnTelemetry += OnTelemetry;
        void OnDisable() { World.OnTelemetry -= OnTelemetry; TutorialHint.Hide(); }

        IEnumerator Start()
        {
            // CampaignDirector.Start places the player first
            yield return null;
            var dummyDef = Dummy();
            // with its own straw picture the dummy needs no name over it
            dummy = Spawn(dummyDef.sheetName == "dummy" ? null : GameText.Get("tut.dummy", "짚인형"), dummyX, dummyDef, 1);
            yield return new WaitForSecondsRealtime(0.6f);
            Say("tut_intro", Step.Move, (line, choice) =>
            {
                // the last choice skips the training
                var l = DialogueDb.Get("tut_intro")?.lines[line];
                if (l != null && choice == l.choices.Count - 1 && DialogueBox.Instance)
                    DialogueBox.Instance.Redirect("tut_skip", () => StageFlow.Go(StageFlow.NextOf("tutorial") ?? nextStage));
            });
        }

        // ------------------------------------------------------------------ steps

        void Say(string id, Step next, System.Action<int, int> choice = null)
        {
            talking = true;
            TutorialHint.Hide();
            if (!DialogueBox.Play(id, () => { talking = false; Enter(next); }, choice)) { talking = false; Enter(next); }
        }

        void Enter(Step s)
        {
            step = s; count = 0; executed = false;
            var p = World.Player;
            switch (s)
            {
                case Step.Parry:
                    if (!partner) partner = Spawn(GameText.Get("tut.partner", "수련 상대"), partnerX, Partner(), -1);
                    Arm("slash", slashDamage);
                    break;
                case Step.Red:
                    Arm("thrust", thrustDamage);
                    break;
                case Step.Talisman:
                    Rest();
                    if (p) p.Ammo = p.MaxAmmo;
                    break;
                case Step.Seal:
                    Arm("slash", slashDamage);
                    if (partner) { partner.Seals.Clear(); partner.Partial = 0; }
                    if (p) p.Ammo = p.MaxAmmo;
                    break;
                case Step.Heal:
                    if (p)
                    {
                        // the step needs something to heal
                        if (p.Hp > p.MaxHp * 0.7f) p.Hp = Mathf.RoundToInt(p.MaxHp * 0.55f);
                        if (p.Potions < 1) p.Potions = 1;
                        potions = p.Potions;
                    }
                    break;
                case Step.Done:
                    if (gate) gate.OpenGate();
                    break;
            }
            ShowHint();
        }

        void ShowHint()
        {
            string Of(int goal) => $"  <color={DialogueDb.Red}>{Mathf.Min(count, goal)} / {goal}</color>";
            string s = step switch
            {
                Step.Move => GameText.Get("tut.hint.move", "[이동]로 걷고, [점프]로 통나무를 뛰어넘으세요"),
                Step.Dash => GameText.Get("tut.hint.dash", "[회피]로 대시하세요") + Of(dashes),
                Step.Slash => GameText.Get("tut.hint.slash", "[베기]를 연달아 눌러 짚인형을 세 번 베세요") + Of(combo),
                Step.Parry => GameText.Get("tut.hint.parry", "흰 칼이 번쩍이면 [튕겨내기]로 튕겨내세요") + Of(parries),
                Step.Red => GameText.Get("tut.hint.red", "붉은 공격은 튕겨낼 수 없습니다. [회피]로 피하세요") + Of(redDodges),
                Step.Talisman => GameText.Get("tut.hint.talisman", "[부적]로 짚인형에 부적을 던지세요"),
                Step.Seal => GameText.Get("tut.hint.seal", "부적을 다 붙여 봉인하고, 다가가서 [처형]로 처형하세요"),
                Step.Heal => GameText.Get("tut.hint.heal", "[환약]로 환약을 마셔 체력을 채우세요"),
                Step.Done => GameText.Get("tut.hint.done", "오른쪽 문을 지나면 황금빛 대숲입니다"),
                _ => null,
            };
            if (s == null) TutorialHint.Hide(); else TutorialHint.Show(s);
        }

        void Update()
        {
            var p = World.Player;
            if (!p) return;
            KeepDummy();
            KeepPartner(p);
            if (talking || GameClock.Paused || p.Dead) { lastState = p.State; return; }

            switch (step)
            {
                case Step.Move:
                    if (p.Feet.x > moveGoalX) Say("tut_dash", Step.Dash);
                    break;
                case Step.Dash:
                    if (p.State == "dodge" && lastState != "dodge") Count(dashes, "tut_slash", Step.Slash);
                    break;
                case Step.Red:
                    TrackRed(p);
                    break;
                case Step.Seal:
                    // the execution plays out before 까치 talks
                    if (executed && !(World.Combat && World.Combat.Exec)) Say("tut_heal", Step.Heal);
                    else if (!executed && p.Ammo == 0 && partner && partner.State != "sealed") { p.Ammo = p.MaxAmmo; }
                    break;
                case Step.Heal:
                    if (p.Potions < potions && p.State != "heal") Say("tut_done", Step.Done);
                    break;
            }
            lastState = p.State;
        }

        /// <summary>
        /// A red thrust counts as dodged when the player dashed late in its windup or while the blade was
        /// out, and it did not hit. Dashing clear so the blade never touches counts too (the game's own
        /// "dodged" event only fires when the blade passes through the dash's invulnerability).
        /// </summary>
        void TrackRed(Game.Player.PlayerController p)
        {
            if (!partner) { redLive = false; return; }
            bool winding = partner.State == "wind", striking = partner.State == "act";
            if ((winding || striking) && !redLive) { redLive = true; redDashed = false; redHurt = false; }
            if (!redLive) return;
            bool late = striking || (winding && partner.Atk != null && partner.Atk.wind - partner.St <= redDodgeWindow);
            if (late && p.State == "dodge") redDashed = true;
            if (!winding && !striking)
            {
                redLive = false;
                if (redDashed && !redHurt) Count(redDodges, "tut_talisman", Step.Talisman);
            }
        }

        void Count(int goal, string nextLine, Step next)
        {
            count++;
            ShowHint();
            Sfx.Ui();
            if (count >= goal) Say(nextLine, next);
        }

        void OnTelemetry(string ev, string data)
        {
            if (talking || GameClock.Paused) return;
            data ??= "";
            switch (step)
            {
                case Step.Parry when ev == "parry" && data.Contains("\"proj\":false"):
                    Count(parries, "tut_red", Step.Red);
                    break;
                case Step.Red when ev == "hurt":
                    redHurt = true;
                    break;
                case Step.Talisman when ev == "talismanHit":
                    Say("tut_seal", Step.Seal);
                    break;
                case Step.Seal when ev == "execute":
                    executed = true;
                    break;
            }
        }

        // ------------------------------------------------------------------ the dummy and the partner

        /// <summary>The dummy never dies: every cut refills it, and cuts close together count as a combo.</summary>
        void KeepDummy()
        {
            if (!dummy || !dummy.Alive()) return;
            if (dummy.Hp < dummy.MaxHp)
            {
                dummy.Hp = dummy.MaxHp;
                if (step == Step.Slash && !talking)
                {
                    float now = GameClock.Now;
                    if (now - lastCut > comboGap) count = 0;
                    lastCut = now;
                    Count(combo, "tut_parry", Step.Parry);
                }
            }
            dummy.Dormant = true; dummy.Engaged = false;
        }

        /// <summary>
        /// The partner cannot be cut down and can only be sealed and executed in the seal step; before that
        /// its talismans stop one short. If it is gone anyway before its execution, a fresh one walks back in.
        /// </summary>
        void KeepPartner(Game.Player.PlayerController p)
        {
            if (partner && (partner.Removed || !partner.Alive())) { partner = null; goneAt = GameClock.Now; }
            if (!partner)
            {
                bool needed = step is Step.Parry or Step.Red || (step == Step.Seal && !executed);
                if (needed && !talking && !(World.Combat && World.Combat.Exec) && GameClock.Now - goneAt > partnerReturn)
                {
                    partner = Spawn(GameText.Get("tut.partner", "수련 상대"), partnerX, Partner(), p.Feet.x < partnerX ? -1 : 1);
                    Arm(step == Step.Red ? "thrust" : "slash", step == Step.Red ? thrustDamage : slashDamage);
                }
                return;
            }
            partner.HoldSeal = step != Step.Seal;
            if (partner.HoldSeal && partner.State == "sealed")
            {
                partner.Seals.Clear(); partner.Partial = 0;
                partner.Set("idle"); partner.Cd = 0.4f;
            }
            if (partner.State != "sealed" && partner.Hp < partner.MaxHp) partner.Hp = partner.MaxHp;
            bool fight = step is Step.Parry or Step.Red or Step.Seal;
            partner.Dormant = !fight;
            if (fight && !partner.Engaged && !p.Dead) partner.Engaged = true;
            if (!fight) partner.Engaged = false;
        }

        /// <summary>Let the partner use only this attack (no follow-ups), with this damage.</summary>
        void Arm(string attackId, int dmg)
        {
            if (!partner) return;
            var src = EnemyFactory.Definition(EnemyKind.Swordsman).Find(attackId);
            if (src == null) { Debug.LogWarning("[Game] tutorial: no Swordsman attack " + attackId); return; }
            var a = src.Clone();
            a.dmg = dmg; a.weight = 1; a.chain = null; a.chainP = 0; a.eliteChain = null; a.eliteChainP = 0;
            partner.Def.attacks = new List<EnemyAttack> { a };
            partner.Atk = null;
            partner.Set("idle");
            partner.Dormant = false; partner.Engaged = true;
        }

        void Rest()
        {
            if (!partner) return;
            if (partner.hasToken) World.ReleaseToken(partner);
            partner.Def.attacks = new List<EnemyAttack>();
            partner.Atk = null;
            partner.Set("idle");
            partner.Dormant = true; partner.Engaged = false;
        }

        static EnemyDefinition Dummy()
        {
            var d = Instantiate(EnemyFactory.Definition(EnemyKind.Swordsman));
            d.name = "Tutorial Dummy";
            d.attacks = new List<EnemyAttack>();
            d.hp = 9999; d.speed = 0; d.req = new List<int> { 99 };
            d.evades = false; d.knockResist = 0f; d.engageRange = 0f; d.souls = 0;
            // the straw dummy picture (Resources/Characters/dummy: one painted frame for every pose)
            var straw = Resources.Load<CharacterSheet>("Characters/dummy");
            if (straw) { d.sheet = straw; d.sheetName = "dummy"; d.height = 1.55f; }
            return d;
        }

        EnemyDefinition Partner()
        {
            var d = Instantiate(EnemyFactory.Definition(EnemyKind.Swordsman));
            d.name = "Tutorial Partner";
            d.attacks = new List<EnemyAttack>();
            d.hp = 9999; d.req = new List<int> { 3 };
            d.evades = false; d.cooldown = partnerCooldown;
            return d;
        }

        static Enemy Spawn(string label, float x, EnemyDefinition def, int facing)
        {
            var p = World.Player;
            float py = p ? p.Feet.y : 0f;
            float y = LevelQuery.FloorBelow(new Vector2(x, py + 2f)) ?? py;
            var e = EnemyFactory.Build(def, new Vector2(x, y));
            e.Facing = facing;
            e.Engaged = false; e.Dormant = true;
            e.Set("idle");
            if (!string.IsNullOrEmpty(label)) Label(e.transform, label, def.height + 0.25f);
            return e;
        }

        /// <summary>Name floating over a training figure (until the real dummy art lands).</summary>
        static void Label(Transform parent, string text, float y)
        {
            var go = new GameObject("Label", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<TextMeshPro>();
            t.font = UiFonts.Serif;
            t.text = text;
            t.fontSize = 2.6f;
            t.alignment = TextAlignmentOptions.Center;
            t.color = new Color(0.12f, 0.1f, 0.09f, 1f);
            t.fontStyle = FontStyles.Bold;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.rectTransform.sizeDelta = new Vector2(2f, 0.5f);
            t.rectTransform.localPosition = new Vector3(0, y, 0);
            var mr = go.GetComponent<MeshRenderer>();
            mr.sortingLayerName = "Foreground"; mr.sortingOrder = 50;
        }
    }
}
