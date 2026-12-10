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

namespace Match3.PlayTests
{
    /// <summary>The four specials on the real Main scene: each plays its own motion, and what it hits waits for the effect.</summary>
    public class SpecialFxTests
    {
        private GameController controller;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.captureDeltaTime = 1f / 60f;
            MotionSettings.ReducedMotion = false;
            foreach (var f in NewOnSet.All) Tutorial.MarkSeen(f.Key);
            for (var i = 0; i < Tutorial.GuidedLevels; i++) Tutorial.Guided(i);
            Wallet.Reset();
            BoosterBag.Reset();
            SceneManager.LoadScene("Main");
            yield return null;
            controller = Object.FindFirstObjectByType<GameController>();
            var level = ScriptableObject.CreateInstance<LevelAsset>();
            level.levelName = "Test";
            level.width = 7;
            level.height = 7;
            level.layout = string.Join("\n", Enumerable.Repeat("_ _ _ _ _ _ _", 7));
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
            MotionSettings.ReducedMotion = false;
            Progress.Reset();
            Studio.Reset();
            Wallet.Reset();
            BoosterBag.Reset();
            Tutorial.Reset();
        }

        private Vector2 W(GridPos p) => controller.boardView.Layout.CellToWorld(p);
        private float Cell => controller.boardView.Layout.CellSize;

        private PieceView ViewAt(GridPos p) =>
            Object.FindObjectsByType<PieceView>(FindObjectsSortMode.None).FirstOrDefault(v => (v.Position - W(p)).magnitude < Cell * 0.01f);

        private IEnumerator Place(GridPos p, SpecialKind kind, LineAxis axis = LineAxis.Horizontal)
        {
            var board = controller.Game.Board;
            board[p].Piece = Piece.MakeSpecial(board.NextPieceId(), kind, axis);
            controller.boardView.Build(board, controller.boardView.Layout);
            yield return null;
        }

        private IEnumerator WaitUntilIdle(int cap = 1200)
        {
            yield return null;
            for (var frames = 0; controller.Busy; frames++)
            {
                if (frames > cap) Assert.Fail($"move still animating after {cap} frames");
                yield return null;
            }
        }

        private static bool Shrinking(PieceView v, float full) => v == null || v.transform.localScale.x < full * 0.97f;

        [UnityTest]
        public IEnumerator Clapper_ArmSnapsShut_TargetsWaitForTheStrike()
        {
            var origin = new GridPos(3, 3);
            yield return Place(origin, SpecialKind.Clapper);
            var color = EffectResolver.MostCommonColor(controller.Game.Board);
            var targets = controller.Game.Board.AllPositions()
                .Where(p => controller.Game.Board[p].Piece != null && controller.Game.Board[p].Piece.IsColored && controller.Game.Board[p].Piece.Color == color)
                .Select(ViewAt).ToList();
            Assert.IsNotEmpty(targets);
            var full = targets[0].transform.localScale.x;
            var clapper = ViewAt(origin);
            Assert.IsNotNull(clapper.Rig);
            Assert.IsTrue(clapper.Rig.Layered, "the v02 base and arm are in Resources/Specials");
            var arm = clapper.Rig.MovingPart;
            var restAngle = arm.localEulerAngles.z;

            controller.input.Tap(origin);
            var opened = 0f;
            var frames = 0;
            for (; !clapper.Rig.Struck; frames++)
            {
                if (frames > 60) Assert.Fail("the arm never came down");
                yield return null;
                opened = Mathf.Max(opened, Mathf.DeltaAngle(restAngle, arm.localEulerAngles.z));
                foreach (var t in targets) Assert.IsFalse(Shrinking(t, full), "a target went before the clapper struck");
            }
            Assert.Greater(frames, 3, "the arm swings: the strike is not on the first frame");
            Assert.Greater(opened, 5f, "the arm opens before it slams");
            for (var i = 0; i < 60 && !clapper.Rig.Rested; i++) yield return null;
            Assert.IsTrue(clapper.Rig.Rested, "the arm comes to rest");
            Assert.AreEqual(PlaceholderArt.ClapperClosed, Mathf.DeltaAngle(0f, arm.localEulerAngles.z), 0.01f, "the arm lies on the rail");
            for (var i = 0; i < 90 && targets.Any(t => t != null); i++) yield return null;
            Assert.IsTrue(targets.All(t => t == null), "every target pops once its line arrives");
            yield return WaitUntilIdle();
            Assert.IsNull(controller.boardView.CompareWithModel(controller.Game.Board));
        }

        [UnityTest]
        public IEnumerator Clapper_OnTheBoard_StaysClearlyOpen_AndShutsWhenFired()
        {
            var origin = new GridPos(3, 3);
            yield return Place(origin, SpecialKind.Clapper);
            var clapper = ViewAt(origin);
            for (var i = 0; i < 30; i++) yield return null;
            var arm = clapper.Rig.MovingPart;
            var armRenderer = arm.GetComponentInChildren<SpriteRenderer>();
            // Degrees between the arm and the slate's rail: the art draws the arm 7° off it, which reads as shut at phone size.
            var open = PlaceholderArt.ClapperRailGap + Mathf.DeltaAngle(0f, arm.localEulerAngles.z);
            Assert.GreaterOrEqual(open, 15f, "at rest the striped arm is clearly raised off the rail");
            Assert.Greater(Top(armRenderer), Top(clapper.GetComponent<SpriteRenderer>()) + Cell * 0.1f, "the arm shows above the slate");
            Assert.IsFalse(clapper.Rig.Struck);
            controller.input.Tap(origin);
            for (var i = 0; i < 60 && clapper != null && !clapper.Rig.Rested; i++) yield return null;
            Assert.IsTrue(clapper != null && clapper.Rig.Rested, "fired, it shuts");
            Assert.AreEqual(0f, Mathf.DeltaAngle(PlaceholderArt.ClapperClosed, arm.localEulerAngles.z), 0.5f, "on the rail");
            yield return WaitUntilIdle();
        }

        /// <summary>The top of what a renderer draws (its sprite's tight mesh), in world units.</summary>
        private static float Top(SpriteRenderer r)
        {
            var top = float.MinValue;
            foreach (var v in r.sprite.vertices) top = Mathf.Max(top, r.transform.TransformPoint(v).y);
            return top;
        }

        [UnityTest]
        public IEnumerator Clapper_InACombo_ShutsFirst_ThenTheComboGoesOff()
        {
            var board = controller.Game.Board;
            board[new GridPos(3, 3)].Piece = Piece.MakeSpecial(board.NextPieceId(), SpecialKind.Clapper);
            yield return Place(new GridPos(4, 3), SpecialKind.Spotlight);
            var clapper = ViewAt(new GridPos(3, 3));
            var others = Object.FindObjectsByType<PieceView>(FindObjectsSortMode.None).Where(v => v != clapper && !v.Piece.IsSpecial).ToList();
            var full = others[0].transform.localScale.y;
            controller.input.Swipe(new GridPos(3, 3), new GridPos(4, 3));
            var frames = 0;
            for (; clapper != null && !clapper.Rig.Struck; frames++)
            {
                if (frames > 90) Assert.Fail("the clapper never shut");
                yield return null;
                foreach (var v in others)
                {
                    Assert.IsTrue(v != null && !v.Piece.IsSpecial, "nothing turns into a special before the clack");
                    Assert.GreaterOrEqual(v.transform.localScale.y, full * 0.97f, "nothing is cleared before the clack");
                }
            }
            Assert.IsNotNull(clapper, "the clapper stays to shut, it does not vanish with the swap");
            Assert.Greater(frames, 3, "the arm swings shut: the clack is not on the first frame");
            yield return WaitUntilIdle();
            Assert.IsNull(controller.boardView.CompareWithModel(controller.Game.Board));
        }

        [UnityTest]
        public IEnumerator Clapper_OnTheTopRow_ItsArmOpensOverTheBoardEdgeUncut()
        {
            var origin = new GridPos(3, controller.Game.Board.Height - 1);
            yield return Place(origin, SpecialKind.Clapper);
            var clapper = ViewAt(origin);
            var arm = clapper.Rig.MovingPart.GetComponentInChildren<SpriteRenderer>();
            Assert.AreEqual(SpriteMaskInteraction.VisibleInsideMask, clapper.GetComponent<SpriteRenderer>().maskInteraction,
                "on the board its slate is masked like every piece (pieces slide in from the board's edge)");
            Assert.AreEqual(SpriteMaskInteraction.None, arm.maskInteraction,
                "its raised arm reaches past the top of its cell: on the top row the cell's mask must not cut it");
            var boardTop = W(origin).y + Cell * 0.5f;
            controller.input.Tap(origin);
            var above = false;
            for (var i = 0; i < 12 && !clapper.Rig.Struck; i++)
            {
                yield return null;
                if (arm.bounds.max.y > boardTop + Cell * 0.09f) above = true; // past the board mask's edge
                foreach (var r in clapper.GetComponentsInChildren<SpriteRenderer>(true))
                    Assert.AreEqual(SpriteMaskInteraction.None, r.maskInteraction,
                        $"{r.name}: a special playing its effect is not cut by the board's edge");
            }
            Assert.IsTrue(above, "the open arm reaches past the top row's edge, where the mask would cut it");
            yield return WaitUntilIdle();
        }

        [UnityTest]
        public IEnumerator Spotlight_LightRunsOut_NearPiecesGoFirst()
        {
            yield return Place(new GridPos(0, 3), SpecialKind.Spotlight);
            var near = ViewAt(new GridPos(1, 3));
            var far = ViewAt(new GridPos(6, 3));
            var full = near.transform.localScale.x;
            controller.input.Tap(new GridPos(0, 3));
            int nearFrame = -1, farFrame = -1;
            for (var i = 0; i < 120 && farFrame < 0; i++)
            {
                yield return null;
                if (nearFrame < 0 && Shrinking(near, full)) nearFrame = i;
                if (farFrame < 0 && Shrinking(far, full)) farFrame = i;
            }
            Assert.GreaterOrEqual(nearFrame, 0);
            Assert.Greater(farFrame, nearFrame + 2, "the beam's head reaches the far end of the row later");
            yield return WaitUntilIdle();
            Assert.IsNull(controller.boardView.CompareWithModel(controller.Game.Board));
        }

        [UnityTest]
        public IEnumerator Spotlight_AColumnFallsAsSoonAsItsCellIsClear_NotAfterTheWholeBeam()
        {
            yield return Place(new GridPos(0, 3), SpecialKind.Spotlight);
            var above = ViewAt(new GridPos(1, 4)); // falls into (1, 3) once the beam has taken that piece
            var far = ViewAt(new GridPos(6, 3));   // the last piece the beam reaches
            var rest = above.Position.y;
            controller.input.Tap(new GridPos(0, 3));
            var fell = false;
            for (var i = 0; i < 240 && far != null; i++)
            {
                yield return null;
                if (above != null && above.Position.y < rest - Cell * 0.05f) fell = true;
            }
            Assert.IsTrue(fell, "the second column drops while the beam is still taking the far end of the row");
            yield return WaitUntilIdle();
            Assert.IsNull(controller.boardView.CompareWithModel(controller.Game.Board));
        }

        [UnityTest]
        public IEnumerator Drones_SetOffTogether_FlyAtTheSameTime()
        {
            var board = controller.Game.Board;
            board[new GridPos(2, 3)].Piece = Piece.MakeSpecial(board.NextPieceId(), SpecialKind.Drone);
            board[new GridPos(4, 3)].Piece = Piece.MakeSpecial(board.NextPieceId(), SpecialKind.Drone);
            yield return Place(new GridPos(3, 3), SpecialKind.Pyro); // its blast sets off both
            var top = ViewAt(new GridPos(3, 6)); // above the 5×5 blast: it falls into the cleared column
            var topRest = top.Position.y;
            controller.input.Tap(new GridPos(3, 3));
            var most = 0;
            var fellWhileFlying = false;
            for (var i = 0; i < 600 && controller.Busy; i++)
            {
                yield return null;
                var flying = Object.FindObjectsByType<PieceView>(FindObjectsSortMode.None).Count(v => v.Rig != null && v.Rig.Flying);
                most = Mathf.Max(most, flying);
                if (flying > 0 && top != null && top.Position.y < topRest - Cell * 0.05f) fellWhileFlying = true;
            }
            Assert.AreEqual(2, most, "both drones are in the air together, not one after the other");
            Assert.IsTrue(fellWhileFlying, "the blast's columns fall while the drones are still in the air");
            yield return WaitUntilIdle();
            Assert.IsNull(controller.boardView.CompareWithModel(controller.Game.Board));
        }

        [UnityTest]
        public IEnumerator FlashPot_SquashesThenGoesOff()
        {
            var origin = new GridPos(3, 3);
            yield return Place(origin, SpecialKind.Pyro);
            var pot = ViewAt(origin);
            var neighbour = ViewAt(new GridPos(4, 3));
            var full = neighbour.transform.localScale.x;
            controller.input.Tap(origin);
            var squashed = false;
            var frames = 0;
            for (; !pot.Rig.Boomed; frames++)
            {
                if (frames > 60) Assert.Fail("the flash pot never went off");
                yield return null;
                if (pot == null) break;
                var s = pot.transform.localScale;
                if (s.y < s.x * 0.97f) squashed = true;
                Assert.AreEqual(0, Object.FindObjectsByType<FxView>(FindObjectsSortMode.None).Length, "no sparks before it goes off");
                Assert.IsFalse(Shrinking(neighbour, full), "the blast has not reached its neighbour yet");
            }
            Assert.IsTrue(squashed, "the pot squashes as the charge catches");
            Assert.Greater(frames, 2);
            yield return null;
            yield return null;
            Assert.Greater(Object.FindObjectsByType<FxView>(FindObjectsSortMode.None).Length, 0, "sparks and smoke when it goes off");
            yield return WaitUntilIdle();
            Assert.IsNull(controller.boardView.CompareWithModel(controller.Game.Board));
        }

        [UnityTest]
        public IEnumerator Drone_ItselfTakesOff_LiftsAndLeavesATrail()
        {
            var origin = new GridPos(0, 3); // at the left edge: wherever it goes, it turns round to fly right
            yield return Place(origin, SpecialKind.Drone);
            var drone = ViewAt(origin);
            var restScale = drone.transform.localScale.y; // y: a flyer's x flips as it turns round
            var rotor = drone.Rig.MovingPart;
            var turned = 0f;
            var sank = 0f;
            var lastRise = 0f;
            var beats = 0;
            var facing = 1f;
            var travel = 0f;
            controller.input.Tap(origin);
            var left = false;
            var lifted = false;
            var trail = 0;
            for (var i = 0; i < 240 && drone != null; i++)
            {
                yield return null;
                if (drone == null) break;
                var drones = Object.FindObjectsByType<PieceView>(FindObjectsSortMode.None).Count(v => v.Rig != null && v.Piece.Special == SpecialKind.Drone);
                Assert.LessOrEqual(drones, 1, "one drone: the one that went off is the one that flies");
                if ((drone.Position - W(origin)).magnitude > Cell * 0.5f) left = true;
                if (drone.Rig.Flying && drone.transform.localScale.y > restScale * 1.05f) lifted = true;
                if (drone.Rig.Flying) trail = Mathf.Max(trail, Object.FindObjectsByType<FxView>(FindObjectsSortMode.None).Length);
                if (rotor != null) turned = Mathf.Max(turned, Mathf.Abs(Mathf.DeltaAngle(0f, rotor.localEulerAngles.z)));
                if (drone.Rig.Flying)
                {
                    // Drawn height above its path: rises on each beat, sinks between.
                    var rise = drone.transform.localPosition.y - drone.Position.y;
                    if (rise < lastRise) sank += lastRise - rise;
                    lastRise = rise;
                    beats = drone.Rig.Wingbeats;
                    facing = drone.Rig.Facing;
                    travel = drone.Position.x - W(origin).x;
                }
            }
            Assert.IsTrue(left, "the drone on the board flies to its target");
            Assert.IsTrue(lifted, "it lifts off the board as it flies");
            Assert.Greater(trail, 1, "motes trail behind it");
            if (rotor != null) Assert.Greater(turned, 8f, "its moving part moves");
            if (SpecialRig.Move == FlyerMove.Flap)
            {
                Assert.GreaterOrEqual(beats, 2, "the pigeon beats its wing as it flies");
                // Lifting off alone sinks it back ≈0.02 cell (its hop's overshoot); every beat adds a rise and a sink.
                Assert.Greater(sank, Cell * 0.04f, "it rises and sinks with its wingbeats");
            }
            Assert.Greater(Mathf.Abs(travel), Cell * 0.5f, "this board sends it across, so its turn is tested");
            if (PlaceholderArt.FlyerFacing != 0)
            {
                var looksAhead = Mathf.Sign(travel) == PlaceholderArt.FlyerFacing ? 1f : -1f;
                Assert.Greater(facing * looksAhead, 0.5f, "it faces where it flies");
            }
            yield return WaitUntilIdle();
            Assert.IsNull(controller.boardView.CompareWithModel(controller.Game.Board));
        }

        [UnityTest]
        public IEnumerator ReducedMotion_SpecialsStillResolveAtOnce()
        {
            MotionSettings.ReducedMotion = true;
            yield return Place(new GridPos(3, 3), SpecialKind.Clapper);
            controller.input.Tap(new GridPos(3, 3));
            yield return WaitUntilIdle(30);
            Assert.IsNull(controller.boardView.CompareWithModel(controller.Game.Board));
        }
    }
}
