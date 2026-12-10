using Match3.Core;
using Match3.Motion;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Match3.Game
{
    /// <summary>
    /// The end of a level. A win: "That's a wrap!" hops in, the rewards (a star for a first win, the coins) count up on the
    /// "smooth" spring and hop when they arrive, confetti flutters down, then Next level / Home. A loss: "Out of moves",
    /// what was still left to do, the coins in hand, then +5 moves (its price on the button), Take two / Home (each marked
    /// with the life it costs). No full-body director here: during a level he is only on his monitor, which cheers or is
    /// sorry with the result.
    /// </summary>
    public sealed class ResultPanel : MonoBehaviour
    {
        public SpringPanel panel;
        public Text title;
        public Text subtitle;
        public Button primary;
        public Button secondary;
        public Button tertiary;
        public GameObject starBadge;
        public Text starLabel;
        public RectTransform goalRow;
        public UiConfetti confetti;
        public GameObject coinBadge;
        public Text coinLabel;
        /// <summary>The coins in hand, shown on a loss next to the offer that spends them.</summary>
        public GameObject coinBalance;
        public Text coinBalanceLabel;

        /// <summary>The card's height for a win (two buttons) and for a loss (goals, coins, three buttons).</summary>
        public const float WinHeight = 900f, LoseHeight = 1160f;

        private Body starCount, coinCount;
        private int starShown, coinShown;

        public bool IsOpen => panel != null && panel.IsOpen;

        public void Open(LevelResult r, AppFlow flow)
        {
            title.text = r.Won ? "That's a wrap!" : "Out of moves";
            subtitle.text = r.Won ? $"{r.LevelName} complete" : "So close. Ready for another take?";
            var card = panel != null ? panel.content : null;
            if (card != null) card.sizeDelta = new Vector2(card.sizeDelta.x, r.Won ? WinHeight : LoseHeight);
            starBadge.SetActive(r.Won && r.NewStar);
            if (coinBadge != null) coinBadge.SetActive(r.Won);
            // Both rewards with one star only centre the star; with the coins they share the row.
            if (coinBadge != null && starBadge.transform is RectTransform sb && coinBadge.transform is RectTransform cb)
            {
                var both = r.NewStar;
                sb.anchoredPosition = new Vector2(both ? -sb.sizeDelta.x * 0.55f : 0f, sb.anchoredPosition.y);
                cb.anchoredPosition = new Vector2(both ? cb.sizeDelta.x * 0.55f : 0f, cb.anchoredPosition.y);
            }
            StartTally(r.Won && r.NewStar ? 1 : 0, r.Won ? Wallet.WinCoins : 0);
            if (coinBalance != null) coinBalance.SetActive(!r.Won);
            if (coinBalanceLabel != null) coinBalanceLabel.text = Wallet.Coins.ToString();
            ShowGoals(r);
            if (r.Won)
            {
                if (r.CanGoNext)
                {
                    Set(primary, "Next level", flow.Next);
                    Set(secondary, "Home", flow.ShowHome);
                }
                else
                {
                    Set(primary, "Home", flow.ShowHome);
                    Set(secondary, null, null);
                }
            }
            else
            {
                // Out of moves: five more for coins if affordable (the red action), else another take; both other ways cost a life.
                if (Wallet.CanAfford(Wallet.PlayOnCost))
                {
                    Set(primary, $"+{Wallet.PlayOnMoves} moves", () => flow.PlayOn(), PlaceholderArt.Coin(), Wallet.PlayOnCost.ToString());
                    Set(secondary, "Take two", flow.Retry, PlaceholderArt.Heart(), LifeCost);
                    Set(tertiary, "Home", flow.GiveUp, PlaceholderArt.Heart(), LifeCost);
                }
                else
                {
                    Set(primary, "Take two", flow.Retry, PlaceholderArt.Heart(), LifeCost);
                    Set(secondary, "Home", flow.GiveUp, PlaceholderArt.Heart(), LifeCost);
                    Set(tertiary, null, null);
                }
            }
            if (r.Won) Set(tertiary, null, null);
            panel.Open();
            var pulse = title.GetComponent<SpringPulse>();
            if (pulse != null) pulse.Pulse();
            if (r.Won) confetti.Burst(r.LevelName.GetHashCode());
            else confetti.Clear();
        }

        /// <summary>Puts the director in a pose and gives him a hop (the "playful" pulse); hidden without the art.</summary>
        internal static void ShowDirector(Image director, DirectorPose pose)
        {
            if (director == null) return;
            var sprite = PlaceholderArt.Director(pose);
            director.sprite = sprite;
            director.gameObject.SetActive(sprite != null);
            if (sprite != null && director.TryGetComponent<SpringPulse>(out var hop)) hop.Pulse();
        }

        /// <summary>What a button that gives up the take costs, on its tag next to the heart.</summary>
        public const string LifeCost = "-1";

        /// <summary>The price tag on a button (its icon and text), or null when it is free.</summary>
        public static string CostOf(Button b)
        {
            var tag = b != null ? b.transform.Find("cost") : null;
            return tag != null && tag.gameObject.activeSelf ? tag.GetComponentInChildren<Text>().text : null;
        }

        public static Sprite CostIcon(Button b)
        {
            var tag = b != null ? b.transform.Find("cost") : null;
            return tag != null && tag.gameObject.activeSelf ? tag.Find("icon").GetComponent<Image>().sprite : null;
        }

        private void StartTally(int stars, int coins)
        {
            starCount = new Body(FeelPresets.Tally, 0f);
            coinCount = new Body(FeelPresets.Tally, 0f);
            starCount.To(stars);
            coinCount.To(coins);
            starShown = coinShown = -1;
            ShowTally();
        }

        private void Update()
        {
            if (starCount == null) return;
            starCount.Step(Time.deltaTime);
            coinCount.Step(Time.deltaTime);
            ShowTally();
        }

        /// <summary>The counts follow their springs; each badge hops the moment its count arrives.</summary>
        private void ShowTally()
        {
            var s = Mathf.RoundToInt(starCount.Value);
            var c = Mathf.RoundToInt(coinCount.Value);
            if (s != starShown)
            {
                starLabel.text = "+" + s;
                if (s == Mathf.RoundToInt(starCount.Target) && starShown >= 0) Hop(starBadge);
                starShown = s;
            }
            if (coinLabel != null && c != coinShown)
            {
                coinLabel.text = "+" + c;
                if (c == Mathf.RoundToInt(coinCount.Target) && coinShown >= 0) Hop(coinBadge);
                coinShown = c;
            }
        }

        private static void Hop(GameObject badge)
        {
            if (badge != null && badge.TryGetComponent<SpringPulse>(out var pulse)) pulse.Pulse();
        }

        public void Close()
        {
            if (panel != null) panel.Close();
            if (confetti != null) confetti.Clear();
        }

        /// <summary>On a loss, one chip per goal: its icon and what was left, or a check if it was done.</summary>
        private void ShowGoals(LevelResult r)
        {
            foreach (Transform child in goalRow) Destroy(child.gameObject);
            goalRow.DetachChildren();
            goalRow.gameObject.SetActive(!r.Won);
            if (r.Won) return;
            foreach (var status in r.Goals)
            {
                var chip = UiFactory.Rect("goal", goalRow, Vector2.zero, Vector2.zero);
                chip.sizeDelta = new Vector2(150, 170);
                var le = chip.gameObject.AddComponent<LayoutElement>();
                le.preferredWidth = 150;
                le.preferredHeight = 170;
                var icon = UiFactory.Rect("icon", chip, new Vector2(0.1f, 0.32f), new Vector2(0.9f, 1f)).gameObject.AddComponent<Image>();
                icon.sprite = PlaceholderArt.GoalIcon(status.Goal);
                icon.preserveAspect = true;
                icon.raycastTarget = false;
                if (status.Done)
                {
                    var check = UiFactory.Rect("check", chip, new Vector2(0.3f, 0f), new Vector2(0.7f, 0.3f)).gameObject.AddComponent<Image>();
                    check.sprite = PlaceholderArt.Check();
                    check.color = PlaceholderArt.ColorOf(PieceColor.Green);
                    check.preserveAspect = true;
                    check.raycastTarget = false;
                }
                else
                {
                    UiFactory.Label("count", chip, status.Remaining.ToString(), UiFactory.Small, PlaceholderArt.Accent, TextAnchor.LowerCenter);
                }
            }
        }

        private static void Set(Button b, string label, UnityAction action, Sprite costIcon = null, string cost = null)
        {
            b.onClick.RemoveAllListeners();
            b.gameObject.SetActive(label != null);
            if (label == null) return;
            UiFactory.SetLabel(b, label);
            b.onClick.AddListener(action);
            var tag = b.transform.Find("cost");
            if (tag == null) return;
            tag.gameObject.SetActive(cost != null);
            if (cost == null) return;
            tag.Find("icon").GetComponent<Image>().sprite = costIcon;
            tag.GetComponentInChildren<Text>().text = cost;
        }
    }
}
