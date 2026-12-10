using Match3.Core;
using Match3.Motion;
using UnityEngine;
using UnityEngine.UI;

namespace Match3.Game
{
    /// <summary>
    /// The popcorn machine button under the board: its icon, the charges left, and the aiming state. Tapping it arms
    /// the machine (the card turns cinema red and the icon lifts on a "tight" spring, with a hint); tapping again disarms.
    /// </summary>
    public sealed class MachineView : MonoBehaviour
    {
        public Button button;
        public Image card;
        public Image icon;
        public Text count;
        public GameObject hint;

        private GameController controller;
        private CanvasGroup group;
        private Body lift;
        private Body Lift => lift ?? (lift = new Body(FeelPresets.Press, 0f));

        public void Show(GameController c)
        {
            controller = c;
            if (group == null) group = GetComponent<CanvasGroup>();
            icon.sprite = PlaceholderArt.MachineIcon();
            icon.preserveAspect = true;
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(controller.ToggleMachine);
            Refresh();
        }

        public void Refresh()
        {
            if (controller == null || controller.Game == null) return;
            var game = controller.Game;
            var usable = game.MachinesLeft > 0 && game.State == GameState.Playing;
            var armed = controller.MachineArmed;
            count.text = game.MachinesLeft.ToString();
            button.interactable = usable;
            if (group != null) group.alpha = usable ? 1f : 0.45f;
            card.color = armed ? PlaceholderArt.Accent : PlaceholderArt.Ground;
            hint.SetActive(armed);
            Lift.To(armed ? 1f : 0f);
        }

        private void Update()
        {
            Lift.Step(Time.deltaTime);
            var v = Lift.Value;
            icon.rectTransform.localScale = Vector3.one * (1f + 0.14f * v);
            icon.rectTransform.anchoredPosition = new Vector2(0f, 10f * v);
        }
    }
}
