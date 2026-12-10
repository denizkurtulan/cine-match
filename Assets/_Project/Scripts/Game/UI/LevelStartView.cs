using UnityEngine;
using UnityEngine.UI;

namespace Match3.Game
{
    /// <summary>
    /// The card before a level: "Level N" (a large "Hard" or "Super Hard" tag and, once drawn, the hard ribbon), its goals,
    /// three pre-level booster slots (only while the powers are on; locked until the economy exists) and Play. Without the
    /// slots the card is shorter, so nothing dead sits on it. It opens on the "solid" panel spring; the goal chips hop.
    /// </summary>
    public sealed class LevelStartView : MonoBehaviour
    {
        public SpringPanel panel;
        public Text title;
        public GameObject hardTag;
        /// <summary>The tag's label: "Hard", or "Super Hard" on a darker, wider tag.</summary>
        public Text hardLabel;
        public RectTransform goalRow;
        public Button play;
        public Button close;
        /// <summary>The three pre-level booster slots; shown only while the powers are on (GameController.PowersOn).</summary>
        public GameObject boosterSlots;
        /// <summary>The title ribbon, which turns to the hard ribbon on hard levels when that art exists.</summary>
        public Image ribbon;

        /// <summary>The card's height with and without the booster slots.</summary>
        public const float HeightWithSlots = 980f, HeightPlain = 800f;
        private Sprite redRibbon;

        public bool IsOpen => panel != null && panel.IsOpen;
        public int LevelIndex { get; private set; } = -1;

        public void Open(int index, LevelAsset level, AppFlow flow)
        {
            LevelIndex = index;
            title.text = level.levelName;
            hardTag.SetActive(level.AnyHard);
            if (level.AnyHard) StyleTag(level.superHard);
            if (ribbon != null)
            {
                if (redRibbon == null) redRibbon = ribbon.sprite;
                var hardArt = level.superHard ? PlaceholderArt.RibbonSuperHard() : PlaceholderArt.RibbonHard();
                ribbon.sprite = level.AnyHard && hardArt != null ? hardArt : redRibbon;
            }
            if (boosterSlots != null) boosterSlots.SetActive(GameController.PowersOn);
            var card = panel != null ? panel.content : null;
            if (card != null) card.sizeDelta = new Vector2(card.sizeDelta.x, GameController.PowersOn ? HeightWithSlots : HeightPlain);
            foreach (Transform child in goalRow) Destroy(child.gameObject);
            goalRow.DetachChildren();
            foreach (var goal in level.ToLevelData().Goals)
            {
                var chip = UiFactory.Rect("goal", goalRow, Vector2.zero, Vector2.zero);
                chip.sizeDelta = new Vector2(150, 170);
                var le = chip.gameObject.AddComponent<LayoutElement>();
                le.preferredWidth = 150;
                le.preferredHeight = 170;
                var icon = UiFactory.Rect("icon", chip, new Vector2(0.1f, 0.32f), new Vector2(0.9f, 1f)).gameObject.AddComponent<Image>();
                icon.sprite = PlaceholderArt.GoalIcon(goal);
                icon.preserveAspect = true;
                icon.raycastTarget = false;
                UiFactory.Label("count", chip, goal.Target.ToString(), UiFactory.Small, PlaceholderArt.Ink, TextAnchor.LowerCenter);
                chip.gameObject.AddComponent<SpringPulse>().Pulse();
            }
            // No lives: Play becomes a refill for coins; once refilled the card offers Play again.
            var noLives = Wallet.Lives <= 0;
            UiFactory.SetLabel(play, noLives ? $"Refill lives for {Wallet.RefillCost}" : "Play");
            play.onClick.RemoveAllListeners();
            play.onClick.AddListener(() =>
            {
                if (Wallet.Lives > 0)
                {
                    flow.StartLevel(index);
                    return;
                }
                if (!Wallet.Refill()) return;
                Sfx.Play(SoundId.Purchase);
                UiFactory.SetLabel(play, "Play");
            });
            close.onClick.RemoveAllListeners();
            close.onClick.AddListener(Hide);
            panel.Open();
            Sfx.Play(SoundId.PanelOpen);
        }

        /// <summary>Hard: the red tag. Super Hard: the same words on an ink tag, wide enough for both words.</summary>
        private void StyleTag(bool super)
        {
            var label = hardLabel != null ? hardLabel : hardTag.GetComponentInChildren<Text>();
            if (label != null) label.text = super ? "Super Hard" : "Hard";
            var rect = (RectTransform)hardTag.transform;
            rect.sizeDelta = new Vector2(super ? 380f : 220f, rect.sizeDelta.y);
            var fill = hardTag.GetComponent<Image>();
            if (fill != null) fill.color = super ? PlaceholderArt.Ink : PlaceholderArt.Accent;
        }

        public void Hide()
        {
            if (panel != null) panel.Close();
        }
    }
}
