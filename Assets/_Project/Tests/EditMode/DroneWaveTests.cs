using System.Collections.Generic;
using System.Linq;
using Match3.Core;
using NUnit.Framework;
using static Match3.Tests.TestBoards;

namespace Match3.Tests
{
    /// <summary>
    /// Drones that go off in one resolution take off together, in one step, each to its own target; the drones their
    /// landings set off form the next wave.
    /// </summary>
    public class DroneWaveTests
    {
        /// <summary>The events cut at every StepEnd.</summary>
        private static List<List<BoardEvent>> Steps(IEnumerable<BoardEvent> events)
        {
            var steps = new List<List<BoardEvent>> { new List<BoardEvent>() };
            foreach (var e in events)
            {
                if (e is StepEnd) steps.Add(new List<BoardEvent>());
                else steps[steps.Count - 1].Add(e);
            }
            return steps;
        }

        private static bool Clears(List<BoardEvent> step, GridPos at) => step.Any(e => e is PieceCleared c && c.At == at);

        [Test]
        public void TwoDronesInOneBlast_TakeOffTogether_EachToItsOwnTarget()
        {
            for (uint seed = 1; seed <= 10; seed++)
            {
                var b = BoardText.Parse(Filled(7, 7));
                Put(b, P(3, 3), SpecialKind.Pyro);
                Put(b, P(1, 1), SpecialKind.Drone); // both inside the 5×5, apart from each other
                Put(b, P(5, 5), SpecialKind.Drone);
                var ctx = Ctx(b, seed);
                EffectResolver.Activate(ctx, P(3, 3));
                var steps = Steps(ctx.Events);
                Assert.AreEqual(2, steps.Count, $"seed {seed}: the blast with both take-offs, then both landings");
                var flights = steps[0].OfType<DroneFlew>().ToList();
                Assert.AreEqual(2, flights.Count, $"seed {seed}: both drones fly in the step of the blast");
                Assert.AreNotEqual(flights[0].To, flights[1].To, $"seed {seed}");
                foreach (var f in flights) Assert.IsTrue(Clears(steps[1], f.To), $"seed {seed}: {f} hits its target as it lands");
            }
        }

        [Test]
        public void TwoDronesOfOneWave_NeverShareATarget()
        {
            for (uint seed = 1; seed <= 10; seed++)
            {
                var b = BoardText.Parse(Filled(7, 7));
                b[P(6, 6)].Piece = null;
                b[P(6, 6)].Cardboard = 2; // the only goal cell, and one hit does not clear it
                Put(b, P(1, 1), SpecialKind.Drone);
                Put(b, P(4, 1), SpecialKind.Drone);
                var ctx = Ctx(b, seed, new Goal(GoalType.ClearCardboard, 1));
                EffectResolver.HitCells(ctx, new[] { P(1, 1), P(4, 1) }, ClearCause.External);
                var flights = ctx.Events.OfType<DroneFlew>().ToList();
                Assert.AreEqual(2, flights.Count, $"seed {seed}");
                Assert.AreEqual(P(6, 6), flights[0].To, $"seed {seed}: the first one takes the goal cell");
                Assert.AreNotEqual(P(6, 6), flights[1].To, $"seed {seed}: the second one flies elsewhere");
                Assert.AreEqual(1, b[P(6, 6)].Cardboard, $"seed {seed}");
                Assert.IsTrue(Empty(b, flights[1].To), $"seed {seed}");
            }
        }

        [Test]
        public void DroneDrone_ThreeFlightsInOneStep_ThenThreeLandings()
        {
            for (uint seed = 1; seed <= 10; seed++)
            {
                var b = BoardText.Parse(Filled(7, 7));
                Put(b, P(3, 3), SpecialKind.Drone);
                Put(b, P(3, 4), SpecialKind.Drone);
                var ctx = Ctx(b, seed);
                ComboResolver.Resolve(ctx, P(3, 3), P(3, 4));
                var steps = Steps(ctx.Events);
                Assert.AreEqual(2, steps.Count, $"seed {seed}: three take-offs, then three landings");
                var flights = steps[0].OfType<DroneFlew>().ToList();
                Assert.AreEqual(3, flights.Count, $"seed {seed}");
                Assert.AreEqual(3, flights.Select(f => f.To).Distinct().Count(), $"seed {seed}: three targets");
                foreach (var f in flights) Assert.IsTrue(Clears(steps[1], f.To), $"seed {seed}: {f} hits its target as it lands");
            }
        }

        [Test]
        public void DronesSetOffByLandings_FlyTogetherInTheNextWave()
        {
            var first = new[] { P(1, 1), P(5, 1) };
            var second = new[] { P(1, 5), P(5, 5) };
            for (uint seed = 1; seed <= 10; seed++)
            {
                var b = BoardText.Parse(Filled(7, 7));
                foreach (var p in first.Concat(second)) Put(b, p, SpecialKind.Drone);
                foreach (var p in second) b[p].Dark = true; // the only goal cells: the first wave flies to them
                var ctx = Ctx(b, seed, new Goal(GoalType.LightAllDark, 2));
                EffectResolver.HitCells(ctx, first, ClearCause.External);
                var steps = Steps(ctx.Events);
                Assert.AreEqual(3, steps.Count, $"seed {seed}: first wave takes off; it lands and the second takes off; that one lands");

                var wave1 = steps[0].OfType<DroneFlew>().ToList();
                CollectionAssert.AreEquivalent(first, wave1.Select(f => f.From), $"seed {seed}");
                CollectionAssert.AreEquivalent(second, wave1.Select(f => f.To), $"seed {seed}");

                // A drone set off by a landing waits for that landing: it is not in the air before the first wave is down.
                var wave2 = steps[1].OfType<DroneFlew>().ToList();
                CollectionAssert.AreEquivalent(second, wave2.Select(f => f.From), $"seed {seed}");
                Assert.AreNotEqual(wave2[0].To, wave2[1].To, $"seed {seed}");
                Assert.AreEqual(2, steps[1].OfType<DarkLit>().Count(), $"seed {seed}: both landings of the first wave are in one step");
                foreach (var f in wave2) Assert.IsTrue(Clears(steps[2], f.To), $"seed {seed}: {f} hits its target as it lands");
            }
        }

        [Test]
        public void ADroneInABeam_DoesNotSplitTheBeam_NorFlyToACellTheBeamClears()
        {
            for (uint seed = 1; seed <= 20; seed++)
            {
                var b = BoardText.Parse(Filled(6, 2));
                Put(b, P(0, 0), SpecialKind.Spotlight, LineAxis.Horizontal);
                Put(b, P(2, 0), SpecialKind.Drone);
                var ctx = Ctx(b, seed);
                EffectResolver.Activate(ctx, P(0, 0));
                var steps = Steps(ctx.Events);
                Assert.AreEqual(2, steps.Count, $"seed {seed}: the beam with the take-off, then the landing");
                foreach (var x in new[] { 1, 3, 4, 5 }) Assert.IsTrue(Clears(steps[0], P(x, 0)), $"seed {seed}: the beam reaches ({x},0) in its own step");
                var flight = steps[0].OfType<DroneFlew>().Single();
                Assert.AreEqual(1, flight.To.Y, $"seed {seed}: the target is picked once the beam is through, so never on its row");
                Assert.IsTrue(Clears(steps[1], flight.To), $"seed {seed}");
            }
        }

        [Test]
        public void WinBonus_EverySpecialFiresInOneStep_AndItsDronesTakeOffTogether()
        {
            // Dragging the red at (2,1) down completes three reds on the bottom row: the goal, with five moves left.
            const string layout = "R Y B G P R\nG P R Y B G\nY B G P R Y\nP R Y B G P\nB G R R Y B\nR R B G P R";
            var together = 0;
            for (uint seed = 1; seed <= 20; seed++)
            {
                var g = new Match3Game(BoardText.Parse(layout), new[] { new Goal(GoalType.CollectColor, 3, PieceColor.Red) }, 6,
                    new RandomPieceSource(new SeededRandom(seed + 100), 5), new SeededRandom(seed));
                var events = g.TrySwap(P(2, 1), P(2, 0)).Events.ToList();
                Assert.AreEqual(GameState.Won, g.State, $"seed {seed}");
                var bonus = events.OfType<PieceConverted>().Select(c => c.Into).ToList();
                Assert.AreEqual(5, bonus.Count, $"seed {seed}");
                var steps = Steps(events.Skip(events.FindIndex(e => e is PieceConverted))); // [0] the conversions, [1] they fire
                CollectionAssert.IsSubsetOf(bonus.Select(p => p.Id).ToList(), steps[1].OfType<SpecialActivated>().Select(a => a.PieceId).ToList(),
                    $"seed {seed}: every bonus special fires in the step after the conversions");
                var drones = new HashSet<int>(bonus.Where(p => p.Special == SpecialKind.Drone).Select(p => p.Id));
                var flights = events.OfType<DroneFlew>().Where(f => drones.Contains(f.PieceId)).ToList();
                CollectionAssert.IsSubsetOf(flights, steps[1], $"seed {seed}: the bonus drones take off in that same step");
                Assert.AreEqual(flights.Count, flights.Select(f => f.To).Distinct().Count(), $"seed {seed}: each to its own target");
                if (flights.Count >= 2) together++;
            }
            Assert.Greater(together, 0, "no seed put two bonus drones in the air: this test saw nothing");
        }
    }
}
