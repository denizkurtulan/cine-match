using System.Linq;
using Match3.Core;
using NUnit.Framework;
using static Match3.Tests.TestBoards;

namespace Match3.Tests
{
    public class EffectTests
    {
        [Test]
        public void Spotlight_Horizontal_ClearsRow()
        {
            var b = BoardText.Parse("R G B\nY H P\nP R G");
            var ctx = Ctx(b);
            EffectResolver.Activate(ctx, P(1, 1));
            Assert.AreEqual("R G B\n_ _ _\nP R G", BoardText.Format(b));
            Assert.AreEqual(1, ctx.CountOf<SpecialActivated>());
            Assert.AreEqual(2, ctx.CountOf<PieceCleared>());
        }

        [Test]
        public void Spotlight_Vertical_ClearsColumn()
        {
            var b = BoardText.Parse("R G B\nY V P\nP R G");
            EffectResolver.Activate(Ctx(b), P(1, 1));
            Assert.AreEqual("R _ B\nY _ P\nP _ G", BoardText.Format(b));
        }

        [Test]
        public void Pyro_Clears5x5_ClippedAtEdges()
        {
            var b = BoardText.Parse(Filled(6, 6));
            Put(b, P(1, 1), SpecialKind.Pyro);
            EffectResolver.Activate(Ctx(b), P(1, 1));
            foreach (var p in b.AllPositions())
                Assert.AreEqual(p.X <= 3 && p.Y <= 3, Empty(b, p), p.ToString());
        }

        [Test]
        public void Drone_HitsNeighbors_ThenTarget()
        {
            var b = BoardText.Parse(Filled(5, 5));
            Put(b, P(2, 2), SpecialKind.Drone);
            var ctx = Ctx(b);
            EffectResolver.Activate(ctx, P(2, 2));
            foreach (var n in new[] { P(2, 3), P(2, 1), P(1, 2), P(3, 2) }) Assert.IsTrue(Empty(b, n), n.ToString());
            var flight = ctx.Events.OfType<DroneFlew>().Single();
            Assert.AreEqual(P(2, 2), flight.From);
            Assert.IsTrue(Empty(b, flight.To));
            Assert.AreEqual(5, ctx.CountOf<PieceCleared>());
        }

        [Test]
        public void Clapper_WithSwappedColor_ClearsThatColor()
        {
            var b = BoardText.Parse("R G R\nK R B");
            EffectResolver.Activate(Ctx(b), P(0, 0), PieceColor.Red);
            Assert.AreEqual("_ G _\n_ _ B", BoardText.Format(b));
        }

        [Test]
        public void Clapper_Tapped_ClearsMostCommon()
        {
            var b = BoardText.Parse("R G R\nK R B");
            EffectResolver.Activate(Ctx(b), P(0, 0));
            Assert.AreEqual("_ G _\n_ _ B", BoardText.Format(b));
        }

        [Test]
        public void MostCommonColor_TieTakesLowest()
        {
            Assert.AreEqual(PieceColor.Red, EffectResolver.MostCommonColor(BoardText.Parse("B R\nR B")));
            Assert.AreEqual(PieceColor.Blue, EffectResolver.MostCommonColor(BoardText.Parse("G B\nB G")));
        }

        [Test]
        public void Chain_SpecialInAreaActivates()
        {
            var b = BoardText.Parse("R G B\nH Y V\nP R G");
            var ctx = Ctx(b);
            EffectResolver.Activate(ctx, P(0, 1));
            Assert.AreEqual("R G _\n_ _ _\nP R _", BoardText.Format(b));
            Assert.AreEqual(2, ctx.CountOf<SpecialActivated>());
        }

        [Test]
        public void Chain_NoInfiniteLoop()
        {
            var b = BoardText.Parse("H V\nV H");
            var ctx = Ctx(b);
            EffectResolver.Activate(ctx, P(0, 1));
            Assert.AreEqual(4, ctx.CountOf<SpecialActivated>());
            Assert.AreEqual("_ _\n_ _", BoardText.Format(b));
        }

        [Test]
        public void Cardboard_TakesOneLayerPerActivation()
        {
            var b = BoardText.Parse("R H 2 G");
            var ctx = Ctx(b);
            EffectResolver.Activate(ctx, P(1, 0));
            Assert.AreEqual("_ _ 1 _", BoardText.Format(b));
            Assert.AreEqual(1, ctx.Events.OfType<CardboardDamaged>().Single().Remaining);
        }

        [Test]
        public void Beam_PassesThroughCardboard_DamagingEach()
        {
            var b = BoardText.Parse("H 1 R 2 G");
            EffectResolver.Activate(Ctx(b), P(0, 0));
            Assert.AreEqual("_ _ _ 1 _", BoardText.Format(b));
        }

        [Test]
        public void Dark_LitWhenPieceOnTopCleared()
        {
            var b = BoardText.Parse("H R! G");
            var ctx = Ctx(b);
            EffectResolver.Activate(ctx, P(0, 0));
            Assert.AreEqual("_ _ _", BoardText.Format(b));
            Assert.AreEqual(P(1, 0), ctx.Events.OfType<DarkLit>().Single().At);
        }

        [Test]
        public void Dark_LitUnderActivatedSpecial()
        {
            var b = BoardText.Parse("H! R");
            var ctx = Ctx(b);
            EffectResolver.Activate(ctx, P(0, 0));
            Assert.IsFalse(b[P(0, 0)].Dark);
        }

        [Test]
        public void GapsAreNeverHit()
        {
            var b = BoardText.Parse("H . R");
            EffectResolver.Activate(Ctx(b), P(0, 0));
            Assert.AreEqual("_ . _", BoardText.Format(b));
        }

        [Test]
        public void HitCells_EachCellOnce()
        {
            var b = BoardText.Parse("2 R");
            var ctx = Ctx(b);
            EffectResolver.HitCells(ctx, new[] { P(0, 0), P(0, 0), P(1, 0) }, ClearCause.External);
            Assert.AreEqual("1 _", BoardText.Format(b));
        }

        [Test]
        public void AdjacentMatch_DamagesCardboardOncePerGroup()
        {
            var b = BoardText.Parse("2 R\nR R");
            var ctx = Ctx(b);
            EffectResolver.DamageAdjacentCardboard(ctx, new[] { P(0, 0), P(1, 0), P(1, 1) });
            Assert.AreEqual(1, b[P(0, 1)].Cardboard);
            Assert.AreEqual(1, ctx.CountOf<CardboardDamaged>());
        }
        [Test]
        public void HitCells_SkipsSpecialAlreadyActivated()
        {
            var b = BoardText.Parse("H R");
            var ctx = Ctx(b);
            ctx.Activated.Add(b[P(0, 0)].Piece.Id);
            EffectResolver.HitCells(ctx, new[] { P(0, 0) }, ClearCause.External);
            Assert.AreEqual("H R", BoardText.Format(b));
            Assert.AreEqual(0, ctx.CountOf<SpecialActivated>());
        }

        [Test]
        public void PieceCleared_CarriesColor()
        {
            var b = BoardText.Parse("H B");
            var ctx = Ctx(b);
            EffectResolver.Activate(ctx, P(0, 0));
            Assert.AreEqual(PieceColor.Blue, ctx.Events.OfType<PieceCleared>().Single().Color);
        }

        [Test]
        public void Drone_FliesFirst_TheTargetIsHitInTheNextStep()
        {
            var b = BoardText.Parse(Filled(5, 5));
            Put(b, P(2, 2), SpecialKind.Drone);
            var ctx = Ctx(b);
            EffectResolver.Activate(ctx, P(2, 2));
            var events = ctx.Events;
            var flew = events.FindIndex(e => e is DroneFlew);
            var to = ((DroneFlew)events[flew]).To;
            var landed = events.FindIndex(flew, e => e is StepEnd);
            Assert.Greater(landed, flew, "the flight is a step of its own");
            var hit = events.FindIndex(e => e is PieceCleared c && c.At == to);
            Assert.Greater(hit, landed, "the target is hit after the drone lands, not as it takes off");
        }
    }
}
