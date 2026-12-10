using System.Collections.Generic;
using System.Linq;
using Match3.Core;
using Match3.Game;
using NUnit.Framework;
using UnityEngine;

namespace Match3.Tests
{
    /// <summary>Which sounds and haptics a step of board events plays, and the generated placeholder sounds.</summary>
    public class SoundTests
    {
        /// <summary>The recorded sounds and music are not part of the public repository; the game plays its synthesised ones.</summary>
        private const string NoRecordedAudio = "The recorded audio is not in the public repository.";

        private static readonly GridPos A = new GridPos(0, 0), B = new GridPos(1, 0);

        private static List<Cue> Cues(int chain, params BoardEvent[] step) =>
            SoundCues.ForStep(step, chain, id => id == 7 ? SpecialKind.Pyro : id == 8 ? SpecialKind.Clapper : SpecialKind.None);

        private static PieceCleared Cleared(int id, ClearCause cause = ClearCause.Match) => new PieceCleared(id, A, cause, PieceColor.Red);

        [Test]
        public void Swap_IsHeard_RejectedSwapTicksLightly()
        {
            Assert.AreEqual(SoundId.Swap, Cues(0, new Swapped(A, B)).Single().Id);
            var rejected = Cues(0, new SwapRejected(A, B)).Single();
            Assert.AreEqual(SoundId.SwapRejected, rejected.Id);
            Assert.AreEqual(HapticKind.Light, rejected.Haptic);
        }

        [Test]
        public void ManyClearsInOneStep_PlayOneMatchSound()
        {
            var cues = Cues(0, Cleared(1), Cleared(2), Cleared(3), Cleared(4));
            Assert.AreEqual(1, cues.Count(c => c.Id == SoundId.Match));
        }

        [Test]
        public void ChainSteps_RaiseThePitch_UpToAnOctave()
        {
            var pitches = Enumerable.Range(0, 10).Select(chain => Cues(chain, Cleared(1)).Single().Pitch).ToList();
            Assert.AreEqual(1f, pitches[0], 1e-4f);
            for (var i = 1; i < pitches.Count; i++) Assert.GreaterOrEqual(pitches[i], pitches[i - 1], "chain " + i);
            Assert.Greater(pitches[1], pitches[0]);
            Assert.AreEqual(2f, pitches[9], 1e-4f, "capped at one octave");
        }

        [Test]
        public void Specials_HaveTheirOwnSounds_AndTheirClearsDoNotAlsoPop()
        {
            var cues = Cues(0, new SpecialActivated(7, A, new[] { A, B }), Cleared(2, ClearCause.Special));
            Assert.AreEqual(SoundId.Pyro, cues.Single().Id);
            Assert.AreEqual(SoundId.Clapper, Cues(0, new SpecialActivated(8, A, new[] { A })).Single().Id);
            Assert.AreEqual(SoundId.SpecialCreated, Cues(0, new SpecialCreated(Piece.MakeSpecial(9, SpecialKind.Drone), A)).Single().Id);
        }

        [Test]
        public void OnlyTheStrongestHapticInAStepFires()
        {
            var cues = Cues(0, Cleared(1), new ComboActivated(A, SpecialKind.Pyro, SpecialKind.Spotlight), new CardboardDamaged(B, 1));
            Assert.AreEqual(1, cues.Count(c => c.Haptic != HapticKind.None));
            Assert.AreEqual(HapticKind.Heavy, cues.Single(c => c.Haptic != HapticKind.None).Haptic);
            Assert.AreEqual(SoundId.Combo, cues.Single(c => c.Haptic != HapticKind.None).Id);
        }

        [Test]
        public void Obstacles_Goals_AndTheEnd_AreHeard()
        {
            Assert.AreEqual(SoundId.Cardboard, Cues(0, new CardboardDamaged(A, 0)).Single().Id);
            Assert.AreEqual(SoundId.DarkLit, Cues(0, new DarkLit(A)).Single().Id);
            Assert.AreEqual(SoundId.DarkLit, Cues(0, new GelBroken(A, PieceColor.Blue)).Single().Id);
            var sandbag = Cues(0, new SandbagBroken(A)).Single();
            Assert.AreEqual(SoundId.Cardboard, sandbag.Id);
            Assert.AreEqual(HapticKind.Medium, sandbag.Haptic, "a sandbag is felt harder than cardboard");
            Assert.AreEqual(SoundId.Shuffle, Cues(0, new NoMovesLeft()).Single().Id);
            Assert.IsEmpty(Cues(0, new GoalProgressed(0, 3)), "a goal ticking down is shown, not heard");
            Assert.AreEqual(SoundId.GoalDone, Cues(0, new GoalProgressed(0, 0)).Single().Id);
            Assert.AreEqual(SoundId.Win, Cues(0, new GameEnded(true)).Single().Id);
            Assert.AreEqual(SoundId.Lose, Cues(0, new GameEnded(false)).Single().Id);
        }

        [Test]
        public void ChainCounts_OnlyStepsThatMatched()
        {
            Assert.IsTrue(SoundCues.Matched(new BoardEvent[] { Cleared(1) }));
            Assert.IsFalse(SoundCues.Matched(new BoardEvent[] { Cleared(1, ClearCause.Special) }));
            Assert.IsFalse(SoundCues.Matched(new BoardEvent[] { new Swapped(A, B) }));
        }

        [Test]
        public void PlaceholderSounds_AreShort_Audible_AndStartAndEndSilent()
        {
            foreach (SoundId id in System.Enum.GetValues(typeof(SoundId)))
            {
                var clip = PlaceholderSound.Synthesised(id);
                Assert.IsNotNull(clip, id.ToString());
                Assert.That(clip.length, Is.InRange(0.03f, 2.5f), id + " length");
                var data = new float[clip.samples * clip.channels];
                clip.GetData(data, 0);
                var peak = data.Max(Mathf.Abs);
                Assert.That(peak, Is.InRange(0.05f, 1f), id + " peak");
                Assert.Less(Mathf.Abs(data[0]), 0.02f, id + " clicks at the start");
                Assert.Less(Mathf.Abs(data[data.Length - 1]), 0.02f, id + " clicks at the end");
            }
        }

        [Test, Ignore(NoRecordedAudio)]
        public void RecordedSounds_ReplaceTheSynth_AndAreHeardAtOnce()
        {
            foreach (SoundId id in System.Enum.GetValues(typeof(SoundId)))
            {
                var clips = PlaceholderSound.Clips(id);
                Assert.IsNotEmpty(clips, id.ToString());
                foreach (var clip in clips)
                {
                    StringAssert.StartsWith(PlaceholderSound.FileId(id), clip.name, id + " is still synthesised");
                    var head = new float[Mathf.Min(clip.samples, clip.frequency / 50) * clip.channels]; // the first 20 ms
                    clip.GetData(head, 0);
                    // Above -50 dBFS within 20 ms: a soft whoosh may swell, but nothing waits in silence after the tap.
                    Assert.Greater(head.Max(Mathf.Abs), 0.003f, clip.name + " starts with silence: a tap must be heard at once");
                }
            }
        }

        [Test, Ignore(NoRecordedAudio)]
        public void FrequentSounds_HaveVariants_SoRepeatsDoNotDrone()
        {
            Assert.AreEqual(2, PlaceholderSound.Clips(SoundId.Swap).Count);
            Assert.AreEqual(3, PlaceholderSound.Clips(SoundId.Match).Count);
            Assert.AreEqual(1, PlaceholderSound.Clips(SoundId.Pyro).Count);
        }

        [Test, Ignore(NoRecordedAudio)]
        public void Music_ComesFromRecordedTracks_ThatLoop()
        {
            Assert.IsNull(Music.Clip(MusicId.None));
            foreach (var (id, name) in new[] { (MusicId.Home, "music_home"), (MusicId.Level, "music_level"), (MusicId.LevelHard, "music_level_hard") })
            {
                var clip = Music.Clip(id);
                Assert.AreEqual(name, clip?.name);
                Assert.Greater(clip.length, 60f, name + " is long enough to loop without wearing thin");
            }
        }

        [Test]
        public void SoundFiles_AreNamedLikeTheArt()
        {
            Assert.AreEqual("sfx_swap_rejected", PlaceholderSound.FileId(SoundId.SwapRejected));
            Assert.AreEqual("sfx_match", PlaceholderSound.FileId(SoundId.Match));
        }

        [Test]
        public void Machine_SizzlesAndPops_WithAHeavyTap_AndItsClearsDoNotAlsoPop()
        {
            var cues = Cues(0, new MachineFired(A, new[] { A, B }), Cleared(1, ClearCause.External), Cleared(2, ClearCause.External));
            var cue = cues.Single();
            Assert.AreEqual(SoundId.Machine, cue.Id);
            Assert.AreEqual(HapticKind.Heavy, cue.Haptic);
        }

        [Test]
        public void Curtain_SwishesOpen()
        {
            var cue = Cues(0, new CurtainOpened(A)).Single();
            Assert.AreEqual(SoundId.Curtain, cue.Id);
            Assert.AreEqual(HapticKind.Light, cue.Haptic);
        }
    }
}
