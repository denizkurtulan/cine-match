using System;
using System.Collections.Generic;
using Match3.Core;

namespace Match3.Game
{
    /// <summary>A moment in the game the director may react to, once. Lasting states (worry, impatience, the end of a
    /// level) are <see cref="DirectorBrain"/>'s; entering worry or impatience is raised here once, for its clip.</summary>
    public enum DirectorEvent
    {
        LevelStart, BigChain, Combo, BigCombo, GoalDone, Worried, Impatient, Tip, NewOnSet, AreaBuilt, Win, Loss,
    }

    /// <summary>What the cut decided about an event, for the log, the debug window and the tests.</summary>
    public enum Verdict { Started, Cut, Queued, Swallowed, Resting, Expired, Finished, LineWaiting, LineSaid, LineDropped, Cleared }

    public readonly struct Decision
    {
        public readonly float At;
        public readonly DirectorEvent Event;
        public readonly Verdict Verdict;
        public readonly string Why;

        public Decision(float at, DirectorEvent e, Verdict verdict, string why)
        {
            At = at;
            Event = e;
            Verdict = verdict;
            Why = why;
        }

        public override string ToString() => $"{At:0.0}s {Event} {Verdict}{(string.IsNullOrEmpty(Why) ? "" : ": " + Why)}";
    }

    /// <summary>One choice among a reaction's clips or lines, picked by weight.</summary>
    public readonly struct Variant<T>
    {
        public readonly T Value;
        public readonly float Weight;
        public Variant(T value, float weight = 1f)
        {
            Value = value;
            Weight = weight;
        }
    }

    /// <summary>One row of the reaction table: how the director answers an event, channel by channel.</summary>
    public sealed class Reaction
    {
        public DirectorEvent Event;
        /// <summary>Higher cuts lower; equal waits (<see cref="QueueOnEqual"/>) or is swallowed; lower is swallowed.</summary>
        public int Priority;
        /// <summary>A higher priority may cut it; if not, the higher one waits in the queue.</summary>
        public bool Interruptible = true;
        public bool QueueOnEqual;
        /// <summary>Seconds it may wait in the queue before it is dropped as stale.</summary>
        public float QueueFor = 2f;
        /// <summary>The rig's face while it shows (none: the lasting state keeps showing, as when he greets the level); seconds
        /// it shows (the same for the rig and the video, so both decide alike).</summary>
        public DirectorMood? Face;
        public float Hold = 1.6f;
        public bool AtPlayer = true;
        /// <summary>Repeat rules per channel, in seconds: the face, the clip (shared by every row with the same
        /// <see cref="Group"/>) and the line each rest on their own.</summary>
        public float FaceRest, ClipRest, LineRest;
        public string Group;
        public Variant<string>[] Clips = Array.Empty<Variant<string>>();
        public Variant<VoiceLine>[] Lines = Array.Empty<Variant<VoiceLine>>();
        /// <summary>Its line cuts a line already playing (the end of a level must not be lost).</summary>
        public bool InterruptLine;
        /// <summary>A mood reaction: it does not show within <see cref="DirectorReactions.Gap"/> seconds of the last one
        /// unless it is bigger, so he mostly watches the board.</summary>
        public bool Gapped;
    }

    /// <summary>
    /// The reaction table: every event the director answers, as data. He mostly watches the board, neutral: an ordinary
    /// move, a special made or fired on its own is only looked at. Joy is for the big moments: two specials combined, a
    /// long cascade, a goal done, the win. Priorities: the end of a level 100 (never cut) &gt; a tip or something new 80 &gt;
    /// a combo 60–70 &gt; a goal done 50 &gt; a big chain 45 &gt; entering worry 40 &gt; impatience 20 &gt; the level's start 10.
    /// Mood reactions keep a long gap between them (<see cref="Gap"/>), and a laugh ("joy") comes at most once per 15 s.
    /// </summary>
    public static class DirectorReactions
    {
        public const string Joy = "joy";
        public const float JoyRest = 15f;
        /// <summary>Seconds after a mood reaction before an equal or smaller one shows.</summary>
        public const float Gap = 12f;

        private static Variant<string>[] Clip(string id) => new[] { new Variant<string>(id) };
        private static Variant<VoiceLine>[] Line(VoiceLine line) => new[] { new Variant<VoiceLine>(line) };

        public static readonly Reaction[] Table =
        {
            new Reaction { Event = DirectorEvent.LevelStart, Priority = 10, Hold = 1.4f, Lines = Line(VoiceLine.LetsRoll) },
            new Reaction
            {
                Event = DirectorEvent.BigChain, Priority = 45, Face = DirectorMood.Happy, Hold = 1.6f, Gapped = true,
                Group = Joy, ClipRest = JoyRest, Clips = Clip("joy"),
            },
            new Reaction
            {
                Event = DirectorEvent.Combo, Priority = 60, Face = DirectorMood.Happy, Hold = 1.6f, Gapped = true,
                Group = Joy, ClipRest = JoyRest, Clips = Clip("joy"),
                Lines = new[] { new Variant<VoiceLine>(VoiceLine.Beautiful), new Variant<VoiceLine>(VoiceLine.Print, 2f) },
            },
            new Reaction
            {
                Event = DirectorEvent.BigCombo, Priority = 70, Face = DirectorMood.Happy, Hold = 2f,
                Group = Joy, ClipRest = JoyRest, Clips = Clip("joy"), Lines = Line(VoiceLine.Spectacular), InterruptLine = true,
            },
            new Reaction
            {
                Event = DirectorEvent.GoalDone, Priority = 50, Face = DirectorMood.Happy, Hold = 1.6f, Gapped = true,
                Group = Joy, ClipRest = JoyRest, Clips = Clip("joy"),
            },
            new Reaction
            {
                Event = DirectorEvent.Worried, Priority = 40, Face = DirectorMood.Worried, Hold = 2f, Gapped = true,
                ClipRest = 40f, Clips = Clip("worried"),
            },
            new Reaction
            {
                Event = DirectorEvent.Impatient, Priority = 20, Face = DirectorMood.Impatient, Hold = 2f, Gapped = true,
                ClipRest = 40f, Clips = Clip("impatient"),
            },
            new Reaction { Event = DirectorEvent.Tip, Priority = 80, Hold = 2.2f }, // he looks up at the player; his face stays
            new Reaction
            {
                Event = DirectorEvent.NewOnSet, Priority = 80, Face = DirectorMood.Pleased, Hold = 2f, QueueOnEqual = true,
                Lines = Line(VoiceLine.NewOnSet),
            },
            new Reaction { Event = DirectorEvent.AreaBuilt, Priority = 40, Face = DirectorMood.Cheer, Hold = 2f, Lines = Line(VoiceLine.WhatASet) },
            new Reaction
            {
                Event = DirectorEvent.Win, Priority = 100, Interruptible = false, Face = DirectorMood.Cheer, Hold = 4f,
                Clips = Clip("cheer"), Lines = Line(VoiceLine.Wrap), InterruptLine = true,
            },
            new Reaction
            {
                Event = DirectorEvent.Loss, Priority = 100, Interruptible = false, Face = DirectorMood.Sad, Hold = 4f,
                Clips = Clip("sad"), Lines = Line(VoiceLine.OneMore), InterruptLine = true,
            },
        };

        public static Reaction For(DirectorEvent e)
        {
            foreach (var r in Table)
                if (r.Event == e) return r;
            return null;
        }

        /// <summary>A move whose matches clear in this many steps (the move's own and its cascades) is a big chain: about
        /// one move in twenty (measured over all 60 levels: 4 or more waves 13% of moves, 5 or more 5%).</summary>
        public const int BigChainWaves = 5;

        /// <summary>The one event a move raises, the biggest it earned: a clapper pair, a combo, a goal done, a big chain;
        /// or none (an ordinary move, also one that makes or fires a special, is only watched).</summary>
        public static DirectorEvent? EventOf(MoveResult result)
        {
            if (result == null) return null;
            bool big = false, combo = false, goal = false, matched = false;
            var waves = 0;
            foreach (var e in result.Events)
            {
                switch (e)
                {
                    case ComboActivated c:
                        combo = true;
                        big |= c.A == SpecialKind.Clapper && c.B == SpecialKind.Clapper;
                        break;
                    case GoalProgressed g: goal |= g.Remaining == 0; break;
                    case PieceCleared p: matched |= p.Cause == ClearCause.Match; break;
                    case StepEnd _:
                        if (matched) waves++;
                        matched = false;
                        break;
                }
            }
            if (matched) waves++;
            if (big) return DirectorEvent.BigCombo;
            if (combo) return DirectorEvent.Combo;
            if (goal) return DirectorEvent.GoalDone;
            if (waves >= BigChainWaves) return DirectorEvent.BigChain;
            return null;
        }
    }

    /// <summary>Where the cut's lines go: says a line and tells how long it lasts (negative when it was not said).</summary>
    public interface IDirectorVoice
    {
        bool Busy { get; }
        float Say(VoiceLine line, bool interrupt);
    }

    /// <summary>
    /// The director's cut: every event goes through here, and here alone it is decided what he does: which reaction shows
    /// (higher priority cuts lower, a reaction that cannot be cut makes the newcomer wait, an equal one waits or is
    /// swallowed, a lower one is swallowed), how long, which clip and which line (weighted, never the same twice in a
    /// row, each channel with its own rest), and what waits in the queue (one place, the highest priority keeps it, stale
    /// waits are dropped, the end of a level clears it). The rig and the video both show what it decides. It is the only
    /// caller of <see cref="Voice.Say"/>. Plain C#: the clock is passed in and the voice is a port, so the rules are tested
    /// without a scene. One cut for the whole app (<see cref="Main"/>), ticked by <see cref="AppFlow"/>.
    /// </summary>
    public sealed class DirectorCut
    {
        public static readonly DirectorCut Main = new DirectorCut(new UnityVoice(), 17);

        /// <summary>The clock the director runs on: real time unless a test drives it.</summary>
        public static Func<float> Clock = RealClock;
        public static float RealClock() => UnityEngine.Time.unscaledTime;

        public const int LogSize = 10;

        private readonly IDirectorVoice voice;
        private readonly Random rng;
        private readonly Dictionary<string, float> rested = new Dictionary<string, float>();
        private readonly Dictionary<string, int> lastPick = new Dictionary<string, int>();
        private readonly List<Decision> log = new List<Decision>();
        private Reaction pendingFor;
        private float gapFrom = float.NegativeInfinity;
        private int gapPriority;
        private VoiceLine pendingLine;
        private float pendingUntil, queuedUntil;

        public DirectorCut(IDirectorVoice voice, int seed)
        {
            this.voice = voice;
            rng = new Random(seed);
        }

        public Reaction Current { get; private set; }
        public float Until { get; private set; }
        /// <summary>The clip the current reaction plays, or null (face or line only, or its clip is resting).</summary>
        public string Clip { get; private set; }
        public bool FaceShown { get; private set; }
        /// <summary>Counts reactions as they start, so a view sees each new one once.</summary>
        public int Serial { get; private set; }
        public Reaction Queued { get; private set; }
        public VoiceLine? Line { get; private set; }
        public float LineUntil { get; private set; } = float.NegativeInfinity;
        /// <summary>The latest decisions, oldest first.</summary>
        public IReadOnlyList<Decision> Log => log;

        /// <summary>The face the current reaction shows, or null when the lasting state shows.</summary>
        public DirectorMood? Face(float now) => Current != null && FaceShown && now < Until ? Current.Face : null;
        public bool AtPlayer(float now) => Current != null && now < Until && Current.AtPlayer;
        /// <summary>A line he said is still playing.</summary>
        public bool Speaking(float now) => now < LineUntil;

        public void Raise(DirectorEvent e) => Raise(e, Clock());

        public void Raise(DirectorEvent e, float now)
        {
            Tick(now);
            var r = DirectorReactions.For(e);
            if (r == null)
            {
                Note(now, e, Verdict.Swallowed, "no row in the table");
                return;
            }
            if (Current == null)
            {
                Begin(r, now, Verdict.Started, "");
                return;
            }
            if (r.Priority > Current.Priority)
            {
                if (Current.Interruptible) Begin(r, now, Verdict.Cut, $"cuts {Current.Event}");
                else Enqueue(r, now, $"{Current.Event} cannot be cut");
                return;
            }
            if (r.Priority == Current.Priority && r.QueueOnEqual)
            {
                Enqueue(r, now, $"waits for {Current.Event}");
                return;
            }
            Note(now, e, Verdict.Swallowed, $"{Current.Event} ({Current.Priority}) is showing");
        }

        /// <summary>Runs the clock on: a reaction ends, a stale wait is dropped, the queue starts, a waiting line is said.</summary>
        public void Tick(float now)
        {
            if (pendingFor != null && !voice.Busy)
            {
                var r = pendingFor;
                pendingFor = null;
                if (now <= pendingUntil) Say(r, pendingLine, now);
                else Note(now, r.Event, Verdict.LineDropped, "waited too long for the voice");
            }
            if (Current != null && now >= Until)
            {
                Note(now, Current.Event, Verdict.Finished, "");
                Current = null;
                Clip = null;
            }
            if (Queued != null && now > queuedUntil)
            {
                Note(now, Queued.Event, Verdict.Expired, "waited too long");
                Queued = null;
            }
            if (Current == null && Queued != null)
            {
                var q = Queued;
                Queued = null;
                Begin(q, now, Verdict.Started, "from the queue");
            }
        }

        /// <summary>A new level: nothing shows, waits or rests from the last one.</summary>
        public void Reset(float now)
        {
            Current = null;
            Queued = null;
            Clip = null;
            pendingFor = null;
            Line = null;
            LineUntil = float.NegativeInfinity;
            rested.Clear();
            gapFrom = float.NegativeInfinity;
            Note(now, DirectorEvent.LevelStart, Verdict.Cleared, "new level");
        }

        private void Enqueue(Reaction r, float now, string why)
        {
            if (Queued != null && Queued.Priority > r.Priority)
            {
                Note(now, r.Event, Verdict.Swallowed, $"{Queued.Event} waits with a higher priority");
                return;
            }
            Queued = r;
            queuedUntil = now + r.QueueFor;
            Note(now, r.Event, Verdict.Queued, why);
        }

        private void Begin(Reaction r, float now, Verdict verdict, string why)
        {
            if (r.Gapped && now - gapFrom < DirectorReactions.Gap && r.Priority <= gapPriority)
            {
                Note(now, r.Event, Verdict.Resting, "too soon after the last reaction");
                return;
            }
            var face = r.Face.HasValue && Free("face:" + r.Event, r.FaceRest, now);
            string clip = null;
            var clipKey = "clip:" + (r.Group ?? r.Event.ToString());
            if (r.Clips.Length > 0 && Free(clipKey, r.ClipRest, now)) clip = Pick(r.Event + ":clip", r.Clips);
            var lineFree = r.Lines.Length > 0 && Free("line:" + r.Event, r.LineRest, now);
            var look = r.AtPlayer && !r.Face.HasValue; // a faceless row (a tip, a greeting) is a look at the player
            if (!face && clip == null && !lineFree && !look)
            {
                Note(now, r.Event, Verdict.Resting, "every channel is resting");
                return;
            }
            if (face) rested["face:" + r.Event] = now;
            if (clip != null) rested[clipKey] = now;
            if (r.Gapped)
            {
                gapFrom = now;
                gapPriority = r.Priority;
            }
            if (r.Priority >= 100) Queued = null; // the end of a level: nothing that waited still matters
            Current = r;
            Until = now + r.Hold;
            Clip = clip;
            FaceShown = face;
            Line = null;
            Serial++;
            var channels = $"{(face ? "face" : "")}{(clip != null ? " clip " + clip : "")}";
            Note(now, r.Event, verdict, string.IsNullOrEmpty(why) ? channels.Trim() : why + "; " + channels.Trim());
            if (lineFree) Say(r, Pick(r.Event + ":line", r.Lines), now);
        }

        private void Say(Reaction r, VoiceLine line, float now)
        {
            if (voice.Busy && !r.InterruptLine)
            {
                pendingFor = r;
                pendingLine = line;
                pendingUntil = now + r.QueueFor;
                Note(now, r.Event, Verdict.LineWaiting, "another line is playing");
                return;
            }
            var seconds = voice.Say(line, r.InterruptLine);
            if (seconds < 0f)
            {
                Note(now, r.Event, Verdict.LineDropped, "voice off or no recording");
                return;
            }
            rested["line:" + r.Event] = now;
            Line = line;
            LineUntil = now + seconds;
            if (Current == r) Until = Math.Max(Until, LineUntil); // the face stays while he speaks
            Note(now, r.Event, Verdict.LineSaid, line.ToString());
        }

        private bool Free(string key, float rest, float now) => !rested.TryGetValue(key, out var at) || now - at >= rest;

        /// <summary>Weighted, and never the same variant twice in a row when there is another.</summary>
        private T Pick<T>(string key, Variant<T>[] variants)
        {
            if (variants.Length == 1) return variants[0].Value;
            lastPick.TryGetValue(key, out var last);
            var total = 0f;
            for (var i = 0; i < variants.Length; i++)
                if (i != last || !lastPick.ContainsKey(key)) total += variants[i].Weight;
            var roll = (float)rng.NextDouble() * total;
            var pick = 0;
            for (var i = 0; i < variants.Length; i++)
            {
                if (i == last && lastPick.ContainsKey(key)) continue;
                pick = i;
                roll -= variants[i].Weight;
                if (roll <= 0f) break;
            }
            lastPick[key] = pick;
            return variants[pick].Value;
        }

        private void Note(float now, DirectorEvent e, Verdict verdict, string why)
        {
            log.Add(new Decision(now, e, verdict, why));
            if (log.Count > LogSize) log.RemoveAt(0);
        }

        /// <summary>The game's voice: the only place a line is said.</summary>
        private sealed class UnityVoice : IDirectorVoice
        {
            public bool Busy => Voice.Speaking;

            public float Say(VoiceLine line, bool interrupt)
            {
                if (!Voice.Say(line, interrupt)) return -1f;
                var clip = Voice.Clip(line);
                return clip != null ? clip.length : 1f;
            }
        }
    }
}
