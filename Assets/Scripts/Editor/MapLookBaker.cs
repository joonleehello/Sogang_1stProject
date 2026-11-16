using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;
using Game.Stages;

namespace Game.EditorTools
{
    /// <summary>
    /// Rebakes a painted map's look from the scene as it is (MapLook on the level root): terrain skin
    /// from the Ground tilemap, grass and plants, foreground pieces, plank art on every one-way
    /// platform, and every WaterZone's body from its own ranges. Runs from the MapLook inspector button,
    /// Tools/Game/Rebake Map Look, and automatically a moment after ground tiles change in edit mode.
    /// </summary>
    [InitializeOnLoad]
    public static class MapLookBaker
    {
        static double rebakeAt = -1;

        static MapLookBaker()
        {
            Tilemap.tilemapTileChanged += OnTilesChanged;
            EditorApplication.update += Tick;
        }

        static void OnTilesChanged(Tilemap tm, Tilemap.SyncTile[] tiles)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || !tm) return;
            var ml = tm.GetComponentInParent<MapLook>();
            if (ml && ml.autoRebake) rebakeAt = EditorApplication.timeSinceStartup + 0.8;
        }

        static void Tick()
        {
            if (rebakeAt < 0 || EditorApplication.timeSinceStartup < rebakeAt) return;
            rebakeAt = -1;
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var ml = Object.FindFirstObjectByType<MapLook>();
            if (ml) Rebake(ml);
        }

        [MenuItem("Tools/Game/Rebake Map Look")]
        static void RebakeMenu()
        {
            var ml = Object.FindFirstObjectByType<MapLook>();
            if (!ml) { EditorUtility.DisplayDialog("Rebake Map Look", "이 씬에는 MapLook이 없습니다 (GameMap 씬을 여세요).", "확인"); return; }
            Rebake(ml);
        }

        public static void Rebake(MapLook ml)
        {
            var tm = ml.GetComponentInChildren<Tilemap>();
            if (!tm) { Debug.LogWarning("[Game] MapLook: no Ground tilemap under " + ml.name); return; }
            float T = ml.tile;

            // water zones: rebuild each body from its ranges, and keep grass off and the bed wet under it
            TerrainSkinBuilder.NoGrass.Clear(); TerrainSkinBuilder.Wet.Clear();
            var pools = Object.FindObjectsByType<WaterZone>(FindObjectsSortMode.None);
            foreach (var wz in pools)
            {
                TerrainSkinBuilder.NoGrass.Add(new Rect(wz.x0, wz.bottom - 0.2f, wz.x1 - wz.x0, wz.top - wz.bottom + 0.35f));
                TerrainSkinBuilder.Wet.Add(new Rect(wz.x0 + 0.2f, wz.bottom - 0.25f, wz.x1 - wz.x0 - 0.4f, wz.top - wz.bottom + 0.05f));
            }

            // no grass right under a plank (it showed through the lift deck and the bridge)
            foreach (var p in Object.FindObjectsByType<OneWayPlatform>(FindObjectsSortMode.None))
            {
                var pp = p.transform.position;
                TerrainSkinBuilder.NoGrass.Add(new Rect(pp.x - p.width * 0.5f - 0.1f, pp.y - 0.7f, p.width + 0.2f, 0.75f));
            }

            // terrain skin, grass, plants
            var old = ml.transform.Find("TerrainSkin");
            if (old) Object.DestroyImmediate(old.gameObject);
            TerrainSkinBuilder.Build(tm, ml.widthTiles, ml.heightTiles, T, ml.surfaceY, ml.key, ml.transform);
            foreach (var wz in pools) GameMapLook.RefreshWater(wz); // after the skin: water masks itself with the fresh SDF
            foreach (var wf in Object.FindObjectsByType<Waterfall>(FindObjectsSortMode.None)) GameMapLook.RefreshWaterfall(wf);

            // foreground pieces
            var zb = Object.FindFirstObjectByType<ZoneBackdrop>();
            if (zb)
            {
                var fg = zb.transform.Find("Foreground");
                if (fg) Object.DestroyImmediate(fg.gameObject);
                zb.foreground.Clear();
                GameMapLook.PlaceForeground(zb, tm, ml.widthTiles, ml.heightTiles, T, ml.surfaceY);
            }

            // planks: re-fit colliders and art to each platform's width (new or resized ones), keep hidden art hidden
            foreach (var p in Object.FindObjectsByType<OneWayPlatform>(FindObjectsSortMode.None))
            {
                bool hidden = p.art && !p.art.enabled;
                p.Configure();
                if (hidden && p.art) p.art.enabled = false;
            }
            GameMapLook.SkinPlatforms(ml.surfaceY);
            TerrainSkinBuilder.SkinCovers(tm, ml.widthTiles, ml.heightTiles, T, ml.key);

            EditorSceneManager.MarkSceneDirty(ml.gameObject.scene);
            Debug.Log("[Game] map look rebaked");
        }
    }

    [CustomEditor(typeof(MapLook))]
    public class MapLookInspector : Editor
    {
        // a small tile brush: the project has no 2D Tilemap Editor package, so no Tile Palette window
        static bool painting;
        static int brush = 1;

        public override void OnInspectorGUI()
        {
            EditorGUILayout.HelpBox(
                "맵 편집\n" +
                "1) 아래 '타일 칠하기'를 켜고 씬 뷰에서 드래그: 왼쪽 버튼으로 땅을 칠하고, Shift를 누른 채 드래그하면 지웁니다. Ctrl+Z로 되돌릴 수 있습니다.\n" +
                "2) 칠하고 잠시 뒤 지형 그림, 풀, 앞쪽 덤불, 숨은 방 덮개가 자동으로 다시 그려집니다.\n" +
                "3) 발판(Level/Platforms)과 소품(Stage)은 오브젝트를 옮기고, 물은 Water 오브젝트의 WaterZone 범위(x0, x1, top, bottom)를, 폭포는 Waterfall 오브젝트의 x, width, top, bottom을 고친 뒤 '다시 굽기'를 누르세요.\n" +
                "Tools/Game/Build Game Map Scene 은 코드로 처음부터 다시 만들기 때문에 여기서 고친 내용이 사라집니다.", MessageType.Info);
            DrawDefaultInspector();
            EditorGUILayout.Space();
            var on = GUILayout.Toggle(painting, painting ? "타일 칠하기 켜짐 (씬 뷰에서 드래그)" : "타일 칠하기", "Button", GUILayout.Height(26));
            if (on != painting) { painting = on; SceneView.RepaintAll(); }
            brush = EditorGUILayout.IntSlider("붓 크기 (타일)", brush, 1, 6);
            if (GUILayout.Button("지형 그림 다시 굽기 (Rebake)", GUILayout.Height(28))) MapLookBaker.Rebake((MapLook)target);
        }

        void OnDisable() { painting = false; }

        void OnSceneGUI()
        {
            if (!painting) return;
            var ml = (MapLook)target;
            var tm = ml.GetComponentInChildren<Tilemap>();
            if (!tm) return;
            var e = Event.current;
            int id = GUIUtility.GetControlID(FocusType.Passive);
            if (e.type == EventType.Layout) HandleUtility.AddDefaultControl(id);

            var ray = HandleUtility.GUIPointToWorldRay(e.mousePosition);
            Vector2 w = ray.origin;
            var cell = tm.WorldToCell(w);
            float T = ml.tile;
            int r0 = -(brush - 1) / 2, r1 = brush / 2;
            bool erase = e.shift;
            // outline of the brush
            var c0 = tm.CellToWorld(new Vector3Int(cell.x + r0, cell.y + r0, 0));
            Handles.color = erase ? new Color(1f, 0.4f, 0.3f, 1f) : new Color(0.4f, 1f, 0.6f, 1f);
            Handles.DrawSolidRectangleWithOutline(new Rect(c0.x, c0.y, brush * T, brush * T),
                erase ? new Color(1f, 0.3f, 0.2f, 0.15f) : new Color(0.3f, 1f, 0.5f, 0.15f), Handles.color);

            if ((e.type == EventType.MouseDown || e.type == EventType.MouseDrag) && e.button == 0 && !e.alt)
            {
                TileBase tile = null;
                foreach (var p in tm.cellBounds.allPositionsWithin) { tile = tm.GetTile(p); if (tile) break; }
                if (!tile) tile = AssetDatabase.LoadAssetAtPath<TileBase>("Assets/Data/Tiles/Ground.asset");
                if (e.type == EventType.MouseDown) Undo.RegisterCompleteObjectUndo(tm, erase ? "Erase ground" : "Paint ground");
                for (int dy = r0; dy <= r1; dy++)
                    for (int dx = r0; dx <= r1; dx++)
                    {
                        var c = new Vector3Int(cell.x + dx, cell.y + dy, 0);
                        // stay inside the level (the outer border stays solid)
                        if (c.x < 1 || c.x >= ml.widthTiles - 1 || -c.y - 1 < 0 || -c.y - 1 >= ml.heightTiles - 1) continue;
                        tm.SetTile(c, erase ? null : tile);
                    }
                EditorUtility.SetDirty(tm);
                e.Use();
            }
            if (e.type == EventType.MouseMove || e.type == EventType.MouseDrag) SceneView.RepaintAll();
        }
    }
}
