using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Match3.Core;
using Match3.Game;
using Match3.Motion;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Match3.PlayTests
{
    /// <summary>Loads the real Main scene and plays moves through the real input, view and rules.</summary>
    public class SmokeTests
    {
        private const int FrameCap = 1200;
        /// <summary>The recorded music and voice lines are not part of the public repository.</summary>
        private const string NoRecordedAudio = "The recorded audio is not in the public repository.";
        private GameController controller;
        private LevelAsset level;
        private bool powersDefault;

        /// <summary>The power bar is off for now: tests of the boosters and the machine switch it on and start the level again.</summary>
        private IEnumerator WithPowers()
        {
            GameController.PowersOn = true;
            controller.StartLevel(level);
            yield return null;
        }

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.captureDeltaTime = 1f / 60f; // fixed frame time: frame counts mean the same on any machine
            powersDefault = GameController.PowersOn;
            MotionSettings.ReducedMotion = false;
            // Every guide and New on set card already seen: tests that need them reset this themselves.
            foreach (var f in NewOnSet.All) Tutorial.MarkSeen(f.Key);
            for (var i = 0; i < Tutorial.GuidedLevels; i++) Tutorial.Guided(i);
            Wallet.Reset();
            BoosterBag.Reset();
            SceneManager.LoadScene("Main");
            yield return null;
            controller = Object.FindFirstObjectByType<GameController>();
            Assert.IsNotNull(controller, "GameController missing from Main scene");
            level = ScriptableObject.CreateInstance<LevelAsset>();
            level.levelName = "Test";
            level.width = 7;
            level.height = 7;
            level.layout = string.Join("\n", System.Linq.Enumerable.Repeat("_ _ _ _ _ _ _", 7));
            level.colorCount = 5;
            level.moves = 30;
            level.goals = new List<GoalEntry> { new GoalEntry { type = GoalType.CollectColor, color = PieceColor.Red, target = 500 } };
            level.seed = 3;
            controller.StartLevel(level);
            yield return null;
        }

        [TearDown]
        public void TearDown()
        {
            Time.captureDeltaTime = 0f;
            GameController.PowersOn = powersDefault;
            MotionSettings.ReducedMotion = false;
            Sfx.SoundOn = true;
            Sfx.HapticsOn = true;
            Music.SetOn(true);
            PlayerPrefs.DeleteKey(Music.Key);
            PlayerPrefs.DeleteKey(Sfx.SoundKey);
            PlayerPrefs.DeleteKey(Sfx.HapticsKey);
            Progress.Reset();
            Studio.Reset();
            Wallet.Reset();
            BoosterBag.Reset();
            Tutorial.Reset();
            Voice.On = true;
        }

        private void PlayOneMove()
        {
            var m = MoveFinder.FindAny(controller.Game.Board).Value;
            if (m.a == m.b) controller.input.Tap(m.a);
            else controller.input.Swipe(m.a, m.b);
        }

        private IEnumerator WaitUntilIdle(int cap = FrameCap)
        {
            var frames = 0;
            yield return null;
            while (controller.Busy)
            {
                if (++frames > cap) Assert.Fail($"move still animating after {cap} frames");
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator PlayingLevel_FiveMoves_NoErrors_ViewMatchesModel()
        {
            for (var i = 0; i < 5; i++)
            {
                var before = controller.Game.MovesLeft;
                PlayOneMove();
                yield return WaitUntilIdle();
                Assert.AreEqual(before - 1, controller.Game.MovesLeft, $"move {i} was not accepted");
                Assert.IsNull(controller.boardView.CompareWithModel(controller.Game.Board), $"after move {i}");
            }
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator InputDuringPlayback_IsIgnored()
        {
            var before = controller.Game.MovesLeft;
            PlayOneMove();
            yield return null;
            Assert.IsTrue(controller.Busy, "the move should be animating");
            var m = MoveFinder.FindAny(controller.Game.Board);
            if (m.HasValue)
            {
                controller.input.Swipe(m.Value.a, m.Value.b);
                controller.input.Tap(m.Value.a);
            }
            yield return WaitUntilIdle();
            Assert.AreEqual(before - 1, controller.Game.MovesLeft);
            Assert.IsNull(controller.boardView.CompareWithModel(controller.Game.Board));
        }

        [UnityTest]
        public IEnumerator ReducedMotion_FinishesInAFewFrames()
        {
            MotionSettings.ReducedMotion = true;
            PlayOneMove();
            yield return WaitUntilIdle(40);
            Assert.IsNull(controller.boardView.CompareWithModel(controller.Game.Board));
        }

        [UnityTest]
        public IEnumerator BackDuringAnimation_ThenNewLevel_AcceptsMoves()
        {
            var flow = Object.FindFirstObjectByType<AppFlow>();
            PlayOneMove();
            yield return null;
            Assert.IsTrue(controller.Busy, "the move should be animating");
            flow.ShowLevelSelect();
            yield return null;
            controller.StartLevel(level);
            yield return null;
            var before = controller.Game.MovesLeft;
            PlayOneMove();
            yield return WaitUntilIdle();
            Assert.AreEqual(before - 1, controller.Game.MovesLeft, "input froze after leaving mid-animation");
        }

        [UnityTest]
        public IEnumerator MovesLabel_DropsWhenMoveAccepted()
        {
            var before = controller.Game.MovesLeft;
            PlayOneMove();
            yield return null;
            Assert.IsTrue(controller.Busy);
            Assert.AreEqual((before - 1).ToString(), controller.hud.MovesLabel, "HUD should update when the move is accepted, not after playback");
            yield return WaitUntilIdle();
        }

        [UnityTest]
        public IEnumerator PieceView_PopIn_IsPlacedBeforeSettled()
        {
            var go = new GameObject("probe");
            var view = go.AddComponent<PieceView>();
            view.Init(Piece.Colored(1, PieceColor.Red), Vector2.zero, 1f, 3);
            view.PopIn();
            yield return null;
            Assert.IsTrue(view.Placed, "a piece sitting on its cell is placed even while it pops");
            Assert.IsFalse(view.Settled);
            Object.Destroy(go);
        }

        [UnityTest]
        public IEnumerator NoMovesNotice_ShowsDuringPlayback_ThenCloses()
        {
            var board = controller.boardView;
            Assert.IsNotNull(board.notice, "notice view missing from Main scene");
            controller.StartCoroutine(board.Play(new BoardEvent[] { new NoMovesLeft(), new StepEnd() }));
            yield return null;
            Assert.IsTrue(board.notice.IsOpen, "notice should open on NoMovesLeft");
            var frames = 0;
            while (board.IsPlaying && ++frames < FrameCap) yield return null;
            Assert.Greater(frames, 3, "the step should wait for the notice to open");
            Assert.IsFalse(board.notice.IsOpen, "notice should close once the move finished");
        }

        [UnityTest]
        public IEnumerator Hud_GoalChipsAreVisible()
        {
            yield return null;
            var row = controller.hud.goalRow;
            Assert.Greater(row.childCount, 0, "no goal chips");
            foreach (RectTransform chip in row)
            {
                Assert.Greater(chip.rect.width, 1f, "goal chip has no width");
                Assert.Greater(chip.rect.height, 1f, "goal chip has no height");
                var icon = (RectTransform)chip.Find("icon");
                Assert.Greater(icon.rect.width, 1f, "goal icon has no size");
            }
        }

        [UnityTest]
        public IEnumerator Hud_ShowsMovesLeft()
        {
            var hud = controller.hud;
            Assert.IsNotNull(hud, "HUD missing");
            PlayOneMove();
            yield return WaitUntilIdle();
            Assert.AreEqual(controller.Game.MovesLeft.ToString(), hud.MovesLabel);
        }

        [UnityTest]
        public IEnumerator Board_PiecesAreMaskedToTheBoard()
        {
            yield return null;
            var masks = controller.boardView.GetComponentsInChildren<SpriteMask>();
            Assert.IsNotEmpty(masks, "no sprite mask on the board");
            var board = controller.boardView.Layout.BoardRect;
            var b = masks[0].bounds;
            foreach (var m in masks) b.Encapsulate(m.bounds); // on a full rectangle the cells' masks cover the whole board
            Assert.LessOrEqual(b.min.x, board.xMin + 1e-3f);
            Assert.GreaterOrEqual(b.max.x, board.xMax - 1e-3f);
            Assert.LessOrEqual(b.min.y, board.yMin + 1e-3f);
            Assert.GreaterOrEqual(b.max.y, board.yMax - 1e-3f);
            Assert.Less(b.max.y, board.yMax + controller.boardView.Layout.CellSize * 0.5f, "mask must stop above the board, so new pieces enter from its edge");
            PlayOneMove();
            yield return null; // new pieces are spawned during the move
            foreach (var piece in controller.boardView.GetComponentsInChildren<PieceView>())
                Assert.AreEqual(SpriteMaskInteraction.VisibleInsideMask, piece.GetComponent<SpriteRenderer>().maskInteraction, piece.name);
            yield return WaitUntilIdle();
        }

        /// <summary>
        /// A shaped board: notched corners, a stepped top and a column split by a hole. Pieces are shown only through the
        /// masks, so the masks must cover every playable cell and nothing else (no gap, nothing above the board).
        /// </summary>
        [UnityTest]
        public IEnumerator ShapedBoard_PiecesShowOnlyOverItsCells_WhileTheyFallAndSlide()
        {
            level.layout = string.Join("\n", new[]
            {
                ". . _ _ _ . .",
                ". _ _ _ _ _ .",
                "_ _ _ _ _ _ _",
                "_ _ _ . _ _ _",
                "_ _ _ . _ _ _",
                ". _ _ _ _ _ .",
                ". . _ _ _ . .",
            });
            controller.StartLevel(level);
            yield return null;
            var view = controller.boardView;
            var layout = view.Layout;
            var model = controller.Game.Board;
            bool Playable(Vector2 w) => layout.TryWorldToCell(w, out var p) && model[p].Kind != CellKind.Gap;
            void CheckMasks(string when)
            {
                var masks = view.GetComponentsInChildren<SpriteMask>();
                Assert.IsNotEmpty(masks);
                var inset = layout.CellSize * 0.03f; // the masks overlap by a hair so no seam shows between cells
                foreach (var m in masks)
                {
                    var b = m.bounds;
                    for (var i = 0; i <= 4; i++)
                    for (var j = 0; j <= 4; j++)
                    {
                        var w = new Vector2(Mathf.Lerp(b.min.x + inset, b.max.x - inset, i / 4f), Mathf.Lerp(b.min.y + inset, b.max.y - inset, j / 4f));
                        Assert.IsTrue(Playable(w), $"{when}: a mask reaches over {w}, outside the board's cells, so a piece would show there");
                    }
                }
                foreach (var p in model.AllPositions())
                {
                    if (model[p].Kind == CellKind.Gap) continue;
                    var c = layout.CellToWorld(p);
                    var covered = false;
                    foreach (var m in masks) covered |= m.bounds.Contains(new Vector3(c.x, c.y, m.bounds.center.z));
                    Assert.IsTrue(covered, $"{when}: cell {p} has no mask, its piece would vanish");
                }
            }
            CheckMasks("at the start");
            // Moves refill through the notches, down the split column's halves and diagonally round the hole.
            for (var move = 0; move < 4; move++)
            {
                if (!MoveFinder.FindAny(controller.Game.Board).HasValue) break;
                PlayOneMove();
                yield return null;
                foreach (var piece in view.GetComponentsInChildren<PieceView>())
                    Assert.AreEqual(SpriteMaskInteraction.VisibleInsideMask, piece.GetComponent<SpriteRenderer>().maskInteraction, piece.name);
                yield return WaitUntilIdle();
                CheckMasks($"after move {move + 1}");
                Assert.IsNull(view.CompareWithModel(controller.Game.Board), $"after move {move + 1}");
            }
        }

        [UnityTest]
        public IEnumerator ScreenChange_RelaysTheBoard()
        {
            var before = controller.boardView.Layout.CellSize;
            controller.ApplyScreen(new Vector2(Screen.width * 2f, Screen.height * 2f), new Rect(0, 0, Screen.width * 2f, Screen.height * 2f));
            yield return null;
            Assert.AreEqual(before * 2f, controller.boardView.Layout.CellSize, before * 0.02f, "board should follow the new screen size");
            Assert.IsNull(controller.boardView.CompareWithModel(controller.Game.Board));
            PlayOneMove();
            yield return WaitUntilIdle();
            Assert.IsNull(controller.boardView.CompareWithModel(controller.Game.Board), "input must map to the new layout");
        }

        [UnityTest]
        public IEnumerator ScreenChange_DuringMove_WaitsForTheMoveToFinish()
        {
            var before = controller.boardView.Layout.CellSize;
            PlayOneMove();
            yield return null;
            Assert.IsTrue(controller.Busy);
            controller.ApplyScreen(new Vector2(Screen.width * 2f, Screen.height * 2f), new Rect(0, 0, Screen.width * 2f, Screen.height * 2f));
            yield return null;
            Assert.AreEqual(before, controller.boardView.Layout.CellSize, 1e-5f, "relayout must not cut a move short");
            yield return WaitUntilIdle();
            yield return null;
            Assert.AreEqual(before * 2f, controller.boardView.Layout.CellSize, before * 0.02f);
            Assert.IsNull(controller.boardView.CompareWithModel(controller.Game.Board));
        }

        [UnityTest]
        public IEnumerator LevelSelect_ListScrolls()
        {
            yield return null;
            var select = Object.FindFirstObjectByType<LevelSelectView>(FindObjectsInactive.Include);
            var scroll = select.list.GetComponentInParent<ScrollRect>(true);
            Assert.IsNotNull(scroll, "level list should sit in a scroll view, so any number of levels fits any screen");
            Assert.AreSame(select.list, scroll.content);
            Assert.IsTrue(scroll.vertical);
            Assert.IsFalse(scroll.horizontal);
            var fitter = select.list.GetComponent<ContentSizeFitter>();
            Assert.IsNotNull(fitter);
            Assert.AreEqual(ContentSizeFitter.FitMode.PreferredSize, fitter.verticalFit);
        }

        [UnityTest]
        public IEnumerator Backdrop_CoversTheScreen_BehindTheBoard()
        {
            yield return null;
            var backdrop = Object.FindFirstObjectByType<Backdrop>();
            Assert.IsNotNull(backdrop, "no backdrop");
            var r = backdrop.GetComponent<SpriteRenderer>();
            Assert.IsTrue(r.enabled);
            var cam = controller.cam;
            var h = cam.orthographicSize * 2f;
            var view = new Rect((Vector2)cam.transform.position - new Vector2(h * cam.aspect, h) * 0.5f, new Vector2(h * cam.aspect, h));
            Assert.LessOrEqual(r.bounds.min.x, view.xMin + 1e-3f);
            Assert.GreaterOrEqual(r.bounds.max.x, view.xMax - 1e-3f);
            Assert.LessOrEqual(r.bounds.min.y, view.yMin + 1e-3f);
            Assert.GreaterOrEqual(r.bounds.max.y, view.yMax - 1e-3f);
            Assert.Less(r.sortingOrder, -1, "backdrop must sit behind the board panel");
        }

        [UnityTest]
        public IEnumerator Hud_Viewfinder_MovesLeft_TargetMiddle_DirectorRight()
        {
            yield return null;
            var hud = controller.hud;
            var bar = hud.GetComponent<Image>();
            Assert.IsTrue(bar == null || bar.color.a == 0f, "the HUD bar must not hide the stage behind it");
            var moves = WorldRect(hud.movesPlate);
            var goals = WorldRect(hud.goalRow);
            var director = WorldRect((RectTransform)hud.director.transform);
            Assert.Less(moves.xMax, goals.xMin, "the moves on the left, clear of the goals");
            Assert.Less(goals.xMax, director.xMin, "the director on the right, clear of the goals");
            Assert.Less(WorldRect((RectTransform)hud.rec.transform).xMax, WorldRect(hud.movesCaption.rectTransform).center.x, "REC beside \"Moves\"");
            Assert.Less(WorldRect((RectTransform)hud.meter[0].transform).yMax, director.yMin, "the level meter under the portrait");
            // The viewfinder: four corner brackets and the crosshair under the goals.
            Assert.AreEqual(4, hud.GetComponentsInChildren<RectTransform>(true).Count(t => t.name == "bracket h"), "four corner brackets");
            var cross = hud.transform.GetComponentsInChildren<RectTransform>(true).First(t => t.name == "crosshair");
            Assert.Less(WorldRect(cross).yMax, goals.yMin, "the crosshair line under the goals");
            // No arch, no ribbon tabs, no cream cards: the old three-card band is gone.
            Assert.IsEmpty(hud.GetComponentsInChildren<ArchShape>(true), "no gilded arch");
            Assert.IsFalse(hud.GetComponentsInChildren<Image>(true).Any(i => i.sprite != null && i.sprite == PlaceholderArt.Ribbon()), "no ribbon tabs");
        }

        [UnityTest]
        public IEnumerator Hud_TargetAndMoves_OnCaptionedCards_HomeInTheCorner()
        {
            yield return null;
            var hud = controller.hud;
            Assert.AreEqual("Target", hud.targetCaption.text, "the call sheet's header");
            Assert.AreEqual("Moves", hud.movesCaption.text, "the counter's caption");
            var home = new Vector3[4];
            ((RectTransform)hud.back.transform).GetWorldCorners(home);
            var bar = new Vector3[4];
            ((RectTransform)hud.transform).GetWorldCorners(bar);
            Assert.Less(home[1].y, bar[0].y, "the way home has left the top bar");
            Assert.IsTrue(hud.back.gameObject.activeInHierarchy, "it shows during a level");
            Flow.ShowHome();
            yield return null;
            Assert.IsFalse(hud.back.gameObject.activeInHierarchy, "and leaves with the bar");
        }

        [UnityTest]
        public IEnumerator Hud_GoalPills_OnePerGoal_ShareTheRow_CountsReadable()
        {
            var colors = new[] { PieceColor.Red, PieceColor.Blue, PieceColor.Green };
            for (var n = 1; n <= 3; n++)
            {
                level.goals = new List<GoalEntry>();
                for (var i = 0; i < n; i++) level.goals.Add(new GoalEntry { type = GoalType.CollectColor, color = colors[i], target = 60 });
                controller.StartLevel(level);
                yield return null;
                Canvas.ForceUpdateCanvases();
                var hud = controller.hud;
                Assert.AreEqual(n, hud.GoalCount, $"{n} goals, {n} pills");
                var row = WorldRect(hud.goalRow);
                for (var i = 0; i < n; i++)
                {
                    var pill = WorldRect(hud.GoalPill(i));
                    Assert.GreaterOrEqual(pill.xMin, row.xMin - 0.5f, $"pill {i} of {n} in the row");
                    Assert.LessOrEqual(pill.xMax, row.xMax + 0.5f, $"pill {i} of {n} in the row");
                    if (i > 0) Assert.Greater(pill.xMin, WorldRect(hud.GoalPill(i - 1)).xMax - 0.5f, "side by side");
                    var count = hud.GoalBadge(i).GetComponent<Text>();
                    Assert.AreEqual("60", count.text);
                    Assert.GreaterOrEqual(count.cachedTextGenerator.fontSizeUsedForBestFit, HudView.CountMin, $"{n} goals: the count reads at a glance");
                }
            }
        }

        [UnityTest]
        public IEnumerator CollectedGoal_FliesOntoItsPill_TheCountDropsWhenItLands()
        {
            level.goals = new List<GoalEntry>
            {
                new GoalEntry { type = GoalType.CollectColor, color = PieceColor.Red, target = 20 },
                new GoalEntry { type = GoalType.CollectColor, color = PieceColor.Blue, target = 20 },
            };
            controller.StartLevel(level);
            yield return null;
            var hud = controller.hud;
            var first = hud.GoalLabel(0);
            var before = controller.Game.Goals[1].Remaining;
            hud.Collect(1, before - 1, new Vector2(Screen.width * 0.5f, Screen.height * 0.4f));
            Assert.AreEqual(1, hud.Flying, "a token flies");
            Assert.AreEqual(before.ToString(), hud.GoalLabel(1), "the count waits for it");
            var frames = 0;
            while (hud.Flying > 0 && ++frames < 240) yield return null;
            Assert.AreEqual(0, hud.Flying, "the token lands");
            Assert.AreEqual((before - 1).ToString(), hud.GoalLabel(1), "and the count drops");
            Assert.AreEqual(first, hud.GoalLabel(0), "the other row is untouched");
            Assert.IsTrue(WorldRect(hud.GoalPill(1)).Contains(hud.LastLanding), "it landed on its own pill");
            Assert.IsFalse(WorldRect(hud.GoalPill(0)).Contains(hud.LastLanding), "not on the first");
        }

        [UnityTest]
        public IEnumerator CollectedGoal_ReducedMotion_CountsAtOnce()
        {
            MotionSettings.ReducedMotion = true;
            yield return null;
            var hud = controller.hud;
            var before = controller.Game.Goals[0].Remaining;
            hud.Collect(0, before - 1, new Vector2(Screen.width * 0.5f, Screen.height * 0.4f));
            Assert.AreEqual(0, hud.Flying);
            Assert.AreEqual((before - 1).ToString(), hud.GoalLabel(0));
        }

        [UnityTest]
        public IEnumerator FewMoves_ACalloutShowsOnce_ThenCloses()
        {
            yield return null;
            var hud = controller.hud;
            hud.SetMoves(6);
            Assert.IsFalse(hud.fewCallout.IsOpen);
            hud.SetMoves(5);
            Assert.IsTrue(hud.fewCallout.IsOpen, "dropping into the few says so");
            Assert.AreEqual("5 moves left", hud.fewLabel.text);
            var frames = 0;
            while (hud.fewCallout.IsOpen && ++frames < 240) yield return null;
            Assert.IsFalse(hud.fewCallout.IsOpen, "and the callout goes again");
            hud.SetMoves(4);
            Assert.IsFalse(hud.fewCallout.IsOpen, "once per level");
        }

        [UnityTest]
        public IEnumerator PowersOff_NoBarUnderTheBoard_NoMachineCard()
        {
            GameController.PowersOn = false;
            controller.StartLevel(level);
            yield return null;
            Assume.That(level.machines, Is.GreaterThan(0), "the level keeps its machine charge");
            Assert.IsFalse(controller.machine.gameObject.activeSelf, "no machine button while the bar is off");
            Assert.IsFalse(controller.boosters.gameObject.activeSelf, "no boosters while the bar is off");
            Assert.AreEqual(level.machines, controller.Game.MachinesLeft, "the level data are untouched");
            Tutorial.Reset();
            foreach (var f in NewOnSet.All) if (f != NewOnSet.Machine) Tutorial.MarkSeen(f.Key);
            Assert.IsNull(NewOnSet.FirstUnseen(level), "no machine card while the bar is off");
            GameController.PowersOn = true;
            Assert.AreSame(NewOnSet.Machine, NewOnSet.FirstUnseen(level), "and it comes back with the bar");
        }

        [UnityTest]
        public IEnumerator NoMachine_NoDeadButton_TheBoostersCloseUp()
        {
            GameController.PowersOn = true;
            level.machines = 0;
            controller.StartLevel(level);
            yield return null;
            Assert.IsFalse(controller.machine.gameObject.activeSelf, "no machine button on a level without one");
            for (var i = 0; i < 4; i++)
                Assert.AreEqual(BoosterBarView.WithoutMachine[i], ((RectTransform)controller.boosters.buttons[i].transform).anchoredPosition.x);
        }

        [UnityTest]
        public IEnumerator Boosters_CountOnABadge_PriceWithACoinWhenEmpty_HintWhileArmed()
        {
            yield return WithPowers();
            var bar = controller.boosters;
            var kind = BoosterBag.All[0];
            Assert.AreEqual(BoosterBag.Count(kind).ToString(), bar.counts[0].text);
            Assert.IsFalse(bar.coins[0].gameObject.activeSelf);
            Assert.IsFalse(bar.hint.activeSelf);
            controller.ArmBooster(kind);
            Assert.IsTrue(bar.hint.activeSelf, "an armed booster asks for a tile");
            controller.ArmBooster(kind);
            Assert.IsFalse(bar.hint.activeSelf);
            while (BoosterBag.Count(kind) > 0) BoosterBag.Take(kind);
            bar.Refresh();
            Assert.AreEqual(Wallet.BoosterCost.ToString(), bar.counts[0].text, "empty: the price");
            Assert.IsTrue(bar.coins[0].gameObject.activeSelf, "with a coin beside it");
        }

        [UnityTest]
        public IEnumerator HudGear_MidLevel_OpensTheMenu_LeavingAsksFirst_AndCostsALife()
        {
            var flow = Flow;
            flow.StartLevel(0);
            yield return null;
            var lives = Wallet.Lives;
            controller.hud.back.onClick.Invoke();
            Assert.IsTrue(flow.menu.IsOpen, "the gear opens the settings card over the level");
            Assert.IsNotNull(flow.menu.leave, "with a way out of the take");
            Assert.IsFalse(controller.input.Enabled, "the board waits while the menu is up");
            flow.menu.done.onClick.Invoke();
            Assert.IsFalse(flow.menu.IsOpen);
            Assert.IsTrue(controller.input.Enabled, "closing the menu gives the board back");
            controller.hud.back.onClick.Invoke();
            flow.menu.leave.onClick.Invoke();
            Assert.IsFalse(flow.menu.IsOpen);
            Assert.IsTrue(flow.leave.IsOpen, "leaving a take asks first");
            Assert.IsFalse(controller.input.Enabled, "the board waits while the card is up");
            flow.leave.stay.onClick.Invoke();
            Assert.IsFalse(flow.leave.IsOpen);
            Assert.IsTrue(controller.input.Enabled, "keep playing gives the board back");
            Assert.AreEqual(lives, Wallet.Lives, "staying costs nothing");
            controller.hud.back.onClick.Invoke();
            flow.menu.leave.onClick.Invoke();
            flow.leave.leave.onClick.Invoke();
            yield return null;
            Assert.IsTrue(flow.home.IsOpen, "leaving goes home");
            Assert.AreEqual(lives - 1, Wallet.Lives, "and costs a life");
        }

        [UnityTest]
        public IEnumerator SmallButtons_AnswerAFingerSizedArea()
        {
            yield return null;
            foreach (var b in new[] { controller.hud.back, Flow.levelStart.close })
            {
                var hit = (RectTransform)b.transform.Find("hit");
                Assert.IsNotNull(hit, b.name + " needs a larger hit area");
                Assert.GreaterOrEqual(hit.rect.width, 132f);
                Assert.GreaterOrEqual(hit.rect.height, 132f);
                Assert.IsTrue(hit.GetComponent<Image>().raycastTarget);
            }
        }

        [UnityTest]
        public IEnumerator Scene_HasOneAudioListener()
        {
            yield return null;
            Assert.AreEqual(1, Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Length, "without a listener nothing is heard");
        }

        [UnityTest]
        public IEnumerator Move_PlaysSounds()
        {
            Sfx.SoundOn = true;
            var before = Sfx.Played;
            PlayOneMove();
            yield return WaitUntilIdle();
            Assert.Greater(Sfx.Played, before, "a move should be heard");
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator SoundOff_MoveIsSilent()
        {
            Sfx.SoundOn = false;
            var before = Sfx.Played;
            PlayOneMove();
            yield return WaitUntilIdle();
            Assert.AreEqual(before, Sfx.Played);
        }

        [UnityTest]
        public IEnumerator Buttons_ClickAudibly()
        {
            yield return null;
            Assert.IsNotNull(controller.hud.back.GetComponent<ClickSound>(), "buttons should tick when pressed");
            var before = Sfx.Played;
            controller.hud.back.GetComponent<ClickSound>().Click();
            Assert.AreEqual(before + 1, Sfx.Played);
        }

        [UnityTest]
        public IEnumerator Machine_ArmThenTap_HeatsTheArea_WithoutSpendingAMove()
        {
            yield return WithPowers();
            var machine = controller.machine;
            Assert.IsNotNull(machine, "no machine button");
            Assert.IsTrue(machine.gameObject.activeInHierarchy, "the machine shows during a level");
            Assert.AreEqual("1", machine.count.text);
            machine.button.onClick.Invoke();
            Assert.IsTrue(controller.MachineArmed);
            Assert.IsTrue(machine.hint.activeSelf, "aiming shows the hint");
            var moves = controller.Game.MovesLeft;
            controller.input.Tap(new GridPos(3, 3));
            yield return null;
            Assert.IsTrue(controller.Busy, "the heat plays like a move");
            yield return WaitUntilIdle();
            Assert.AreEqual(moves, controller.Game.MovesLeft, "a rescue costs no move");
            Assert.AreEqual(0, controller.Game.MachinesLeft);
            Assert.IsFalse(controller.MachineArmed);
            Assert.IsFalse(machine.hint.activeSelf);
            Assert.IsFalse(machine.button.interactable, "no charge left");
            Assert.AreEqual("0", machine.count.text);
            Assert.IsNull(controller.boardView.CompareWithModel(controller.Game.Board));
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator Machine_TappedTwice_Disarms_AndTheBoardMovesAsUsual()
        {
            yield return WithPowers();
            controller.ToggleMachine();
            controller.ToggleMachine();
            Assert.IsFalse(controller.MachineArmed);
            var before = controller.Game.MovesLeft;
            PlayOneMove();
            yield return WaitUntilIdle();
            Assert.AreEqual(before - 1, controller.Game.MovesLeft);
            Assert.AreEqual(1, controller.Game.MachinesLeft);
        }

        [UnityTest]
        public IEnumerator Machine_CannotArm_WhileAMovePlays()
        {
            yield return WithPowers();
            PlayOneMove();
            yield return null;
            Assert.IsTrue(controller.Busy);
            controller.ToggleMachine();
            Assert.IsFalse(controller.MachineArmed);
            yield return WaitUntilIdle();
        }

        private static AppFlow Flow => Object.FindFirstObjectByType<AppFlow>();

        [UnityTest]
        public IEnumerator Home_OffersTheNextLevel_AndPlayOpensIt()
        {
            Progress.Reset();
            var flow = Flow;
            flow.ShowHome();
            yield return null;
            Assert.IsTrue(flow.home.IsOpen, "home did not open");
            Assert.AreEqual("Level 1", flow.home.playLabel.text);
            Assert.IsFalse(controller.hud.gameObject.activeSelf, "no HUD on the home screen");
            Assert.IsFalse(controller.boardView.gameObject.activeSelf, "no board on the home screen");
            var backdrop = Object.FindFirstObjectByType<Backdrop>();
            Assert.IsNotNull(backdrop, "the studio shows behind the home screen");
            Assert.IsTrue(backdrop.GetComponent<SpriteRenderer>().enabled);
            flow.home.play.onClick.Invoke();
            yield return null;
            Assert.IsTrue(flow.levelStart.IsOpen, "Play opens the level start card first");
            Assert.AreEqual(0, flow.levelStart.LevelIndex);
            flow.levelStart.play.onClick.Invoke();
            yield return null;
            Assert.AreSame(flow.catalog.levels[0], controller.Level);
            Assert.IsFalse(flow.home.IsOpen);
            Assert.IsFalse(flow.levelStart.IsOpen);
        }

        [UnityTest]
        public IEnumerator Winning_MovesHomeOnToTheNextLevel()
        {
            Progress.Reset();
            var flow = Flow;
            flow.StartLevel(0);
            yield return null;
            flow.LevelEnded(true);
            Assert.AreEqual(1, Progress.Completed);
            flow.ShowHome();
            yield return null;
            Assert.AreEqual("Level 2", flow.home.playLabel.text);
        }

        [UnityTest]
        public IEnumerator WinningTheLastLevel_HomeSaysMoreAreComing_NoLevelAfterIt()
        {
            Progress.Reset();
            var flow = Flow;
            var last = flow.catalog.levels.Count - 1;
            Progress.MarkWon(last - 1);
            flow.ShowHome();
            yield return null;
            Assert.AreEqual(flow.catalog.levels[last].levelName, flow.home.playLabel.text, "the last level is still to play");
            Assert.IsTrue(flow.home.play.interactable);
            flow.StartLevel(last);
            yield return null;
            Assert.IsFalse(flow.HasNext, "no level after the last one");
            flow.LevelEnded(true);
            flow.ShowHome();
            yield return null;
            Assert.IsTrue(flow.home.IsOpen);
            Assert.AreEqual(HomeView.AllWonText, flow.home.playLabel.text, "no Level 16: more levels are coming");
            Assert.IsFalse(flow.home.play.interactable, "Play rests");
            flow.home.play.onClick.Invoke();
            yield return null;
            Assert.IsFalse(flow.levelStart.IsOpen, "Play opens nothing");
            for (var i = 0; i < 300; i++) yield return null; // a few breaths' worth
            Assert.AreEqual(0f, flow.home.BreathNow, 1e-3f, "a resting Play does not breathe");
        }

        [UnityTest]
        public IEnumerator Home_Settings_SwitchesPersist()
        {
            var flow = Flow;
            flow.ShowHome();
            yield return null;
            flow.home.settings.onClick.Invoke();
            var settings = flow.home.settingsView;
            Assert.IsTrue(settings.IsOpen, "settings did not open");
            Assert.IsTrue(settings.Shows(settings.soundToggle), "the switch shows sound on");
            settings.soundToggle.onClick.Invoke();
            Assert.IsFalse(Sfx.SoundOn);
            Assert.IsFalse(settings.Shows(settings.soundToggle), "and turns off with it");
            Assert.AreEqual(0, PlayerPrefs.GetInt(Sfx.SoundKey, 1));
            settings.hapticsToggle.onClick.Invoke();
            Assert.IsFalse(Sfx.HapticsOn);
            Assert.AreEqual(0, PlayerPrefs.GetInt(Sfx.HapticsKey, 1));
            settings.soundToggle.onClick.Invoke();
            Assert.IsTrue(Sfx.SoundOn);
            settings.done.onClick.Invoke();
            Assert.IsFalse(settings.IsOpen);
        }

        [UnityTest]
        public IEnumerator HomeButtons_InTheHudTheListAndTheResult_GoHome()
        {
            var flow = Flow;
            yield return null;
            Assert.IsTrue(HasIcon(controller.hud.back, "settings"), "the HUD's gear shows the settings icon (home is the studio's icon)");
            controller.hud.back.onClick.Invoke();
            yield return null;
            Assert.IsTrue(flow.home.IsOpen, "HUD back should go home");
            flow.ShowLevelSelect();
            yield return null;
            var select = Object.FindFirstObjectByType<LevelSelectView>(FindObjectsInactive.Include);
            Assert.IsNotNull(select.home, "the level list needs a way home");
            select.home.onClick.Invoke();
            yield return null;
            Assert.IsTrue(flow.home.IsOpen);
            flow.StartLevel(0);
            yield return null;
            flow.LevelEnded(false);
            Assert.AreEqual("Home", flow.result.tertiary.GetComponentInChildren<Text>().text);
        }

        [UnityTest]
        public IEnumerator Hud_FewMovesLeft_TurnRed()
        {
            yield return null;
            controller.hud.SetMoves(6);
            Assert.AreEqual(PlaceholderArt.Ground, controller.hud.moves.color, "cream on the smoked plate");
            controller.hud.SetMoves(5);
            Assert.Greater(controller.hud.moves.color.r, controller.hud.moves.color.g + 0.4f, "few moves: the count turns red");
        }

        [UnityTest]
        public IEnumerator Hud_GoalDone_ShowsACheck()
        {
            yield return null;
            Assert.IsFalse(controller.hud.GoalShowsCheck(0));
            controller.hud.SetGoal(0, 0);
            Assert.IsTrue(controller.hud.GoalShowsCheck(0), "a finished goal gets its tick");
            Assert.AreEqual("0", controller.hud.GoalLabel(0), "next to its 0");
            Assert.Less(controller.hud.TickPop(0), 0.2f, "the tick starts small");
            var most = 0f;
            for (var i = 0; i < 60; i++)
            {
                yield return null;
                most = Mathf.Max(most, controller.hud.TickPop(0));
            }
            Assert.Greater(most, 1.02f, "it pops: a spring swell past its size");
            Assert.AreEqual(1f, controller.hud.TickPop(0), 0.01f, "then sits in its box");
            MotionSettings.ReducedMotion = true;
            controller.StartLevel(level);
            yield return null;
            controller.hud.SetGoal(0, 0);
            Assert.AreEqual(1f, controller.hud.TickPop(0), 1e-4f, "at once under reduced motion");
        }

        [UnityTest]
        public IEnumerator Hud_LevelMeter_KicksWithThePlay_StillUnderReducedMotion()
        {
            yield return null;
            var hud = controller.hud;
            for (var i = 0; i < 30; i++) yield return null;
            var rest = hud.MeterLit;
            Assert.Greater(rest, 0, "the room's hum lights a bar or two");
            hud.Collect(0, controller.Game.Goals[0].Remaining - 1, new Vector2(Screen.width * 0.5f, Screen.height * 0.4f));
            var most = 0;
            for (var i = 0; i < 20; i++)
            {
                yield return null;
                most = Mathf.Max(most, hud.MeterLit);
            }
            Assert.Greater(most, rest + 4, "a collected piece kicks the meter up");
            Assert.AreEqual(HudView.MeterGreen, hud.meter[0].color, "green at the bottom of the scale");
            for (var i = 0; i < 90; i++) yield return null;
            Assert.AreEqual(rest, hud.MeterLit, "and it falls back to the hum");
            MotionSettings.ReducedMotion = true;
            hud.Collect(0, controller.Game.Goals[0].Remaining - 1, new Vector2(Screen.width * 0.5f, Screen.height * 0.4f));
            for (var i = 0; i < 10; i++)
            {
                yield return null;
                Assert.AreEqual(rest, hud.MeterLit, "still under reduced motion");
            }
        }

        [Test]
        public void DevSave_BonusAddsToTheStars_AndAnyResetClearsIt()
        {
            Progress.Reset();
            Studio.Reset();
            for (var i = 0; i < 3; i++) Progress.MarkWon(i);
            Assert.AreEqual(3, Studio.Stars, "a real save: the stars earned");
            DevSave.Turn(true, 100);
            Assert.AreEqual(103, Studio.Stars, "the dev save's bonus on top");
            PlayerPrefs.SetInt(Studio.Key, 2);
            Assert.AreEqual(103 - Studio.Areas[0].Tasks[0].Cost - Studio.Areas[0].Tasks[1].Cost, Studio.Stars, "building spends them like any star");
            Studio.Reset();
            Assert.IsFalse(DevSave.On, "a studio reset clears the dev save");
            Assert.AreEqual(3, Studio.Stars, "and its bonus");
            DevSave.Turn(true, 100);
            Progress.Reset();
            Assert.IsFalse(DevSave.On, "so does a progress reset");
            Assert.AreEqual(0, DevSave.Bonus);
        }

        [UnityTest]
        public IEnumerator DevSave_HomeShowsALevelsButton_ThatOpensEveryLevel_OnlyWhileItIsOn()
        {
            var flow = Flow;
            flow.ShowHome();
            yield return null;
            Assert.IsFalse(flow.home.levels.gameObject.activeInHierarchy, "a real save: no Levels button on Home");
            DevSave.Turn(true, 100);
            flow.ShowHome();
            yield return null;
            Assert.IsTrue(flow.home.levels.gameObject.activeInHierarchy, "the dev save puts it there");
            flow.home.levels.onClick.Invoke();
            yield return null;
            Assert.IsTrue(flow.levelSelect.panel.IsOpen, "it opens the level list");
            Assert.IsFalse(LevelSelectView.LocksOn, "where every level is open");
            DevSave.Turn(false, 0);
            flow.ShowHome();
            yield return null;
            Assert.IsFalse(flow.home.levels.gameObject.activeInHierarchy, "gone again with the dev save");
        }

        [UnityTest]
        public IEnumerator Settings_MusicVoiceMotion_ShowTheirIcons()
        {
            var flow = Flow;
            flow.ShowHome();
            yield return null;
            flow.home.settings.onClick.Invoke();
            yield return null;
            var rows = flow.home.settingsView.GetComponentsInChildren<Button>(true);
            foreach (var n in new[] { "music", "voice", "motion" })
            {
                var row = rows.First(b => b.name == n);
                var icon = row.transform.Find("icon");
                Assert.IsNotNull(icon, n + " row has its icon");
                Assert.AreEqual("ui_icon_" + n, icon.GetComponent<Image>().sprite.name);
            }
        }

        [UnityTest]
        public IEnumerator Hud_Rec_BlinksSlowly_SteadyUnderReducedMotion()
        {
            yield return null;
            var hud = controller.hud;
            float lo = 1f, hi = 0f;
            for (var i = 0; i < 240; i++)
            {
                yield return null;
                lo = Mathf.Min(lo, hud.RecLevel);
                hi = Mathf.Max(hi, hud.RecLevel);
            }
            Assert.Greater(hi - lo, 0.5f, "the REC light blinks");
            MotionSettings.ReducedMotion = true;
            lo = 1f;
            for (var i = 0; i < 240; i++)
            {
                yield return null;
                lo = Mathf.Min(lo, hud.RecLevel);
            }
            Assert.AreEqual(1f, lo, 1e-3f, "steady under reduced motion");
        }

        private IEnumerator FireSpecialAt(GridPos p, SpecialKind kind)
        {
            var board = controller.Game.Board;
            board[p].Piece = Piece.MakeSpecial(board.NextPieceId(), kind, LineAxis.Horizontal);
            controller.boardView.Build(board, controller.boardView.Layout);
            yield return null;
            controller.input.Tap(p);
            yield return null;
        }

        /// <summary>Effects play out from where the special stands: waits up to <paramref name="frames"/> for one to show.</summary>
        private static IEnumerator Within(int frames, System.Func<bool> shown, string message)
        {
            for (var i = 0; !shown(); i++)
            {
                if (i >= frames) Assert.Fail(message);
                yield return null;
            }
        }

        private IEnumerator WaitForFxToClear()
        {
            for (var frames = 0; Object.FindObjectsByType<FxView>(FindObjectsSortMode.None).Length > 0; frames++)
            {
                if (frames > 240) Assert.Fail("particles never faded away");
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator Pyro_ThrowsSparksAndSmoke_ThatFadeAway()
        {
            yield return FireSpecialAt(new GridPos(3, 3), SpecialKind.Pyro);
            yield return Within(30, () => Count<FxView>() > 0, "the flash pot should throw particles when it goes off");
            yield return WaitUntilIdle();
            yield return WaitForFxToClear();
            Assert.IsNull(controller.boardView.CompareWithModel(controller.Game.Board));
        }

        [UnityTest]
        public IEnumerator Spotlight_FillsItsBeamWithMotes()
        {
            yield return FireSpecialAt(new GridPos(3, 3), SpecialKind.Spotlight);
            yield return Within(30, () => Count<FxView>() > 0, "dust should hang in the beam");
            yield return WaitUntilIdle();
            yield return WaitForFxToClear();
        }

        [UnityTest]
        public IEnumerator ReducedMotion_NoParticles()
        {
            MotionSettings.ReducedMotion = true;
            yield return FireSpecialAt(new GridPos(3, 3), SpecialKind.Pyro);
            Assert.AreEqual(0, Object.FindObjectsByType<FxView>(FindObjectsSortMode.None).Length);
            yield return WaitUntilIdle();
        }

        private static int Count<T>() where T : Object => Object.FindObjectsByType<T>(FindObjectsSortMode.None).Length;

        [UnityTest]
        public IEnumerator Clapper_ZapsEveryTarget()
        {
            var board = controller.Game.Board;
            var color = board[new GridPos(0, 0)].Piece.Color;
            var targets = 0;
            foreach (var p in board.AllPositions())
                if (board[p].Piece != null && !board[p].Piece.IsSpecial && board[p].Piece.Color == color) targets++;
            yield return FireSpecialAt(new GridPos(3, 3), SpecialKind.Clapper);
            yield return Within(30, () => Count<EffectView>() >= 3, "a snap flash and a light line to the targets");
            yield return Within(60, () => Count<FxView>() > 0, "sparks where the lines land");
            yield return WaitUntilIdle();
            yield return WaitForFxToClear();
        }

        [UnityTest]
        public IEnumerator Drone_FlashesWhereItStrikes()
        {
            yield return FireSpecialAt(new GridPos(3, 3), SpecialKind.Drone);
            Assert.Greater(Count<FxView>(), 0, "take-off puff and a camera flash");
            yield return WaitUntilIdle();
            yield return WaitForFxToClear();
        }

        [UnityTest]
        public IEnumerator Combo_JoltsTheBoard_ThenItSettlesBack()
        {
            var board = controller.Game.Board;
            board[new GridPos(3, 3)].Piece = Piece.MakeSpecial(board.NextPieceId(), SpecialKind.Pyro);
            board[new GridPos(4, 3)].Piece = Piece.MakeSpecial(board.NextPieceId(), SpecialKind.Spotlight, LineAxis.Vertical);
            controller.boardView.Build(board, controller.boardView.Layout);
            yield return null;
            controller.input.Swipe(new GridPos(3, 3), new GridPos(4, 3));
            var moved = false;
            for (var i = 0; i < 30 && !moved; i++)
            {
                yield return null;
                moved = controller.boardView.transform.localPosition.sqrMagnitude > 1e-6f;
            }
            Assert.IsTrue(moved, "a combo should jolt the board");
            yield return WaitUntilIdle();
            for (var i = 0; i < 120 && controller.boardView.transform.localPosition.sqrMagnitude > 1e-8f; i++) yield return null;
            Assert.AreEqual(Vector3.zero, controller.boardView.transform.localPosition, "the board must come back to rest exactly");
            yield return WaitForFxToClear();
        }

        [UnityTest]
        public IEnumerator ReducedMotion_NoJolt()
        {
            MotionSettings.ReducedMotion = true;
            var board = controller.Game.Board;
            board[new GridPos(3, 3)].Piece = Piece.MakeSpecial(board.NextPieceId(), SpecialKind.Pyro);
            board[new GridPos(4, 3)].Piece = Piece.MakeSpecial(board.NextPieceId(), SpecialKind.Pyro);
            controller.boardView.Build(board, controller.boardView.Layout);
            yield return null;
            controller.input.Swipe(new GridPos(3, 3), new GridPos(4, 3));
            for (var i = 0; i < 10; i++)
            {
                yield return null;
                Assert.AreEqual(Vector3.zero, controller.boardView.transform.localPosition);
            }
            yield return WaitUntilIdle();
        }

        [UnityTest]
        public IEnumerator Machine_TossesPopcorn()
        {
            yield return WithPowers();
            controller.ToggleMachine();
            controller.input.Tap(new GridPos(3, 3));
            yield return null;
            Assert.Greater(Count<FxView>(), 0, "heated kernels should pop out");
            yield return WaitUntilIdle();
            yield return WaitForFxToClear();
        }

        [UnityTest]
        public IEnumerator TwoSpotlights_BurstIntoAPlusOfLight()
        {
            var board = controller.Game.Board;
            board[new GridPos(3, 3)].Piece = Piece.MakeSpecial(board.NextPieceId(), SpecialKind.Spotlight, LineAxis.Horizontal);
            board[new GridPos(4, 3)].Piece = Piece.MakeSpecial(board.NextPieceId(), SpecialKind.Spotlight, LineAxis.Vertical);
            controller.boardView.Build(board, controller.boardView.Layout);
            yield return null;
            controller.input.Swipe(new GridPos(3, 3), new GridPos(4, 3));
            var most = 0;
            for (var i = 0; i < FrameCap && (controller.Busy || i < 2); i++)
            {
                yield return null; // the combo plays after the swap has landed
                var beams = 0;
                foreach (var e in Object.FindObjectsByType<EffectView>(FindObjectsSortMode.None))
                    if (e.Shape == "beam") beams++;
                most = Mathf.Max(most, beams);
            }
            Assert.GreaterOrEqual(most, 4, "four shafts of light out from the centre at once");
            yield return WaitForFxToClear();
        }

        [UnityTest]
        public IEnumerator DroneCarryingASpotlight_CastsTheBeamWhereItLands()
        {
            var board = controller.Game.Board;
            board[new GridPos(3, 3)].Piece = Piece.MakeSpecial(board.NextPieceId(), SpecialKind.Drone);
            board[new GridPos(4, 3)].Piece = Piece.MakeSpecial(board.NextPieceId(), SpecialKind.Spotlight, LineAxis.Horizontal);
            controller.boardView.Build(board, controller.boardView.Layout);
            yield return null;
            controller.input.Swipe(new GridPos(3, 3), new GridPos(4, 3));
            var beam = false;
            for (var i = 0; i < FrameCap && (controller.Busy || i < 2); i++)
            {
                yield return null;
                foreach (var e in Object.FindObjectsByType<EffectView>(FindObjectsSortMode.None))
                    if (e.Shape == "beam") beam = true;
            }
            Assert.IsTrue(beam, "the carried spotlight should still light its line, not a generic burst");
            yield return WaitForFxToClear();
        }

        private static string Label(Button b) => b.GetComponentInChildren<Text>().text;

        [UnityTest]
        public IEnumerator Win_IsAWrap_WithAStarAndConfetti()
        {
            Progress.Reset();
            var flow = Flow;
            flow.StartLevel(0);
            yield return null;
            flow.LevelEnded(true);
            yield return null;
            var r = flow.result;
            Assert.IsTrue(r.IsOpen);
            Assert.AreEqual("That's a wrap!", r.title.text);
            Assert.AreEqual("Level 1 complete", r.subtitle.text);
            Assert.IsTrue(r.starBadge.activeSelf, "a first win earns a star");
            Assert.IsNull(ResultPanel.CostOf(r.primary), "a win's buttons cost nothing");
            Assert.IsFalse(r.coinBalance.activeSelf);
            Assert.Greater(r.confetti.Count, 0, "confetti falls on a win");
            for (var i = 0; i < 90; i++) yield return null; // the rewards count up on their spring
            Assert.AreEqual("+1", r.starLabel.text);
            Assert.AreEqual("+" + Wallet.WinCoins, r.coinLabel.text, "the coins count up to what was won, no further");
            Assert.AreEqual("Next level", Label(r.primary));
            Assert.AreEqual("Home", Label(r.secondary));
            Assert.IsFalse(r.goalRow.gameObject.activeSelf, "nothing left to show on a win");
            r.primary.onClick.Invoke();
            yield return null;
            Assert.AreSame(flow.catalog.levels[1], controller.Level, "Next level plays level 2");
        }

        [UnityTest]
        public IEnumerator Win_Replayed_EarnsNoNewStar()
        {
            Progress.Reset();
            Progress.MarkWon(0);
            var flow = Flow;
            flow.StartLevel(0);
            yield return null;
            flow.LevelEnded(true);
            Assert.IsFalse(flow.result.starBadge.activeSelf, "a level already won gives no second star");
        }

        [UnityTest]
        public IEnumerator Lose_ShowsWhatWasLeft()
        {
            var flow = Flow;
            flow.StartLevel(5);
            yield return null;
            flow.LevelEnded(false);
            var r = flow.result;
            Assert.AreEqual("Out of moves", r.title.text);
            Assert.IsTrue(r.goalRow.gameObject.activeSelf);
            Assert.AreEqual(controller.Game.Goals.Count, r.goalRow.childCount, "one chip per goal");
            Assert.AreEqual(controller.Game.Goals[0].Remaining.ToString(), r.goalRow.GetChild(0).GetComponentInChildren<Text>().text);
            Assert.IsFalse(r.starBadge.activeSelf);
            Assert.AreEqual(0, r.confetti.Count, "no confetti for a loss");
            Assert.AreEqual($"+{Wallet.PlayOnMoves} moves", Label(r.primary), "first offer: play on for coins");
            Assert.AreEqual(Wallet.PlayOnCost.ToString(), ResultPanel.CostOf(r.primary), "its price is on the button");
            Assert.AreEqual(PlaceholderArt.Coin(), ResultPanel.CostIcon(r.primary));
            Assert.AreEqual("Take two", Label(r.secondary));
            Assert.AreEqual("Home", Label(r.tertiary));
            foreach (var b in new[] { r.secondary, r.tertiary })
            {
                Assert.AreEqual(ResultPanel.LifeCost, ResultPanel.CostOf(b), b.name + " says it costs a life");
                Assert.AreEqual(PlaceholderArt.Heart(), ResultPanel.CostIcon(b));
            }
            Assert.IsTrue(r.coinBalance.activeSelf, "the coins in hand show next to the offer");
            Assert.AreEqual(Wallet.Coins.ToString(), r.coinBalanceLabel.text);
        }

        [UnityTest]
        public IEnumerator Result_ButtonsStayOnTheCard_TheCoinsStayOnOneLine()
        {
            var flow = Flow;
            flow.StartLevel(5);
            yield return null;
            flow.LevelEnded(false);
            yield return null;
            var card = (RectTransform)flow.result.panel.content;
            var c = new Vector3[4];
            card.GetWorldCorners(c);
            foreach (var b in new[] { flow.result.primary, flow.result.secondary, flow.result.tertiary })
            {
                var bc = new Vector3[4];
                ((RectTransform)b.transform).GetWorldCorners(bc);
                Assert.GreaterOrEqual(bc[0].y, c[0].y - 0.5f, b.name + " spills out of the card");
            }
            flow.StartLevel(0);
            yield return null;
            flow.LevelEnded(true);
            yield return null;
            var coins = flow.result.coinLabel;
            coins.text = "+100"; // wider than any reward so far: it must shrink, never wrap
            Canvas.ForceUpdateCanvases();
            yield return null;
            Assert.AreEqual(1, coins.cachedTextGenerator.lineCount, "the coins must not wrap");
        }

        [UnityTest]
        public IEnumerator Guide_SpeaksFromTheMonitor_NeverOverTheBoard()
        {
            Tutorial.Reset();
            foreach (var f in NewOnSet.All) Tutorial.MarkSeen(f.Key);
            Flow.StartLevel(0);
            yield return null;
            var guide = controller.guide;
            Assert.IsTrue(guide.IsOpen, "level 1 is guided");
            for (var i = 0; i < 90; i++) yield return null; // the bubble settles
            var board = controller.boardView.Layout.BoardRect;
            var edge = controller.boardView.Layout.CellSize * 0.09f; // the backing's rim, as GameController measures it
            var boardTop = controller.cam.WorldToScreenPoint(new Vector3(0f, board.yMax + edge, 0f)).y;
            var boardBottom = controller.cam.WorldToScreenPoint(new Vector3(0f, board.yMin, 0f)).y;
            var canvas = guide.GetComponentInParent<Canvas>();
            var canvasCam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            // The bubble's screen rect, unscaled: its opening spring is motion, not layout.
            Rect Bubble()
            {
                var rt = (RectTransform)guide.panel.content;
                var c = new Vector3[4];
                rt.GetWorldCorners(c);
                var pivot = RectTransformUtility.WorldToScreenPoint(canvasCam, rt.position);
                var scale = Mathf.Max(rt.lossyScale.y / canvas.transform.lossyScale.y, 1e-3f);
                var lo = RectTransformUtility.WorldToScreenPoint(canvasCam, c[0]);
                var hi = RectTransformUtility.WorldToScreenPoint(canvasCam, c[2]);
                lo = pivot + (lo - pivot) / scale;
                hi = pivot + (hi - pivot) / scale;
                return Rect.MinMaxRect(lo.x, lo.y, hi.x, hi.y);
            }
            void Clear(float top, float bottom, string screen)
            {
                var r = Bubble();
                Assert.IsTrue(r.yMin >= top - 1f || r.yMax <= bottom + 1f, $"the tip covers the board ({screen}): {r} vs {bottom}..{top}");
            }
            Clear(boardTop, boardBottom, "this screen");
            var monitor = (RectTransform)controller.hud.director.transform;
            var m = new Vector3[4];
            monitor.GetWorldCorners(m);
            var monitorBottom = RectTransformUtility.WorldToScreenPoint(canvasCam, m[0]);
            var monitorMiddle = RectTransformUtility.WorldToScreenPoint(canvasCam, (m[0] + m[3]) * 0.5f).x;
            var unit = Screen.height / ((RectTransform)canvas.transform).rect.height;
            var gap = (monitorBottom.y - boardTop) / unit; // canvas units between his monitor and the board
            Assert.AreEqual(gap >= GuideView.BubbleMin + 2f * GuideView.Gap, guide.FromMonitor,
                $"the tip hangs from his monitor exactly when it fits between it and the board ({gap:0} units)");
            if (guide.FromMonitor)
            {
                var bubble = Bubble();
                Assert.LessOrEqual(bubble.yMax, monitorBottom.y + 1f, "under the monitor");
                var tail = guide.Mirrored ? bubble.xMax - GuideView.TailInset * unit : bubble.xMin + GuideView.TailInset * unit;
                Assert.AreEqual(monitorMiddle, tail, 2f * unit, "its tail under the monitor's middle");
                Assert.AreEqual(-1f, guide.back.localScale.y, "the tail points up at him");
                Assert.AreEqual(monitorMiddle > Screen.width * 0.5f, guide.Mirrored, "the bubble opens toward the middle of the screen");
                Assert.GreaterOrEqual(bubble.xMin, -1f, "and stays on screen");
                Assert.LessOrEqual(bubble.xMax, Screen.width + 1f);
            }

            // A board that reaches up to the bar (a squarer screen): no room above it, the tip goes under the board.
            var safeBottom = Screen.safeArea.yMin;
            var drop = GameController.PowersOn ? 0f : GuideView.NoBarDrop;
            var low = safeBottom + (GuideView.BubbleBottom - drop + GuideView.BubbleMin + GuideView.Gap + 20f) * unit;
            guide.Fit(monitorBottom.y - 10f * unit, low, monitor);
            Canvas.ForceUpdateCanvases();
            Assert.IsFalse(guide.FromMonitor);
            Assert.AreEqual(1f, guide.back.localScale.y, "under the board the tail points down");
            Clear(monitorBottom.y - 10f * unit, low, "a tall board");
        }

        /// <summary>The view in world units (1 unit = 100 screen pixels): the stage is laid against its edges.</summary>
        private static Rect ViewWorld => new Rect(0f, 0f, Screen.width / 100f, Screen.height / 100f);

        [UnityTest]
        public IEnumerator Stage_TheGenresWallpaper_ValanceOnTop_SeatsBelow_AllUnderTheBoard()
        {
            var flow = Flow;
            flow.StartLevel(0);
            for (var i = 0; i < 120; i++) yield return null;
            var backdrop = Object.FindFirstObjectByType<Backdrop>();
            var view = ViewWorld;
            Assert.AreSame(PlaceholderArt.Wallpaper(0), backdrop.Current, "the level's wallpaper is the backdrop");
            StringAssert.StartsWith("bg_wall_", backdrop.Current.name, "the genre's wall, not a still");
            Assert.IsFalse(backdrop.ScreenShown, "no cinema frame and no cover on its screen any more");
            var wall = backdrop.WallRenderer.bounds;
            Assert.LessOrEqual(wall.min.x, view.xMin + 1e-3f);
            Assert.GreaterOrEqual(wall.max.x, view.xMax - 1e-3f, "the wallpaper is as wide as the screen");
            Assert.LessOrEqual(wall.min.y, backdrop.OpeningBottom + 1e-3f);
            Assert.GreaterOrEqual(wall.max.y, backdrop.OpeningTop - 1e-3f, "and fills the opening between the valance and the seats");

            var valance = backdrop.ValanceRenderer;
            var seats = backdrop.SeatsRenderer;
            Assert.IsTrue(valance.enabled && seats.enabled, "the valance and the seats are up");
            Assert.AreSame(PlaceholderArt.Valance().texture, valance.sprite.texture, "the valance's art (sliced so its velvet can stretch)");
            Assert.AreSame(PlaceholderArt.Seats(), seats.sprite);
            Assert.AreEqual(view.width, valance.bounds.size.x, 0.01f, "the valance as wide as the screen");
            Assert.AreEqual(view.width, seats.bounds.size.x, 0.01f, "the seats as wide as the screen");
            Assert.AreEqual(view.yMax, valance.bounds.max.y, 0.02f, "the valance hangs from the very top");
            Assert.AreEqual(view.yMin, seats.bounds.min.y, 0.02f, "the seats stand on the very bottom");

            // Order: the wallpaper, then the valance and seats, then the board (its tray and everything on it).
            Assert.Less(backdrop.WallRenderer.sortingOrder, valance.sortingOrder, "the valance over the wallpaper");
            Assert.Less(backdrop.WallRenderer.sortingOrder, seats.sortingOrder, "the seats over the wallpaper");
            var board = flow.controller.boardView.GetComponentsInChildren<SpriteRenderer>(true).Min(r => r.sortingOrder);
            Assert.Less(valance.sortingOrder, board, "the board over the valance");
            Assert.Less(seats.sortingOrder, board, "the board over the seats");
            foreach (var r in new[] { backdrop.WallRenderer, valance, seats })
                Assert.AreEqual(0, r.sortingLayerID, r.name + " on the board's sorting layer");

            // The board keeps clear of the swag's hem and the seat tops: the wall's scenery shows between.
            var rect = flow.controller.boardView.Layout.BoardRect;
            var hem = backdrop.HemY;
            var seatTops = backdrop.SeatTopY;
            Assert.Less(rect.yMax, hem, "the board stays under the valance's hem");
            Assert.Greater(rect.yMin, seatTops, "the board stays over the seat tops");

            flow.ShowHome();
            yield return null;
            Assert.IsFalse(valance.enabled || seats.enabled, "no stage over the studio at home");
        }

        [UnityTest]
        public IEnumerator Stage_TheHemHangsUnderTheBar_TheBoardIsCentredInTheOpening_TheWallFitsIt()
        {
            var flow = Flow;
            flow.StartLevel(0);
            for (var i = 0; i < 120; i++) yield return null;
            var backdrop = Object.FindFirstObjectByType<Backdrop>();
            var view = ViewWorld;
            // The hem just under the top bar: the bar sits on the plain velvet, the swags and fringe show under it.
            var bar = new Vector3[4];
            ((RectTransform)controller.hud.transform).GetWorldCorners(bar); // an overlay canvas: world = screen pixels
            var barBottom = bar[0].y / 100f;
            Assert.Less(backdrop.HemY, barBottom, "the hem hangs below the bar's bottom");
            // The user (2026-12-10): the bar hid the swags. Where they begin (the solid velvet's end) is under the bar now.
            var swagsTop = backdrop.HemY + (Backdrop.ValanceHem - Backdrop.ValanceSolid) * view.width / 3f;
            Assert.Less(swagsTop, barBottom, "the whole swag and fringe hang below the bar, none of it behind the plates");
            Assert.Greater(swagsTop, barBottom - 0.4f, "just below it");
            foreach (var plate in new[] { controller.hud.movesPlate, controller.hud.goalRow, (RectTransform)controller.hud.director.transform })
                Assert.Greater(WorldRect(plate).yMin / 100f, backdrop.HemY, plate.name + " is above the hem");
            var valance = backdrop.ValanceRenderer;
            Assert.AreEqual(view.yMax, valance.bounds.max.y, 0.02f, "the velvet reaches the top of the screen");
            Assert.Greater(valance.bounds.size.y, view.width / 3f + 0.1f, "its plain velvet stretched to get there");
            Assert.AreEqual(backdrop.HemY - (1f - Backdrop.ValanceHem) * view.width / 3f, valance.bounds.min.y, 0.02f,
                "the swags and fringe keep their size at the bottom");

            // The board in the middle of the opening between the hem and the seat tops.
            var board = flow.controller.boardView.Layout.BoardRect;
            Assert.AreEqual((backdrop.HemY + backdrop.SeatTopY) * 0.5f, board.center.y, 0.05f, "centred between hem and seats");
            Assert.Less(board.yMax, backdrop.HemY, "under the hem");
            Assert.Greater(board.yMin, backdrop.SeatTopY, "over the seats");

            // The wall's scenery bands (its top and bottom fifths) show in the opening: just under the hem, just over the seats.
            var wall = backdrop.WallRenderer.bounds;
            var band = wall.size.y * 0.2f;
            Assert.AreEqual((backdrop.OpeningTop + backdrop.OpeningBottom) * 0.5f, wall.center.y, 0.02f, "the wall is centred on the opening, not the screen");
            Assert.GreaterOrEqual(backdrop.HemY - (wall.max.y - band), 0.4f * band, "most of the top scenery band shows under the hem");
            Assert.GreaterOrEqual((wall.min.y + band) - backdrop.SeatTopY, 0.4f * band, "most of the bottom band shows over the seats");
            Assert.Less(wall.max.y - band, backdrop.HemY, "the top scenery band reaches down past the hem");
            Assert.Greater(wall.max.y - band, board.yMax - 0.5f * band, "and ends near the board's top: no flat field between");
            Assert.Greater(wall.min.y + band, backdrop.SeatTopY, "the bottom band reaches up past the seat tops");
            Assert.Less(wall.min.y + band, board.yMin + 0.5f * band, "and starts near the board's foot");
        }

        [UnityTest]
        public IEnumerator Stage_TheGenreFollowsTheLevel()
        {
            foreach (var i in new[] { 0, 10 })
            {
                var still = PlaceholderArt.ScreenFilm(i);
                Assume.That(still.name, Does.StartWith("bg_screen_"), "the episode's still names its genre");
                Assert.AreEqual("bg_wall_" + still.name.Substring("bg_screen_".Length), PlaceholderArt.Wallpaper(i).name,
                    $"level {i + 1}: the wall of its episode's genre");
            }
            Assert.AreNotSame(PlaceholderArt.Wallpaper(0), PlaceholderArt.Wallpaper(10), "another episode, another wall");
            var flow = Flow;
            Assume.That(flow.catalog.levels.Count, Is.GreaterThan(10));
            flow.StartLevel(10);
            yield return null;
            Assert.AreSame(PlaceholderArt.Wallpaper(10), Object.FindFirstObjectByType<Backdrop>().Current, "level 11 plays on its episode's wall");
        }

        [Test]
        public void Stage_WallpaperFallsBack_ToTheEpisodesStill_ThenTheBacklot()
        {
            var genre = PlaceholderArt.ScreenFilm(0).name.Substring("bg_screen_".Length);
            try
            {
                PlaceholderArt.Override("Backgrounds/bg_wall_" + genre, null); // the wall not drawn yet
                Assert.AreSame(PlaceholderArt.ScreenFilm(0), PlaceholderArt.Wallpaper(0), "without its wall, the episode's still");
                StringAssert.StartsWith("bg_screen_", PlaceholderArt.Wallpaper(0).name);
                PlaceholderArt.Override("Backgrounds/bg_screen_" + genre, null); // nor the still
                Assert.AreSame(PlaceholderArt.Backdrop(), PlaceholderArt.Wallpaper(0), "then the backlot");
                Assert.IsNull(PlaceholderArt.Wallpaper(-1), "no level, no wallpaper");
            }
            finally
            {
                PlaceholderArt.ClearOverrides();
            }
        }

        [UnityTest]
        public IEnumerator Stage_SettlesInWhenALevelOpens_AtOnceUnderReducedMotion()
        {
            var flow = Flow;
            flow.StartLevel(0);
            yield return null;
            var backdrop = Object.FindFirstObjectByType<Backdrop>();
            var view = ViewWorld;
            Assert.Greater(backdrop.SettleNow, 0.1f, "the valance and seats start out past the edges");
            Assert.Greater(backdrop.ValanceRenderer.bounds.max.y, view.yMax + 0.1f, "the valance still up above the top");
            Assert.Less(backdrop.SeatsRenderer.bounds.min.y, view.yMin - 0.1f, "the seats still down below the bottom");
            var least = 1f;
            for (var i = 0; i < 120; i++)
            {
                yield return null;
                least = Mathf.Min(least, backdrop.SettleNow);
            }
            Assert.AreEqual(0f, backdrop.SettleNow, 0.005f, "they have settled in place");
            Assert.Greater(least, -0.01f, "without swinging past (no gap opens at the edges)");
            MotionSettings.ReducedMotion = true;
            flow.StartLevel(0);
            yield return null;
            Assert.AreEqual(0f, backdrop.SettleNow, 1e-4f, "in place at once under reduced motion");
        }

        [Test]
        public void ScreenFilm_TheChaptersStill_OnceItsArtExists()
        {
            var tex = new Texture2D(8, 8);
            var still = Sprite.Create(tex, new Rect(0, 0, 8, 8), new Vector2(0.5f, 0.5f));
            try
            {
                PlaceholderArt.Override("Backgrounds/bg_screen_" + PlaceholderArt.ScreenFilms[0], still);
                Assert.AreSame(still, PlaceholderArt.ScreenFilm(0));
                Assert.AreSame(still, PlaceholderArt.ScreenFilm(4), "one film for the whole episode of five levels");
                Assert.AreNotSame(still, PlaceholderArt.ScreenFilm(5), "Level 6 starts the next episode");
                Assert.IsNull(PlaceholderArt.ScreenFilm(-1), "no level, no film");
            }
            finally
            {
                PlaceholderArt.ClearOverrides();
                Object.Destroy(tex);
            }
        }

        [UnityTest]
        public IEnumerator Win_ReducedMotion_NoConfetti()
        {
            MotionSettings.ReducedMotion = true;
            var flow = Flow;
            flow.StartLevel(0);
            yield return null;
            flow.LevelEnded(true);
            Assert.AreEqual(0, flow.result.confetti.Count);
        }

        [UnityTest]
        public IEnumerator Curtain_HangsOverItsPiece_AndOpensWhenHit()
        {
            var board = controller.Game.Board;
            var p = new GridPos(3, 3);
            board[p].Curtain = true;
            controller.boardView.Build(board, controller.boardView.Layout);
            yield return null;
            Assert.IsTrue(controller.boardView.CurtainShown(p), "the curtain hangs over the piece");
            controller.ToggleMachine();
            controller.input.Tap(p);
            yield return WaitUntilIdle();
            Assert.IsFalse(board[p].Curtain, "the machine's heat opened it");
            for (var i = 0; i < 120 && controller.boardView.CurtainShown(p); i++) yield return null;
            Assert.IsFalse(controller.boardView.CurtainShown(p), "and the view drew it open");
        }

        [UnityTest]
        public IEnumerator Curtain_DrapesSlideApart_AndScrapsOfVelvetAndCardboardFly()
        {
            var board = controller.Game.Board;
            var p = new GridPos(3, 3);
            var q = new GridPos(4, 3);
            board[p].Curtain = true;
            board[q].Piece = null;
            board[q].Cardboard = 1;
            controller.boardView.Build(board, controller.boardView.Layout);
            yield return null;
            var closed = controller.boardView.CurtainSpread(p);
            controller.ToggleMachine();
            controller.input.Tap(p);
            int velvet = 0, cardboard = 0;
            var widest = closed;
            for (var i = 0; i < 90; i++)
            {
                yield return null;
                widest = Mathf.Max(widest, controller.boardView.CurtainSpread(p));
                velvet = Mathf.Max(velvet, Count(PlaceholderArt.Fx("fx_velvet_bit")));
                cardboard = Mathf.Max(cardboard, Count(PlaceholderArt.Fx("fx_cardboard_bit")));
            }
            Assert.Greater(widest, closed + 0.3f * controller.boardView.Layout.CellSize, "the two drapes part to the sides");
            Assert.Greater(velvet, 0, "scraps of velvet fly off the curtain");
            Assert.Greater(cardboard, 0, "bits of cardboard fly off");
        }

        private static int Count(Sprite sprite)
        {
            var n = 0;
            foreach (var r in Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None))
                if (r.sprite == sprite && r.enabled) n++;
            return n;
        }

        [UnityTest]
        public IEnumerator Board_IsOneTray_InARim_NoTilesOfItsOwn()
        {
            yield return null;
            var view = controller.boardView;
            var tray = view.Tray;
            Assert.IsNotNull(tray, "the board needs its tray");
            Assert.Less(tray.sortingOrder, 0, "under the pieces and the cells' overlays");
            var rect = view.Layout.BoardRect;
            var b = tray.bounds;
            var margin = BoardTray.Margin * view.Layout.CellSize;
            Assert.AreEqual(rect.xMin - margin, b.min.x, 0.02f, "the tray's picture is the grid plus its margin");
            Assert.AreEqual(rect.yMax + margin, b.max.y, 0.02f);
            foreach (var cell in view.GetComponentsInChildren<CellView>())
                foreach (var r in cell.GetComponentsInChildren<SpriteRenderer>(true))
                    Assert.AreNotSame(PlaceholderArt.Cell(), r.sprite, "no cell draws a tile of its own any more");
        }

        [UnityTest]
        public IEnumerator Ui_WearsTheKit()
        {
            var flow = Flow;
            flow.ShowHome();
            yield return null;
            Assert.AreEqual(flow.home.play.gameObject, flow.home.playLabel.transform.parent.gameObject, "Play itself says the level");
            Assert.AreEqual(PlaceholderArt.ButtonArt(true), flow.home.play.GetComponent<Image>().sprite, "Play is the red pill");
            Assert.IsTrue(HasIcon(flow.home.settings, "settings"));
            flow.OpenLevelStart(0);
            yield return null;
            var card = flow.levelStart;
            Assert.AreEqual(PlaceholderArt.ButtonArt(true), card.play.GetComponent<Image>().sprite, "a red action wears the red button");
            Assert.AreEqual(PlaceholderArt.UiPanel(), card.panel.content.GetComponent<Image>().sprite, "the card wears the panel");
            Assert.IsTrue(HasIcon(card.close, "close"));
        }

        [UnityTest, Ignore(NoRecordedAudio)]
        public IEnumerator Music_FollowsTheScreen_DucksForTheResult_AndCanBeSwitchedOff()
        {
            var flow = Flow;
            flow.ShowHome();
            yield return null;
            Assert.AreEqual(MusicId.Home, Music.Current, "the home theme on the home screen");
            Assert.IsTrue(Music.Audible);
            flow.StartLevel(0);
            yield return null;
            Assert.AreEqual(MusicId.Level, Music.Current);
            flow.StartLevel(11);
            yield return null;
            Assert.IsTrue(flow.catalog.levels[11].hard, "Level 12 is the Hard one");
            Assert.AreEqual(MusicId.LevelHard, Music.Current, "a Hard level has its own tenser track");
            flow.StartLevel(13);
            yield return null;
            Assert.IsTrue(flow.catalog.levels[13].superHard, "Level 14 is the Super Hard one");
            Assert.AreEqual(MusicId.LevelHard, Music.Current, "Super Hard plays the hard track too");
            flow.LevelEnded(false);
            Assert.IsTrue(Music.Ducked, "the result jingle plays over quieter music");
            flow.ShowHome();
            yield return null;
            Assert.IsFalse(Music.Ducked);
            flow.SetMusic(false);
            Assert.IsFalse(Music.Audible, "Music: off is silent");
            Assert.AreEqual(0, PlayerPrefs.GetInt(Music.Key, 1), "and the choice is kept");
            flow.SetMusic(true);
            Assert.IsTrue(Music.Audible);
        }

        [UnityTest, Ignore(NoRecordedAudio)]
        public IEnumerator StudioBuild_StarAndPanels_AreHeard()
        {
            Progress.Reset();
            Studio.Reset();
            Progress.MarkWon(0);
            var flow = Flow;
            flow.ShowStudio();
            yield return null;
            Assert.AreEqual(SoundId.PanelOpen, Sfx.Last, "a card slides up with a soft whoosh");
            flow.studio.list.GetChild(0).GetComponentInChildren<Button>().onClick.Invoke();
            CollectionAssert.Contains(Sfx.History, SoundId.Build, "building a task is heard");
            Progress.Reset();
            flow.StartLevel(0);
            yield return null;
            flow.LevelEnded(true);
            CollectionAssert.Contains(Sfx.History, SoundId.Star, "a first win's star chimes");
            Assert.AreEqual(VoiceLine.Wrap, Voice.Last, "and the director calls it");
        }

        [UnityTest]
        public IEnumerator OutOfMoves_PlayOnForCoins_TheLevelGoesOn()
        {
            var flow = Flow;
            // A one-move copy of level 1: it is lost whatever the autoplayer finds, so the test never turns inconclusive.
            var original = flow.catalog.levels[0];
            var oneMove = Object.Instantiate(original);
            oneMove.moves = 1;
            flow.catalog.levels[0] = oneMove;
            try
            {
                flow.StartLevel(0);
            }
            finally
            {
                flow.catalog.levels[0] = original;
            }
            yield return null;
            var coins = Wallet.Coins;
            // Run the level out of moves through the real rule, then open the result as the controller does.
            while (controller.Game.State == GameState.Playing)
            {
                var m = MoveFinder.FindAny(controller.Game.Board);
                if (m == null) break;
                controller.Game.TrySwap(m.Value.a, m.Value.b);
            }
            Assert.AreEqual(GameState.Lost, controller.Game.State, "the one-move level must be lost to test play on");
            flow.LevelEnded(false);
            flow.result.primary.onClick.Invoke();
            yield return null;
            Assert.AreEqual(GameState.Playing, controller.Game.State, "five more moves: back in play");
            Assert.AreEqual(Wallet.PlayOnMoves, controller.Game.MovesLeft);
            Assert.AreEqual(coins - Wallet.PlayOnCost, Wallet.Coins, "paid in coins");
            Assert.IsFalse(flow.result.IsOpen);
            Assert.AreEqual(Wallet.MaxLives, Wallet.Lives, "playing on costs no life");
        }

        [UnityTest]
        public IEnumerator Lose_TakeTwo_CostsALife()
        {
            var flow = Flow;
            flow.StartLevel(0);
            yield return null;
            flow.LevelEnded(false);
            flow.result.secondary.onClick.Invoke();
            yield return null;
            Assert.AreEqual(Wallet.MaxLives - 1, Wallet.Lives);
            CollectionAssert.Contains(Sfx.History, SoundId.HeartLost);
        }

        [UnityTest]
        public IEnumerator Booster_BoomMic_ClearsTheRow_WithoutAMove()
        {
            yield return WithPowers();
            var moves = controller.Game.MovesLeft;
            controller.ArmBooster(BoosterKind.BoomMic);
            Assert.AreEqual(BoosterKind.BoomMic, controller.ArmedBooster);
            controller.input.Tap(new GridPos(3, 3));
            yield return WaitUntilIdle();
            Assert.IsNull(controller.ArmedBooster);
            Assert.AreEqual(moves, controller.Game.MovesLeft, "a booster spends no move");
            Assert.AreEqual(BoosterBag.StartCount - 1, BoosterBag.Count(BoosterKind.BoomMic));
            Assert.AreEqual(SoundId.BoosterBoom, Sfx.History.Find(id => id == SoundId.BoosterBoom));
        }

        [UnityTest]
        public IEnumerator NewOnSet_IntroducesCurtains_Once()
        {
            Tutorial.Reset();
            for (var i = 0; i < Tutorial.GuidedLevels; i++) Tutorial.Guided(i);
            foreach (var f in NewOnSet.All) if (f != NewOnSet.Curtain) Tutorial.MarkSeen(f.Key);
            var flow = Flow;
            flow.StartLevel(7);
            yield return null;
            Assert.IsTrue(flow.newOnSet.IsOpen, "level 8 brings curtains: the card comes first");
            Assert.AreSame(NewOnSet.Curtain, flow.newOnSet.Showing);
            Assert.IsFalse(controller.input.Enabled, "no play under the card");
            flow.newOnSet.gotIt.onClick.Invoke();
            Assert.IsTrue(controller.input.Enabled);
            flow.StartLevel(7);
            yield return null;
            Assert.IsFalse(flow.newOnSet.IsOpen, "only the first time");
        }

        [UnityTest]
        public IEnumerator FirstLevel_TheHand_OutlivesANewScreenLayout()
        {
            Tutorial.Reset();
            foreach (var f in NewOnSet.All) Tutorial.MarkSeen(f.Key);
            var flow = Flow;
            flow.StartLevel(0);
            yield return null;
            Assume.That(controller.boardView.HintShown, "the hand shows the first move");
            // A late safe area, a rotation or split screen rebuilds the board: the guided move must stay pointed at.
            controller.ApplyScreen(new Vector2(1080, 2340), new Rect(0, 90, 1080, 2160));
            yield return null;
            yield return null;
            Assert.IsTrue(controller.boardView.HintShown, "the hand is still there after the board is laid out again");
        }

        [UnityTest]
        public IEnumerator TheHand_IsAboutACellWide_WhateverTheArtResolution()
        {
            Tutorial.Reset();
            foreach (var f in NewOnSet.All) Tutorial.MarkSeen(f.Key);
            Flow.StartLevel(0);
            yield return null;
            var hand = controller.boardView.transform.Find("effects/hint hand").GetComponent<SpriteRenderer>();
            var cell = controller.boardView.Layout.CellSize;
            Assert.AreEqual(1.1f * cell, hand.sprite.bounds.size.x * hand.transform.lossyScale.x, 0.05f * cell,
                "a 512 px hand drawn at 1024 px per unit must still be a cell wide");
        }

        [UnityTest]
        public IEnumerator NewLevel_DoesNotInherit_TheLastLevelsHand()
        {
            Tutorial.Reset();
            foreach (var f in NewOnSet.All) Tutorial.MarkSeen(f.Key);
            var flow = Flow;
            flow.StartLevel(0);
            yield return null;
            Assume.That(controller.boardView.HintShown);
            for (var i = 0; i < Tutorial.GuidedLevels; i++) Tutorial.Guided(i);
            flow.StartLevel(4);
            yield return null;
            Assert.IsFalse(controller.boardView.HintShown, "an unguided level starts without a hand");
        }

        [UnityTest]
        public IEnumerator FirstLevel_TheHandShowsAMove_UntilThePlayerMoves()
        {
            Tutorial.Reset();
            foreach (var f in NewOnSet.All) Tutorial.MarkSeen(f.Key);
            var flow = Flow;
            flow.StartLevel(0);
            yield return null;
            Assert.IsTrue(controller.boardView.HintShown, "the hand shows the first move");
            Assert.IsTrue(controller.guide.IsOpen, "and the director says how");
            PlayOneMove();
            yield return WaitUntilIdle();
            Assert.IsFalse(controller.boardView.HintShown);
            Assert.IsFalse(Tutorial.ShouldGuide(0), "once");
        }

        private static bool HasIcon(Button b, string icon)
        {
            foreach (var image in b.GetComponentsInChildren<Image>())
                if (image.sprite == PlaceholderArt.Icon(icon)) return true;
            return false;
        }

        [UnityTest]
        public IEnumerator LevelStart_ShowsTheGoals_AndCloses()
        {
            var flow = Flow;
            flow.ShowHome();
            yield return null;
            flow.OpenLevelStart(5);
            var card = flow.levelStart;
            Assert.IsTrue(card.IsOpen);
            Assert.AreEqual(flow.catalog.levels[5].levelName, card.title.text);
            Assert.AreEqual(flow.catalog.levels[5].goals.Count, card.goalRow.childCount);
            Assert.AreEqual(flow.catalog.levels[5].hard, card.hardTag.activeSelf);
            var locks = 0;
            foreach (var image in card.GetComponentsInChildren<Image>(true))
                if (image.sprite == PlaceholderArt.LockIcon()) locks++;
            Assert.AreEqual(3, locks, "the three booster slots are locked");
            Assert.AreEqual(GameController.PowersOn, card.boosterSlots.activeSelf, "the slots show only while the powers are on");
            Assert.AreEqual(GameController.PowersOn ? LevelStartView.HeightWithSlots : LevelStartView.HeightPlain,
                card.panel.content.sizeDelta.y, "and the card is shorter without them");
            card.close.onClick.Invoke();
            Assert.IsFalse(card.IsOpen);
            Assert.IsTrue(flow.home.IsOpen, "closing the card leaves home as it was");
        }

        [UnityTest]
        public IEnumerator LevelStart_TagsHardAndSuperHard_InTheirOwnWords()
        {
            var flow = Flow;
            flow.ShowHome();
            yield return null;
            var card = flow.levelStart;
            flow.OpenLevelStart(11);
            Assert.IsTrue(card.hardTag.activeSelf);
            Assert.AreEqual("Hard", card.hardLabel.text);
            var hardWidth = ((RectTransform)card.hardTag.transform).sizeDelta.x;
            card.close.onClick.Invoke();
            yield return null;
            flow.OpenLevelStart(13);
            Assert.IsTrue(card.hardTag.activeSelf);
            Assert.AreEqual("Super Hard", card.hardLabel.text);
            Assert.Greater(((RectTransform)card.hardTag.transform).sizeDelta.x, hardWidth, "a wider tag for two words");
            Assert.AreEqual(PlaceholderArt.Ink, card.hardTag.GetComponent<Image>().color, "an ink tag, not the red one");
            var gen = card.hardLabel.cachedTextGenerator;
            Canvas.ForceUpdateCanvases();
            Assert.AreEqual(1, gen.lineCount, "\"Super Hard\" stays on one line");
            card.close.onClick.Invoke();
            yield return null;
            flow.OpenLevelStart(0);
            Assert.IsFalse(card.hardTag.activeSelf, "a normal level has no tag");
            card.close.onClick.Invoke();
        }

        [UnityTest]
        public IEnumerator ArtLab_PreviewsAVersionOnTheBoard_AndClosingPutsBackTheApprovedArt()
        {
            var root = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "artlab-" + System.Guid.NewGuid().ToString("N"));
            System.IO.Directory.CreateDirectory(System.IO.Path.Combine(root, "pieces"));
            foreach (var v in new[] { "v01", "v02", "v03", "v04", "v05", "v06", "v07", "v08", "v09" })
            {
                var tex = new Texture2D(64, 64);
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(root, "pieces", "piece_award_" + v + ".png"), tex.EncodeToPNG());
                Object.Destroy(tex);
            }
            System.IO.File.WriteAllText(System.IO.Path.Combine(root, "PROMPTS.md"), "## 2026-12-09 · pieces/piece_award_v02.png\n\nLabel: Film camera\n");
            try
            {
                var lab = Flow.OpenArtLab(root);
                yield return null;
                // The lab board: every colour, unlit tiles and all four specials, so one look shows everything.
                var board = controller.Game.Board;
                var specials = new HashSet<SpecialKind>();
                var dark = false;
                foreach (var p in board.AllPositions())
                {
                    if (board[p].Dark) dark = true;
                    if (board[p].Piece != null && board[p].Piece.IsSpecial) specials.Add(board[p].Piece.Special);
                }
                Assert.IsTrue(dark, "unlit tiles to judge the pieces on");
                Assert.AreEqual(4, specials.Count, "every special on the board");
                var award = ArtLab.Entries.First(e => e.Id == "piece_award");
                Assert.IsNotNull(lab.Cell(award, 2), "a cell for each version found");
                StringAssert.Contains("Film camera", lab.Cell(award, 2).GetComponentInChildren<Text>().text, "the cell names what the version is");
                Canvas.ForceUpdateCanvases();
                var light = new Vector3[4];
                var unlit = new Vector3[4];
                ((RectTransform)lab.Cell(award, 2).transform.Find("light/tile")).GetWorldCorners(light);
                ((RectTransform)lab.Cell(award, 2).transform.Find("dark/tile")).GetWorldCorners(unlit);
                Assert.GreaterOrEqual(light[0].y, unlit[1].y - 0.01f, "the cream tile sits above the unlit one, not under it");
                var last = new Vector3[4];
                var panel = new Vector3[4];
                ((RectTransform)lab.Cell(award, 9).transform).GetWorldCorners(last);
                ((RectTransform)lab.transform).GetWorldCorners(panel);
                Assert.LessOrEqual(last[2].x, panel[2].x + 0.01f, "with nine versions the last one still fits on the row");
                lab.Cell(award, 2).onClick.Invoke();
                yield return null;
                yield return null;
                var shown = new List<string>();
                foreach (var sr in controller.boardView.GetComponentsInChildren<SpriteRenderer>())
                    if (sr.sprite != null) shown.Add(sr.sprite.name);
                CollectionAssert.Contains(shown, "piece_award_v02", "the board shows the version tapped");
                lab.Close();
                yield return null;
                Assert.AreEqual("piece_award", PlaceholderArt.Piece(PieceColor.Yellow).name, "closing puts back the approved art");
            }
            finally
            {
                PlaceholderArt.ClearOverrides();
                System.IO.Directory.Delete(root, true);
            }
        }

        [UnityTest]
        public IEnumerator Director_PlaysInHisPortrait_InsideItsFrame()
        {
            Flow.StartLevel(0);
            yield return null;
            var cam = controller.hud.director;
            Assert.IsTrue(cam.gameObject.activeInHierarchy, "the director watches the level");
            Assert.IsNotNull(cam.Footage, "he is on video");
            Assert.IsNotNull(cam.stage.GetComponentInParent<Mask>(), "inside the portrait's frame");
            Assert.IsNotNull(cam.overRim.GetComponentInParent<Mask>(), "all of him: nothing leaves the frame");
            Assert.AreEqual(DirectorCamView.StageLight, cam.lens.color, "warm studio light behind him");
            Assert.AreEqual(PlaceholderArt.Ground, cam.frame.color, "a cream frame");
            var screen = WorldRect(cam.lens.rectTransform);
            var face = WorldRect(cam.stage).width * 270f / 512f; // the head is 270 of the canvas's 512 px
            Assert.Greater(face / screen.width, 0.6f, "his face fills the portrait");
        }

        [UnityTest]
        public IEnumerator Home_ShowsTheArea_BuildIsItsOwnScreen_BackReturnsHome()
        {
            Progress.Reset();
            Studio.Reset();
            for (var i = 0; i < 3; i++) Progress.MarkWon(i);
            var flow = Flow;
            flow.ShowHome();
            yield return null;
            var home = flow.home;
            var studio = flow.studio;
            Assert.IsTrue(home.IsOpen, "home opens");
            Assert.AreEqual(PlaceholderArt.AreaEmpty(Studio.CurrentArea), Object.FindFirstObjectByType<Backdrop>().Current,
                "the area being built is the home screen's picture");
            Assert.IsFalse(studio.card.gameObject.activeInHierarchy, "no build card on the home screen");
            Assert.IsTrue(home.starBadge.activeSelf, "the star counter wears a badge: a task can be built");
            home.stars.onClick.Invoke();
            yield return null;
            Assert.IsFalse(home.IsOpen, "the stars leave home");
            Assert.IsTrue(studio.IsOpen && studio.card.gameObject.activeInHierarchy, "for the build screen and its card");
            Assert.IsTrue(studio.home.gameObject.activeInHierarchy, "which has its way back");
            studio.list.GetChild(0).GetComponentInChildren<Button>().onClick.Invoke();
            yield return null;
            Assert.AreEqual(1, Studio.TasksBuilt, "Build spends stars there");
            Assert.AreEqual(1, studio.scene.Count, "the built prop stands in the area");
            var left = (3 - Studio.Areas[0].Tasks[0].Cost).ToString();
            Assert.AreEqual(left, studio.stars.text);
            studio.home.onClick.Invoke();
            yield return null;
            Assert.IsTrue(home.IsOpen, "back returns home");
            Assert.IsFalse(studio.card.gameObject.activeInHierarchy, "where there is no card again");
            Assert.AreEqual(left, home.starCount.text);
        }

        /// <summary>
        /// The director on home is a person of the area painting: 1.8 m tall at the row he stands on. Measured on the
        /// paintings, independently of the code: the Backlot's 3 m roll-up door is 270 px tall at the wall's foot
        /// (y 712), the Sound Stage's 1.6 m lamp stand 165 px at its wall (y 895); with the eye 1.6 m up, the horizon is at
        /// y 568 and y 735, and a metre is 0.625 px per pixel below the horizon in both.
        /// </summary>
        [UnityTest]
        public IEnumerator Home_TheDirectorIsAPersonOfTheArea_ClearOfTheButtons()
        {
            var horizons = new[] { 568f, 735f };
            for (var areaIndex = 0; areaIndex < 2; areaIndex++)
            {
                Progress.Reset();
                Studio.Reset();
                var before = 0;
                for (var i = 0; i < areaIndex; i++) before += Studio.Areas[i].Tasks.Count;
                PlayerPrefs.SetInt(Studio.Key, before);
                var flow = Flow;
                flow.ShowHome();
                for (var i = 0; i < 40; i++) yield return null;
                var settled = flow.studio.director.rectTransform.anchoredPosition;
                flow.ShowHome(); // shown again while open: he must stand in the same place
                for (var i = 0; i < 40; i++) yield return null;
                Assert.AreEqual(settled.y, flow.studio.director.rectTransform.anchoredPosition.y, 0.5f, "his place does not depend on the panel's opening spring");
                var area = Studio.CurrentArea;
                Assert.AreEqual(Studio.Areas[areaIndex], area);
                var painting = PlaceholderArt.AreaEmpty(area);
                Assume.That(painting, Is.Not.Null, area.Name + " has its painting");
                var d = flow.studio.director.rectTransform;
                Assert.IsTrue(d.gameObject.activeInHierarchy, "he stands on the home screen (his department's rule)");
                // His figure inside the rect: the art's 1024×1536 canvas holds him from row 136 to his feet at row 1445.
                var c = new Vector3[4];
                d.GetWorldCorners(c);
                float RowY(float row) => Mathf.Lerp(c[1].y, c[0].y, row / 1536f);
                float ColX(float col) => Mathf.Lerp(c[0].x, c[3].x, col / 1024f);
                var scene = (RectTransform)flow.studio.scene.transform;
                var view = scene.rect.size;
                var fit = Backdrop.CoverScale(painting.rect.size, view);
                var feet = scene.InverseTransformPoint(new Vector3(0f, RowY(1445f), 0f)).y - scene.rect.yMin;
                var head = scene.InverseTransformPoint(new Vector3(0f, RowY(136f), 0f)).y - scene.rect.yMin;
                // His size: a 1.8 m person on the area's floor row (where the painting's own people would stand).
                var expected = 1.8f * 0.625f * (area.StandRow - horizons[areaIndex]) * fit;
                Assert.Greater(area.StandRow, horizons[areaIndex] + 50f, area.Name + ": the floor row is below the horizon");
                Assert.AreEqual(expected, head - feet, expected * 0.06f, area.Name + ": as tall as a 1.8 m person of the painting");
                Assert.Greater(head - feet, 500f, area.Name + ": clearly larger than the small figure he was (≈380 units)");
                // His place, as before the resize (user, 2026-12-09): the bottom left corner, in front, at the frame's edge,
                // his feet just over the Play row.
                var safeRect = WorldRect((RectTransform)flow.home.transform.Find("safe"));
                Assert.Less(ColX(217f) - safeRect.xMin, 40f, area.Name + ": his figure starts at the frame's left edge");
                var playTop = WorldRect((RectTransform)flow.home.play.transform).yMax;
                Assert.GreaterOrEqual(RowY(1445f), playTop, area.Name + ": his feet stand over the Play row");
                Assert.Less(RowY(1445f) - playTop, 60f, area.Name + ": just over it, in the bottom left corner");
                var figure = Rect.MinMaxRect(ColX(217f), RowY(1445f), ColX(858f), RowY(136f));
                var home = flow.home;
                foreach (var other in new[] { (RectTransform)home.play.transform, (RectTransform)home.tabs.transform,
                    home.starChip, (RectTransform)home.coinCount.transform.parent, (RectTransform)home.lifeTimer.transform.parent })
                    Assert.IsFalse(figure.Overlaps(WorldRect(other)), $"{area.Name}: he covers {other.name}");
            }
        }

        [UnityTest]
        public IEnumerator Home_StarBadge_CountsWhatCanBeBuilt_AndTheStarsOpenTheBuildScreen()
        {
            Progress.Reset();
            Studio.Reset();
            var flow = Flow;
            flow.ShowHome();
            yield return null;
            Assert.IsFalse(flow.home.starBadge.activeSelf, "no stars, no badge");
            Assert.IsTrue(flow.home.stars.gameObject.activeInHierarchy, "the counter is there all the same");
            // Stars for exactly the first two tasks (whatever they cost), and one short of the third.
            var tasks = Studio.Areas[0].Tasks;
            var two = tasks[0].Cost + tasks[1].Cost;
            for (var i = 0; i < two + tasks[2].Cost - 1; i++) Progress.MarkWon(i);
            flow.ShowHome();
            yield return null;
            Assert.IsTrue(flow.home.starBadge.activeSelf, "stars to build with: the badge");
            Assert.AreEqual("2", flow.home.starBadgeCount.text, "the two tasks the stars pay for, in order");
            flow.home.stars.onClick.Invoke();
            yield return null;
            Assert.IsFalse(flow.home.IsOpen, "the stars leave home");
            Assert.IsTrue(flow.studio.IsOpen && flow.studio.card.gameObject.activeInHierarchy, "for the build screen");
        }

        [UnityTest]
        public IEnumerator Button_MadeWhileItsPanelIsClosing_IsNotLeftFaded()
        {
            // A panel that closes and opens again in one frame (home → the build screen) makes its rows while its group is not
            // interactable; a button made then must not keep the disabled tint once the panel is open.
            var canvas = Object.FindFirstObjectByType<Canvas>();
            var host = UiFactory.Stretch("faded test", canvas.transform);
            var group = host.gameObject.AddComponent<CanvasGroup>();
            group.interactable = false;
            var b = UiFactory.Button("b", host, "Build", PlaceholderArt.Accent, Color.white);
            yield return null;
            group.interactable = true;
            yield return null;
            Assert.AreEqual(1f, b.targetGraphic.canvasRenderer.GetAlpha(), 1e-3f, "the button is not left half transparent");
            Assert.AreEqual(Color.white, b.targetGraphic.canvasRenderer.GetColor(), "nor tinted");
            Object.Destroy(host.gameObject);
        }

        [UnityTest]
        public IEnumerator BuildScreen_AnAreaFinished_MovesOnToTheNext()
        {
            Progress.Reset();
            Studio.Reset();
            for (var i = 0; i < 20; i++) Progress.MarkWon(i);
            PlayerPrefs.SetInt(Studio.Key, Studio.Areas[0].Tasks.Count - 1); // the Backlot's last task is next
            var flow = Flow;
            flow.ShowStudio();
            yield return null;
            var studio = flow.studio;
            studio.list.GetChild(0).GetComponentInChildren<Button>().onClick.Invoke();
            yield return null;
            Assert.AreEqual(Studio.Areas[0].Tasks.Count, studio.scene.Count, "the finished area stands complete");
            var next = studio.list.GetChild(0).GetComponentInChildren<Button>();
            Assert.AreEqual("Next area", next.GetComponentInChildren<Text>().text);
            next.onClick.Invoke();
            yield return null;
            Assert.AreEqual(Studio.Areas[1].Name, studio.areaTitle.text, "the next area comes up on the build screen");
        }

        [UnityTest]
        public IEnumerator Home_SettingsAreAButtonAway_TheLevelListStaysInTheCode()
        {
            var flow = Flow;
            flow.ShowHome();
            yield return null;
            flow.home.settings.onClick.Invoke();
            Assert.IsTrue(flow.home.settingsView.IsOpen, "settings open over home");
            flow.home.settingsView.Close();
            // Home has no way to the level list for now (only Home and Areas), but the list itself still works.
            flow.ShowLevelSelect();
            yield return null;
            Assert.IsTrue(flow.levelSelect.panel.IsOpen, "the level list opens");
            Assert.IsFalse(flow.studio.IsOpen, "and the studio goes with home");
        }

        [UnityTest]
        public IEnumerator Home_Tabs_SlideBetweenHomeAndAreas_TheSelectedOneRaisedAndWider()
        {
            var flow = Flow;
            flow.ShowHome();
            yield return null;
            var home = flow.home;
            var tabs = home.tabs;
            var width = ((RectTransform)tabs.homePage.parent).rect.width;
            Assert.AreEqual(HomeTab.Home, tabs.Selected, "home opens on its Home tab");
            Assert.AreEqual(0f, tabs.homePage.anchoredPosition.x, 1f, "Home's page in view");
            Assert.AreEqual(-width, tabs.areasPage.anchoredPosition.x, 1f, "Areas waiting off to the left");
            Assert.Greater(((RectTransform)tabs.homeTab.transform).rect.width, ((RectTransform)tabs.areasTab.transform).rect.width, "the selected tab is wider");
            Assert.IsTrue(tabs.homeLabel.enabled && !tabs.areasLabel.enabled, "only the selected tab shows its name");
            Assert.Less(WorldRect((RectTransform)tabs.areasTab.transform).center.x, WorldRect((RectTransform)tabs.homeTab.transform).center.x, "Areas on the left");

            tabs.areasTab.onClick.Invoke();
            yield return null;
            yield return null;
            Assert.AreEqual(HomeTab.Areas, tabs.Selected);
            var mid = tabs.areasPage.anchoredPosition.x;
            Assert.Greater(mid, -width + 1f, "Areas is on its way in");
            Assert.Less(mid, -1f, "not there at once: it slides");
            for (var i = 0; i < 60; i++) yield return null;
            Assert.AreEqual(0f, tabs.areasPage.anchoredPosition.x, 1f, "Areas in view");
            Assert.AreEqual(width, tabs.homePage.anchoredPosition.x, 1f, "Home's page gone off to the right");
            Assert.Greater(((RectTransform)tabs.areasTab.transform).rect.width, ((RectTransform)tabs.homeTab.transform).rect.width, "now Areas is the wide one");
            Assert.IsTrue(tabs.areasLabel.enabled && !tabs.homeLabel.enabled);
            var raised = WorldRect(tabs.highlight);
            Assert.Greater(raised.yMax, WorldRect((RectTransform)tabs.transform).yMax, "the selected tab stands up out of the bar");
            Assert.AreEqual(WorldRect((RectTransform)tabs.areasTab.transform).center.x, raised.center.x, 2f, "over the Areas tab");
            Assert.Greater(home.areas.Shown.Count, 0, "the area cards are laid out");

            // Grabbed mid-flight: back to Home two frames in, the same spring turns round and lands there cleanly.
            tabs.homeTab.onClick.Invoke();
            yield return null;
            yield return null;
            tabs.areasTab.onClick.Invoke();
            yield return null;
            tabs.homeTab.onClick.Invoke();
            var most = float.MinValue;
            for (var i = 0; i < 60; i++)
            {
                yield return null;
                most = Mathf.Max(most, tabs.Position);
            }
            Assert.AreEqual(HomeTab.Home, tabs.Selected);
            Assert.AreEqual(0f, tabs.homePage.anchoredPosition.x, 1f, "Home's page back in view");
            Assert.Less(most, 1.005f, "it settles cleanly: no visible overshoot");

            // Reduced motion: the change is immediate.
            MotionSettings.ReducedMotion = true;
            tabs.areasTab.onClick.Invoke();
            Assert.AreEqual(0f, tabs.areasPage.anchoredPosition.x, 1f, "at once under reduced motion");
        }

        /// <summary>Sets how many studio tasks are built (the stars to pay for them won first) and opens the Areas tab.</summary>
        private IEnumerator OpenAreas(int tasksBuilt, int extraStars = 0)
        {
            Progress.Reset();
            Studio.Reset();
            var cost = 0;
            var left = tasksBuilt;
            foreach (var a in Studio.Areas)
            foreach (var t in a.Tasks)
                if (left-- > 0) cost += t.Cost;
            for (var i = 0; i < cost + extraStars; i++) Progress.MarkWon(i);
            PlayerPrefs.SetInt(Studio.Key, tasksBuilt);
            Flow.ShowHome();
            yield return null;
            Flow.home.ShowTab(HomeTab.Areas);
            for (var i = 0; i < 90; i++) yield return null;
        }

        [UnityTest]
        public IEnumerator Areas_Cards_NextLockedOnTop_ThenTheCurrent_ThenTheFinished()
        {
            var a0 = Studio.Areas[0].Tasks.Count;
            // Two tasks into the second area: the third locked on top, the second being built, the first finished.
            yield return OpenAreas(a0 + 2);
            var areas = Flow.home.areas;
            var shown = areas.Shown;
            Assert.AreEqual(3, shown.Count);
            Assert.AreEqual((2, AreaCardState.Locked), (shown[0].Index, shown[0].State), "the next area, locked, on top");
            Assert.AreEqual((1, AreaCardState.Current), (shown[1].Index, shown[1].State), "then the one being built");
            Assert.AreEqual((0, AreaCardState.Finished), (shown[2].Index, shown[2].State), "then the finished one");
            Assert.AreEqual(3, areas.list.childCount, "one card each");
            // Each card: its "Area N" tab and the name on the ribbon.
            for (var i = 0; i < 3; i++)
            {
                var card = areas.list.GetChild(i);
                var texts = card.GetComponentsInChildren<Text>();
                Assert.IsTrue(System.Array.Exists(texts, t => t.text == $"Area {shown[i].Index + 1}"), $"card {i} says its number");
                Assert.IsTrue(System.Array.Exists(texts, t => t.text == Studio.Areas[shown[i].Index].Name), $"card {i} says its name");
            }
            // The finished card shows the whole painting (the empty one and every layer); the locked one has its padlock.
            var finished = areas.list.GetChild(2);
            var layers = System.Array.FindAll(finished.GetComponentsInChildren<Image>(), img => img.sprite != null && img.sprite.name.StartsWith("area_"));
            Assert.AreEqual(Studio.Areas[0].Tasks.Count + 1, layers.Length, "the finished painting: empty + every built layer");
            var locked = areas.list.GetChild(0);
            Assert.IsNotNull(locked.GetComponentsInChildren<Image>().FirstOrDefault(img => img.sprite == PlaceholderArt.LockIcon() || img.sprite == PlaceholderArt.AreaLockedPlate()),
                "the locked card has its padlock");
            Assert.IsNull(locked.GetComponentInChildren<Button>(), "nothing to do on a locked card");

            // The current card: "Complete Area ★ N", N being what its remaining tasks cost, read from Studio.
            var tasks = Studio.Areas[1].Tasks;
            var n = 0;
            for (var i = 2; i < tasks.Count; i++) n += tasks[i].Cost;
            Assert.AreEqual(n, AreasView.StarsToFinish(1));
            var complete = areas.Complete;
            Assert.IsNotNull(complete, "the current card has its button");
            Assert.IsTrue(complete.transform.IsChildOf(areas.list.GetChild(1)), "on the current card");
            Assert.AreEqual("Complete Area", complete.GetComponentInChildren<Text>().text);
            Assert.AreEqual(n.ToString(), complete.transform.Find("stars").GetComponent<Text>().text, "the stars still to spend on it");
            complete.onClick.Invoke();
            yield return null;
            Assert.IsFalse(Flow.home.IsOpen, "it leaves home");
            Assert.IsTrue(Flow.studio.IsOpen && Flow.studio.card.gameObject.activeInHierarchy, "for the build screen");
        }

        [UnityTest]
        public IEnumerator Areas_AtTheStart_TheFirstAreaAndTheNextLocked()
        {
            yield return OpenAreas(0);
            var shown = Flow.home.areas.Shown;
            Assert.AreEqual(2, shown.Count);
            Assert.AreEqual((1, AreaCardState.Locked), (shown[0].Index, shown[0].State));
            Assert.AreEqual((0, AreaCardState.Current), (shown[1].Index, shown[1].State));
            var all = 0;
            foreach (var t in Studio.Areas[0].Tasks) all += t.Cost;
            Assert.AreEqual(all.ToString(), Flow.home.areas.Complete.transform.Find("stars").GetComponent<Text>().text, "the whole area's cost");
        }

        [UnityTest]
        public IEnumerator Areas_AnAreaWithoutItsPainting_ShowsOnlyItsLockedCard()
        {
            // All six are painted now: take the third's painting away to check the rule for an area still to come.
            var built = Studio.Areas[0].Tasks.Count + Studio.Areas[1].Tasks.Count;
            PlaceholderArt.Override("Areas/area_costume_empty", null);
            try
            {
                yield return OpenAreas(built);
                var shown = Flow.home.areas.Shown;
                Assert.AreEqual(3, shown.Count, "the unpainted area and the finished ones, nothing beyond");
                Assert.AreEqual((2, AreaCardState.Locked), (shown[0].Index, shown[0].State), "the unpainted area stays behind its lock");
                for (var i = 1; i < shown.Count; i++) Assert.AreEqual(AreaCardState.Finished, shown[i].State);
                Assert.IsNull(Flow.home.areas.Complete, "no Complete Area for an area that cannot be seen yet");
            }
            finally
            {
                PlaceholderArt.ClearOverrides();
            }
        }

        [UnityTest]
        public IEnumerator Areas_ThePaintedThirdArea_IsTheNextLockedCard_WithTheApprovedFrameAndPlate()
        {
            yield return OpenAreas(Studio.Areas[0].Tasks.Count + 2);
            var areas = Flow.home.areas;
            Assert.AreEqual((2, AreaCardState.Locked), (areas.Shown[0].Index, areas.Shown[0].State), "Costume Department: the next, locked");
            var locked = areas.list.GetChild(0);
            Assert.AreSame(PlaceholderArt.AreaLockedPlate(), locked.GetComponentsInChildren<Image>().First(i => i.name == "locked").sprite, "its barred door");
            foreach (Transform card in areas.list)
            {
                var rim = card.GetComponentsInChildren<Image>().FirstOrDefault(i => i.name == "rim");
                Assert.IsNotNull(rim, card.name + " wears the card frame");
                Assert.AreSame(PlaceholderArt.AreaCardFrame(), rim.sprite);
                Assert.AreEqual(Image.Type.Sliced, rim.type);
                Assert.AreSame(PlaceholderArt.AreaTab(), card.GetComponentsInChildren<Image>().First(i => i.name == "area tab").sprite, "the Area N tab");
            }
            Assert.AreSame(PlaceholderArt.TabIcon(HomeTab.Areas), Flow.home.tabs.areasIcon.GetComponent<Image>().sprite, "the Areas tab icon");
        }

        [UnityTest]
        public IEnumerator Splash_ShowsTheName_SettlesIn_ThenGoesHome_AlsoUnderReducedMotion()
        {
            foreach (var reduced in new[] { false, true })
            {
                MotionSettings.ReducedMotion = reduced;
                Flow.ShowHome();
                yield return null;
                Flow.home.Hide();
                yield return null;
                var splash = Flow.splash;
                Assert.IsTrue(Flow.ShowSplash(), "the splash's art is in the game");
                Assert.IsTrue(splash.IsUp, "it shows at launch");
                Assert.AreEqual("Cine Match", splash.title.text, "the name, written by code on the plate");
                Assert.AreSame(PlaceholderArt.TitlePlate(), splash.plate.GetComponent<Image>().sprite);
                if (reduced) Assert.AreEqual(1f, splash.PlateScale, 1e-4f, "no settle under reduced motion");
                else Assert.Less(splash.PlateScale, 0.95f, "the plate starts small and settles in");
                yield return null;
                Assert.IsFalse(Flow.home.IsOpen, "it holds before Home");
                var frames = 0;
                while (!Flow.home.IsOpen && ++frames < 300) yield return null;
                Assert.IsTrue(Flow.home.IsOpen, "then Home");
                Assert.AreEqual(1f, splash.PlateScale, 0.01f, "the plate settled");
                if (reduced) Assert.IsFalse(splash.IsUp, "cut straight to Home under reduced motion");
                else
                {
                    Assert.IsTrue(splash.IsUp, "it fades away over Home");
                    while (splash.IsUp && ++frames < 400) yield return null;
                    Assert.IsFalse(splash.IsUp, "and is gone");
                }
            }
            // A level taking the screen first: the splash steps aside without going Home.
            MotionSettings.ReducedMotion = false;
            Flow.ShowSplash();
            Flow.StartLevel(0);
            yield return null;
            Assert.IsFalse(Flow.splash.IsUp);
            for (var i = 0; i < 120; i++) yield return null;
            Assert.IsFalse(Flow.home.IsOpen, "the level stays");
        }

        [UnityTest]
        public IEnumerator Areas_CardsComeInOneAfterTheOther()
        {
            Progress.Reset();
            Studio.Reset();
            PlayerPrefs.SetInt(Studio.Key, Studio.Areas[0].Tasks.Count + 1);
            Flow.ShowHome();
            yield return null;
            var areas = Flow.home.areas;
            Flow.home.ShowTab(HomeTab.Areas);
            for (var i = 0; i < 4; i++) yield return null;
            Assert.Greater(areas.Arrived(0), 0.2f, "the top card is coming in");
            Assert.Less(areas.Arrived(2), areas.Arrived(0) - 0.1f, "the ones below follow it");
            for (var i = 0; i < 90; i++) yield return null;
            for (var i = 0; i < 3; i++) Assert.AreEqual(1f, areas.Arrived(i), 0.01f, $"card {i} has landed");
            MotionSettings.ReducedMotion = true;
            Flow.home.ShowTab(HomeTab.Areas);
            Assert.AreEqual(1f, areas.Arrived(2), 0.001f, "all at once under reduced motion");
        }

        [UnityTest]
        public IEnumerator Home_PlayBreathes_NowAndThen_NotUnderReducedMotion()
        {
            var flow = Flow;
            flow.ShowHome();
            var most = 0f;
            for (var i = 0; i < 300; i++)
            {
                yield return null;
                most = Mathf.Max(most, flow.home.BreathNow);
            }
            Assert.Greater(most, 0.008f, "Play swells a little now and then");
            Assert.Less(most, 0.03f, "but only a little");
            MotionSettings.ReducedMotion = true;
            flow.ShowHome();
            most = 0f;
            for (var i = 0; i < 300; i++)
            {
                yield return null;
                most = Mathf.Max(most, flow.home.BreathNow);
            }
            Assert.AreEqual(0f, most, 1e-4f, "never under reduced motion");
        }

        private static Rect WorldRect(RectTransform rt)
        {
            var c = new Vector3[4];
            rt.GetWorldCorners(c);
            return Rect.MinMaxRect(c[0].x, c[0].y, c[2].x, c[2].y);
        }

        [UnityTest]
        public IEnumerator Hud_GoalCounts_ReadAtAGlance()
        {
            level.goals = new List<GoalEntry>
            {
                new GoalEntry { type = GoalType.CollectColor, color = PieceColor.Red, target = 40 },
                new GoalEntry { type = GoalType.CollectColor, color = PieceColor.Green, target = 40 },
                new GoalEntry { type = GoalType.CollectColor, color = PieceColor.Blue, target = 40 },
            };
            controller.StartLevel(level);
            yield return null;
            Canvas.ForceUpdateCanvases();
            for (var i = 0; i < 3; i++)
            {
                var badge = controller.hud.GoalBadge(i);
                // Canvas units (the HUD is not scaled): the moves read at 88, a goal's count needs at least half of that.
                Assert.GreaterOrEqual(badge.rect.height, 44f, $"goal {i}'s count is too small to read at a glance");
                Assert.GreaterOrEqual(badge.GetComponent<Text>().cachedTextGenerator.fontSizeUsedForBestFit, 44, $"goal {i}'s count is drawn large enough");
            }
        }

        [UnityTest]
        public IEnumerator LevelList_MarksWonNextAndLocked_AndOpensTheStartCard()
        {
            var locks = LevelSelectView.LocksOn;
            LevelSelectView.LocksOn = true; // the locks as they were; LevelList_LocksOff_OpensAnyLevel covers today's list
            try
            {
            Progress.Reset();
            Progress.MarkWon(0);
            Progress.MarkWon(1);
            var flow = Flow;
            flow.ShowLevelSelect();
            yield return null;
            var rows = flow.levelSelect.list;
            Button Row(int i) => rows.GetChild(i).GetComponent<Button>();
            Assert.AreEqual(LevelState.Done, LevelSelectView.StateOf(1, Progress.Completed));
            Assert.IsTrue(Row(0).interactable && Row(1).interactable, "won levels can be played again");
            Assert.IsTrue(Row(2).interactable, "the next level can be played");
            Assert.IsFalse(Row(3).interactable, "levels after the next are locked");
            Assert.AreEqual(Color.white, Row(2).GetComponentInChildren<Text>().color, "the next level is the red row (white on red)");
            Assert.AreEqual(PlaceholderArt.Ink, Row(0).GetComponentInChildren<Text>().color);
            Row(3).onClick.Invoke();
            Assert.IsFalse(flow.levelStart.IsOpen, "a locked level opens nothing");
            Row(2).onClick.Invoke();
            Assert.IsTrue(flow.levelStart.IsOpen, "a level opens its start card first, as Play on home does");
            Assert.AreEqual(2, flow.levelStart.LevelIndex);
            Assert.AreNotEqual(2, flow.CurrentIndex, "and nothing starts before Play");
            }
            finally { LevelSelectView.LocksOn = locks; }
        }

        [UnityTest]
        public IEnumerator RibbonTitles_SitOnTheRibbonsBand_NotItsTails()
        {
            Assume.That(PlaceholderArt.Ribbon(), Is.Not.Null, "the ribbon art");
            yield return null;
            var ribbons = 0;
            foreach (var img in Object.FindObjectsByType<Image>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (img.sprite != PlaceholderArt.Ribbon()) continue;
                var label = img.GetComponentInChildren<Text>(true);
                if (label == null) continue;
                ribbons++;
                var r = new Vector3[4];
                img.rectTransform.GetWorldCorners(r);
                var t = new Vector3[4];
                label.rectTransform.GetWorldCorners(t);
                var lift = ((t[0].y + t[1].y) - (r[0].y + r[1].y)) / 2f / (r[1].y - r[0].y);
                Assert.AreEqual(PlaceholderArt.RibbonBand.center.y - 0.5f, lift, 0.01f, img.name + "'s title is not centred on its band");
            }
            Assert.Greater(ribbons, 4, "the cards' and the counters' ribbons");
        }

        [UnityTest]
        public IEnumerator RibbonTitles_ACapitalSitsInTheMiddleOfTheBand()
        {
            Assume.That(PlaceholderArt.Ribbon(), Is.Not.Null, "the ribbon art");
            yield return null;
            var checkedOnes = 0;
            var report = new System.Text.StringBuilder();
            foreach (var img in Object.FindObjectsByType<Image>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (img.sprite != PlaceholderArt.Ribbon()) continue;
                var label = img.GetComponentInChildren<Text>(true);
                if (label == null) continue;
                // A capital H, in the label's own settings: its quad runs from the baseline to the cap height.
                var rect = label.rectTransform.rect;
                var settings = label.GetGenerationSettings(rect.size);
                var gen = new TextGenerator();
                gen.Populate("H", settings);
                var verts = gen.verts;
                Assume.That(verts.Count, Is.GreaterThanOrEqualTo(4));
                float lo = float.MaxValue, hi = float.MinValue;
                for (var i = 0; i < 4; i++)
                {
                    lo = Mathf.Min(lo, verts[i].position.y);
                    hi = Mathf.Max(hi, verts[i].position.y);
                }
                var unit = label.pixelsPerUnit;
                var capMiddle = (lo + hi) / 2f / unit; // in the label's local space, the pivot at its rect's centre
                var off = (capMiddle - rect.center.y) / rect.height; // the label's rect is the band
                report.AppendLine($"{img.transform.parent.name}/{img.name}: cap middle {off:0.000} of the band");
                Assert.AreEqual(0f, off, 0.02f, $"{img.transform.parent.name}'s ribbon title sits off its band's middle ({off:0.000})");
                checkedOnes++;
            }
            Debug.Log("Ribbon titles:\n" + report);
            Assert.Greater(checkedOnes, 4);
            // Every title written on a ribbon stays on one line, however long ("Leave this take?").
            foreach (var img in Object.FindObjectsByType<Image>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (img.sprite != PlaceholderArt.Ribbon()) continue;
                var label = img.GetComponentInChildren<Text>(true);
                if (label == null || string.IsNullOrEmpty(label.text)) continue;
                var gen = new TextGenerator();
                gen.Populate(label.text, label.GetGenerationSettings(label.rectTransform.rect.size));
                Assert.AreEqual(1, gen.lineCount, $"\"{label.text}\" breaks over two lines on its ribbon");
            }
        }

        [UnityTest]
        public IEnumerator LevelList_LocksOff_OpensAnyLevel()
        {
            var locks = LevelSelectView.LocksOn;
            LevelSelectView.LocksOn = false;
            try
            {
            Progress.Reset();
            Progress.MarkWon(0);
            var flow = Flow;
            flow.ShowLevelSelect();
            yield return null;
            var rows = flow.levelSelect.list;
            Button Row(int i) => rows.GetChild(i).GetComponent<Button>();
            for (var i = 0; i < rows.childCount; i++) Assert.IsTrue(Row(i).interactable, $"level {i + 1} can be chosen");
            Assert.IsNull(Row(5).transform.Find("mark"), "an open level wears no lock");
            Assert.IsNotNull(Row(0).transform.Find("mark"), "a won level keeps its check");
            Row(5).onClick.Invoke();
            Assert.IsTrue(flow.levelStart.IsOpen, "any level opens its start card");
            Assert.AreEqual(5, flow.levelStart.LevelIndex);
            }
            finally { LevelSelectView.LocksOn = locks; }
        }

        [Test]
        public void LevelLocks_AreOffForNow()
        {
            Assert.IsFalse(LevelSelectView.LocksOn, "the user turned the level locks off for now (2026-12-08)");
        }

        [UnityTest]
        public IEnumerator Studio_CardShowsProgressAndTheProp_BuildSendsAStar()
        {
            Progress.Reset();
            Studio.Reset();
            for (var i = 0; i < 3; i++) Progress.MarkWon(i);
            var flow = Flow;
            flow.ShowStudio();
            yield return null;
            var studio = flow.studio;
            Assert.AreEqual(0f, studio.ProgressShare, 1e-4f);
            var row = studio.list.GetChild(0);
            Assert.AreEqual(PlaceholderArt.TaskArt(Studio.Areas[0].Tasks[0]), row.Find("prop")?.GetComponent<Image>().sprite,
                "the row shows the prop the task builds");
            row.GetComponentInChildren<Button>().onClick.Invoke();
            Assert.AreEqual(1f / Studio.Areas[0].Tasks.Count, studio.ProgressShare, 1e-4f, "the bar fills to the share built");
            Assert.Greater(studio.StarsFlying, 0, "the spent star flies into the card");
            for (var i = 0; i < 120; i++) yield return null;
            Assert.AreEqual(0, studio.StarsFlying, "and lands");
            Assert.AreEqual(1f / Studio.Areas[0].Tasks.Count, studio.progressFill.anchorMax.x, 0.01f, "the fill reaches its share");
        }

        [UnityTest]
        public IEnumerator Home_PlayIsInTheThumbsReach_LivesShowTheirClock()
        {
            Wallet.LoseLife();
            var flow = Flow;
            flow.ShowHome();
            for (var i = 0; i < 30; i++) yield return null;
            var home = flow.home;
            var screen = WorldRect((RectTransform)home.transform);
            var play = WorldRect((RectTransform)home.play.transform);
            Assert.Less(play.yMax, screen.yMin + screen.height * 0.25f, "Play sits in the bottom quarter, under the thumb");
            Assert.AreEqual(screen.center.x, play.center.x, 1f, "Play is centred");
            Assert.Greater(play.yMin, WorldRect(home.tabs.highlight).yMax, "above the tab bar and its raised tab");
            var lives = (RectTransform)home.lifeTimer.transform.parent;
            Assert.AreEqual("lives", lives.name, "the refill clock is inside the lives chip");
            Assert.GreaterOrEqual(home.lifeTimer.fontSize, 34, "at a readable size");
            StringAssert.Contains(":", home.lifeTimer.text, "counting down to the next life");
        }
    }
}
