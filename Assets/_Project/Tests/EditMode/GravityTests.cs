using System.Collections.Generic;
using System.Linq;
using Match3.Core;
using NUnit.Framework;

namespace Match3.Tests
{
    public class GravityTests
    {
        private static (Board board, List<BoardEvent> events) Settle(string layout, params string[] feed)
        {
            var board = BoardText.Parse(layout);
            var events = new List<BoardEvent>();
            Gravity.Settle(board, new ScriptedPieceSource(feed), events);
            return (board, events);
        }

        private static IReadOnlyList<GridPos> PathOf(List<BoardEvent> events, int pieceId)
        {
            foreach (var e in events)
            {
                if (e is PieceMoved m && m.PieceId == pieceId) return m.Path;
                if (e is PieceSpawned s && s.Piece.Id == pieceId) return s.Path;
            }
            return null;
        }

        private static GridPos P(int x, int y) => new GridPos(x, y);

        [Test]
        public void Vertical_FallsIntoHole()
        {
            var board = BoardText.Parse("R\n_\nG");
            var redId = board[P(0, 2)].Piece.Id;
            var events = new List<BoardEvent>();
            Gravity.Settle(board, new ScriptedPieceSource("B"), events);
            Assert.AreEqual("B\nR\nG", BoardText.Format(board));
            CollectionAssert.AreEqual(new[] { P(0, 2), P(0, 1) }, PathOf(events, redId));
            var spawned = events.OfType<PieceSpawned>().Single();
            CollectionAssert.AreEqual(new[] { P(0, 3), P(0, 2) }, spawned.Path);
            Assert.AreEqual(0, spawned.Column);
        }

        [Test]
        public void Vertical_ColumnCompacts()
        {
            var board = BoardText.Parse("R\n_\nG\n_\nY");
            var redId = board[P(0, 4)].Piece.Id;
            var events = new List<BoardEvent>();
            Gravity.Settle(board, new ScriptedPieceSource("B P"), events);
            Assert.AreEqual("P\nB\nR\nG\nY", BoardText.Format(board));
            CollectionAssert.AreEqual(new[] { P(0, 4), P(0, 3), P(0, 2) }, PathOf(events, redId));
            var spawns = events.OfType<PieceSpawned>().ToList();
            CollectionAssert.AreEqual(new[] { P(0, 5), P(0, 4), P(0, 3) }, spawns[0].Path);
            CollectionAssert.AreEqual(new[] { P(0, 6), P(0, 5), P(0, 4) }, spawns[1].Path);
        }

        [Test]
        public void Spawn_FillsFromTop_InColumnOrder()
        {
            var (board, _) = Settle("_ _\n_ _", "R G", "B Y");
            Assert.AreEqual("G Y\nR B", BoardText.Format(board));
        }

        [Test]
        public void Gap_BlocksVerticalFall()
        {
            var (board, _) = Settle("R G\n. B\n_ Y", "", "P");
            Assert.AreEqual(PieceColor.Red, board[P(0, 2)].Piece.Color);
        }

        [Test]
        public void UnderGap_FilledDiagonally()
        {
            var board = BoardText.Parse("R G\n. B\n_ Y");
            var blueId = board[P(1, 1)].Piece.Id;
            var events = new List<BoardEvent>();
            Gravity.Settle(board, new ScriptedPieceSource("", "P"), events);
            Assert.AreEqual("R P\n. G\nB Y", BoardText.Format(board));
            CollectionAssert.AreEqual(new[] { P(1, 1), P(0, 0) }, PathOf(events, blueId));
        }

        [Test]
        public void Cardboard_BlocksVerticalFall()
        {
            var (board, _) = Settle("R G\n2 B\n_ Y", "", "P");
            Assert.AreEqual(PieceColor.Red, board[P(0, 2)].Piece.Color);
            Assert.AreEqual(2, board[P(0, 1)].Cardboard);
        }

        [Test]
        public void UnderCardboard_FilledDiagonally()
        {
            var (board, _) = Settle("R G\n2 B\n_ Y", "", "P");
            Assert.AreEqual("R P\n2 G\nB Y", BoardText.Format(board));
        }

        [Test]
        public void Diagonal_PrefersUpperLeft()
        {
            var (board, _) = Settle("R G B\nY 1 P\nP _ R", "G", "", "");
            Assert.AreEqual("G G B\nR 1 P\nP Y R", BoardText.Format(board));
        }

        [Test]
        public void Diagonal_APieceWithBothSidesOpen_GoesDownLeft()
        {
            var (board, _) = Settle("1 R 1\n_ B _\nP G P", "", "G Y", "");
            Assert.AreEqual("1 Y 1\nR B G\nP G P", BoardText.Format(board));
        }

        [Test]
        public void Diagonal_OnlyWhenVerticalImpossible()
        {
            var (board, _) = Settle("R G B\nY _ P\nP _ R", "", "P B", "");
            Assert.AreEqual("R B B\nY P P\nP G R", BoardText.Format(board));
        }

        [Test]
        public void Diagonal_FlowsWhileTheNeighbourColumnStillFalls()
        {
            // The cell under the cardboard does not wait for the left column to refill: the green beside it, which
            // cannot fall, slides in at once, while new pieces still come down on the left.
            var board = BoardText.Parse("_ R B\n_ 1 G\nY _ P\nY R Y");
            var greenId = board[P(2, 2)].Piece.Id;
            var events = new List<BoardEvent>();
            Gravity.Settle(board, new ScriptedPieceSource("B P", "", "R"), events);
            Assert.AreEqual(greenId, board[P(1, 1)].Piece.Id);
            CollectionAssert.AreEqual(new[] { P(2, 2), P(1, 1) }, PathOf(events, greenId));
        }

        [Test]
        public void Diagonal_FillsUnderATwoWideObstacle()
        {
            var (board, _) = Settle("R G B Y\nP 1 1 R\nG _ _ B\nY R P G", "Y", "", "", "B");
            foreach (var p in board.AllPositions())
                if (board[p].IsPlayable) Assert.IsNotNull(board[p].Piece, p.ToString());
            Assert.AreEqual("Y G B B\nR 1 1 Y\nG P R B\nY R P G", BoardText.Format(board));
        }

        [Test]
        public void Diagonal_SlideIsOneStepOfTheFall_NotAfterIt()
        {
            // A piece that falls down its column and then slides under the obstacle has one path, straight then diagonal.
            var board = BoardText.Parse("R G\n_ B\n_ 1\nP _\nY G");
            var redId = board[P(0, 4)].Piece.Id;
            var events = new List<BoardEvent>();
            Gravity.Settle(board, new ScriptedPieceSource("B Y P", ""), events);
            var path = PathOf(events, redId);
            Assert.AreEqual(P(0, 4), path[0]);
            for (var i = 1; i < path.Count; i++) Assert.AreEqual(-1, path[i].Y - path[i - 1].Y);
        }

        [Test]
        public void Diagonal_NeverTakesASpawnerUnderTheBoardsShapedTop()
        {
            // (0,1) is column 0's top cell (only a gap above it): it gets a new piece, the red beside it stays.
            var (board, _) = Settle(". R G\n_ B Y\nY G P", "P", "", "");
            Assert.AreEqual(". R G\nP B Y\nY G P", BoardText.Format(board));
        }

        [Test]
        public void Spawns_InSameColumn_StartStacked()
        {
            var (_, events) = Settle("_\n_\n_", "R G B");
            var starts = events.OfType<PieceSpawned>().Select(s => s.Path[0]).ToList();
            CollectionAssert.AreEqual(new[] { P(0, 3), P(0, 4), P(0, 5) }, starts);
        }

        [Test]
        public void ShapedTop_SpawnsAtTopmostCell()
        {
            var (board, events) = Settle(".\n.\n_\n_", "R G");
            Assert.AreEqual(".\n.\nG\nR", BoardText.Format(board));
            Assert.AreEqual(P(0, 2), events.OfType<PieceSpawned>().First().Path[0]);
        }

        [Test]
        public void NothingToDo_NoEvents()
        {
            var (board, events) = Settle("R G\nB Y");
            Assert.AreEqual("R G\nB Y", BoardText.Format(board));
            Assert.AreEqual(0, events.Count);
        }

        private const string BigLayout =
            ". . _ _ _ _ _ . .\n" +
            "_ _ _ _ _ _ _ _ _\n" +
            "_ _ 2 _ _ _ 1 _ _\n" +
            "_ _ _ _ _ _ _ _ _\n" +
            "_ _ _ _ . _ _ _ _\n" +
            "_ _ _ _ _ _ _ _ _\n" +
            "_ 3 _ _ _ _ _ 2 _\n" +
            "_ _ _ _ _ _ _ _ _\n" +
            "_ _ _ _ 1 _ _ _ _\n" +
            "_ _ _ _ _ _ _ _ _\n" +
            "_ _ _ _ _ _ _ _ _";

        private static Board BigBoardWithHoles(uint seed, int holes)
        {
            var board = BoardText.Parse(BigLayout);
            var rng = new SeededRandom(seed);
            var fill = new RandomPieceSource(rng, 5);
            var playable = board.AllPositions().Where(p => board[p].IsPlayable).ToList();
            foreach (var p in playable) board[p].Piece = fill.Next(board, p.X);
            for (var i = 0; i < holes; i++) board[playable[rng.Next(playable.Count)]].Piece = null;
            return board;
        }

        [Test]
        public void PathIsContinuous()
        {
            var board = BigBoardWithHoles(11, 30);
            var events = new List<BoardEvent>();
            Gravity.Settle(board, new RandomPieceSource(new SeededRandom(5), 5), events);
            Assert.Greater(events.Count, 0);
            var spawnIndex = new Dictionary<int, int>();
            foreach (var e in events)
            {
                IReadOnlyList<GridPos> path = e is PieceMoved m ? m.Path : ((PieceSpawned)e).Path;
                Assert.GreaterOrEqual(path.Count, 2, e.ToString());
                for (var i = 1; i < path.Count; i++)
                {
                    Assert.AreEqual(-1, path[i].Y - path[i - 1].Y, e.ToString());
                    Assert.LessOrEqual(System.Math.Abs(path[i].X - path[i - 1].X), 1, e.ToString());
                }
                if (e is PieceSpawned s)
                {
                    var spawnerY = Enumerable.Range(0, board.Height).Reverse()
                        .First(y => board[new GridPos(s.Column, y)].Kind != CellKind.Gap);
                    var k = spawnIndex.TryGetValue(s.Column, out var n) ? n : 0;
                    spawnIndex[s.Column] = k + 1;
                    Assert.AreEqual(new GridPos(s.Column, spawnerY + 1 + k), s.Path[0], e.ToString());
                }
            }
        }

        [Test]
        public void Settle_LeavesNoEmptyPlayableCell()
        {
            for (uint seed = 1; seed <= 20; seed++)
            {
                var board = BigBoardWithHoles(seed, 30);
                Gravity.Settle(board, new RandomPieceSource(new SeededRandom(seed + 100), 5), new List<BoardEvent>());
                foreach (var p in board.AllPositions())
                    if (board[p].IsPlayable) Assert.IsNotNull(board[p].Piece, $"seed {seed}: empty playable cell {p}");
            }
        }

        [Test]
        public void EachPieceHasOneEvent()
        {
            var board = BigBoardWithHoles(3, 30);
            var events = new List<BoardEvent>();
            Gravity.Settle(board, new RandomPieceSource(new SeededRandom(9), 5), events);
            var ids = events.Select(e => e is PieceMoved m ? m.PieceId : ((PieceSpawned)e).Piece.Id).ToList();
            Assert.AreEqual(ids.Count, ids.Distinct().Count());
        }
    }
}
