using UnityEngine;
using UnityEngine.Tilemaps;

namespace Game.Stages
{
    /// <summary>
    /// Marks a painted map's level root (the Grid with the Ground tilemap). The scene is the source of
    /// truth: paint ground tiles with the Tile Palette, move platforms and props, edit WaterZone ranges,
    /// and the painted look (terrain skin, grass, plants, foreground pieces, plank art, water) is baked
    /// again from what is in the scene: automatically after tile edits, or with the inspector button.
    /// In edit mode the collision tiles show faintly under the painted terrain; in play they are hidden.
    /// </summary>
    [ExecuteAlways]
    public class MapLook : MonoBehaviour
    {
        public string key = "GameMap";
        public int widthTiles = 240, heightTiles = 100;
        [Tooltip("World y of the ground line between the forest and the caves.")]
        public float surfaceY = -16.8f;
        public float tile = 0.4f;
        [Tooltip("Rebake the painted look a moment after ground tiles are painted or erased.")]
        public bool autoRebake = true;
        [Tooltip("Show the collision tiles faintly in edit mode.")]
        public bool showTilesInEditor = true;
        [Range(0, 1)] public float tilePreviewAlpha = 0.3f;

        void Update()
        {
            var tm = GetComponentInChildren<Tilemap>();
            if (!tm) return;
            var r = tm.GetComponent<TilemapRenderer>();
            if (!r) return;
            bool show = !Application.isPlaying && showTilesInEditor;
            if (r.enabled != show) r.enabled = show;
            var c = new Color(1f, 0.35f, 0.35f, tilePreviewAlpha);
            if (show && tm.color != c) tm.color = c;
            if (!show && tm.color != Color.white) tm.color = Color.white;
        }
    }
}
