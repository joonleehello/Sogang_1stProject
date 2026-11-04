using UnityEngine;
using UnityEngine.UI;

namespace Ofuda.UI
{
    /// <summary>One seal slot on the seal tab: the free picture, and the used picture on top of it.</summary>
    public class SlotDot : MonoBehaviour
    {
        public Image free, used;

        public RectTransform Rect => (RectTransform)transform;

        public void Set(bool isUsed)
        {
            UiUtil.Show(used, isUsed);
            UiUtil.Show(free, !isUsed);
        }
    }
}
