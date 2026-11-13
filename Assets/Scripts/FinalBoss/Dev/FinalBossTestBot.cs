using UnityEngine;
using Game.Core;

namespace Game.FinalBoss.Dev
{
    /// <summary>
    /// Dev only: plays the final boss fight through <see cref="GameInput.Injected"/> so the fight can
    /// be timed without a keyboard. Parries every white telegraph (glint), dodges every red hit,
    /// executes when it can, otherwise closes in and attacks. Add it to any object in
    /// FinalBossTraining while playing; read <see cref="Report"/>.
    /// </summary>
    [DefaultExecutionOrder(-1100)]
    public class FinalBossTestBot : MonoBehaviour
    {
        [Tooltip("0..1: chance to react to each telegraph (1 = perfect player).")]
        public float skill = 0.85f;

        float parryAt = -1, start = -1, killedAt = -1;
        int parries, hurts, redHurts, executes, glints;
        bool dodging;
        public string Report => $"time {(killedAt > 0 ? killedAt - start : World.Now - start):0.0}s killed {killedAt > 0} glints {glints} parries {parries} hurts {hurts} (red {redHurts}) executes {executes}";

        void OnEnable() => World.OnTelemetry += OnEv;
        void OnDisable() { World.OnTelemetry -= OnEv; for (int i = 0; i < GameInput.Injected.Length; i++) GameInput.Injected[i] = false; }

        void OnEv(string ev, string data)
        {
            if (ev == "glint") { glints++; if (Random.value < skill) parryAt = World.Now + 0.22f - 0.07f; }
            else if (ev == "parry") parries++;
            else if (ev == "hurt") { hurts++; if (data != null && data.Contains("\"red\":true")) redHurts++; }
            else if (ev == "execute") executes++;
        }

        static void Inj(Act a, bool v) => GameInput.Injected[(int)a] = v;

        void Update()
        {
            for (int i = 0; i < GameInput.Injected.Length; i++) GameInput.Injected[i] = false;
            var p = World.Player;
            var b = FindAnyObjectByType<FinalBossBrain>();
            if (!p || !b || !b.E) return;
            if (start < 0) start = World.Now;
            var e = b.E;
            if (!e.Alive()) { if (killedAt < 0) { killedAt = World.Now; Debug.Log("[FBBot] " + Report); } return; }
            float now = World.Now;
            float dx = e.Feet.x - p.Feet.x;
            int toward = dx > 0 ? 1 : -1;

            if (e.State == "sealed") { if (Mathf.Abs(dx) > 1.4f) Inj(toward > 0 ? Act.Right : Act.Left, true); else Inj(Act.Execute, true); return; }
            if (parryAt > 0 && now >= parryAt)
            {
                parryAt = -1;
                // face the threat first
                if (p.Facing != toward) Inj(toward > 0 ? Act.Right : Act.Left, true);
                Inj(Act.Parry, true);
                return;
            }
            float red = b.NextRedIn;
            if (red < 0.1f && !dodging && Random.value < skill)
            {
                dodging = true;
                Inj(toward > 0 ? Act.Left : Act.Right, true); // dodge away
                Inj(Act.Dodge, true);
                return;
            }
            if (red > 0.3f) dodging = false;
            if (b.Current != FinalBossBrain.Pattern.None) return; // wait it out (parry/dodge only)
            if (Mathf.Abs(dx) > 1.8f) Inj(toward > 0 ? Act.Right : Act.Left, true);
            else if (Time.frameCount % 12 < 2) Inj(Act.Attack, true);
        }
    }
}
