using Match3.Motion;
using UnityEngine;
using UnityEngine.UI;

namespace Match3.Game
{
    /// <summary>Home's two tabs, left to right on the bar.</summary>
    public enum HomeTab { Areas = 0, Home = 1 }

    /// <summary>
    /// The bar at the bottom of home with its two tabs, Areas (left) and Home. The selected tab is wider and raised, with
    /// its name under its icon; the other shows its icon only. One spring (FeelPresets.Tab, "light, quick, settles
    /// cleanly") drives everything: the pages slide across (Areas comes in from the left, Home's page goes out to the
    /// right), the raised tile glides to the selected tab, the tabs trade widths and the names fade. A tap mid-slide turns
    /// the same spring around, keeping its speed. Under reduced motion the change is immediate.
    /// </summary>
    public sealed class TabBarView : MonoBehaviour
    {
        public Button areasTab, homeTab;
        public RectTransform highlight;
        public RectTransform areasIcon, homeIcon;
        public Text areasLabel, homeLabel;
        /// <summary>Home's page (counters, Play) and the Areas page, siblings in home's safe area.</summary>
        public RectTransform homePage, areasPage;

        /// <summary>The selected tab's share of the bar's width; the other has the rest.</summary>
        public const float WideShare = 0.62f;
        /// <summary>How far the selected tab stands up out of the bar, canvas units.</summary>
        public const float Raise = 26f;

        private Body slide; // 1 = Home selected, 0 = Areas selected
        private Body Slide => slide ?? (slide = new Body(FeelPresets.Tab, (float)HomeTab.Home));

        public HomeTab Selected { get; private set; } = HomeTab.Home;
        /// <summary>Where the slide is: 1 on Home, 0 on Areas, in between while it moves.</summary>
        public float Position => Slide.Value;
        public bool Settled => Slide.Settled;
        /// <summary>Called when a tab is chosen (not when it is set from code).</summary>
        public System.Action<HomeTab> Chosen;

        private void Awake()
        {
            if (areasTab != null) areasTab.onClick.AddListener(() => Choose(HomeTab.Areas));
            if (homeTab != null) homeTab.onClick.AddListener(() => Choose(HomeTab.Home));
        }

        private void Choose(HomeTab tab)
        {
            if (tab == Selected) return;
            Select(tab);
            Chosen?.Invoke(tab);
        }

        /// <summary>Selects a tab; the pages and the bar move there on the tab spring (at once if <paramref name="instant"/>).</summary>
        public void Select(HomeTab tab, bool instant = false)
        {
            Selected = tab;
            var to = (float)tab;
            if (instant || MotionSettings.ReducedMotion) Slide.Snap(to);
            Slide.To(to);
            Layout();
        }

        private void Update()
        {
            Slide.Step(Time.deltaTime);
            Layout();
        }

        /// <summary>Lays out the pages and the bar for the slide's place (clamped: the pages stop at their edges).</summary>
        private void Layout()
        {
            var t = Mathf.Clamp01(Slide.Value); // 1 Home, 0 Areas
            var a = 1f - t;                     // how much Areas is selected
            if (homePage != null)
            {
                var w = ((RectTransform)homePage.parent).rect.width;
                homePage.anchoredPosition = new Vector2(a * w, 0f);
                if (areasPage != null) areasPage.anchoredPosition = new Vector2(-t * w, 0f);
            }
            if (areasTab == null || homeTab == null) return;
            var bar = ((RectTransform)transform).rect.width;
            var areasWidth = Mathf.Lerp(1f - WideShare, WideShare, a) * bar;
            Place((RectTransform)areasTab.transform, 0f, areasWidth);
            Place((RectTransform)homeTab.transform, areasWidth, bar);
            if (highlight != null)
            {
                // The raised tile covers the selected tab: [0, areas] on Areas, [areas, bar] on Home, gliding between.
                var left = t * areasWidth;
                var right = t * bar + a * areasWidth;
                highlight.anchorMin = new Vector2(0f, 0f);
                highlight.anchorMax = new Vector2(0f, 1f);
                highlight.pivot = new Vector2(0f, 0f);
                highlight.offsetMin = new Vector2(left + 8f, 8f);
                highlight.offsetMax = new Vector2(right - 8f, Raise);
            }
            Mark(areasIcon, areasLabel, a);
            Mark(homeIcon, homeLabel, t);
        }

        private static void Place(RectTransform tab, float from, float to)
        {
            tab.anchorMin = new Vector2(0f, 0f);
            tab.anchorMax = new Vector2(0f, 1f);
            tab.pivot = new Vector2(0.5f, 0.5f);
            tab.offsetMin = new Vector2(from, 0f);
            tab.offsetMax = new Vector2(to, 0f);
        }

        /// <summary>A tab's icon rises and grows a little as it is selected; its name comes in under it.</summary>
        private static void Mark(RectTransform icon, Text label, float selected)
        {
            if (icon != null)
            {
                icon.anchoredPosition = new Vector2(0f, Mathf.Lerp(0f, Raise * 0.5f + 18f, selected));
                icon.localScale = Vector3.one * Mathf.Lerp(0.82f, 1f, selected);
                var img = icon.GetComponent<Image>();
                if (img != null) img.color = new Color(1f, 1f, 1f, Mathf.Lerp(0.72f, 1f, selected));
            }
            if (label != null)
            {
                var c = label.color;
                label.color = new Color(c.r, c.g, c.b, selected);
                label.enabled = selected > 0.02f;
            }
        }
    }
}
