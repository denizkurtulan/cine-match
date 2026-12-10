using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Match3.Core;
using Match3.Motion;
using UnityEngine;

namespace Match3.Game
{
    /// <summary>
    /// Draws the board and plays a move's events. Events between two StepEnd markers start together; the next
    /// step waits until every body has settled. Nothing here waits for a time.
    /// </summary>
    public sealed class BoardView : MonoBehaviour
    {
        private readonly Dictionary<int, PieceView> byId = new Dictionary<int, PieceView>();
        private readonly Dictionary<GridPos, PieceView> at = new Dictionary<GridPos, PieceView>();
        private readonly Dictionary<GridPos, CellView> cells = new Dictionary<GridPos, CellView>();
        private readonly List<PieceView> leaving = new List<PieceView>();
        private readonly List<EffectView> effects = new List<EffectView>();
        private readonly List<(PieceView ghost, GridPos at)> strikes = new List<(PieceView, GridPos)>();

        // Specials that have left the board, by piece id. A combo takes both specials off before a drone carries one
        // to its target and fires it there, so its kind must still be known when it goes off.
        private readonly Dictionary<int, SpecialKind> gone = new Dictionary<int, SpecialKind>();

        // A special's effect spreads from where it stands: a beam runs along its line, the flash pot's blast grows, the
        // clapper's lines shoot out once it has snapped. What the effect hits waits on screen until the effect reaches it (a
        // hold), so the board reads in the order the effect travels; a special set off by another starts when that one
        // reaches it. The model has already changed: holds only order what the view shows.
        private sealed class Wave
        {
            public HashSet<GridPos> Area;
            public bool Started;
            public System.Func<GridPos, bool> Reached = _ => false;
        }

        private readonly List<(System.Func<bool> ready, System.Action act)> holds = new List<(System.Func<bool>, System.Action)>();
        private readonly List<Wave> waves = new List<Wave>();                 // this step's, oldest first
        // Where drones in the air will land: what is hit there (the target, a special it sets off) waits for the landing,
        // across steps, so the rest of the board can fall while they fly.
        private readonly List<Wave> landings = new List<Wave>();
        private readonly Dictionary<int, Wave> waveOf = new Dictionary<int, Wave>(); // by special piece id, this step
        // Drones that went off this step, still on their cells: each one takes off itself when its DroneFlew comes.
        private readonly Dictionary<int, (PieceView view, Wave wave)> grounded = new Dictionary<int, (PieceView, Wave)>();
        private BoardLayout layout;
        private Board board;
        private Transform pieceRoot, cellRoot, effectRoot;
        private (GridPos a, GridPos b)? lastSwap;
        private readonly Body joltX = new Body(FeelPresets.Jolt, 0f), joltY = new Body(FeelPresets.Jolt, 0f);

        public bool IsPlaying { get; private set; }
        public NoticeView notice;
        /// <summary>A goal advanced, with the world point it advanced at (the cleared piece, the opened curtain …).</summary>
        public event System.Action<GoalProgressed, Vector2> GoalProgress;
        private Vector2 goalSource;
        private GridPos? goalCell; // the cell a GoalProgressed comes from: the goal counts when what happened there shows
        public BoardLayout Layout => layout;

        /// <summary>Is a curtain drawn over the cell? Used by PlayMode tests.</summary>
        public bool CurtainShown(GridPos p) => cells.TryGetValue(p, out var cv) && cv != null && cv.CurtainShown;

        /// <summary>The board's one tray: the cells, their outline and the rim, drawn as one picture (BoardTray).</summary>
        public SpriteRenderer Tray { get; private set; }
        private Texture2D trayTexture;

        private HintHand hint;

        /// <summary>The tutorial / idle hand is on the board.</summary>
        public bool HintShown => hint != null && hint.Showing;

        /// <summary>The hand shows a swap of <paramref name="a"/> toward <paramref name="b"/> (a tap if they are the same cell).</summary>
        public void ShowHint(GridPos a, GridPos b)
        {
            hintMove = (a, b);
            if (hint != null) hint.Show(W(a), W(b));
        }

        public void HideHint()
        {
            hintMove = null;
            if (hint != null && hint.Showing) hint.Hide();
        }

        // The move the hand shows, kept so a rebuild for a new screen layout puts the hand back on it.
        private (GridPos a, GridPos b)? hintMove;

        /// <summary>Tape layers drawn on a cell (0 if none). Used by PlayMode tests.</summary>
        public int TapeShown(GridPos p) => cells.TryGetValue(p, out var cv) ? cv.TapeShown : 0;

        private static bool HasProps(Board model)
        {
            foreach (var p in model.AllPositions())
                if (model[p].Piece != null && model[p].Piece.IsProp) return true;
            return false;
        }

        /// <summary>A small gold chevron under each column's lowest cell: where the film cans leave the board.</summary>
        private void ShowExits(Board model)
        {
            for (var x = 0; x < model.Width; x++)
            {
                for (var y = 0; y < model.Height; y++)
                {
                    var p = new GridPos(x, y);
                    if (model[p].Kind == CellKind.Gap) continue;
                    var marker = new GameObject($"exit {x}").AddComponent<SpriteRenderer>();
                    marker.transform.SetParent(cellRoot, false);
                    marker.sprite = PlaceholderArt.DropExit();
                    marker.sortingOrder = 6;
                    marker.transform.localPosition = W(p) + Vector2.down * layout.CellSize * 0.58f;
                    marker.transform.localScale = Vector3.one * layout.CellSize * 0.55f;
                    break;
                }
            }
        }

        /// <summary>How far apart the curtain's drapes are drawn at a cell, in world units (0 when it has none).</summary>
        public float CurtainSpread(GridPos p) => cells.TryGetValue(p, out var cv) ? cv.CurtainSpread * layout.CellSize : 0f;

        public void Build(Board model, BoardLayout boardLayout)
        {
            foreach (Transform child in transform) Destroy(child.gameObject);
            StopAllCoroutines();
            IsPlaying = false; // a level left mid-animation must not keep the next one locked
            joltX.Snap(0f);
            joltY.Snap(0f);
            transform.localPosition = Vector3.zero;
            if (notice != null) notice.Hide();
            byId.Clear();
            at.Clear();
            cells.Clear();
            leaving.Clear();
            effects.Clear();
            strikes.Clear();
            gone.Clear();
            holds.Clear();
            waves.Clear();
            landings.Clear();
            waveOf.Clear();
            grounded.Clear();
            board = model;
            layout = boardLayout;
            cellRoot = NewRoot("cells");
            pieceRoot = NewRoot("pieces");
            effectRoot = NewRoot("effects");

            Tray = BuildTray(model);

            // Pieces show only over the board's own cells: one mask per playable cell, so on a shaped board nothing shows over
            // a gap, a notch or above the board. A new piece starts above its column's top cell (a gap or past the edge) and
            // comes out of that cell; a piece sliding diagonally round a hole is cut where it crosses the hole. The masks
            // overlap by a hair (2%) so no seam shows where a piece crosses from one cell to the next.
            foreach (var p in model.AllPositions())
            {
                if (model[p].Kind == CellKind.Gap) continue;
                var mask = new GameObject($"mask {p}").AddComponent<SpriteMask>();
                mask.transform.SetParent(cellRoot, false);
                mask.sprite = PlaceholderArt.Square();
                mask.transform.localPosition = layout.CellToWorld(p);
                mask.transform.localScale = Vector3.one * layout.CellSize * 1.02f;
            }

            foreach (var p in model.AllPositions())
            {
                var cell = model[p];
                if (cell.Kind == CellKind.Gap) continue;
                var cv = new GameObject($"cell {p}").AddComponent<CellView>();
                cv.transform.SetParent(cellRoot, false);
                cv.transform.localPosition = layout.CellToWorld(p);
                cv.Init(layout.CellSize, cell.Cardboard, cell.Dark, cell.Curtain, cell.Tape, cell.Gel, cell.Sandbag);
                cells[p] = cv;
                if (cell.Piece != null) Spawn(cell.Piece, p, layout.CellToWorld(p));
            }
            hint = HintHand.Create(effectRoot, layout.CellSize);
            if (hintMove.HasValue) hint.Show(W(hintMove.Value.a), W(hintMove.Value.b));
            if (HasProps(model)) ShowExits(model);
        }

        /// <summary>
        /// The tray under the cells, baked for this board's shape at about the screen's own resolution (a cell is
        /// CellSize × 100 pixels on screen) and placed so one tray cell is one board cell.
        /// </summary>
        private SpriteRenderer BuildTray(Board model)
        {
            if (Tray != null && Tray.sprite != null) Destroy(Tray.sprite);
            if (trayTexture != null) Destroy(trayTexture);
            var pixelsPerCell = Mathf.Clamp(Mathf.RoundToInt(layout.CellSize * 100f), 24, 160);
            trayTexture = BoardTray.Bake(model.Width, model.Height,
                (x, y) => model[new GridPos(x, y)].Kind != CellKind.Gap, pixelsPerCell);
            var tray = new GameObject("tray").AddComponent<SpriteRenderer>();
            tray.transform.SetParent(cellRoot, false);
            tray.sprite = Sprite.Create(trayTexture, new Rect(0, 0, trayTexture.width, trayTexture.height), new Vector2(0.5f, 0.5f),
                pixelsPerCell / layout.CellSize, 0, SpriteMeshType.FullRect);
            tray.sortingOrder = -2; // under the cells' overlays (dark, cardboard) and the pieces
            // The picture is centred on the grid with the same margin each side, so its centre is the board's.
            tray.transform.localPosition = layout.BoardRect.center;
            return tray;
        }

        private void OnDestroy()
        {
            if (trayTexture != null) Destroy(trayTexture);
        }

        /// <summary>Knocks the whole board on the "jolt" spring; it wobbles and comes back to rest exactly. Not under reduced motion.</summary>
        public void Jolt(float cells, int seed)
        {
            if (MotionSettings.ReducedMotion || layout == null) return;
            var angle = (seed * 2.399963f) % (2f * Mathf.PI); // golden-angle steps: a different direction each time
            var speed = cells * layout.CellSize * FeelPresets.Jolt.NaturalFrequency;
            joltX.Kick(Mathf.Cos(angle) * speed);
            joltY.Kick(Mathf.Sin(angle) * speed);
        }

        private void Update()
        {
            for (var i = 0; i < holds.Count; i++)
            {
                if (!holds[i].ready()) continue;
                var act = holds[i].act;
                holds.RemoveAt(i--);
                act();
            }
            for (var i = strikes.Count - 1; i >= 0; i--)
            {
                var (ghost, at) = strikes[i];
                if (ghost != null && !ghost.Arrived) continue;
                strikes.RemoveAt(i);
                var cell = layout.CellSize;
                var seed = at.X * 31 + at.Y * 7 + effects.Count;
                if (SpecialRig.Move == FlyerMove.Flap)
                {
                    // The bird lands on it: a soft flash, a twinkle, and a little down that flutters off and drifts away.
                    effects.Add(EffectView.Burst(effectRoot, W(at), cell * 1.3f, Color.white, PlaceholderArt.Fx("fx_flash")));
                    FxView.Throw(effectRoot, W(at), 4, PlaceholderArt.Fx("fx_sparkle"), Color.white, FeelPresets.Motes, cell, 1.2f, 2.4f, 0.26f,
                        Mathf.PI / 2f, Mathf.PI, seed);
                    FxView.Throw(effectRoot, W(at), 6, PlaceholderArt.Fx("fx_flash"), Down, FeelPresets.Confetti, cell, 1.5f, 3f, 0.24f,
                        Mathf.PI / 2f, Mathf.PI * 0.8f, seed + 1);
                }
                else
                {
                    // The drone's camera flash where it strikes.
                    effects.Add(EffectView.Burst(effectRoot, W(at), cell * 1.9f, Color.white, PlaceholderArt.Fx("fx_flash")));
                    FxView.Throw(effectRoot, W(at), 10, PlaceholderArt.Fx("fx_spark"), Honey, FeelPresets.Sparks, cell, 2f, 5f, 0.24f, 0f, Mathf.PI,
                        seed, heading: SparkHeading);
                }
            }
            joltX.Step(Time.deltaTime);
            joltY.Step(Time.deltaTime);
            if (joltX.Settled && joltY.Settled)
            {
                joltX.Snap(0f);
                joltY.Snap(0f);
            }
            transform.localPosition = new Vector3(joltX.Value, joltY.Value, 0f);
        }

        public IEnumerator Play(IReadOnlyList<BoardEvent> events)
        {
            IsPlaying = true;
            goalCell = null;
            var steps = new List<List<BoardEvent>> { new List<BoardEvent>() };
            foreach (var e in events)
            {
                if (e is StepEnd) steps.Add(new List<BoardEvent>());
                else steps[steps.Count - 1].Add(e);
            }
            var chain = 0; // matching steps so far in this move: each one sounds a little higher
            for (var i = 0; i < steps.Count; i++)
            {
                if (steps[i].Count == 0) continue;
                var next = i + 1 < steps.Count ? steps[i + 1] : null;
                yield return RunStep(steps[i], chain, next != null && IsFall(next));
                if (SoundCues.Matched(steps[i])) chain++;
            }
            if (notice != null) notice.Hide();
            IsPlaying = false;
        }

        /// <summary>A step where pieces fall into the gaps (and new ones drop in).</summary>
        private static bool IsFall(List<BoardEvent> step) => step.Any(e => e is PieceMoved || e is PieceSpawned);

        /// <summary>
        /// Plays one step. Before a fall the step only waits for its own moves (a swap): what its effects hit leaves as they
        /// reach it, and each column of the fall drops as soon as nothing is leaving it any more, while the effects carry on
        /// elsewhere (<see cref="WhenColumnsFree"/>).
        /// </summary>
        private IEnumerator RunStep(List<BoardEvent> step, int chain, bool fallNext)
        {
            Sfx.PlayStep(SoundCues.ForStep(step, chain, KindOf)); // before Apply: activated specials are still on the board
            waves.Clear();
            waveOf.Clear();
            foreach (var e in step) Apply(e);
            // A drone with nowhere to fly stays until its effect has started, then leaves like any cleared piece.
            foreach (var g in grounded.Values)
            {
                var (view, wave) = g;
                When(() => wave.Started, () => { if (view != null) view.Clear(); });
            }
            grounded.Clear();
            yield return null;
            // Drones take off and the next steps go on: what they hit waits for their landing (landings).
            var flights = step.Any(e => e is DroneFlew);
            yield return new WaitUntil(fallNext || flights ? (System.Func<bool>)Moved : AllSettled);
            landings.RemoveAll(w => w.Reached(default));
        }

        /// <summary>The pieces this step moves are in place: a fall may start column by column (drones may still be in the air).</summary>
        private bool Moved()
        {
            if (notice != null && notice.IsOpen && !notice.Settled) return false;
            foreach (var v in byId.Values)
                if (v != null && !v.Placed) return false;
            return true;
        }

        /// <summary>Something is still leaving column <paramref name="x"/>: a piece waiting for its hit, shrinking away, or a special playing its effect there.</summary>
        private bool ColumnBusy(int x)
        {
            var cx = W(new GridPos(x, 0)).x;
            var half = layout.CellSize * 0.5f;
            foreach (var v in leaving)
            {
                if (v == null || (v.Rig != null && v.Rig.Flying)) continue; // a drone in the air belongs to no column
                if (Mathf.Abs(v.Position.x - cx) < half) return true;
            }
            return false;
        }

        /// <summary>Runs <paramref name="act"/> (a fall) once every column <paramref name="path"/> crosses has nothing leaving it.</summary>
        private void WhenColumnsFree(IReadOnlyList<GridPos> path, System.Action act)
        {
            var columns = path.Select(p => p.X).Distinct().ToList();
            bool Free() => columns.All(c => !ColumnBusy(c));
            if (Free()) act();
            else When(Free, act);
        }

        /// <summary>
        /// A step is done when cleared pieces are gone and every piece is placed. Pops, squashes, flashes and
        /// cardboard pulses keep running into the next step, so they never lengthen the input lock.
        /// </summary>
        private bool AllSettled()
        {
            leaving.RemoveAll(v => v == null);
            effects.RemoveAll(v => v == null);
            if (leaving.Count > 0) return false;
            if (holds.Count > 0) return false; // an effect is still travelling to what it hit
            if (notice != null && notice.IsOpen && !notice.Settled) return false; // let the notice open before the shuffle
            foreach (var v in byId.Values)
                if (v != null && !v.Placed) return false;
            return true;
        }

        private void Apply(BoardEvent e)
        {
            if (SourceOf(e, out var source)) // a GoalProgressed follows the event that caused it
            {
                goalSource = W(source);
                goalCell = source;
            }
            switch (e)
            {
                case Swapped s:
                {
                    lastSwap = (s.A, s.B);
                    at.TryGetValue(s.A, out var va);
                    at.TryGetValue(s.B, out var vb);
                    Place(s.B, va);
                    Place(s.A, vb);
                    va?.SwapTo(W(s.B));
                    vb?.SwapTo(W(s.A));
                    break;
                }
                case SwapRejected r:
                {
                    if (at.TryGetValue(r.A, out var va)) va.BounceSwap(W(r.B), W(r.A));
                    if (at.TryGetValue(r.B, out var vb)) vb.BounceSwap(W(r.A), W(r.B));
                    break;
                }
                case PieceCleared c:
                    Remove(c.PieceId, c.At, waitForEffect: true);
                    break;
                case SpecialActivated s:
                {
                    var kind = KindOf(s.PieceId);
                    var actor = Hold(s.PieceId, s.At); // off the board in the model; on screen it plays its own effect
                    var wave = new Wave { Area = new HashSet<GridPos>(s.Area) };
                    waveOf[s.PieceId] = wave;
                    if (kind == SpecialKind.Drone && actor != null) grounded[s.PieceId] = (actor, wave);
                    var origin = s.At;
                    var area = s.Area;
                    Defer(origin, () => ShowActivation(kind, origin, area, wave, actor));
                    waves.Add(wave);
                    break;
                }
                case ComboActivated c:
                {
                    // A clapper in the combo shuts first: the combo goes off on its clack, and what it hits waits for that.
                    PieceView clapper = null;
                    if (lastSwap.HasValue)
                        foreach (var p in new[] { lastSwap.Value.a, lastSwap.Value.b })
                        {
                            if (clapper == null && at.TryGetValue(p, out var v) && v != null && v.Piece.Special == SpecialKind.Clapper && v.Rig != null)
                                clapper = Hold(v.Piece.Id, p);
                            else RemoveAt(p);
                        }
                    var combo = c;
                    if (clapper == null)
                    {
                        ShowCombo(combo);
                        break;
                    }
                    var rig = clapper.Rig;
                    rig.Snap();
                    waves.Add(new Wave { Area = new HashSet<GridPos>(board.AllPositions()), Started = true, Reached = _ => rig == null || rig.Struck });
                    When(() => rig == null || rig.Struck, () => ShowCombo(combo));
                    When(() => rig == null || rig.Rested, () => { if (clapper != null) clapper.Clear(); });
                    break;
                }
                case PieceConverted c:
                    if (byId.TryGetValue(c.PieceId, out var conv) && conv != null)
                    {
                        byId.Remove(c.PieceId);
                        byId[c.Into.Id] = conv;
                        Defer(c.At, () => // shows when the effect that turns it gets there (a clapper combo's clack)
                        {
                            if (conv == null) return;
                            conv.SetPiece(c.Into);
                            conv.PopIn();
                        });
                    }
                    break;
                case DroneFlew d:
                {
                    // The drone that went off is the one that flies (a combo's carrier has no view left: a stand-in flies).
                    PieceView flyer;
                    if (grounded.TryGetValue(d.PieceId, out var g))
                    {
                        grounded.Remove(d.PieceId);
                        flyer = g.view;
                    }
                    else
                    {
                        flyer = Spawn(Piece.MakeSpecial(-d.PieceId, SpecialKind.Drone), d.From, W(d.From), register: false);
                        leaving.Add(flyer);
                    }
                    waveOf.TryGetValue(d.PieceId, out var launchWave);
                    var to = d.To;
                    var lands = flyer;
                    landings.Add(new Wave { Area = new HashSet<GridPos> { to }, Started = true, Reached = _ => lands == null || lands.Arrived });
                    When(() => launchWave == null || launchWave.Started, () => Launch(flyer, to));
                    break;
                }
                case PieceMoved m:
                    if (byId.TryGetValue(m.PieceId, out var mv) && mv != null)
                    {
                        if (at.TryGetValue(m.Path[0], out var occupant) && occupant == mv) at.Remove(m.Path[0]);
                        at[m.Path[m.Path.Count - 1]] = mv;
                        var points = m.Path.Select(W).ToList();
                        WhenColumnsFree(m.Path, () => { if (mv != null) mv.FollowPath(points); });
                    }
                    break;
                case PieceSpawned s:
                {
                    var view = Spawn(s.Piece, s.Path[s.Path.Count - 1], W(s.Path[0])); // waits above the board's edge, masked
                    var points = s.Path.Select(W).ToList();
                    WhenColumnsFree(s.Path, () => { if (view != null) view.FollowPath(points); });
                    break;
                }
                case SpecialCreated c:
                {
                    Spawn(c.Piece, c.At, W(c.At)).PopIn();
                    // A gold ring and a few twinkles mark the new special.
                    var cell = layout.CellSize;
                    var seed = c.At.X * 31 + c.At.Y * 17 + effects.Count;
                    effects.Add(EffectView.Burst(effectRoot, W(c.At), cell * 1.7f, Honey, PlaceholderArt.Fx("fx_ring")));
                    FxView.Throw(effectRoot, W(c.At), 5, PlaceholderArt.Fx("fx_sparkle"), Color.white, FeelPresets.Motes, cell, 1.2f, 2.4f, 0.3f,
                        Mathf.PI / 2f, Mathf.PI, seed);
                    break;
                }
                case CardboardDamaged d:
                    Defer(d.At, () =>
                    {
                        if (cells.TryGetValue(d.At, out var cd)) cd.SetCardboard(d.Remaining);
                        // Torn bits of cardboard hop up and drop.
                        FxView.Throw(effectRoot, W(d.At), 6, PlaceholderArt.Fx("fx_cardboard_bit"), Color.white, FeelPresets.Kernels, layout.CellSize,
                            3f, 6f, 0.3f, Mathf.PI / 2f, Mathf.PI * 0.6f, d.At.X * 13 + d.At.Y * 7 + d.Remaining);
                    });
                    break;
                case GelBroken gb:
                    Defer(gb.At, () =>
                    {
                        if (cells.TryGetValue(gb.At, out var cg)) cg.BreakGel();
                        // Flakes of the coloured sheet flutter off.
                        FxView.Throw(effectRoot, W(gb.At), 6, PlaceholderArt.Fx("fx_confetti"), PlaceholderArt.ColorOf(gb.Color), FeelPresets.Confetti,
                            layout.CellSize, 2f, 4f, 0.22f, Mathf.PI / 2f, Mathf.PI * 0.7f, gb.At.X * 17 + gb.At.Y * 3);
                    });
                    break;
                case SandbagBroken sb:
                    Defer(sb.At, () =>
                    {
                        if (cells.TryGetValue(sb.At, out var cs)) cs.BreakSandbag();
                        // The sack bursts: a puff of sand, and a few heavy grains hop and drop.
                        FxView.Throw(effectRoot, W(sb.At), 4, PlaceholderArt.Fx("fx_smoke"), Sand, FeelPresets.Smoke, layout.CellSize,
                            0.3f, 0.9f, 0.6f, Mathf.PI / 2f, Mathf.PI, sb.At.X * 37 + sb.At.Y * 5, grows: true);
                        FxView.Throw(effectRoot, W(sb.At), 6, PlaceholderArt.Fx("fx_kernel"), Sand, FeelPresets.Kernels, layout.CellSize,
                            3f, 6f, 0.16f, Mathf.PI / 2f, Mathf.PI * 0.6f, sb.At.X * 11 + sb.At.Y * 29);
                    });
                    break;
                case CurtainOpened o:
                    Defer(o.At, () =>
                    {
                        if (cells.TryGetValue(o.At, out var co)) co.OpenCurtain();
                        // Scraps of velvet flutter off as the drapes part.
                        FxView.Throw(effectRoot, W(o.At), 6, PlaceholderArt.Fx("fx_velvet_bit"), Color.white, FeelPresets.Confetti, layout.CellSize,
                            2f, 4f, 0.26f, Mathf.PI / 2f, Mathf.PI * 0.7f, o.At.X * 19 + o.At.Y * 11);
                    });
                    break;
                case TapeCut t:
                    Defer(t.At, () =>
                    {
                        if (cells.TryGetValue(t.At, out var ct)) ct.SetTape(t.Remaining);
                        FxView.Throw(effectRoot, W(t.At), t.Remaining == 0 ? 6 : 3, PlaceholderArt.Fx("fx_spark"), PlaceholderArt.Ink, FeelPresets.Sparks,
                            layout.CellSize, 2f, 4f, 0.2f, Mathf.PI / 2f, Mathf.PI, t.At.X * 23 + t.At.Y * 5 + t.Remaining, heading: SparkHeading);
                    });
                    break;
                case PropCollected pc:
                {
                    // The can leaves through the bottom with a little gold burst.
                    Remove(pc.PieceId, pc.At);
                    effects.Add(EffectView.Burst(effectRoot, W(pc.At), layout.CellSize * 1.5f, Honey, PlaceholderArt.Fx("fx_ring")));
                    FxView.Throw(effectRoot, W(pc.At), 6, PlaceholderArt.Fx("fx_sparkle"), Color.white, FeelPresets.Motes, layout.CellSize,
                        1.2f, 2.6f, 0.3f, Mathf.PI / 2f, Mathf.PI, pc.At.X * 29 + pc.At.Y);
                    break;
                }
                case BoosterUsed b:
                    ShowBooster(b);
                    break;
                case DarkLit l:
                    Defer(l.At, () => { if (cells.TryGetValue(l.At, out var cl)) cl.SetDark(false); });
                    break;
                case MachineFired m:
                {
                    var min = W(m.Area[0]);
                    var max = min;
                    foreach (var cell in m.Area)
                    {
                        min = Vector2.Min(min, W(cell));
                        max = Vector2.Max(max, W(cell));
                    }
                    var half = Vector2.one * layout.CellSize * 0.5f;
                    var heat = Rect.MinMaxRect(min.x - half.x, min.y - half.y, max.x + half.x, max.y + half.y);
                    effects.Add(EffectView.Heat(effectRoot, heat, PlaceholderArt.Heat));
                    // Popped kernels tossed up out of the heat; they arc over and fall back as the drag lets them.
                    FxView.Throw(effectRoot, heat.center, 12, PlaceholderArt.Fx("fx_kernel"), Kernel, FeelPresets.Kernels, layout.CellSize,
                        4f, 8f, 0.32f, Mathf.PI / 2f, 0.8f, m.Target.X * 41 + m.Target.Y * 13);
                    break;
                }
                case NoMovesLeft _:
                    if (notice != null) notice.Show("No moves left — shuffling");
                    break;
                case GoalProgressed g:
                {
                    var from = goalSource;
                    if (goalCell.HasValue) Defer(goalCell.Value, () => GoalProgress?.Invoke(g, from));
                    else GoalProgress?.Invoke(g, from);
                    break;
                }
                case Shuffled sh:
                    foreach (var (id, to) in sh.Moves)
                        if (byId.TryGetValue(id, out var sv) && sv != null) sv.SwapTo(W(to));
                    RebuildOccupancy();
                    break;
            }
        }

        /// <summary>Where an event that can count toward a goal happened.</summary>
        private static bool SourceOf(BoardEvent e, out GridPos p)
        {
            switch (e)
            {
                case PieceCleared c: p = c.At; return true;
                case CardboardDamaged d: p = d.At; return true;
                case GelBroken gb: p = gb.At; return true;
                case SandbagBroken sb: p = sb.At; return true;
                case CurtainOpened o: p = o.At; return true;
                case TapeCut t: p = t.At; return true;
                case PropCollected pc: p = pc.At; return true;
                case DarkLit l: p = l.At; return true;
                default: p = default; return false;
            }
        }

        /// <summary>Two specials at once: a big flash, a shower of sparks, smoke, and the board takes the knock.</summary>
        private void ShowCombo(ComboActivated c)
        {
            var cell = layout.CellSize;
            var seed = c.At.X * 53 + c.At.Y * 29 + effects.Count;
            var spots = (c.A == SpecialKind.Spotlight ? 1 : 0) + (c.B == SpecialKind.Spotlight ? 1 : 0);
            var withPyro = c.A == SpecialKind.Pyro || c.B == SpecialKind.Pyro;
            var pyroPair = c.A == SpecialKind.Pyro && c.B == SpecialKind.Pyro;
            // Two fireworks clear 9×9: the flash spans the whole blast.
            effects.Add(EffectView.Burst(effectRoot, W(c.At), cell * (pyroPair ? 9f : 4.4f), Honey, PlaceholderArt.Fx("fx_flash")));
            if (spots == 2 || (spots == 1 && withPyro))
            {
                // Light bursts out in a plus: a shaft from the centre to each end of its row and column
                // (three cells wide when a firework rides along, as the rule clears three of each).
                var width = (spots == 2 ? 1.8f : 3.6f) * cell;
                foreach (var end in new[] { new GridPos(0, c.At.Y), new GridPos(board.Width - 1, c.At.Y), new GridPos(c.At.X, 0), new GridPos(c.At.X, board.Height - 1) })
                    if (end != c.At) effects.Add(EffectView.Beam(effectRoot, W(c.At), W(end), width, Honey, PlaceholderArt.Fx("fx_light_beam")));
            }
            FxView.Throw(effectRoot, W(c.At), 36, PlaceholderArt.Fx("fx_spark"), Ember, FeelPresets.Sparks, cell, 6f, 12f, 0.34f, 0f, Mathf.PI, seed, heading: SparkHeading);
            FxView.Throw(effectRoot, W(c.At), 8, PlaceholderArt.Fx("fx_smoke"), Smoke, FeelPresets.Smoke, cell, 0.5f, 1.4f, 1.1f,
                Mathf.PI / 2f, Mathf.PI, seed + 1, grows: true);
            Jolt(pyroPair ? 0.18f : 0.12f, seed);
        }

        private static readonly Color Honey = new Color(1f, 0.78f, 0.32f);  // stage light on a cream board
        private static readonly Color Ember = new Color(1f, 0.55f, 0.1f);   // sparks and dust in the light
        private const float SparkHeading = Mathf.PI / 4f;                   // the spark art flies up-right, tail behind
        private static readonly Color Smoke = new Color(0.75f, 0.73f, 0.72f, 0.35f);
        private static readonly Color Kernel = new Color(1f, 0.95f, 0.82f);
        private static readonly Color Sand = new Color(0.86f, 0.78f, 0.6f, 0.8f); // the ballast spilling from a broken sandbag
        private static readonly Color Fireball = new Color(1f, 0.5f, 0.12f);  // the flash pot's orange
        private static readonly Color Down = new Color(0.95f, 0.91f, 0.84f, 0.95f); // the pigeon's down: a shade off the cream tiles, so it reads

        private void ShowActivation(SpecialKind kind, GridPos origin, IReadOnlyList<GridPos> area, Wave wave, PieceView actor)
        {
            wave.Started = true;
            var rig = actor != null ? actor.Rig : null;
            var cell = layout.CellSize;
            var seed = origin.X * 73 + origin.Y * 19 + effects.Count;
            switch (kind)
            {
                case SpecialKind.Spotlight when area.Count > 0:
                    ShowSpotlight(origin, area, wave, actor, rig, seed);
                    break;
                case SpecialKind.Pyro:
                    ShowFlashPot(origin, wave, actor, rig, seed);
                    break;
                case SpecialKind.Clapper:
                    ShowClapper(origin, area, wave, actor, rig, seed);
                    break;
                case SpecialKind.Drone:
                    // Take-off: the rotor wash kicks up a little dust; the flight itself comes with DroneFlew.
                    wave.Reached = _ => true;
                    FxView.Throw(effectRoot, W(origin), 4, PlaceholderArt.Fx("fx_smoke"), Smoke, FeelPresets.Smoke, cell, 0.3f, 0.9f, 0.7f,
                        Mathf.PI / 2f, Mathf.PI, seed, grows: true);
                    break;
                default:
                    wave.Reached = _ => true;
                    if (actor != null) actor.Clear();
                    effects.Add(EffectView.Burst(effectRoot, W(origin), cell * 1.6f, new Color(1f, 0.97f, 0.85f)));
                    break;
            }
        }

        /// <summary>
        /// The lamp switches on: its lens glows and a shaft of warm stage light runs out to each end of its line. A piece pops
        /// as the head of the light reaches it and dust hangs where the light has passed. The lamp goes once both shafts are out.
        /// </summary>
        private void ShowSpotlight(GridPos origin, IReadOnlyList<GridPos> area, Wave wave, PieceView actor, SpecialRig rig, int seed)
        {
            var cell = layout.CellSize;
            var horizontal = area.All(p => p.Y == origin.Y);
            var low = horizontal ? new GridPos(0, origin.Y) : new GridPos(origin.X, 0);
            var high = horizontal ? new GridPos(board.Width - 1, origin.Y) : new GridPos(origin.X, board.Height - 1);
            var beam = PlaceholderArt.Fx("fx_light_beam");
            // Saturated honey light: a pale glow would vanish on the cream tiles.
            var toLow = low != origin ? EffectView.Shaft(effectRoot, W(origin), W(low), cell * 1.6f, Honey, beam) : null;
            var toHigh = high != origin ? EffectView.Shaft(effectRoot, W(origin), W(high), cell * 1.6f, Honey, beam) : null;
            if (toLow != null) effects.Add(toLow);
            if (toHigh != null) effects.Add(toHigh);
            effects.Add(EffectView.Burst(effectRoot, W(origin), cell * 1.5f, Honey, PlaceholderArt.Fx("fx_flash")));
            if (rig != null) rig.Light();
            wave.Reached = c =>
            {
                var shaft = (horizontal ? c.X < origin.X : c.Y < origin.Y) ? toLow : toHigh;
                return shaft == null || shaft.Peaked || shaft.Front >= (W(c) - W(origin)).magnitude;
            };
            foreach (var p in area)
            {
                var q = p;
                When(() => wave.Reached(q), () => FxView.Throw(effectRoot, W(q), 2, PlaceholderArt.Fx("fx_flash"), Ember, FeelPresets.Motes,
                    cell, 0.3f, 1f, 0.18f, 0f, Mathf.PI, seed + q.X * 7 + q.Y));
            }
            When(() => (toLow == null || toLow.Peaked) && (toHigh == null || toHigh.Peaked), () => { if (actor != null) actor.Clear(); });
        }

        /// <summary>
        /// The flash pot on a film set: its warning light flares and it squashes as the charge catches, then it goes off at the
        /// bottom of the squash. An orange fireball flares over it (in front of its own smoke), sparks shoot up and droop, smoke rolls upward, and a ring of
        /// heat runs out over the blast: a piece pops as the ring reaches it.
        /// </summary>
        private void ShowFlashPot(GridPos origin, Wave wave, PieceView actor, SpecialRig rig, int seed)
        {
            var cell = layout.CellSize;
            if (rig != null) rig.Charge();
            EffectView ring = null;
            var boomed = false;
            wave.Reached = c => boomed && (ring == null || ring.Peaked || ring.Radius >= (W(c) - W(origin)).magnitude);
            When(() => rig == null || rig.Boomed, () =>
            {
                boomed = true;
                if (actor != null) actor.Clear();
                var at = W(origin);
                // The ring reaches the far corners of the 5×5 (2.83 cells) as it peaks.
                ring = EffectView.Ring(effectRoot, at, cell * 6f, Fireball, PlaceholderArt.Fx("fx_ring"));
                effects.Add(ring);
                effects.Add(EffectView.Burst(effectRoot, at, cell * 3.4f, Fireball, PlaceholderArt.Fx("fx_flash")).OverParticles());
                effects.Add(EffectView.Burst(effectRoot, at, cell * 1.6f, new Color(1f, 0.95f, 0.8f), PlaceholderArt.Fx("fx_flash")).OverParticles());
                // Flash pots throw up, not out: a cone of sparks, and smoke that climbs.
                FxView.Throw(effectRoot, at, 20, PlaceholderArt.Fx("fx_spark"), Ember, FeelPresets.Sparks,
                    cell, 5f, 10f, 0.3f, Mathf.PI / 2f, 0.9f, seed, heading: SparkHeading);
                FxView.Throw(effectRoot, at, 7, PlaceholderArt.Fx("fx_smoke"), Smoke, FeelPresets.Smoke,
                    cell, 0.6f, 1.6f, 0.7f, Mathf.PI / 2f, 0.6f, seed + 1, grows: true);
                Jolt(0.06f, seed);
            });
        }

        /// <summary>
        /// The clapper snaps: a flick opens the arm and it slams onto the rail. On the strike a flash goes off at the slate, a
        /// thin line of light shoots to every target, and each target pops (with a few sparks) as its line arrives. The clapper
        /// goes once its arm has come to rest.
        /// </summary>
        private void ShowClapper(GridPos origin, IReadOnlyList<GridPos> area, Wave wave, PieceView actor, SpecialRig rig, int seed)
        {
            var cell = layout.CellSize;
            if (rig != null) rig.Snap();
            var struck = false;
            var lines = new Dictionary<GridPos, EffectView>();
            wave.Reached = c => struck && (!lines.TryGetValue(c, out var l) || l == null || l.Peaked || l.Front >= (W(c) - W(origin)).magnitude);
            When(() => rig == null || rig.Struck, () =>
            {
                struck = true;
                effects.Add(EffectView.Burst(effectRoot, W(origin), cell * 2f, Honey, PlaceholderArt.Fx("fx_flash")));
                foreach (var p in area)
                {
                    if (p == origin) continue;
                    var line = EffectView.Shaft(effectRoot, W(origin), W(p), cell * 0.32f, Honey, PlaceholderArt.Fx("fx_light_beam"));
                    lines[p] = line;
                    effects.Add(line);
                    var q = p;
                    When(() => wave.Reached(q), () => FxView.Throw(effectRoot, W(q), 4, PlaceholderArt.Fx("fx_spark"), Ember, FeelPresets.Sparks,
                        cell, 1.5f, 4f, 0.2f, 0f, Mathf.PI, seed + q.X * 7 + q.Y * 3, heading: SparkHeading));
                }
                Jolt(0.035f, seed);
            });
            When(() => rig == null || rig.Rested, () => { if (actor != null) actor.Clear(); });
        }

        /// <summary>Null when every piece view sits on its model cell; otherwise what differs. Used by PlayMode tests.</summary>
        public string CompareWithModel(Board model)
        {
            var live = byId.Values.Where(v => v != null).ToList();
            var pieces = model.AllPositions().Where(p => model[p].Piece != null).ToList();
            if (live.Count != pieces.Count) return $"{live.Count} views for {pieces.Count} pieces";
            foreach (var p in pieces)
            {
                var id = model[p].Piece.Id;
                if (!byId.TryGetValue(id, out var v) || v == null) return $"no view for {model[p].Piece} at {p}";
                if ((v.Position - W(p)).magnitude > layout.CellSize * 0.01f) return $"{model[p].Piece} drawn at {v.Position}, model {p}";
            }
            return null;
        }

        private PieceView Spawn(Piece piece, GridPos cell, Vector2 pos, bool register = true)
        {
            var go = new GameObject(piece.ToString());
            go.transform.SetParent(pieceRoot, false);
            var view = go.AddComponent<PieceView>();
            view.Init(piece, pos, layout.CellSize, 3);
            if (register)
            {
                byId[piece.Id] = view;
                at[cell] = view;
            }
            return view;
        }

        /// <summary>
        /// Takes the piece off the board. It shrinks away at once, or with <paramref name="waitForEffect"/> when the effect
        /// that hit it reaches it; either way the step waits for it to be gone.
        /// </summary>
        private void Remove(int pieceId, GridPos cell, bool waitForEffect = false)
        {
            var v = Hold(pieceId, cell);
            if (v == null) return;
            if (waitForEffect) Defer(cell, () => { if (v != null) v.Clear(); });
            else v.Clear();
        }

        /// <summary>Takes the piece off the board in the view's books but leaves it drawn; the step waits until it is gone.</summary>
        private PieceView Hold(int pieceId, GridPos cell)
        {
            PieceView v = null;
            if (byId.TryGetValue(pieceId, out v) && v != null)
            {
                if (v.Piece.IsSpecial) gone[pieceId] = v.Piece.Special;
                byId.Remove(pieceId);
                leaving.Add(v);
            }
            if (at.TryGetValue(cell, out var occupant) && (occupant == null || occupant == v)) at.Remove(cell);
            return v;
        }

        /// <summary>Runs <paramref name="act"/> once <paramref name="ready"/> holds (checked every frame); the step waits for it.</summary>
        private void When(System.Func<bool> ready, System.Action act) => holds.Add((ready, act));

        /// <summary>Runs <paramref name="act"/> when the newest effect of this step that covers <paramref name="cell"/> reaches it; at once if none does.</summary>
        private void Defer(GridPos cell, System.Action act)
        {
            for (var i = waves.Count - 1; i >= 0; i--)
            {
                var w = waves[i];
                if (!w.Area.Contains(cell)) continue;
                When(() => w.Reached(cell), act);
                return;
            }
            foreach (var w in landings)
            {
                if (!w.Area.Contains(cell) || w.Reached(cell)) continue;
                When(() => w.Reached(cell), act);
                return;
            }
            act();
        }

        /// <summary>The drone (or its stand-in) takes off for <paramref name="to"/>; its camera flash goes off when it lands.</summary>
        private void Launch(PieceView flyer, GridPos to)
        {
            if (flyer == null) return;
            flyer.FlyTo(W(to));
            flyer.ClearOnArrival();
            if (flyer.Rig != null) flyer.Rig.TakeOff(effectRoot, W(to));
            strikes.Add((flyer, to));
        }

        private void RemoveAt(GridPos cell)
        {
            if (at.TryGetValue(cell, out var v) && v != null) Remove(v.Piece.Id, cell);
        }

        private void Place(GridPos cell, PieceView v)
        {
            if (v == null) at.Remove(cell);
            else at[cell] = v;
        }

        private void RebuildOccupancy()
        {
            at.Clear();
            foreach (var p in board.AllPositions())
                if (board[p].Piece != null && byId.TryGetValue(board[p].Piece.Id, out var v) && v != null)
                    at[p] = v;
        }

        private Transform NewRoot(string rootName)
        {
            var go = new GameObject(rootName);
            go.transform.SetParent(transform, false);
            return go.transform;
        }

        private SpecialKind KindOf(int pieceId) =>
            byId.TryGetValue(pieceId, out var v) && v != null ? v.Piece.Special
            : gone.TryGetValue(pieceId, out var kind) ? kind : SpecialKind.None;

        private Vector2 W(GridPos p) => layout.CellToWorld(p);

        /// <summary>A booster's flourish: the clapper snaps on one tile, the boom sweeps a row, the dolly rolls a column.</summary>
        private void ShowBooster(BoosterUsed b)
        {
            var cell = layout.CellSize;
            var seed = b.At.X * 41 + b.At.Y * 7 + effects.Count;
            switch (b.Kind)
            {
                case BoosterKind.ClapperSnap:
                    effects.Add(EffectView.Burst(effectRoot, W(b.At), cell * 2f, Honey, PlaceholderArt.Fx("fx_flash")));
                    FxView.Throw(effectRoot, W(b.At), 14, PlaceholderArt.Fx("fx_spark"), Ember, FeelPresets.Sparks, cell, 4f, 8f, 0.28f, 0f, Mathf.PI, seed, heading: SparkHeading);
                    Jolt(0.05f, seed);
                    break;
                case BoosterKind.BoomMic:
                case BoosterKind.CameraDolly:
                {
                    var row = b.Kind == BoosterKind.BoomMic;
                    var from = row ? new GridPos(0, b.At.Y) : new GridPos(b.At.X, 0);
                    var to = row ? new GridPos(board.Width - 1, b.At.Y) : new GridPos(b.At.X, board.Height - 1);
                    effects.Add(EffectView.Beam(effectRoot, W(from), W(to), cell * 1.4f, Honey, PlaceholderArt.Fx("fx_light_beam")));
                    FxView.Throw(effectRoot, W(b.At), 10, PlaceholderArt.Fx("fx_smoke"), Smoke, FeelPresets.Smoke, cell, 0.5f, 1.2f, 0.8f,
                        Mathf.PI / 2f, Mathf.PI, seed, grows: true);
                    break;
                }
            }
        }
    }
}
