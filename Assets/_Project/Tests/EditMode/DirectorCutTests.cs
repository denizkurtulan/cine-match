using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Match3.Core;
using Match3.Game;
using NUnit.Framework;
using UnityEngine;

namespace Match3.Tests
{
    /// <summary>The director's cut: the reaction table and the rules that decide what he does.</summary>
    public class DirectorCutTests
    {
        /// <summary>A voice that only remembers what it was asked to say.</summary>
        private sealed class FakeVoice : IDirectorVoice
        {
            public readonly List<VoiceLine> Said = new List<VoiceLine>();
            public float Length = 1.5f;
            public bool Busy { get; set; }
            public bool Off;
            public float Say(VoiceLine line, bool interrupt)
            {
                if (Off || (Busy && !interrupt)) return -1f;
                Said.Add(line);
                return Length;
            }
        }

        private FakeVoice voice;
        private DirectorCut cut;

        [SetUp]
        public void SetUp()
        {
            voice = new FakeVoice();
            cut = new DirectorCut(voice, 3);
        }

        private Verdict LastVerdict(DirectorEvent e) => cut.Log.Last(d => d.Event == e).Verdict;

        // ---- the table ----

        [Test]
        public void EveryEvent_HasOneRow()
        {
            foreach (DirectorEvent e in System.Enum.GetValues(typeof(DirectorEvent)))
                Assert.AreEqual(1, DirectorReactions.Table.Count(r => r.Event == e), e.ToString());
        }

        [Test]
        public void TheTable_NamesOnlyClipsTheFootageHas()
        {
            foreach (var r in DirectorReactions.Table)
                foreach (var c in r.Clips)
                    CollectionAssert.Contains(DirectorFootage.Reactions, c.Value, $"{r.Event} names a clip the footage has not");
        }

        [Test]
        public void TheEndOfALevel_OutranksEverything_AndCannotBeCut()
        {
            foreach (var e in new[] { DirectorEvent.Win, DirectorEvent.Loss })
            {
                var row = DirectorReactions.For(e);
                Assert.IsFalse(row.Interruptible);
                Assert.IsTrue(DirectorReactions.Table.Where(r => r.Event != DirectorEvent.Win && r.Event != DirectorEvent.Loss)
                    .All(r => r.Priority < row.Priority));
            }
            Assert.Greater(DirectorReactions.For(DirectorEvent.BigChain).Priority, DirectorReactions.For(DirectorEvent.Impatient).Priority,
                "a big chain cuts impatience");
        }

        [Test]
        public void OnlyTheCut_SaysLines()
        {
            var root = Path.Combine(Application.dataPath, "_Project", "Scripts");
            var callers = Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories)
                .Where(f => Regex.IsMatch(File.ReadAllText(f), @"\bVoice\.Say\("))
                .Select(f => Path.GetFileName(f)).ToList();
            CollectionAssert.AreEquivalent(new[] { "DirectorCut.cs" }, callers, "Voice.Say is called outside the director's cut");
        }

        [Test]
        public void HeIsJoyful_OnlyAtBigMoments()
        {
            var joyful = DirectorReactions.Table
                .Where(r => r.Face == DirectorMood.Happy || r.Face == DirectorMood.Cheer).Select(r => r.Event);
            CollectionAssert.AreEquivalent(new[]
            {
                DirectorEvent.BigChain, DirectorEvent.Combo, DirectorEvent.BigCombo, DirectorEvent.GoalDone, DirectorEvent.Win,
                DirectorEvent.AreaBuilt, // in the studio, not in a level
            }, joyful);
            foreach (var e in new[] { DirectorEvent.BigChain, DirectorEvent.Combo, DirectorEvent.BigCombo, DirectorEvent.GoalDone })
                Assert.IsTrue(DirectorReactions.For(e).Clips.Any(c => c.Value == "joy"), e + " laughs");
            Assert.AreEqual(DirectorMood.Cheer, DirectorReactions.For(DirectorEvent.Win).Face);
        }

        [Test]
        public void MoodReactions_KeepALongGap_ExceptTheBiggestMoments()
        {
            foreach (var e in new[] { DirectorEvent.BigChain, DirectorEvent.Combo, DirectorEvent.GoalDone, DirectorEvent.Worried, DirectorEvent.Impatient })
                Assert.IsTrue(DirectorReactions.For(e).Gapped, e.ToString());
            Assert.GreaterOrEqual(DirectorReactions.Gap, 10f, "a long gap");
            foreach (var e in new[] { DirectorEvent.BigCombo, DirectorEvent.Win, DirectorEvent.Loss, DirectorEvent.Tip, DirectorEvent.NewOnSet, DirectorEvent.LevelStart })
                Assert.IsFalse(DirectorReactions.For(e).Gapped, e.ToString());
        }

        // ---- one event per move ----

        private static readonly GridPos At = new GridPos(1, 1);
        private static MoveResult With(params BoardEvent[] events) => new MoveResult(true, events);

        /// <summary>A move whose matches cascade: <paramref name="waves"/> steps, each clearing a match of three.</summary>
        private static BoardEvent[] Waves(int waves) => Enumerable.Range(0, waves).SelectMany(w => new BoardEvent[]
        {
            new PieceCleared(w * 3, At, ClearCause.Match, PieceColor.Red), new PieceCleared(w * 3 + 1, At, ClearCause.Match, PieceColor.Red),
            new PieceCleared(w * 3 + 2, At, ClearCause.Match, PieceColor.Red), new StepEnd(),
        }).ToArray();

        [Test]
        public void AMove_RaisesTheBiggestThingItEarned()
        {
            Assert.AreEqual(DirectorEvent.BigCombo, DirectorReactions.EventOf(With(new ComboActivated(At, SpecialKind.Clapper, SpecialKind.Clapper))));
            Assert.AreEqual(DirectorEvent.Combo, DirectorReactions.EventOf(With(new GoalProgressed(0, 0), new ComboActivated(At, SpecialKind.Drone, SpecialKind.Pyro))));
            Assert.AreEqual(DirectorEvent.GoalDone, DirectorReactions.EventOf(With(Waves(DirectorReactions.BigChainWaves).Append(new GoalProgressed(0, 0)).ToArray())));
            Assert.IsNull(DirectorReactions.EventOf(With(new GoalProgressed(0, 3))), "a goal still open is nothing");
            Assert.AreEqual(DirectorEvent.BigChain, DirectorReactions.EventOf(With(Waves(DirectorReactions.BigChainWaves))));
        }

        [Test]
        public void AnOrdinaryMove_IsOnlyWatched()
        {
            Assert.GreaterOrEqual(DirectorReactions.BigChainWaves, 5, "a big chain is a long cascade (4 waves is 13% of moves)");
            Assert.IsNull(DirectorReactions.EventOf(With(Waves(DirectorReactions.BigChainWaves - 1))), "a few cascades");
            var wide = Enumerable.Range(0, 15).Select(i => (BoardEvent)new PieceCleared(i, At, ClearCause.Match, PieceColor.Red))
                .Append(new StepEnd()).ToArray();
            Assert.IsNull(DirectorReactions.EventOf(With(wide)), "many pieces at once, one wave");
            Assert.IsNull(DirectorReactions.EventOf(With(new SpecialCreated(Piece.MakeSpecial(9, SpecialKind.Drone), At))), "a special made");
            Assert.IsNull(DirectorReactions.EventOf(With(new SpecialActivated(9, At, new[] { At }))), "a special fired on its own");
        }

        // ---- the rules ----

        [Test]
        public void AReaction_ShowsForItsHold_ThenTheStateReturns()
        {
            cut.Raise(DirectorEvent.BigChain, 10f);
            Assert.AreEqual(DirectorMood.Happy, cut.Face(10.5f));
            Assert.IsNull(cut.Face(10f + DirectorReactions.For(DirectorEvent.BigChain).Hold + 0.01f), "then the lasting state shows");
            cut.Tick(20f);
            Assert.IsNull(cut.Current);
            Assert.AreEqual(Verdict.Finished, LastVerdict(DirectorEvent.BigChain));
        }

        [Test]
        public void AHigherPriority_CutsALowerOne()
        {
            cut.Raise(DirectorEvent.Impatient, 10f);
            cut.Raise(DirectorEvent.BigChain, 10.2f);
            Assert.AreEqual(DirectorEvent.BigChain, cut.Current.Event, "a big chain cuts impatience, the gap does not hold it back");
            Assert.AreEqual(Verdict.Cut, LastVerdict(DirectorEvent.BigChain));
        }

        [Test]
        public void ALowerPriority_IsSwallowed()
        {
            cut.Raise(DirectorEvent.Combo, 10f);
            cut.Raise(DirectorEvent.BigChain, 10.2f);
            Assert.AreEqual(DirectorEvent.Combo, cut.Current.Event);
            Assert.AreEqual(Verdict.Swallowed, LastVerdict(DirectorEvent.BigChain));
            cut.Tick(30f);
            Assert.IsNull(cut.Current, "and never comes back");
        }

        [Test]
        public void AnEqualPriority_WaitsWhenItsRowSaysSo_ElseIsSwallowed()
        {
            voice.Off = true; // the line would keep the first one on screen
            cut.Raise(DirectorEvent.NewOnSet, 10f);
            cut.Raise(DirectorEvent.NewOnSet, 10.2f);
            Assert.AreEqual(Verdict.Queued, LastVerdict(DirectorEvent.NewOnSet), "something new waits for its equal");
            cut.Tick(10f + DirectorReactions.For(DirectorEvent.NewOnSet).Hold + 0.01f);
            Assert.AreEqual(DirectorEvent.NewOnSet, cut.Current.Event, "and shows once it ends");
            Assert.IsNull(cut.Queued);
            Assert.IsTrue(cut.Log.Any(d => d.Verdict == Verdict.Finished) && cut.Log.Last(d => d.Verdict == Verdict.Started).Why.StartsWith("from the queue"),
                "the first ended, the second started from the queue");

            var other = new DirectorCut(new FakeVoice(), 3);
            other.Raise(DirectorEvent.Combo, 10f);
            other.Raise(DirectorEvent.Combo, 10.2f);
            Assert.AreEqual(Verdict.Swallowed, other.Log.Last().Verdict, "an equal combo does not wait");
        }

        [Test]
        public void TheEndOfALevel_CutsEverything_ClearsTheQueue_AndMakesOthersWait()
        {
            cut.Raise(DirectorEvent.NewOnSet, 10f);
            cut.Raise(DirectorEvent.NewOnSet, 10.1f);
            Assert.IsNotNull(cut.Queued);
            cut.Raise(DirectorEvent.Win, 10.2f);
            Assert.AreEqual(DirectorEvent.Win, cut.Current.Event);
            Assert.IsNull(cut.Queued, "what waited no longer matters");
            cut.Raise(DirectorEvent.Tip, 10.3f);
            Assert.AreEqual(DirectorEvent.Win, cut.Current.Event, "nothing cuts the end of a level");
            Assert.AreEqual(Verdict.Swallowed, LastVerdict(DirectorEvent.Tip));
        }

        [Test]
        public void TheQueue_DropsStaleWaits()
        {
            cut.Raise(DirectorEvent.NewOnSet, 10f);
            cut.Raise(DirectorEvent.NewOnSet, 10.1f);
            Assert.AreEqual(Verdict.Queued, LastVerdict(DirectorEvent.NewOnSet), "an equal one waits");
            cut.Tick(10.1f + DirectorReactions.For(DirectorEvent.NewOnSet).QueueFor + 0.01f);
            Assert.IsNull(cut.Queued, "it waited too long");
            Assert.IsNull(cut.Current, "and does not show late");
            Assert.AreEqual(Verdict.Expired, LastVerdict(DirectorEvent.NewOnSet));
        }

        [Test]
        public void EachChannel_RestsOnItsOwn_AndLaughsShareOneRest()
        {
            cut.Raise(DirectorEvent.Combo, 10f);
            Assert.AreEqual("joy", cut.Clip);
            cut.Tick(20f);
            cut.Raise(DirectorEvent.BigCombo, 20f);
            Assert.AreEqual(DirectorEvent.BigCombo, cut.Current.Event, "his face still reacts");
            Assert.IsTrue(cut.FaceShown);
            Assert.IsNull(cut.Clip, "but the laugh rests: every big moment shares it");
            cut.Tick(22f);
            cut.Raise(DirectorEvent.Combo, 10f + DirectorReactions.JoyRest + 0.01f);
            Assert.AreEqual("joy", cut.Clip, "after the rest he laughs again");
        }

        [Test]
        public void TooSoonAfterAReaction_AnEqualOrSmallerOne_DoesNotShow()
        {
            cut.Raise(DirectorEvent.Combo, 10f);
            cut.Tick(15f);
            Assert.IsNull(cut.Current);
            cut.Raise(DirectorEvent.GoalDone, 15f);
            Assert.IsNull(cut.Current, "a goal done right after a combo");
            Assert.AreEqual(Verdict.Resting, LastVerdict(DirectorEvent.GoalDone));
            cut.Raise(DirectorEvent.Worried, 16f);
            Assert.AreEqual(Verdict.Resting, LastVerdict(DirectorEvent.Worried), "nor worry");
            cut.Raise(DirectorEvent.Combo, 17f);
            Assert.AreEqual(Verdict.Resting, LastVerdict(DirectorEvent.Combo), "nor the same again");
            cut.Raise(DirectorEvent.GoalDone, 10f + DirectorReactions.Gap + 0.01f);
            Assert.AreEqual(DirectorEvent.GoalDone, cut.Current?.Event, "after the gap");
            Assert.AreEqual(DirectorMood.Happy, cut.Face(10f + DirectorReactions.Gap + 0.1f));
        }

        [Test]
        public void ABiggerMoment_IsNotHeldBackByTheGap()
        {
            cut.Raise(DirectorEvent.GoalDone, 10f);
            cut.Tick(13f);
            cut.Raise(DirectorEvent.Combo, 13f);
            Assert.AreEqual(DirectorEvent.Combo, cut.Current?.Event);
            cut.Tick(16f);
            cut.Raise(DirectorEvent.BigCombo, 16f);
            Assert.AreEqual(DirectorEvent.BigCombo, cut.Current?.Event);
        }

        [Test]
        public void Lines_AreSaid_Varied_AndWaitForAFreeVoice()
        {
            var every = DirectorReactions.Gap + 1f;
            for (var i = 0; i < 6; i++)
            {
                cut.Raise(DirectorEvent.Combo, 10f + i * every);
                cut.Tick(12f + i * every);
            }
            Assert.AreEqual(6, voice.Said.Count, "every combo is praised");
            for (var i = 1; i < voice.Said.Count; i++) Assert.AreNotEqual(voice.Said[i - 1], voice.Said[i], "never the same line twice in a row");

            voice.Busy = true;
            cut.Raise(DirectorEvent.NewOnSet, 200f);
            Assert.AreEqual(Verdict.LineWaiting, LastVerdict(DirectorEvent.NewOnSet), "another line is playing");
            voice.Busy = false;
            cut.Tick(200.5f);
            Assert.AreEqual(VoiceLine.NewOnSet, voice.Said.Last(), "said as soon as the voice is free");
            Assert.IsTrue(cut.Speaking(200.6f));
            Assert.GreaterOrEqual(cut.Until, cut.LineUntil, "his face stays while he speaks");
        }

        [Test]
        public void TheEndOfALevel_CutsALineInsteadOfWaiting()
        {
            voice.Busy = true;
            cut.Raise(DirectorEvent.Loss, 10f);
            Assert.AreEqual(VoiceLine.OneMore, voice.Said.Last());
        }

        [Test]
        public void WithTheVoiceOff_TheLineIsDropped_TheFaceStillShows()
        {
            voice.Off = true;
            cut.Raise(DirectorEvent.AreaBuilt, 10f);
            Assert.AreEqual(Verdict.LineDropped, LastVerdict(DirectorEvent.AreaBuilt));
            Assert.AreEqual(DirectorMood.Cheer, cut.Face(10.1f));
        }

        [Test]
        public void ATip_IsALookAtThePlayer_AndCutsTheGreeting()
        {
            cut.Raise(DirectorEvent.LevelStart, 10f);
            cut.Raise(DirectorEvent.Tip, 10.1f);
            Assert.AreEqual(DirectorEvent.Tip, cut.Current.Event);
            Assert.IsTrue(cut.AtPlayer(10.2f));
            Assert.IsNull(cut.Face(10.2f), "his face stays the state's");
        }

        [Test]
        public void HisGreeting_LooksUp_ButLeavesHisFaceToTheState()
        {
            cut.Raise(DirectorEvent.LevelStart, 10f);
            Assert.IsTrue(cut.AtPlayer(10.1f));
            Assert.IsNull(cut.Face(10.1f));
        }

        [Test]
        public void ANewLevel_StartsClean()
        {
            cut.Raise(DirectorEvent.Combo, 10f);
            cut.Reset(11f);
            Assert.IsNull(cut.Current);
            cut.Raise(DirectorEvent.Combo, 11.1f);
            Assert.AreEqual("joy", cut.Clip, "no rest carried over from the last level");
        }

        [Test]
        public void TheLog_KeepsTheLastTenDecisions()
        {
            for (var i = 0; i < 25; i++) cut.Raise(DirectorEvent.BigChain, i * 20f);
            Assert.AreEqual(DirectorCut.LogSize, cut.Log.Count);
            Assert.Greater(cut.Log[cut.Log.Count - 1].At, cut.Log[0].At, "oldest first");
        }
    }
}
