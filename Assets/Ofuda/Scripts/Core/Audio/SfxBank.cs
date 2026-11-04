using System.Collections.Generic;
using UnityEngine;

namespace Ofuda.Core
{
    /// <summary>
    /// Named groups of recorded clips (spec 3-15). Each play picks a clip from the group that
    /// differs from the last one. Swap or add sounds by editing the clip lists in the Inspector.
    /// Group names used by code: swing, swingH, clash, clashD, slice, thud, thudH, metalL, metalH,
    /// step, stepW, cloth, draw, chop, plate, wood, ambDay, ambWind.
    /// </summary>
    [CreateAssetMenu(menuName = "Ofuda/Sfx Bank")]
    public class SfxBank : ScriptableObject
    {
        [System.Serializable]
        public class Group
        {
            public string name;
            public AudioClip[] clips = new AudioClip[0];
        }

        [Range(0, 1)] public float masterVolume = 0.7f;
        [Range(0, 1)] public float ambienceVolume = 0.55f;
        [Tooltip("Random pitch spread per play (0.06 = ±6%).")]
        public float pitchJitter = 0.06f;
        public List<Group> groups = new();

        Dictionary<string, Group> map;

        public Group Get(string name)
        {
            if (map == null || map.Count != groups.Count)
            {
                map = new Dictionary<string, Group>();
                foreach (var g in groups) map[g.name] = g;
            }
            return map.TryGetValue(name, out var r) ? r : null;
        }
    }
}
