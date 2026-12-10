using Match3.Motion;
using UnityEngine;
using UnityEngine.UI;

namespace Match3.Game
{
    /// <summary>
    /// Home, in two tabs on a bar at the bottom: Areas (left) and Home.
    ///
    /// The Home tab stands in the studio area the player is building: its painting, with what is built standing in it,
    /// fills the screen (StudioView in its home mode, the director in the bottom left corner). The counters run along the
    /// top: coins, lives (with the refill clock), stars, and the settings gear. The stars are the way to the build screen
    /// and wear a number badge when tasks can be built. Play is the one big red action, centred above the tab bar, and
    /// says which level it plays ("Level N"); it breathes now and then on a soft spring. Once every level is won it rests,
    /// greyed, and says more levels are coming.
    ///
    /// The Areas tab lists the studio's areas as cards (AreasView); the current one's "Complete Area" also opens the build
    /// screen. The level list (LevelSelectView) is not reachable from home for now.
    /// </summary>
    public sealed class HomeView : MonoBehaviour
    {
        public SpringPanel panel;
        public Button play;
        /// <summary>What Play says: the level it plays.</summary>
        public Text playLabel;
        /// <summary>Play's holder: the breath scales it, so it never fights Play's own press spring.</summary>
        public RectTransform playBreath;
        /// <summary>The star counter: tapping it opens the build screen.</summary>
        public Button stars;
        /// <summary>On the star counter when tasks can be built now: how many, in a row, the stars pay for.</summary>
        public GameObject starBadge;
        public Text starBadgeCount;
        public Button settings;
        public SettingsView settingsView;
        public Text starCount;
        /// <summary>The star count's chip: spent stars leave from here.</summary>
        public RectTransform starChip;
        public StudioView studioView;
        public Text coinCount;
        public Text lifeCount;
        public Text lifeTimer;
        /// <summary>The developer save's way to every level (only while DevSave is on; the demo has none).</summary>
        public Button levels;
        public TabBarView tabs;
        public AreasView areas;

        /// <summary>The tab bar's height and Play's place above it, canvas units from the safe area's bottom.</summary>
        public const float TabBarHeight = 172f, PlayBottom = TabBarHeight + 36f, PlayHeight = 164f, PlayWidth = 560f;
        public const float PlayTop = PlayBottom + PlayHeight;

        /// <summary>The pause between two breaths of Play, in seconds: a pause, not a motion (the motion is the spring).</summary>
        public const float BreathEvery = 3.5f;
        /// <summary>What Play says once every level is won.</summary>
        public const string AllWonText = "More levels soon!";
        /// <summary>Its size: smaller than the level name, so the line fits Play's width.</summary>
        public const int AllWonSize = 60;

        /// <summary>How hard each breath pushes Play's scale (per second), on the "soft" spring: a swell of about 1.5%.</summary>
        public const float BreathKick = 0.35f;

        private Body breath;
        private Body Breath => breath ?? (breath = new Body(FeelPresets.Breath, 0f));
        private float breathIn;
        private int labelSize;
        private bool finished;
        private AppFlow flow;

        public bool IsOpen => panel != null && panel.IsOpen;
        /// <summary>How much Play is swollen by its breath now (0 at rest).</summary>
        public float BreathNow => Breath.Value;

        /// <summary>How many of the next tasks, in order, the stars there are now pay for.</summary>
        public static int Buildable
        {
            get
            {
                var left = Studio.Stars;
                var skip = Studio.TasksBuilt;
                var n = 0;
                foreach (var area in Studio.Areas)
                foreach (var task in area.Tasks)
                {
                    if (skip-- > 0) continue;
                    if (left < task.Cost) return n;
                    left -= task.Cost;
                    n++;
                }
                return n;
            }
        }

        public void Show(AppFlow appFlow)
        {
            flow = appFlow;
            var count = flow.catalog != null ? flow.catalog.levels.Count : 0;
            var next = Progress.NextIndex(count);
            if (labelSize == 0) labelSize = playLabel.fontSize;
            finished = Progress.AllWon(count);
            playLabel.text = finished ? AllWonText : count > 0 ? flow.catalog.levels[next].levelName : "Level 1";
            playLabel.fontSize = finished ? AllWonSize : labelSize;
            play.interactable = !finished;
            play.onClick.RemoveAllListeners();
            if (!finished) play.onClick.AddListener(() => flow.OpenLevelStart(next));
            if (stars != null)
            {
                stars.onClick.RemoveAllListeners();
                stars.onClick.AddListener(flow.ShowStudio);
                RefreshBadge();
                if (Buildable > 0 && stars.TryGetComponent<SpringPulse>(out var nudge)) nudge.Pulse(); // something to build: a nudge
            }
            settings.onClick.RemoveAllListeners();
            settings.onClick.AddListener(() => settingsView.Open(flow));
            if (levels != null)
            {
                levels.gameObject.SetActive(DevSave.On);
                levels.onClick.RemoveAllListeners();
                levels.onClick.AddListener(flow.ShowLevelSelect);
            }
            if (tabs != null)
            {
                tabs.Chosen = OnTab;
                tabs.Select(HomeTab.Home, instant: true); // home always opens on its Home tab
            }
            if (studioView != null) studioView.Show(flow, starChip);
            panel.Open();
            breathIn = BreathEvery * 0.5f; // the first breath comes soon after the screen settles
        }

        /// <summary>Opens a tab as a tap on it does.</summary>
        public void ShowTab(HomeTab tab)
        {
            if (tabs != null) tabs.Select(tab);
            OnTab(tab);
        }

        private void OnTab(HomeTab tab)
        {
            if (tab == HomeTab.Areas && areas != null) areas.Show(flow); // the cards come in afresh each time
        }

        private void RefreshBadge()
        {
            if (starBadge == null) return;
            var n = Buildable;
            starBadge.SetActive(n > 0);
            if (starBadgeCount != null) starBadgeCount.text = n.ToString();
        }

        private void Update()
        {
            // The counters follow the wallet and the studio (lives come back with the clock; building spends stars).
            if (starCount != null) starCount.text = Studio.Stars.ToString();
            if (coinCount != null) coinCount.text = Wallet.Coins.ToString();
            if (lifeCount != null) lifeCount.text = Wallet.Lives.ToString();
            if (lifeTimer != null)
            {
                var next = Wallet.NextLifeIn;
                lifeTimer.text = next > System.TimeSpan.Zero ? $"{(int)next.TotalMinutes}:{next.Seconds:00}" : "Full";
            }
            if (!IsOpen) return;
            RefreshBadge();
            breathIn -= Time.deltaTime;
            if (breathIn <= 0f)
            {
                breathIn = BreathEvery;
                if (!MotionSettings.ReducedMotion && !finished) Breath.Kick(BreathKick);
            }
            Breath.Step(Time.deltaTime);
            if (playBreath != null) playBreath.localScale = Vector3.one * (1f + Breath.Value);
        }

        public void Hide()
        {
            if (settingsView != null) settingsView.Close();
            if (studioView != null) studioView.Hide();
            if (panel != null) panel.Close();
        }
    }
}
