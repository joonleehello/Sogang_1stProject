using UnityEngine;
using UnityEngine.UI;

namespace Ofuda.UI
{
    /// <summary>One talisman segment of the boss bar: a dark back and a horizontally filled front.</summary>
    public class BossSegment : MonoBehaviour
    {
        public Image back;
        [Tooltip("Image Type Filled, Horizontal. Fill amount = talisman progress.")]
        public Image fill;

        public RectTransform Rect => (RectTransform)transform;
    }
}
