using Match3.Motion;
using UnityEngine;

namespace Match3.Game
{
    /// <summary>Screens: home ↔ level list ↔ a level ↔ result panel. Winning a level records progress for home.</summary>
    public sealed class AppFlow : MonoBehaviour
    {
        public const string ReducedMotionKey = "Match3.ReducedMotion";

        public LevelCatalog catalog;
        public GameController controller;
        public LevelSelectView levelSelect;
        public HomeView home;
        public LevelStartView levelStart;
        public StudioView studio;
        public ResultPanel result;
        public LeaveView leave;
        /// <summary>The settings card the top bar's gear opens over a level (with "Leave level").</summary>
        public SettingsView menu;
        public NewOnSetView newOnSet;
        /// <summary>The splash at launch, before Home.</summary>
        public SplashView splash;

        public int CurrentIndex { get; private set; } = -1;

        // The home theme's take for this session: chosen once, so moving between home screens never restarts it.
        private int homeTakeChosen = -1;
        private int homeTake => homeTakeChosen >= 0 ? homeTakeChosen : (homeTakeChosen = UnityEngine.Random.Range(0, 2));

        /// <summary>The director's cut runs on for the whole app: reactions end, waits expire, waiting lines are said.</summary>
        private void Update() => DirectorCut.Main.Tick(DirectorCut.Clock());

        private void Start()
        {
            MotionSettings.ReducedMotion = PlayerPrefs.GetInt(ReducedMotionKey, 0) == 1;
            Sfx.SoundOn = PlayerPrefs.GetInt(Sfx.SoundKey, 1) == 1;
            Sfx.HapticsOn = PlayerPrefs.GetInt(Sfx.HapticsKey, 1) == 1;
            Music.SetOn(PlayerPrefs.GetInt(Music.Key, 1) == 1);
            Voice.On = PlayerPrefs.GetInt(Voice.Key, 1) == 1;
            controller.Ended += LevelEnded;

            var overridePath = PlayOverride.TakeOnce();
#if UNITY_EDITOR
            if (!string.IsNullOrEmpty(overridePath))
            {
                var level = UnityEditor.AssetDatabase.LoadAssetAtPath<LevelAsset>(overridePath);
                if (level != null)
                {
                    CurrentIndex = catalog != null ? catalog.levels.IndexOf(level) : -1;
                    ShowGame(level);
                    return;
                }
            }
#endif
            if (ArtLab.TakeRequest())
            {
                OpenArtLab(ArtLab.Root);
                return;
            }
            if (ShowSplash()) return; // it goes Home itself
            ShowHome();
        }

        /// <summary>The splash, then Home (false without its art: nothing shown).</summary>
        public bool ShowSplash()
        {
            if (splash == null || !SplashView.Available) return false;
            Music.Play(MusicId.Home, homeTake);
            splash.Show(this);
            return true;
        }

        /// <summary>Another screen takes over before the splash is done: it steps aside without going Home.</summary>
        private void EndSplash()
        {
            if (splash != null && splash.IsUp && !splash.Leaving) splash.Hide();
        }

        private ArtLabView artLab;

        /// <summary>The Art Lab (a developer tool): the lab board with a panel of every version of the pieces and specials.</summary>
        public ArtLabView OpenArtLab(string root)
        {
            EndSplash();
            if (home != null) home.Hide();
            if (levelSelect != null) levelSelect.Hide();
            if (studio != null) studio.Hide();
            if (levelStart != null) levelStart.Hide();
            if (result != null) result.Close();
            CurrentIndex = -1;
            controller.LabReserve = ArtLabView.Share;
            controller.boardView.gameObject.SetActive(true);
            if (controller.hud != null) controller.hud.gameObject.SetActive(true);
            controller.ShowBackdrop(PlaceholderArt.Cinema());
            controller.ScreenFilm = null; // the lab judges pieces on the plain screen
            controller.StartLevel(ArtLabView.LabLevel());
            if (controller.machine != null) controller.machine.gameObject.SetActive(false); // under the panel
            if (controller.boosters != null) controller.boosters.gameObject.SetActive(false);
            if (artLab == null) artLab = ArtLabView.Create(controller.hud.transform.parent);
            artLab.Open(this, root);
            return artLab;
        }

        /// <summary>Leaves the lab: the approved art comes back and the board gets its full height again.</summary>
        public void CloseArtLab()
        {
            controller.LabReserve = 0f;
            ShowHome();
        }

        /// <summary>Home stands in the studio area being built (HomeView shows StudioView in its home mode, without its card), Play in front.</summary>
        public void ShowHome()
        {
            LeaveLevel();
            if (levelSelect != null) levelSelect.Hide();
            if (studio == null) controller.ShowBackdrop(); // with the studio, its area's painting is the backdrop
            Music.Play(MusicId.Home, homeTake);
            if (home != null) home.Show(this);
            else ShowLevelSelect();
        }

        public void ShowLevelSelect()
        {
            EndSplash();
            LeaveLevel();
            if (home != null) home.Hide();
            if (studio != null) studio.Hide();
            Music.Play(MusicId.Home, homeTake);
            if (levelSelect != null) levelSelect.Show(this);
            else StartLevel(0);
        }

        /// <summary>The build screen: the area with its card (Build, Next area) and the way back home. Home's star counter and the Areas tab's "Complete Area" open it.</summary>
        public void ShowStudio()
        {
            EndSplash();
            LeaveLevel();
            if (home != null) home.Hide();
            if (levelSelect != null) levelSelect.Hide();
            Music.Play(MusicId.Home, homeTake);
            if (studio != null) studio.Show(this);
        }

        /// <summary>The card before a level (goals, Play); straight into the level if the scene has no card.</summary>
        public void OpenLevelStart(int index)
        {
            if (catalog == null || index < 0 || index >= catalog.levels.Count) return;
            if (levelStart != null) levelStart.Open(index, catalog.levels[index], this);
            else StartLevel(index);
        }

        /// <summary>A level ended: a win counts toward progress, then the result panel opens.</summary>
        public void LevelEnded(bool won)
        {
            var newStar = won && CurrentIndex >= 0 && CurrentIndex + 1 > Progress.Completed;
            if (won && CurrentIndex >= 0) Progress.MarkWon(CurrentIndex);
            if (won) Wallet.AddCoins(Wallet.WinCoins);
            if (result == null) return;
            var level = controller.Level;
            Music.Duck(true);
            result.Open(new LevelResult(won, newStar, won && HasNext, level != null ? level.levelName : "",
                controller.Game != null ? controller.Game.Goals : null), this);
            if (newStar) Sfx.Play(SoundId.Star);
            DirectorCut.Main.Raise(won ? DirectorEvent.Win : DirectorEvent.Loss); // the cut says the line and plays the clip
            if (won) Sfx.Play(SoundId.Coin);
        }

        /// <summary>
        /// The top bar's gear: mid-level the settings card with "Leave level" opens and the board waits; once the level is
        /// over, or on the Art Lab's board, it is the way home as before.
        /// </summary>
        public void OpenMenu()
        {
            var game = controller.Game;
            if (menu == null || CurrentIndex < 0 || game == null || game.State != Match3.Core.GameState.Playing)
            {
                AskLeave();
                return;
            }
            controller.input.Enabled = false;
            menu.Open(this, () => controller.input.Enabled = true);
        }

        /// <summary>
        /// The way home from a level. Mid-level it asks first, since leaving a take costs a life (as giving up after a loss
        /// does); once the level is over, or on the Art Lab's board, it goes home at once.
        /// </summary>
        public void AskLeave()
        {
            var game = controller.Game;
            if (leave == null || CurrentIndex < 0 || game == null || game.State != Match3.Core.GameState.Playing)
            {
                ShowHome();
                return;
            }
            leave.Open(this);
        }

        private void LeaveLevel()
        {
            if (menu != null && menu.IsOpen) menu.Close();
            if (leave != null) leave.Close();
            controller.Stop();
            controller.boardView.gameObject.SetActive(false);
            if (result != null) result.Close();
            if (controller.hud != null) controller.hud.gameObject.SetActive(false);
            if (controller.machine != null) controller.machine.gameObject.SetActive(false);
            if (controller.boosters != null) controller.boosters.gameObject.SetActive(false);
            if (controller.guide != null) controller.guide.Hide();
            if (newOnSet != null) newOnSet.Close();
        }

        public void StartLevel(int index)
        {
            if (catalog == null || index < 0 || index >= catalog.levels.Count)
            {
                Debug.LogWarning($"Level {index} not found.");
                return;
            }
            if (Wallet.Lives <= 0) return; // the start card offers a refill instead
            CurrentIndex = index;
            ShowGame(catalog.levels[index]);
        }

        /// <summary>Another take after a loss: it costs the life of the failed one; with none left, back home.</summary>
        public void Retry()
        {
            if (controller.Level == null) return;
            LoseLife();
            if (Wallet.Lives <= 0)
            {
                ShowHome();
                return;
            }
            ShowGame(controller.Level);
        }

        /// <summary>Home after a loss: the failed take costs a life.</summary>
        public void GiveUp()
        {
            LoseLife();
            ShowHome();
        }

        private static void LoseLife()
        {
            Wallet.LoseLife();
            Sfx.Play(SoundId.HeartLost);
        }

        /// <summary>Out of moves: five more for coins, and the level goes on where it stopped.</summary>
        public bool PlayOn()
        {
            if (!Wallet.CanAfford(Wallet.PlayOnCost) || controller.Game == null) return false;
            if (!controller.PlayOn(Wallet.PlayOnMoves)) return false;
            Wallet.Spend(Wallet.PlayOnCost);
            if (result != null) result.Close();
            Music.Duck(false);
            Sfx.Play(SoundId.PlusMoves);
            return true;
        }

        public void Next() => StartLevel(CurrentIndex + 1);

        public bool HasNext => catalog != null && CurrentIndex >= 0 && CurrentIndex + 1 < catalog.levels.Count;

        public void SetReducedMotion(bool on)
        {
            MotionSettings.ReducedMotion = on;
            PlayerPrefs.SetInt(ReducedMotionKey, on ? 1 : 0);
        }

        public void SetSound(bool on)
        {
            Sfx.SoundOn = on;
            PlayerPrefs.SetInt(Sfx.SoundKey, on ? 1 : 0);
        }

        public void SetVoice(bool on)
        {
            Voice.On = on;
            PlayerPrefs.SetInt(Voice.Key, on ? 1 : 0);
        }

        public void SetMusic(bool on)
        {
            Music.SetOn(on);
            PlayerPrefs.SetInt(Music.Key, on ? 1 : 0);
        }

        public void SetHaptics(bool on)
        {
            Sfx.HapticsOn = on;
            PlayerPrefs.SetInt(Sfx.HapticsKey, on ? 1 : 0);
        }

        private void ShowGame(LevelAsset level)
        {
            EndSplash();
            if (levelSelect != null) levelSelect.Hide();
            if (home != null) home.Hide();
            if (studio != null) studio.Hide();
            if (levelStart != null) levelStart.Hide();
            if (result != null) result.Close();
            controller.boardView.gameObject.SetActive(true);
            if (controller.hud != null) controller.hud.gameObject.SetActive(true);
            if (controller.machine != null) controller.machine.gameObject.SetActive(true);
            Music.Play(level.AnyHard ? MusicId.LevelHard : MusicId.Level, Mathf.Max(0, CurrentIndex) % 2); // the two takes take turns, level by level
            // The phone is the cinema screen: the episode's genre wallpaper, a valance on top and seat backs at the bottom.
            controller.ScreenFilm = null;
            controller.ShowBackdrop(PlaceholderArt.Wallpaper(Mathf.Max(0, CurrentIndex)), stage: true);
            controller.StartLevel(level);
            DirectorCut.Main.Raise(DirectorEvent.LevelStart); // after the level's start has cleared the cut
            Introduce(level);
        }

        /// <summary>Before play: a "New on set" card for anything new, then the guided first move on the first levels.</summary>
        private void Introduce(LevelAsset level)
        {
            var feature = newOnSet != null ? NewOnSet.FirstUnseen(level) : null;
            if (feature != null)
            {
                controller.input.Enabled = false;
                newOnSet.Open(feature, () =>
                {
                    controller.input.Enabled = true;
                    GuideIfNew();
                });
                return;
            }
            GuideIfNew();
        }

        /// <summary>The guided first move of levels 1–4, one special each; the levels stage the match (DefaultLevels).</summary>
        private static readonly string[] GuideTips =
        {
            "Swipe to line up four for a spotlight!",
            "Match two-by-two for a stunt pigeon!",
            "Make an L or a T for a pyro!",
            "Line up five for a clapper!",
        };

        private void GuideIfNew()
        {
            var index = CurrentIndex;
            if (!Tutorial.ShouldGuide(index)) return;
            controller.Guide(GuideTips[index], () => Tutorial.Guided(index));
        }

    }
}
