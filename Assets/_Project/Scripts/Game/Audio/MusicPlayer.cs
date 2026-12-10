using Match3.Motion;
using UnityEngine;

namespace Match3.Game
{
    /// <summary>
    /// Two audio sources that hand over: the new track rises while the old one sinks, each volume on the "solid" panel
    /// spring, so a change of screen never cuts the music. Ducking lowers the playing track's target.
    /// </summary>
    public sealed class MusicPlayer : MonoBehaviour
    {
        private const float Level = 0.55f; // music sits under the effects
        private const float DuckedLevel = 0.18f;

        private readonly AudioSource[] sources = new AudioSource[2];
        private readonly Body[] volumes = new Body[2];
        private int live;

        public bool Audible => sources[live].clip != null && volumes[live].Target > 0f;

        public static MusicPlayer Create()
        {
            var go = new GameObject("Music");
            if (Application.isPlaying) DontDestroyOnLoad(go);
            var p = go.AddComponent<MusicPlayer>();
            for (var i = 0; i < 2; i++)
            {
                var s = go.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.loop = true;
                s.spatialBlend = 0f;
                s.volume = 0f;
                p.sources[i] = s;
                p.volumes[i] = new Body(FeelPresets.Panel, 0f);
            }
            return p;
        }

        public void Play(AudioClip clip, bool ducked)
        {
            var target = ducked ? DuckedLevel : Level;
            if (clip != null && sources[live].clip == clip)
            {
                volumes[live].To(target);
                return;
            }
            volumes[live].To(0f);
            if (clip == null) return;
            live = 1 - live;
            var s = sources[live];
            s.clip = clip;
            s.time = 0f;
            s.Play();
            volumes[live].Snap(0f);
            volumes[live].To(target);
        }

        private void Update()
        {
            for (var i = 0; i < 2; i++)
            {
                volumes[i].Step(Time.unscaledDeltaTime);
                var v = Mathf.Clamp01(volumes[i].Value);
                sources[i].volume = v;
                if (i != live && volumes[i].Target <= 0f && v < 0.005f && sources[i].isPlaying)
                {
                    sources[i].Stop();
                    sources[i].clip = null;
                }
            }
        }
    }
}
