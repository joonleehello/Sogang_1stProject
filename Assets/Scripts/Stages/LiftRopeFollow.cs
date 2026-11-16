using UnityEngine;

namespace Game.Stages
{
    /// <summary>Keeps the counterweight's rope (local-space LineRenderer) ending on the weight as it moves.</summary>
    public class LiftRopeFollow : MonoBehaviour
    {
        public LineRenderer rope;
        void LateUpdate()
        {
            if (!rope) return;
            var lp = rope.transform.InverseTransformPoint(transform.position + new Vector3(0, 0.25f, 0));
            rope.SetPosition(1, new Vector3(rope.GetPosition(0).x, lp.y, 0));
        }
    }
}
