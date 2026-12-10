using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Match3.Game
{
    /// <summary>
    /// Sounds: the recorded files in Resources/Sounds (&lt;sfx_name&gt;, or variants &lt;sfx_name&gt;_a, _b, …) if there are
    /// any, otherwise a short sound synthesised here
    /// (sine tones, bells and filtered noise). Like PlaceholderArt, nothing outside this class knows how a sound is made.
    /// </summary>
    public static class PlaceholderSound
    {
        private const int Rate = 44100;
        private const float FadeIn = 0.003f, FadeOut = 0.012f; // seconds of fade, so no clip starts or ends with a click
        private static readonly Dictionary<SoundId, AudioClip> Cache = new Dictionary<SoundId, AudioClip>();

        /// <summary>File name for a sound, in the art repo's style: SwapRejected → sfx_swap_rejected.</summary>
        public static string FileId(SoundId id)
        {
            var sb = new StringBuilder("sfx");
            foreach (var ch in id.ToString())
            {
                if (char.IsUpper(ch)) sb.Append('_').Append(char.ToLowerInvariant(ch));
                else sb.Append(ch);
            }
            return sb.ToString();
        }

        public static AudioClip Clip(SoundId id) => Clips(id)[0];

        /// <summary>Every take of a sound: the file itself, or its variants _a, _b, … in order; the synthesised one if none.</summary>
        public static IReadOnlyList<AudioClip> Clips(SoundId id)
        {
            if (Takes.TryGetValue(id, out var cached) && cached[0] != null) return cached;
            var name = FileId(id);
            var list = new List<AudioClip>();
            var single = Resources.Load<AudioClip>("Sounds/" + name);
            if (single != null) list.Add(single);
            for (var v = 'a'; v <= 'z'; v++)
            {
                var take = Resources.Load<AudioClip>($"Sounds/{name}_{v}");
                if (take == null) break;
                list.Add(take);
            }
            if (list.Count == 0) list.Add(Synthesised(id));
            var takes = list.ToArray();
            Takes[id] = takes;
            return takes;
        }

        /// <summary>The sound made here, cached; what plays when no recording exists.</summary>
        public static AudioClip Synthesised(SoundId id)
        {
            if (Cache.TryGetValue(id, out var cached) && cached != null) return cached;
            var clip = Synth(id);
            Cache[id] = clip;
            return clip;
        }

        private static readonly Dictionary<SoundId, AudioClip[]> Takes = new Dictionary<SoundId, AudioClip[]>();

        // ---- synthesis ----

        private static AudioClip Synth(SoundId id)
        {
            var rng = new System.Random((int)id + 17);
            float Noise() => (float)rng.NextDouble() * 2f - 1f;
            float lp = 0f, crack = 0f;
            float LowNoise(float alpha) => lp += alpha * (Noise() - lp);

            switch (id)
            {
                case SoundId.Tap:
                    return Make(id, 0.06f, 0.25f, t => Sine(1900f, t) * Decay(t, 70f));
                case SoundId.Swap:
                    return Make(id, 0.16f, 0.35f, t => (Glide(380f, 820f, 0.16f, t) + 0.3f * LowNoise(0.2f)) * Decay(t, 14f));
                case SoundId.SwapRejected:
                    return Make(id, 0.24f, 0.4f, t =>
                        Blip(330f, t, 0.09f) + Blip(247f, t - 0.11f, 0.09f));
                case SoundId.Match:
                    return Make(id, 0.14f, 0.45f, t => Glide(1100f, 260f, 0.14f, t) * Decay(t, 30f) + 0.4f * Noise() * Decay(t, 400f));
                case SoundId.SpecialCreated:
                    return Make(id, 0.45f, 0.4f, t => Bell(1047f, t, 12f) + Bell(1568f, t - 0.1f, 10f));
                case SoundId.Spotlight:
                    return Make(id, 0.4f, 0.45f, t => (Glide(300f, 2200f, 0.4f, t) * 0.7f + 0.3f * LowNoise(0.3f)) * Hump(t, 0.4f));
                case SoundId.Drone:
                    return Make(id, 0.5f, 0.4f, t =>
                    {
                        var wobble = 1f + 0.03f * Sine(9f, t);
                        var buzz = Saw(150f * wobble, t) + Saw(157f * wobble, t);
                        lp += 0.15f * (buzz - lp);
                        return lp * Mathf.Min(1f, t / 0.04f) * Decay(t, 3f);
                    });
                case SoundId.Pyro:
                    return Make(id, 0.8f, 0.55f, t =>
                    {
                        crack *= 0.9f;
                        if (rng.NextDouble() < 0.002 * (1f - t / 0.8f)) crack = Noise() > 0 ? 1f : -1f;
                        return LowNoise(0.5f) * Decay(t, 6f) + 0.6f * crack + Glide(120f, 50f, 0.3f, t) * Decay(t, 12f);
                    });
                case SoundId.Clapper:
                    return Make(id, 0.26f, 0.5f, t => Clap(Noise(), t) + 0.8f * Clap(Noise(), t - 0.08f));
                case SoundId.Combo:
                    return Make(id, 0.9f, 0.6f, t => Glide(90f, 40f, 0.9f, t) * Decay(t, 4f) + 0.5f * Bell(1319f, t - 0.02f, 6f) + 0.4f * LowNoise(0.4f) * Decay(t, 10f));
                case SoundId.Cardboard:
                    return Make(id, 0.2f, 0.45f, t => Glide(160f, 80f, 0.2f, t) * Decay(t, 22f) + 0.6f * LowNoise(0.2f) * Decay(t, 45f));
                case SoundId.DarkLit:
                    return Make(id, 0.5f, 0.35f, t => 0.8f * Bell(1568f, t, 8f) + 0.3f * Bell(2093f, t - 0.03f, 9f));
                case SoundId.Shuffle:
                    return Make(id, 0.55f, 0.35f, t => LowNoise(0.08f + 0.25f * t / 0.55f) * Hump(t, 0.55f));
                case SoundId.GoalDone:
                    return Make(id, 0.55f, 0.4f, t => Bell(1319f, t, 7f) + Bell(1760f, t - 0.07f, 7f));
                case SoundId.Win:
                    return Make(id, 1.4f, 0.5f, t => Bell(523f, t, 4f) + Bell(659f, t - 0.12f, 4f) + Bell(784f, t - 0.24f, 4f) + 1.2f * Bell(1047f, t - 0.38f, 3f));
                case SoundId.Machine: // a short sizzle, then a handful of kernels popping
                    return Make(id, 0.65f, 0.5f, t =>
                        0.35f * LowNoise(0.35f) * Hump(t, 0.3f)
                        + Pop(t - 0.14f) + 0.8f * Pop(t - 0.22f) + 0.9f * Pop(t - 0.29f) + 0.7f * Pop(t - 0.35f) + 0.6f * Pop(t - 0.42f));
                case SoundId.Curtain: // velvet drawn aside: a soft swish over a muffled thump
                    return Make(id, 0.4f, 0.35f, t => LowNoise(0.25f) * Hump(t, 0.32f) + 0.5f * Glide(110f, 70f, 0.15f, t) * Decay(t, 20f));
                case SoundId.Star: // a bright chime with a sparkle on top
                    return Make(id, 0.6f, 0.45f, t => Bell(1568f, t, 6f) + 0.6f * Bell(2349f, t - 0.06f, 8f));
                case SoundId.Build: // two soft knocks, then a happy ding
                    return Make(id, 0.6f, 0.45f, t => Glide(180f, 120f, 0.05f, t) * Decay(t, 40f) + Glide(180f, 120f, 0.05f, t - 0.12f) * Decay(t - 0.12f, 40f) + Bell(1319f, t - 0.26f, 7f));
                case SoundId.PanelOpen: // a soft airy rise
                    return Make(id, 0.25f, 0.25f, t => LowNoise(0.1f + 0.4f * t / 0.25f) * Hump(t, 0.25f));
                case SoundId.Lose:
                    return Make(id, 1.2f, 0.4f, t => Soft(392f, t, 3f) + Soft(311f, t - 0.22f, 3f) + Soft(262f, t - 0.44f, 2.5f));
                case SoundId.BoosterClapper:
                case SoundId.TapeCut:
                    return Make(id, 0.2f, 0.5f, t => Clap(Noise(), t));
                case SoundId.BoosterBoom:
                case SoundId.BoosterDolly:
                case SoundId.BoosterReshoot:
                case SoundId.PropDrop:
                    return Make(id, 0.4f, 0.4f, t => (Glide(300f, 1600f, 0.4f, t) * 0.6f + 0.3f * LowNoise(0.3f)) * Hump(t, 0.4f));
                case SoundId.HeartLost:
                    return Make(id, 0.5f, 0.35f, t => Soft(330f, t, 5f) + Soft(262f, t - 0.15f, 5f));
                case SoundId.PropPlace:
                case SoundId.TapeBreak:
                case SoundId.DroneLand:
                    return Make(id, 0.3f, 0.45f, t => Glide(160f, 80f, 0.2f, t) * Decay(t, 22f) + 0.5f * Bell(1319f, t - 0.08f, 9f));
                default: // short bright chimes: hint, cards, coins, rewards
                    return Make(id, 0.5f, 0.4f, t => Bell(1319f, t, 7f) + 0.6f * Bell(1760f, t - 0.07f, 7f));
            }
        }

        /// <summary>Samples a wave in order (so stateful filters work), fades both ends and scales it to a peak of gain.</summary>
        private static AudioClip Make(SoundId id, float seconds, float gain, Func<float, float> wave)
        {
            var n = Mathf.CeilToInt(seconds * Rate);
            var data = new float[n];
            var peak = 0f;
            for (var i = 0; i < n; i++)
            {
                var t = (float)i / Rate;
                var edge = Mathf.Min(1f, t / FadeIn, (seconds - t) / FadeOut);
                data[i] = wave(t) * Mathf.Max(edge, 0f);
                peak = Mathf.Max(peak, Mathf.Abs(data[i]));
            }
            if (peak > 0f)
                for (var i = 0; i < n; i++) data[i] *= gain / peak;
            var clip = AudioClip.Create(FileId(id), n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static float Sine(float f, float t) => Mathf.Sin(2f * Mathf.PI * f * t);
        private static float Saw(float f, float t) => 2f * (f * t - Mathf.Floor(f * t + 0.5f));
        private static float Decay(float t, float rate) => t < 0f ? 0f : Mathf.Exp(-rate * t);
        private static float Hump(float t, float seconds) => Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / seconds));

        /// <summary>A sine whose frequency slides exponentially from f0 to f1 over the given seconds.</summary>
        private static float Glide(float f0, float f1, float seconds, float t)
        {
            if (t < 0f) return 0f;
            var k = f1 / f0;
            var phase = f0 * seconds / Mathf.Log(k) * (Mathf.Pow(k, t / seconds) - 1f);
            return Mathf.Sin(2f * Mathf.PI * phase);
        }

        private static float Bell(float f, float t, float rate) =>
            t < 0f ? 0f : (Sine(f, t) + 0.35f * Sine(f * 2.01f, t) + 0.15f * Sine(f * 3.02f, t)) * Decay(t, rate);

        private static float Soft(float f, float t, float rate) =>
            t < 0f ? 0f : (Sine(f, t) + 0.25f * Sine(f * 2f, t)) * Decay(t, rate) * Mathf.Min(1f, t / 0.02f);

        private static float Blip(float f, float t, float seconds) =>
            t < 0f || t > seconds ? 0f : (Sine(f, t) + 0.25f * Sine(3f * f, t)) * Hump(t, seconds);

        private static float Pop(float t) => t < 0f ? 0f : Glide(1300f, 380f, 0.08f, t) * Decay(t, 45f);

        private static float Clap(float noise, float t) =>
            t < 0f ? 0f : noise * Decay(t, 80f) + 0.5f * Sine(2400f, t) * Decay(t, 120f);
    }
}
