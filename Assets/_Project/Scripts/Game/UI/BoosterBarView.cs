using Match3.Core;
using Match3.Motion;
using UnityEngine;
using UnityEngine.UI;

namespace Match3.Game
{
    /// <summary>
    /// The four in-level boosters under the board, two on each side of the popcorn machine (closed up around the middle
    /// when the level has no machine). Each shows how many are left on a corner badge; an empty one shows a coin and its
    /// price instead and buys one when tapped. Tapping a booster arms it (its card turns cinema red, the icon lifts on
    /// the "tight" press spring and a hint asks for a tile) and the next tile tapped receives it; the Reshoot needs no
    /// tile and fires at once. Tapping the armed booster again disarms it.
    /// </summary>
    public sealed class BoosterBarView : MonoBehaviour
    {
        /// <summary>Centres of the four buttons with the machine in the middle, and without it.</summary>
        public static readonly float[] WithMachine = { -330f, -180f, 180f, 330f };
        public static readonly float[] WithoutMachine = { -225f, -75f, 75f, 225f };

        public Button[] buttons = new Button[4];
        public Image[] cards = new Image[4];
        public Image[] icons = new Image[4];
        public Text[] counts = new Text[4];
        public Image[] coins = new Image[4];
        public GameObject hint;

        private GameController controller;
        private readonly Body[] lifts = new Body[4];

        public void Show(GameController c)
        {
            controller = c;
            var xs = c.Level != null && c.Level.machines > 0 ? WithMachine : WithoutMachine;
            for (var i = 0; i < 4; i++)
            {
                var kind = BoosterBag.All[i];
                icons[i].sprite = PlaceholderArt.BoosterIcon(kind);
                icons[i].preserveAspect = true;
                var rt = (RectTransform)buttons[i].transform;
                rt.anchoredPosition = new Vector2(xs[i], rt.anchoredPosition.y);
                buttons[i].onClick.RemoveAllListeners();
                buttons[i].onClick.AddListener(() => controller.ArmBooster(kind));
                if (lifts[i] == null) lifts[i] = new Body(FeelPresets.Press, 0f);
            }
            Refresh();
        }

        public void Refresh()
        {
            if (controller == null || controller.Game == null) return;
            var playing = controller.Game.State == GameState.Playing;
            for (var i = 0; i < 4; i++)
            {
                var kind = BoosterBag.All[i];
                var count = BoosterBag.Count(kind);
                var armed = controller.ArmedBooster == kind;
                counts[i].text = count > 0 ? count.ToString() : Wallet.BoosterCost.ToString();
                if (coins[i] != null) coins[i].gameObject.SetActive(count == 0);
                buttons[i].interactable = playing && (count > 0 || Wallet.CanAfford(Wallet.BoosterCost));
                cards[i].color = armed ? PlaceholderArt.Accent : PlaceholderArt.Ground;
                lifts[i]?.To(armed ? 1f : 0f);
            }
            if (hint != null) hint.SetActive(controller.ArmedBooster != null);
        }

        private void Update()
        {
            for (var i = 0; i < 4; i++)
            {
                if (lifts[i] == null) continue;
                lifts[i].Step(Time.deltaTime);
                var v = lifts[i].Value;
                icons[i].rectTransform.localScale = Vector3.one * (1f + 0.14f * v);
                icons[i].rectTransform.anchoredPosition = new Vector2(0f, 10f * v);
            }
        }
    }
}
