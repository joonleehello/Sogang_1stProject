using UnityEngine;
using UnityEngine.EventSystems;

namespace Ofuda.UI
{
    /// <summary>Mouse on a title menu entry: hover selects it, pressing starts it.</summary>
    public class TitleMenuItem : MonoBehaviour, IPointerEnterHandler, IPointerDownHandler
    {
        public TitleMenu menu;
        public int index;

        public void OnPointerEnter(PointerEventData e) { if (menu) menu.Hover(index); }
        public void OnPointerDown(PointerEventData e) { if (menu) menu.Go(index); }
    }
}
