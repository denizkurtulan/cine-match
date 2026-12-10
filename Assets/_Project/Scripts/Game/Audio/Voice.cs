using System.Text;
using UnityEngine;

namespace Match3.Game
{
    public enum VoiceLine { Action, Wrap, Print, OneMore, Beautiful, Spectacular, NewOnSet, Welcome, WhatASet, LetsRoll }

    /// <summary>
    /// The director's voice: short lines at the big moments (a level starts, ends, a huge combo, something new, an area
    /// finished). One line at a time; a new line waits until the last one has finished rather than talking over it, and
    /// praise is kept rare so it stays special. Its own switch in settings, kept on the device.
    /// </summary>
    public static class Voice
    {
        public const string Key = "Match3.Voice";

        public static bool On = true;
        public static VoiceLine? Last { get; private set; }
        public static int Spoken { get; private set; }

        private static AudioSource source;
        private static readonly float[] samples = new float[256];

        /// <summary>Is a line playing right now?</summary>
        public static bool Speaking => source != null && source.isPlaying;

        /// <summary>How loud the line is at this moment (RMS of the last few milliseconds), for the mouth to follow.</summary>
        public static float Level
        {
            get
            {
                if (!Speaking) return 0f;
                source.GetOutputData(samples, 0);
                var sum = 0f;
                foreach (var v in samples) sum += v * v;
                return Mathf.Sqrt(sum / samples.Length);
            }
        }

        /// <summary>File name for a line, as in the art repo: WhatASet → vo_what_a_set.</summary>
        public static string FileId(VoiceLine line)
        {
            var sb = new StringBuilder("vo");
            foreach (var ch in line.ToString())
            {
                if (char.IsUpper(ch)) sb.Append('_').Append(char.ToLowerInvariant(ch));
                else sb.Append(ch);
            }
            return sb.ToString();
        }

        public static AudioClip Clip(VoiceLine line) => Resources.Load<AudioClip>("Voice/" + FileId(line));

        /// <summary>
        /// Says a line unless voice is off, the line has no recording, or another line is still playing; with
        /// <paramref name="interrupt"/> it cuts that line off instead (the result call must not be lost to a combo cheer).
        /// </summary>
        public static bool Say(VoiceLine line, bool interrupt = false)
        {
            if (!On) return false;
            var clip = Clip(line);
            if (clip == null) return false;
            if (source == null)
            {
                var go = new GameObject("Voice");
                SfxPlayer.KeepAcrossLoads(go);
                source = go.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 0f;
            }
            if (source.isPlaying && !interrupt) return false;
            source.clip = clip;
            source.Play();
            Last = line;
            Spoken++;
            return true;
        }
    }
}
