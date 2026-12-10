using System;
using System.Collections.Generic;
using Match3.Core;
using UnityEngine;

namespace Match3.Game
{
    /// <summary>
    /// What a step of board events sounds like: at most one sound of each kind per step, matches rising in pitch
    /// as a chain grows, and only the step's strongest haptic, so a big cascade never buzzes the phone over and over.
    /// </summary>
    public static class SoundCues
    {
        private const int ChainCap = 6;          // steps
        private const float SemitonesPerStep = 2f;

        /// <summary>1 for the first match of a move, two semitones higher per chain step, capped at one octave.</summary>
        public static float ChainPitch(int chain) => Mathf.Pow(2f, Mathf.Min(chain, ChainCap) * SemitonesPerStep / 12f);

        /// <summary>Did this step clear pieces by matching? Those steps count toward the chain.</summary>
        public static bool Matched(IReadOnlyList<BoardEvent> step)
        {
            foreach (var e in step)
                if (e is PieceCleared c && c.Cause == ClearCause.Match) return true;
            return false;
        }

        public static List<Cue> ForStep(IReadOnlyList<BoardEvent> step, int chain, Func<int, SpecialKind> kindOf)
        {
            var cues = new List<Cue>();
            void Add(SoundId id, HapticKind haptic, float pitch = 1f)
            {
                if (!cues.Exists(c => c.Id == id)) cues.Add(new Cue(id, pitch, haptic));
            }

            foreach (var e in step)
            {
                switch (e)
                {
                    case Swapped _: Add(SoundId.Swap, HapticKind.None); break;
                    case SwapRejected _: Add(SoundId.SwapRejected, HapticKind.Light); break;
                    case PieceCleared c when c.Cause == ClearCause.Match: Add(SoundId.Match, HapticKind.None, ChainPitch(chain)); break;
                    case SpecialCreated _: Add(SoundId.SpecialCreated, HapticKind.Medium); break;
                    case SpecialActivated s:
                        switch (kindOf(s.PieceId))
                        {
                            case SpecialKind.Spotlight: Add(SoundId.Spotlight, HapticKind.Medium); break;
                            case SpecialKind.Drone: Add(SoundId.Drone, HapticKind.Medium); break;
                            case SpecialKind.Pyro: Add(SoundId.Pyro, HapticKind.Medium); break;
                            case SpecialKind.Clapper: Add(SoundId.Clapper, HapticKind.Heavy); break;
                        }
                        break;
                    case ComboActivated _: Add(SoundId.Combo, HapticKind.Heavy); break;
                    case CardboardDamaged _: Add(SoundId.Cardboard, HapticKind.Light); break;
                    case GelBroken _: Add(SoundId.DarkLit, HapticKind.Light); break; // its bells ring like a thin sheet breaking
                    case SandbagBroken _: Add(SoundId.Cardboard, HapticKind.Medium); break; // the low thud, felt harder: the sack is heavy
                    case CurtainOpened _: Add(SoundId.Curtain, HapticKind.Light); break;
                    case DarkLit _: Add(SoundId.DarkLit, HapticKind.None); break;
                    case NoMovesLeft _: Add(SoundId.Shuffle, HapticKind.None); break;
                    case MachineFired _: Add(SoundId.Machine, HapticKind.Heavy); break;
                    case BoosterUsed b:
                        Add(b.Kind == BoosterKind.ClapperSnap ? SoundId.BoosterClapper : b.Kind == BoosterKind.BoomMic ? SoundId.BoosterBoom
                            : b.Kind == BoosterKind.CameraDolly ? SoundId.BoosterDolly : SoundId.BoosterReshoot, HapticKind.Medium);
                        break;
                    case TapeCut t: Add(t.Remaining == 0 ? SoundId.TapeBreak : SoundId.TapeCut, HapticKind.Light); break;
                    case PropCollected _: Add(SoundId.PropDrop, HapticKind.Medium); break;
                    case DroneFlew _: Add(SoundId.DroneLand, HapticKind.Light); break;
                    case GoalProgressed g when g.Remaining == 0: Add(SoundId.GoalDone, HapticKind.Light); break;
                    case GameEnded end: Add(end.Won ? SoundId.Win : SoundId.Lose, end.Won ? HapticKind.Medium : HapticKind.None); break;
                }
            }

            var strongest = -1;
            for (var i = 0; i < cues.Count; i++)
                if (cues[i].Haptic != HapticKind.None && (strongest < 0 || cues[i].Haptic > cues[strongest].Haptic)) strongest = i;
            for (var i = 0; i < cues.Count; i++)
                if (i != strongest && cues[i].Haptic != HapticKind.None) cues[i] = new Cue(cues[i].Id, cues[i].Pitch, HapticKind.None);
            return cues;
        }
    }
}
