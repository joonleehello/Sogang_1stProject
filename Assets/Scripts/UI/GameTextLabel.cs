using Game.Core;
using TMPro;
using UnityEngine;

namespace Game.UI
{
    /// <summary>
    /// A fixed piece of screen text (a heading, a button label) that takes its words from the game text
    /// table (<see cref="GameText"/>) by <see cref="key"/> when it wakes. The text saved in the prefab or
    /// scene is the fallback. Text that code rewrites every frame does not need this.
    /// </summary>
    [RequireComponent(typeof(TMP_Text))]
    public class GameTextLabel : MonoBehaviour
    {
        public string key;

        void Awake() => Apply();

        public void Apply()
        {
            var t = GetComponent<TMP_Text>();
            if (t && !string.IsNullOrEmpty(key)) t.text = GameText.Get(key, t.text);
        }
    }
}
