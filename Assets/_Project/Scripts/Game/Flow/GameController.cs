using System;
using System.Collections;
using Match3.Core;
using UnityEngine;

namespace Match3.Game
{
    /// <summary>Runs one level: builds the board, routes input to the rules, plays the resulting events, reports the end.</summary>
    public sealed class GameController : MonoBehaviour
    {
        public BoardView boardView;
        public BoardInput input;
        public Camera cam;
        public HudView hud;
        /// <summary>
        /// The bar under the board: the four boosters and the popcorn machine. Off for now (user's call, 2026-12-08);
        /// true brings it all back. Off, the bar never shows, the board takes its room, and the machine's "New on set"
        /// card never comes; level data keep their machine charges and the economy is unchanged.
        /// </summary>
        public static bool PowersOn = false;

        /// <summary>A film still for the cinema screen (bg_cinema, now only the Art Lab's); null for the plain dark screen. Levels play on their wallpaper instead (docs/design/level-stage.md).</summary>
        public Sprite ScreenFilm;

        public MachineView machine;
        public BoosterBarView boosters;
        public GuideView guide;

        /// <summary>The popcorn machine is armed: the next tap or swipe on the board aims it instead of moving.</summary>
        public bool MachineArmed { get; private set; }
        public BoosterKind? ArmedBooster { get; private set; }

        /// <summary>Seconds without a move before the hand shows one (a real-time wait, not motion).</summary>
        public const float IdleHintAfter = 8f;
        private float lastActivity;
        private Action guidedDone;

        public Match3Game Game { get; private set; }
        public LevelAsset Level { get; private set; }
        public bool Busy => boardView != null && boardView.IsPlaying;

        /// <summary>A share of the screen height kept free at the bottom (the Art Lab's panel); 0 in the game.</summary>
        public float LabReserve;

        public event Action<bool> Ended;

        private bool wired;
        private Backdrop backdrop;
        private Vector2 seenScreen;
        private Rect seenSafe;
        private bool relayoutPending;
        private Vector2 pendingScreen;
        private Rect pendingSafe;

        private void Awake() => Wire();

        /// <summary>Subscribes once; also called from StartLevel so nothing depends on Awake having run.</summary>
        private void Wire()
        {
            if (wired) return;
            wired = true;
            input.Swiped += OnSwiped;
            input.Tapped += OnTapped;
            boardView.GoalProgress += (e, world) => { if (hud != null) hud.Collect(e.GoalIndex, e.Remaining, cam.WorldToScreenPoint(world)); };
        }

        public void StartLevel(LevelAsset level)
        {
            Wire();
            StopAllCoroutines();
            Level = level;
            Game = Match3Game.FromLevel(level.ToLevelData());
            gameObject.SetActive(true);
            boardView.gameObject.SetActive(true);
            if (hud != null) hud.gameObject.SetActive(true);
            if (machine != null) machine.gameObject.SetActive(PowersOn && level.machines > 0); // no dead button on a level without one
            if (boosters != null) boosters.gameObject.SetActive(PowersOn);
            seenScreen = new Vector2(Screen.width, Screen.height);
            seenSafe = Screen.safeArea;
            relayoutPending = false;
            boardView.HideHint(); // a new level starts without the last one's hand
            Layout(seenScreen, seenSafe);
            if (backdrop != null) backdrop.LightsDown(ScreenFilm); // the house lights go down; the film plays behind the board
            input.Camera = cam;
            input.Enabled = true;
            MachineArmed = false;
            ArmedBooster = null;
            guidedDone = null;
            lastActivity = Time.unscaledTime;
            if (guide != null) guide.Hide();
            DirectorCut.Main.Reset(DirectorCut.Clock()); // every level starts clean: nothing shows, waits or rests from the last
            if (hud != null) hud.Show(Game, level);
            Settle(); // the director learns how many moves the level has
            if (machine != null) machine.Show(this);
            if (boosters != null) boosters.Show(this);
        }

        /// <summary>
        /// Lays the board out again for a new screen or safe area (split screen, foldables, a resized window).
        /// Waits until the current move has finished playing, so a move is never cut short.
        /// </summary>
        public void ApplyScreen(Vector2 screenPx, Rect safeAreaPx)
        {
            pendingScreen = screenPx;
            pendingSafe = safeAreaPx;
            relayoutPending = true;
        }

        private void Update()
        {
            if (Game == null) return;
            HintWhenIdle();
            var screen = new Vector2(Screen.width, Screen.height);
            if (screen != seenScreen || Screen.safeArea != seenSafe)
            {
                seenScreen = screen;
                seenSafe = Screen.safeArea;
                ApplyScreen(seenScreen, seenSafe);
            }
            if (relayoutPending && !Busy)
            {
                relayoutPending = false;
                Layout(pendingScreen, pendingSafe); // the view is rebuilt from the model, which is settled between moves
            }
        }

        // World units = screen pixels / 100. The HUD keeps the top of the screen, a margin the bottom and the sides.
        private void Layout(Vector2 screenPx, Rect safeAreaPx)
        {
            // On the stage the valance's swags begin just under the top bar (the bar sits on its plain velvet).
            if (backdrop != null && backdrop.Stage) backdrop.HangValanceAt(HudBottom(screenPx, safeAreaPx) - HemGap);
            ShowBackdrop(screenPx);
            var safe = new Rect(safeAreaPx.x / 100f, safeAreaPx.y / 100f, safeAreaPx.width / 100f, safeAreaPx.height / 100f);
            var top = screenPx.y / 100f * 0.16f;
            var bottom = screenPx.y / 100f * (PowersOn ? 0.07f : 0.025f); // without the power bar the board may come down
            var side = screenPx.x / 100f * 0.04f;
            if (LabReserve > 0f) bottom = Mathf.Max(bottom, screenPx.y / 100f * LabReserve);
            else if (backdrop != null && backdrop.Stage) OnTheStage(safe, ref top, ref bottom);
            else OnTheScreen(safe, side, ref top, ref bottom);
            var layout = new BoardLayout(Level.width, Level.height, safe, top, bottom, side);
            boardView.Build(Game.Board, layout);
            input.ResetFor(layout);
            if (guide != null && guide.IsOpen) guide.Fit(BoardTopOnScreen(), BoardBottomOnScreen(), Monitor()); // a new layout moves the board under the tip
        }

        /// <summary>The lower edge of the board's backing, in screen pixels.</summary>
        private float BoardBottomOnScreen()
        {
            var board = boardView.Layout;
            return cam.WorldToScreenPoint(new Vector3(0f, board.BoardRect.yMin - board.CellSize * 0.09f, 0f)).y;
        }

        /// <summary>The upper edge of the board's backing, in screen pixels.</summary>
        private float BoardTopOnScreen()
        {
            var board = boardView.Layout;
            return cam.WorldToScreenPoint(new Vector3(0f, board.BoardRect.yMax + board.CellSize * 0.09f, 0f)).y;
        }

        /// <summary>The director's monitor in the bar, which his tips speak from.</summary>
        private RectTransform Monitor() => hud != null && hud.director != null ? (RectTransform)hud.director.transform : null;

        /// <summary>How far under the top bar the valance's swags begin, world units.</summary>
        public const float HemGap = 0.06f;
        /// <summary>How far the board keeps from the hem and the seat tops, world units.</summary>
        public const float StagePad = 0.2f;

        /// <summary>The CanvasScaler's scale (1080×2340 reference, width and height matched half and half).</summary>
        public static float CanvasScale(Vector2 screenPx) => Mathf.Sqrt(screenPx.x / 1080f * screenPx.y / 2340f);

        /// <summary>The top bar's lower edge, world units: a fixed height under the safe area's top.</summary>
        public static float HudBottom(Vector2 screenPx, Rect safeAreaPx) => (safeAreaPx.yMax - HudView.BarHeight * CanvasScale(screenPx)) / 100f;

        /// <summary>
        /// On the stage the board is centred in the opening between the valance's hem and the seat tops (or the power bar
        /// when it shows), as large as that opening and the width allow.
        /// </summary>
        private void OnTheStage(Rect safe, ref float top, ref float bottom)
        {
            var hem = backdrop.HemY - StagePad;
            var floor = backdrop.SeatTopY + StagePad;
            if (PowersOn) floor = Mathf.Max(floor, safe.yMin + bottom); // the bar under the board keeps its room
            if (hem - floor <= 1f) return;
            top = safe.yMax - hem;
            bottom = floor - safe.yMin;
        }

        /// <summary>
        /// With the cinema behind it the board plays on the screen: centred on the screen's middle, inside its edges and
        /// still clear of the bar above and the boosters below. Narrows the top and bottom margins to do so.
        /// </summary>
        private void OnTheScreen(Rect safe, float pad, ref float top, ref float bottom)
        {
            if (backdrop == null || backdrop.Current == null || backdrop.Current != PlaceholderArt.Cinema()) return;
            CentreOn(backdrop.WorldRect(PlaceholderArt.CinemaScreen), safe, pad, ref top, ref bottom);
        }

        /// <summary>Margins that centre the board on <paramref name="screen"/>, inside it by <paramref name="pad"/> and inside the
        /// old margins; unchanged when the screen's middle lies outside them.</summary>
        public static void CentreOn(Rect screen, Rect safe, float pad, ref float top, ref float bottom)
        {
            var lo = Mathf.Max(safe.yMin + bottom, screen.yMin + pad);
            var hi = Mathf.Min(safe.yMax - top, screen.yMax - pad);
            var middle = screen.center.y;
            var half = Mathf.Min(middle - lo, hi - middle);
            if (half <= 0f) return;
            bottom = middle - half - safe.yMin;
            top = safe.yMax - (middle + half);
        }

        /// <summary>Arms the machine, or disarms it if it is armed. Ignored while a move plays or with no charge left.</summary>
        public void ToggleMachine()
        {
            var usable = Game != null && !Busy && Game.State == GameState.Playing && Game.MachinesLeft > 0;
            MachineArmed = usable && !MachineArmed;
            if (MachineArmed) ArmedBooster = null;
            if (machine != null) machine.Refresh();
            if (boosters != null) boosters.Refresh();
        }

        /// <summary>Fires the armed machine at a cell. A refused target (a gap) keeps the charge and disarms.</summary>
        public void FireMachine(GridPos target)
        {
            if (Game == null || Busy) return;
            MachineArmed = false;
            var result = Game.UseMachine(target);
            if (machine != null) machine.Refresh();
            if (result.Accepted) Handle(result, Game.MovesLeft);
        }

        /// <summary>
        /// Arms a booster (buying one for coins if none is left), or disarms it if it is armed. The Reshoot needs no
        /// tile and fires at once. Ignored while a move plays.
        /// </summary>
        public void ArmBooster(BoosterKind kind)
        {
            if (Game == null || Busy || Game.State != GameState.Playing) return;
            if (ArmedBooster == kind)
            {
                ArmedBooster = null;
            }
            else if (BoosterBag.Count(kind) > 0 || BoosterBag.Buy(kind))
            {
                MachineArmed = false;
                if (kind == BoosterKind.Reshoot)
                {
                    FireBooster(kind, new GridPos(0, 0));
                    return;
                }
                ArmedBooster = kind;
            }
            if (machine != null) machine.Refresh();
            if (boosters != null) boosters.Refresh();
        }

        /// <summary>Uses a booster on a tile without spending a move; one is taken from the bag only if the board takes it.</summary>
        public void FireBooster(BoosterKind kind, GridPos at)
        {
            if (Game == null || Busy) return;
            ArmedBooster = null;
            var result = Game.UseBooster(kind, at);
            if (result.Accepted) BoosterBag.Take(kind);
            if (boosters != null) boosters.Refresh();
            if (result.Accepted) Handle(result, Game.MovesLeft);
        }

        /// <summary>Out of moves: a few more, bought from the result card. False if the game cannot go on.</summary>
        public bool PlayOn(int moves)
        {
            if (Game == null || !Game.AddMoves(moves)) return false;
            input.Enabled = true;
            lastActivity = Time.unscaledTime;
            Settle();
            if (hud != null) hud.Refresh();
            if (machine != null) machine.Refresh();
            if (boosters != null) boosters.Refresh();
            return true;
        }

        /// <summary>The first move of a guided level: the hand shows it and the director says how; both go with the move.</summary>
        public void Guide(string tip, Action done)
        {
            guidedDone = done;
            if (guide != null) guide.Show(tip, BoardTopOnScreen(), BoardBottomOnScreen(), Monitor());
            DirectorCut.Main.Raise(DirectorEvent.Tip); // the bubble is his: he looks up from the monitor
            ShowHint();
        }

        private void ShowHint()
        {
            if (Game == null || Game.State != GameState.Playing) return;
            var move = MoveFinder.FindHint(Game.Board); // the biggest special on offer, so a guided level shows its lesson
            if (move.HasValue) boardView.ShowHint(move.Value.a, move.Value.b);
        }

        private void Acted()
        {
            lastActivity = Time.unscaledTime;
            boardView.HideHint();
        }

        /// <summary>The idle hint: after a quiet spell the hand shows a move, as a reminder that one exists.</summary>
        private void HintWhenIdle()
        {
            if (Game == null || Busy || !input.Enabled || Game.State != GameState.Playing || boardView.HintShown) return;
            if (Time.unscaledTime - lastActivity >= IdleHintAfter) ShowHint();
        }

        /// <summary>The director looks where the move was made; what it earned (one event, the biggest) goes to his cut,
        /// which decides his reaction and line.</summary>
        private void React(MoveResult result)
        {
            if (hud != null && hud.director != null) hud.director.Saw(result, Game);
            var earned = DirectorReactions.EventOf(result);
            if (earned.HasValue) DirectorCut.Main.Raise(earned.Value);
        }

        /// <summary>After a move the director's face follows how the level goes (see <see cref="DirectorBrain"/>).</summary>
        private void Settle()
        {
            if (hud != null && hud.director != null) hud.director.Follow(Game);
        }


        public void Stop()
        {
            StopAllCoroutines();
            input.Enabled = false;
        }

        /// <summary>The studio backdrop and camera for the current screen, also for screens without a board (home).</summary>
        public void ShowBackdrop() => ShowBackdrop(null);

        /// <summary>Slides the backdrop sideways in step with the studio painting (a share of its crop, -1 … 1).</summary>
        public void PanBackdrop(float share)
        {
            if (backdrop != null) backdrop.Pan(share);
        }

        /// <summary>The backdrop for a screen: a studio area's image, or the game's backlot when null; with
        /// <paramref name="stage"/> a level's wallpaper with the valance and seats.</summary>
        public void ShowBackdrop(Sprite image, bool stage = false)
        {
            var screenPx = new Vector2(Screen.width, Screen.height);
            SetupCamera(screenPx);
            if (backdrop == null) backdrop = Backdrop.Create(transform);
            backdrop.Use(image, stage);
            backdrop.Fit(screenPx / 200f, screenPx / 100f);
        }

        private void ShowBackdrop(Vector2 screenPx)
        {
            SetupCamera(screenPx);
            if (backdrop == null) backdrop = Backdrop.Create(transform);
            backdrop.Fit(screenPx / 200f, screenPx / 100f);
        }

        private void SetupCamera(Vector2 screenPx)
        {
            cam.orthographic = true;
            cam.orthographicSize = screenPx.y / 200f;
            cam.transform.position = new Vector3(screenPx.x / 200f, screenPx.y / 200f, -10f);
            cam.backgroundColor = PlaceholderArt.Ground;
            cam.clearFlags = CameraClearFlags.SolidColor;
        }

        private void OnSwiped(GridPos a, GridPos b)
        {
            if (Game == null || Busy) return;
            Acted();
            if (MachineArmed)
            {
                FireMachine(a);
                return;
            }
            if (ArmedBooster.HasValue)
            {
                FireBooster(ArmedBooster.Value, a);
                return;
            }
            var before = Game.MovesLeft;
            var result = Game.TrySwap(a, b);
            Handle(result, result.Accepted ? before - 1 : before);
        }

        private void OnTapped(GridPos p)
        {
            if (Game == null || Busy) return;
            Acted();
            if (MachineArmed)
            {
                FireMachine(p);
                return;
            }
            if (ArmedBooster.HasValue)
            {
                FireBooster(ArmedBooster.Value, p);
                return;
            }
            var before = Game.MovesLeft;
            var result = Game.Tap(p);
            Handle(result, result.Accepted ? before - 1 : before);
        }

        private void Handle(MoveResult result, int movesShown)
        {
            if (result.Events.Count == 0) return;
            if (result.Accepted && guidedDone != null)
            {
                if (guide != null) guide.Hide();
                var done = guidedDone;
                guidedDone = null;
                done();
            }
            if (hud != null) hud.SetMoves(movesShown); // the counter answers the move at once; goals follow step by step
            input.Enabled = false;
            StartCoroutine(PlayThenContinue(result));
        }

        private IEnumerator PlayThenContinue(MoveResult result)
        {
            React(result);
            yield return boardView.Play(result.Events);
            Settle();
            if (hud != null) hud.Refresh();
            if (machine != null) machine.Refresh();
            if (boosters != null) boosters.Refresh();
            lastActivity = Time.unscaledTime;
            if (Game.State == GameState.Playing) input.Enabled = true;
            else Ended?.Invoke(Game.State == GameState.Won);
        }
    }
}
