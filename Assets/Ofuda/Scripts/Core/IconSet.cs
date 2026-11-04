using System.Collections.Generic;
using UnityEngine;

namespace Ofuda.Core
{
    /// <summary>
    /// Every UI and item picture by id (Resources/IconSet). All are PNG files under
    /// Assets/Ofuda/Art/UI and Art/Icons; to replace art, overwrite the PNG with the same name
    /// or point the entry at another sprite here. Code never draws these, it only looks them up.
    /// Ids are the PNG file names (Tools/Ofuda/Build Icon Set fills this):
    /// icons seal, slot, shard, pouch, scroll, gourd, sword, souls, map, talisman_basic|fire|bind|wind|shadow
    /// (each also with a _locked variant); HUD hud_wash, hud_hp_back, hud_hp_trail, hud_hp_fill, hud_gourd,
    /// hud_gourd_empty, hud_talisman, hud_talisman_empty, bag_frame, white; props prop_jar, prop_torii,
    /// prop_torii_rope, prop_thicket, prop_bamboo, prop_bamboo_mark, prop_platform, prop_cover_leaf,
    /// prop_glow, prop_glow_small, tile_ground.
    /// </summary>
    [CreateAssetMenu(menuName = "Ofuda/Icon Set")]
    public class IconSet : ScriptableObject
    {
        [System.Serializable]
        public class Entry
        {
            public string id;
            public Sprite sprite;
        }

        public List<Entry> entries = new();

        static IconSet instance;
        Dictionary<string, Sprite> map;

        public static IconSet Instance => instance ? instance : instance = Resources.Load<IconSet>("IconSet");

        public Sprite Get(string id)
        {
            if (map == null || map.Count != entries.Count)
            {
                map = new Dictionary<string, Sprite>();
                foreach (var e in entries) map[e.id] = e.sprite;
            }
            return map.TryGetValue(id, out var s) ? s : null;
        }

        /// <summary>Shortcut: <c>IconSet.Sprite("potion")</c>. Null if missing.</summary>
        public static Sprite Sprite(string id) => Instance ? Instance.Get(id) : null;
    }
}
