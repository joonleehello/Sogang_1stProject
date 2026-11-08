using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// Stage result card (prototype hud.ts "over"): a dark veil, the title ("一. 황금빛 대숲 통과")
    /// and the result lines from <c>CampaignDirector.Over</c>, then "Enter 계속" when it can continue.
    /// The HUD shows it and calls <c>CampaignDirector.Continue()</c> on Enter.
    /// </summary>
    public class ResultScreen : MonoBehaviour
    {
        public GameObject panel;
        public Image dim;
        public TMP_Text title;
        public TMP_Text lines;
        [Tooltip("Appended under the lines after a blank line when Enter continues.")]
        public string continueHint = "Enter 계속";

        public bool Visible => panel && panel.activeSelf;

        public void Show(string resultTitle, IEnumerable<string> resultLines, bool hasNext)
        {
            UiUtil.Show(panel, true);
            UiUtil.Text(title, resultTitle);
            string body = resultLines != null ? string.Join("\n", resultLines) : "";
            if (hasNext && !string.IsNullOrEmpty(continueHint)) body += "\n\n" + Game.Core.GameText.Get("result.continue", "[확인] 계속");
            UiUtil.Text(lines, body);
        }

        public void Hide() => UiUtil.Show(panel, false);
    }
}
