using Match3.Motion;
using UnityEngine;
using UnityEngine.UI;

namespace Match3.Game
{
    /// <summary>
    /// The splash at launch, before Home: the studio's entrance (bg_splash) covering the screen and the title plate
    /// (ui_title_plate) in its calm band with the game's name written on it. The plate settles in on the "solid" spring,
    /// the splash holds a moment, then Home opens under it and the splash fades away on the "crisp" spring. Under reduced
    /// motion there is no settle and the splash cuts to Home. Anything else taking the screen first (a level started, the
    /// Art Lab) ends it without going Home.
    /// </summary>
    public sealed class SplashView : MonoBehaviour
    {
        public const string GameName = "Cine Match";
        /// <summary>How long the splash stays before Home: a pause to read the name, not a motion.</summary>
        public const float Hold = 1.4f;
        /// <summary>How small the plate starts as it settles in.</summary>
        public const float SettleFrom = 0.86f;

        public CanvasGroup group;
        public RectTransform plate;
        public Text title;

        private AppFlow flow;
        private Body settle, fade;
        private float holdLeft;

        /// <summary>The splash's art is in the game (without it, launch goes straight Home).</summary>
        public static bool Available => PlaceholderArt.Splash() != null;
        public bool IsUp => gameObject.activeSelf;
        /// <summary>Home has been asked for and the splash is going away.</summary>
        public bool Leaving { get; private set; }
        public float PlateScale => plate != null ? plate.localScale.x : 1f;

        public void Show(AppFlow appFlow)
        {
            flow = appFlow;
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            Leaving = false;
            holdLeft = Hold;
            if (title != null) title.text = GameName;
            settle = new Body(FeelPresets.Panel, MotionSettings.ReducedMotion ? 1f : SettleFrom);
            settle.To(1f);
            fade = new Body(FeelPresets.Clear, 1f);
            group.alpha = 1f;
            group.blocksRaycasts = true;
            Apply();
        }

        public void Hide()
        {
            Leaving = false;
            gameObject.SetActive(false);
        }

        private void Update()
        {
            if (flow == null) return;
            // A level started (or the lab opened) before the splash was done: it just steps aside.
            if (!Leaving && flow.controller != null && flow.controller.Game != null && flow.controller.boardView.gameObject.activeInHierarchy)
            {
                Hide();
                return;
            }
            settle.Step(Time.deltaTime);
            if (!Leaving)
            {
                holdLeft -= Time.deltaTime;
                if (holdLeft <= 0f)
                {
                    Leaving = true;
                    group.blocksRaycasts = false;
                    flow.ShowHome(); // Home opens under the splash
                    if (MotionSettings.ReducedMotion)
                    {
                        Hide();
                        return;
                    }
                    fade.To(0f);
                }
            }
            else
            {
                fade.Step(Time.deltaTime);
                if (fade.Value <= 0.01f)
                {
                    Hide();
                    return;
                }
            }
            Apply();
        }

        private void Apply()
        {
            if (plate != null) plate.localScale = Vector3.one * settle.Value;
            group.alpha = Mathf.Clamp01(fade.Value);
        }
    }
}
