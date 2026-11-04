using UnityEngine;

namespace Ofuda.Stages
{
    public enum StageKind { Stage, Shrine, Boss }

    /// <summary>
    /// Per-scene stage settings (prototype StageDef header). The level spans x 0..Width and
    /// y 0 (top) .. Bottom; tiles are 0.4u. Falling more than 0.6u below Bottom is a pit.
    /// </summary>
    public class StageInfo : MonoBehaviour
    {
        [Tooltip("Stage id: s1, s2, s3, shrine1 (the shrine scene reads its real id from the flow), boss.")]
        public string id = "s1";
        public string title = "一. 황금빛 대숲";
        public string subtitle = "";
        [Tooltip("Time of day: 0 day, 1 dusk, 2 night (shrines between stages use 0.55, 1.45, 2).")]
        [Range(0, 2)] public float theme;
        public StageKind kind = StageKind.Stage;
        [Tooltip("Number of secret routes on this stage (result grade and map).")]
        public int secrets;

        [Header("Level size (tiles of 0.4u)")]
        public int widthTiles = 150;
        public int heightTiles = 46;

        [Header("Start and exit")]
        [Tooltip("Player start (feet). Also the first respawn point.")]
        public Transform start;
        [Tooltip("Walking right past this world x ends the stage (when no arena is locked and the gate is open).")]
        public float exitX = 59.2f;
        [Tooltip("Gate that must be open before the exit counts (stage 1 torii). Optional.")]
        public ExitGate gate;

        public const float Tile = 0.4f;
        public float Width => widthTiles * Tile;
        public float Bottom => -heightTiles * Tile;

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(1, 1, 1, 0.25f);
            Gizmos.DrawWireCube(new Vector3(Width / 2, Bottom / 2), new Vector3(Width, -Bottom));
            if (exitX < Width)
            {
                Gizmos.color = new Color(1, 0.2f, 0.2f, 0.9f);
                Gizmos.DrawLine(new Vector3(exitX, 0), new Vector3(exitX, Bottom));
                StageGizmos.Label(new Vector3(exitX, -0.3f), "exit");
            }
            if (start)
            {
                Gizmos.color = Color.green;
                Gizmos.DrawWireCube(start.position + new Vector3(0, 0.56f), new Vector3(0.44f, 1.12f));
                StageGizmos.Label(start.position + new Vector3(0, 1.3f), "start");
            }
        }
    }
}
