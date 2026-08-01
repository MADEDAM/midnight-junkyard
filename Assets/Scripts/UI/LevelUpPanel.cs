using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MJ
{
    /// <summary>부품 3개 중 1개 선택.</summary>
    public class LevelUpPanel : MonoBehaviour
    {
        [Serializable]
        public class Card
        {
            public Button button;
            public Image icon;
            public Text nameText;
            public Text roleText;
            public Text weightText;
            public Text effectText;
        }

        public Card[] cards = new Card[3];
        public Text titleText;

        Action<PartDefinition> onPick;
        readonly List<PartDefinition> current = new List<PartDefinition>();

        public void Show(List<PartDefinition> choices, Action<PartDefinition> callback)
        {
            onPick = callback;
            current.Clear();
            current.AddRange(choices);

            gameObject.SetActive(true);
            if (titleText != null) titleText.text = "부품 회수";

            for (int i = 0; i < cards.Length; i++)
            {
                var c = cards[i];
                if (c == null || c.button == null) continue;

                if (i >= choices.Count)
                {
                    c.button.gameObject.SetActive(false);
                    continue;
                }

                var def = choices[i];
                c.button.gameObject.SetActive(true);
                if (c.icon != null) c.icon.sprite = def.icon;
                if (c.nameText != null) c.nameText.text = def.displayName;
                if (c.roleText != null) c.roleText.text = def.roleText;
                if (c.weightText != null) c.weightText.text = "무게 " + def.weight;
                if (c.effectText != null) c.effectText.text = Describe(def);

                int idx = i;
                c.button.onClick.RemoveAllListeners();
                c.button.onClick.AddListener(() => Pick(idx));
            }
        }

        static string Describe(PartDefinition def)
        {
            var sb = new System.Text.StringBuilder();
            int n = Mathf.Min(3, def.atoms.Count);
            for (int i = 0; i < n; i++)
            {
                if (i > 0) sb.Append('\n');
                sb.Append(AtomUtil.Describe(def.atoms[i]));
            }
            return sb.ToString();
        }

        void Pick(int index)
        {
            if (index < 0 || index >= current.Count) return;
            var def = current[index];
            onPick?.Invoke(def);
        }
    }

    /// <summary>사망/승리 결과. 칭호는 삭제 확정이므로 만들지 않는다.</summary>
    public class ResultPanel : MonoBehaviour
    {
        [Header("텍스트")]
        public Text headlineText;
        public Text survivedText;
        public Text killsText;
        public Text scrapText;
        public Text maxWeightText;
        public Text fusionText;
        public Text partsText;
        public Text scoreText;
        public Text bestText;

        [Header("버튼")]
        public Button restartButton;

        public void Show(RunStats stats, bool victory)
        {
            gameObject.SetActive(true);

            if (headlineText != null)
                headlineText.text = victory ? "탈출 성공" : "폐기 처리됨";

            int min = Mathf.FloorToInt(stats.survivedSeconds / 60f);
            int sec = Mathf.FloorToInt(stats.survivedSeconds % 60f);

            if (survivedText != null) survivedText.text = $"생존 시간   {min}:{sec:00}";
            if (killsText != null) killsText.text = $"처치        {stats.kills}";
            if (scrapText != null) scrapText.text = $"고철        {stats.scrapCollected}";
            if (maxWeightText != null) maxWeightText.text = $"최대 무게   {stats.maxWeight}";
            if (fusionText != null)
                fusionText.text = $"융합        {stats.fusionCount}회" +
                                  (stats.fallbackCount > 0 ? $" (임시 규격 {stats.fallbackCount})" : "");
            if (partsText != null)
                partsText.text = stats.finalPartNames.Count > 0
                    ? string.Join(" · ", stats.finalPartNames) : "-";

            int score = stats.Score();
            if (scoreText != null) scoreText.text = score.ToString("N0");
            if (bestText != null) bestText.text = "최고 기록 " + SaveManager.BestScore.ToString("N0");

            if (restartButton != null)
            {
                restartButton.onClick.RemoveAllListeners();
                restartButton.onClick.AddListener(() => GameManager.Instance?.Restart());
            }
        }
    }
}
