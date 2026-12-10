using UnityEngine;

namespace Match3.Game
{
    /// <summary>A few audio sources used in turn, so overlapping sounds do not cut each other off.</summary>
    public sealed class SfxPlayer : MonoBehaviour
    {
        private const int Voices = 10;
        private AudioSource[] voices;
        private int next;

        /// <summary>Keeps an audio object alive when the screen's scene is reloaded (play mode only).</summary>
        public static void KeepAcrossLoads(GameObject go)
        {
            if (Application.isPlaying) DontDestroyOnLoad(go);
        }

        public static SfxPlayer Create()
        {
            var go = new GameObject("Sfx");
            if (Application.isPlaying) DontDestroyOnLoad(go);
            var p = go.AddComponent<SfxPlayer>();
            p.voices = new AudioSource[Voices];
            for (var i = 0; i < Voices; i++)
            {
                var s = go.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.spatialBlend = 0f;
                p.voices[i] = s;
            }
            return p;
        }

        public void Play(AudioClip clip, float pitch)
        {
            var v = voices[next];
            next = (next + 1) % Voices;
            v.clip = clip;
            v.pitch = pitch;
            v.Play();
        }
    }
}
