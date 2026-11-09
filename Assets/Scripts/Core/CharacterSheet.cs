using System.Collections.Generic;
using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// One character's sprite frames by animation name. Sprites are sliced so the pivot is at the
    /// feet and one unit is the character's full height (PPU = height in pixels); the character
    /// is then scaled to its in-game height. <c>fx</c> holds the white slash pixels drawn
    /// untinted on top of the silhouette. To swap art, re-slice new sheets into these lists.
    /// </summary>
    [CreateAssetMenu(menuName = "Game/Character Sheet")]
    public class CharacterSheet : ScriptableObject
    {
        [System.Serializable]
        public class Anim
        {
            public string name;
            public Sprite[] body = new Sprite[0];
            public Sprite[] fx = new Sprite[0];
            [Tooltip("Multiplies the frame rate code picks for this animation (e.g. a long walk cycle on a sheet drawn with more frames).")]
            public float rate = 1f;
        }

        [Tooltip("The frames are finished art (the player's hand-drawn sheets): drawn as painted, not filled with the silhouette colour.")]
        public bool painted;

        [Tooltip("The frames are drawn facing left (the other sheets face right); the renderer flips them the other way round.")]
        public bool facesLeft;

        public List<Anim> anims = new();

        Dictionary<string, Anim> map;

        public Anim Get(string name)
        {
            if (map == null || map.Count != anims.Count)
            {
                map = new Dictionary<string, Anim>();
                foreach (var a in anims) map[a.name] = a;
            }
            return map.TryGetValue(name, out var r) ? r : null;
        }

        public int Frames(string name) { var a = Get(name); return a != null && a.body.Length > 0 ? a.body.Length : 1; }

        /// <summary>Frame-rate multiplier of an animation (1 when unset).</summary>
        public float Rate(string name) { var a = Get(name); return a != null && a.rate > 0 ? a.rate : 1f; }
    }
}
