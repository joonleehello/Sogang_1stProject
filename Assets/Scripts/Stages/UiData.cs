using System.Collections.Generic;
using UnityEngine;
using Game.Core;

namespace Game.Stages
{
    /// <summary>Open bag state (prototype BagState). Tabs are "map", "bag", "seal", "shop"; shrine is "big", "small" or null.</summary>
    public class BagState
    {
        public List<string> tabs = new();
        public int tab, col, row;
        public string shrine;
        public string Tab => tabs.Count > 0 ? tabs[Mathf.Clamp(tab, 0, tabs.Count - 1)] : null;
    }

    /// <summary>One list column in a bag tab.</summary>
    public class BagColumn
    {
        public string title;
        public List<BagItem> items = new();
    }

    /// <summary>
    /// One row in the bag. <see cref="icon"/> is an IconSet id without "_locked";
    /// <see cref="state"/> is equipped, owned, locked or sold (null = owned).
    /// </summary>
    public class BagItem
    {
        public string id, name, icon, state, tag;
        public int cost;
        /// <summary>Optional description under the big icon on the bag's right side (empty for now).</summary>
        public string desc;
    }

    /// <summary>Result card after a stage, or the ending after the boss (prototype ctl.over).</summary>
    public class ResultData
    {
        public string title;
        public List<string> lines = new();
        /// <summary>상 / 중 / 하 for a stage result, null for the ending.</summary>
        public string grade;
        /// <summary>True for the whole-run ending card after the boss.</summary>
        public bool ending;
        /// <summary>Enter continues (the prototype's over.next).</summary>
        public bool hasNext = true;
    }

    /// <summary>A switchable block on the map (thicket, gate, bamboo bridge).</summary>
    public struct MapBlock
    {
        public Box box;
        public bool on, oneWay, gate;
    }

    /// <summary>A small shrine on the map; lit once reached.</summary>
    public struct MapCheck
    {
        public Vector2 pos;
        public bool reached;
    }

    /// <summary>
    /// Everything the map tab draws (prototype bag.ts drawMap), world units with +y up.
    /// <see cref="covers"/> only lists secret covers not found yet, so hidden rooms stay solid.
    /// </summary>
    public class MapData
    {
        public Box level;
        public List<Box> solids = new(), plats = new(), covers = new();
        public List<MapBlock> blocks = new();
        public List<MapCheck> checks = new();
        public Vector2? shrine;
        /// <summary>Oath duel foe position, null once won (or when the stage has none).</summary>
        public Vector2? oath;
        /// <summary>Exit line x, null when the stage has no exit.</summary>
        public float? exitX;
        public Vector2 player;
    }
}
