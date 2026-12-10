using System.Collections.Generic;
using Match3.Motion;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

namespace Match3.Game
{
    /// <summary>
    /// The director, on video only: plays what the cut decides (<see cref="DirectorCut"/>) as generated clips in the
    /// monitor's window. It decides nothing itself: each new reaction with a clip plays it, a line said without a clip
    /// plays the talking clip for as long as the voice lasts, and in between idle variants follow each other at random,
    /// so no loop repeats in step.
    ///
    /// Seamless by construction: every clip starts and ends on the same frame, the director looking down at the board.
    /// Two decks (a player, its texture, its images) take turns: the next clip starts on the back deck while the front one
    /// keeps showing (a finished clip holds its last frame, which is that shared frame), and once the back deck has drawn
    /// its first frame it comes forward through a crossfade on the "soft" spring, so no blank or frozen frame and no cut
    /// ever shows. A reaction over an idle clip waits a moment for the shared pose when it is near, else cuts in on the
    /// "quick" spring. The video sits on the rig's 512 px canvas (its middle square is that canvas), cut by the window; the
    /// part above his neck is drawn again over the rim, and in both the clips' flat backdrop is keyed out, so the monitor's
    /// stage light shows behind him and his beret spills past the window. Until the first frame is drawn, and under
    /// reduced motion, a still frame shows instead: the one of the clip the cut chose, the talking one while he speaks,
    /// else the shared frame (looking down at the board).
    /// </summary>
    public sealed class DirectorFootage : MonoBehaviour
    {
        public const string Prefix = "char_director_vid_";
        public const string StillPrefix = "char_director_still_";
        public const string Neutral = "neutral";
        public static readonly string[] Idles = { "idle_a", "idle_b", "idle_c" };
        public static readonly string[] Reactions = { "joy", "talk", "worried", "impatient", "cheer", "sad" };

        // The clips are 1280×720 with the rig's 512 px canvas scaled into their middle 720 px square.
        private const float CanvasPx = 512f, VideoW = 1280f, VideoH = 720f;
        private const float NeckPx = 366f, HeadLeftPx = 80f, HeadRightPx = 432f;
        /// <summary>The same idle variant again only this often, so the variants mix without a fixed order.</summary>
        private const double SameIdleChance = 0.3;

        /// <summary>
        /// Where each clip hands over, in seconds: the frame in its last 1.5 s that is closest to the shared one (mean
        /// difference ≈4/255, measured frame by frame). Some clips drift after it (a blink, a settle), so the next clip takes
        /// over there instead of at the end. Clips not listed end on the shared frame.
        /// </summary>
        private static readonly Dictionary<string, double> Exit = new Dictionary<string, double>
        {
            { "idle_a", 7.49 }, { "idle_b", 7.70 }, { "idle_c", 5.69 }, { "talk", 3.69 }, { "worried", 3.61 }, { "impatient", 3.69 }, { "sad", 3.69 },
        };

        /// <summary>
        /// The moments in each idle clip whose frame is within ≈6/255 of the shared one (measured frame by frame): only its
        /// first fraction of a second and its last second. A reaction that starts there takes over from the same pose.
        /// </summary>
        private static readonly Dictionary<string, (double from, double to)[]> NearShared = new Dictionary<string, (double, double)[]>
        {
            { "idle_a", new[] { (0.0, 0.25), (6.96, 7.71) } },
            { "idle_b", new[] { (0.0, 0.08), (6.79, 7.96) } },
            { "idle_c", new[] { (0.0, 0.46), (4.92, 5.96) } },
        };

        /// <summary>How long a reaction may wait for the idle clip to come round to the shared pose, and how far ahead of that
        /// moment it is started (a clip takes ≈0.2 s to draw its first frame).</summary>
        public const double MaxWait = 1.5, StartLead = 0.2;

        /// <summary>"quick" 3.6 Hz, ζ 0.95, settles ≈233 ms: the crossfade when a reaction must cut in while the idle clip is
        /// in another pose, so the double image is over in a blink instead of the "soft" ≈663 ms.</summary>
        private static readonly SpringParams Quick = FeelPresets.Glance;

        /// <summary>
        /// When a reaction should start, in seconds from now, given the idle clip in front and its time: 0 when starting now
        /// lands near the shared pose, the wait for the next such moment when it comes within <see cref="MaxWait"/>, or -1
        /// when none is near (start at once, with the quick crossfade).
        /// </summary>
        public static double HandOverDelay(string idle, double time)
        {
            if (idle == null || !NearShared.TryGetValue(idle, out var windows)) return -1;
            foreach (var (from, to) in windows)
            {
                if (time >= from - StartLead && time <= to - StartLead) return 0;
                var wait = from - StartLead - time;
                if (wait > 0 && wait <= MaxWait) return wait;
            }
            return -1;
        }

        private sealed class Deck
        {
            public VideoPlayer Player;
            public RenderTexture Texture;
            public RawImage InLens, OverRim;
        }

        private DirectorCamView view;
        private Deck front, back;
        private RectTransform rim;
        private Rect square, top;
        private RawImage stillInLens, stillOverRim;
        private Material keyed;
        private readonly List<VideoClip> idles = new List<VideoClip>();
        private readonly Dictionary<string, VideoClip> reactions = new Dictionary<string, VideoClip>();
        private readonly Body fade = new Body(FeelPresets.Follow, 1f);
        private readonly System.Random rng = new System.Random(11);
        private VideoClip lastIdle, deferred, scheduled;
        private double scheduledAt;
        private bool quick;
        private int seenSerial;
        private bool showing, built;

        /// <summary>The back deck: free, holding the next idle variant ready, starting a clip, or fading out behind the front.</summary>
        private enum BackState { Free, Readied, Starting, Behind }
        private BackState backState = BackState.Free;

        /// <summary>The video is on screen (it has drawn its first frame) instead of the still.</summary>
        public bool Showing => showing;
        /// <summary>The still frame on screen (neutral, joy, talk, …), or null while the video shows.</summary>
        public string StillShown { get; private set; }
        /// <summary>The clip in front, without the prefix (idle_a, joy, …).</summary>
        public string Playing => Name(front?.Player.clip);
        /// <summary>What the decks are doing, for a test that fails to say why.</summary>
        public override string ToString() =>
            $"front {Name(front?.Player.clip)} playing={front?.Player.isPlaying} | back {Name(back?.Player.clip)} {backState} | " +
            $"showing={showing} blending={Blending} deferred={Name(deferred)} scheduled={Name(scheduled)}@{scheduledAt:0.00} serial={seenSerial}";

        /// <summary>A crossfade between two clips is under way.</summary>
        public bool Blending => fade.Value < 0.995f;
        /// <summary>How opaque the picture is in the lens, both decks and the still together: 1 means no backing shows
        /// through.</summary>
        public float Cover
        {
            get
            {
                var clear = 1f;
                foreach (var deck in new[] { front, back })
                    if (deck != null && deck.InLens.gameObject.activeInHierarchy) clear *= 1f - deck.InLens.color.a;
                if (stillInLens != null && stillInLens.gameObject.activeInHierarchy) clear *= 1f - stillInLens.color.a;
                return 1f - clear;
            }
        }

        /// <summary>Where the clips come from (a test may take them away).</summary>
        public static System.Func<string, VideoClip> Load = id => Resources.Load<VideoClip>("Characters/Video/" + Prefix + id);
        public static VideoClip Clip(string id) => Load(id);
        public static Texture2D Still(string id) => Resources.Load<Texture2D>("Characters/Video/" + StillPrefix + id);
        public static bool Available => Clip(Idles[0]) != null;
        private static string Name(VideoClip c) => c == null ? null : c.name.Replace(Prefix, "");

        /// <summary>Adds the footage to the monitor once (null without the clips) and starts it: the shared still at once,
        /// the video as soon as its first frame is drawn.</summary>
        public static DirectorFootage Attach(DirectorCamView cam)
        {
            if (!Available || cam.stage == null || cam.overRim == null) return null;
            if (!cam.TryGetComponent<DirectorFootage>(out var footage)) footage = cam.gameObject.AddComponent<DirectorFootage>();
            footage.Build(cam);
            footage.Restart();
            return footage;
        }

        private void Build(DirectorCamView cam)
        {
            view = cam;
            if (built) return;
            built = true;
            foreach (var id in Idles)
            {
                var c = Clip(id);
                if (c != null) idles.Add(c);
            }
            foreach (var id in Reactions)
            {
                var c = Clip(id);
                if (c != null) reactions[id] = c;
            }
            square = new Rect((VideoW - VideoH) / 2f / VideoW, 0f, VideoH / VideoW, 1f);
            float left = HeadLeftPx / CanvasPx, right = HeadRightPx / CanvasPx, neck = 1f - NeckPx / CanvasPx;
            top = new Rect(square.x + square.width * left, neck, square.width * (right - left), 1f - neck);
            var shader = Resources.Load<Shader>("Shaders/UIChromaKey");
            if (shader != null) keyed = new Material(shader);
            rim = view.overRim;
            rim.SetAsLastSibling();
            // The stills are the clips' middle square: the whole of them, the same part above the neck over the rim.
            stillInLens = Raw("still", view.stage, Vector2.zero, Vector2.one, new Rect(0f, 0f, 1f, 1f), null);
            stillOverRim = Raw("still head", rim, new Vector2(left, neck), new Vector2(right, 1f), new Rect(left, neck, right - left, 1f - neck), null);
            stillInLens.material = stillOverRim.material = keyed;
            front = NewDeck("a");
            back = NewDeck("b");
        }

        private Deck NewDeck(string name)
        {
            var deck = new Deck { Texture = new RenderTexture((int)VideoW, (int)VideoH, 0) };
            var host = new GameObject("video player " + name);
            host.transform.SetParent(transform, false);
            deck.Player = host.AddComponent<VideoPlayer>();
            deck.Player.playOnAwake = false;
            deck.Player.renderMode = VideoRenderMode.RenderTexture;
            deck.Player.targetTexture = deck.Texture;
            deck.Player.audioOutputMode = VideoAudioOutputMode.None;
            deck.Player.skipOnDrop = true;
            deck.Player.isLooping = false;
            deck.Player.started += _ => Started(deck);
            deck.Player.loopPointReached += _ => Ended(deck);
            deck.InLens = Raw("video " + name, view.stage, Vector2.zero, Vector2.one, square, deck.Texture);
            float left = HeadLeftPx / CanvasPx, right = HeadRightPx / CanvasPx, neck = 1f - NeckPx / CanvasPx;
            deck.OverRim = Raw("head " + name, rim, new Vector2(left, neck), new Vector2(right, 1f), top, deck.Texture);
            // The clips' flat backdrop gives way to the monitor's stage light.
            deck.OverRim.material = deck.InLens.material = keyed;
            return deck;
        }

        private static RawImage Raw(string name, Transform parent, Vector2 min, Vector2 max, Rect uv, Texture texture)
        {
            var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var img = rt.gameObject.AddComponent<RawImage>();
            img.texture = texture;
            img.uvRect = uv;
            img.raycastTarget = false;
            img.gameObject.SetActive(false);
            return img;
        }

        /// <summary>From the start: the shared still, then (without reduced motion) an idle variant as soon as it draws.</summary>
        private void Restart()
        {
            Hide();
            ShowStill(Neutral, true);
            if (MotionSettings.ReducedMotion) return;
            firstPlayAt = Time.realtimeSinceStartup;
            tries = 0;
            front.Player.clip = NextIdle();
            Kick(front.Player);
        }

        /// <summary>Asks the first clip to run (or, through the test seam, misses).</summary>
        private static void Kick(VideoPlayer player)
        {
            if (MissedStarts > 0)
            {
                MissedStarts--;
                player.Prepare();
                return;
            }
            player.Play();
        }

        /// <summary>Shows a still frame over the lens (or takes it away).</summary>
        private void ShowStill(string id, bool on)
        {
            var tex = on ? Still(id) ?? Still(Neutral) : null;
            StillShown = tex != null ? id : null;
            foreach (var img in new[] { stillInLens, stillOverRim })
            {
                if (img == null) continue;
                img.texture = tex;
                img.color = Color.white;
                img.gameObject.SetActive(tex != null);
                if (tex != null) img.transform.SetAsLastSibling();
            }
        }

        /// <summary>The still for what the cut shows now: its clip's frame, the talking frame while he speaks, else neutral.</summary>
        public static string StillFor(DirectorCut cut, float now)
        {
            if (cut.Current != null && now < cut.Until && cut.Clip != null) return cut.Clip;
            return cut.Speaking(now) ? "talk" : Neutral;
        }

        /// <summary>
        /// Follows the cut: each new reaction with a clip plays it (the end of a level at once; others may wait a moment
        /// for the shared pose); a line said without a clip plays the talking clip while the voice lasts, then idle again.
        /// </summary>
        private void Follow()
        {
            if (MotionSettings.ReducedMotion)
            {
                Hide();
                return;
            }
            var cut = DirectorCut.Main;
            var now = DirectorCut.Clock();
            if (cut.Serial != seenSerial)
            {
                seenSerial = cut.Serial;
                if (cut.Clip != null) Request(cut.Clip, cut.Current == null || cut.Current.Priority < 100);
            }
            var speaking = cut.Speaking(now) && cut.Clip == null;
            if (speaking && IsIdle(Playing)) Request("talk", false); // the voice is already playing: no waiting
            else if (!speaking && Playing == "talk" && backState != BackState.Starting && deferred == null && scheduled == null)
                Next(NextIdle(), true, false); // the line ended: back to watching, without waiting for the clip's end
        }

        private static bool IsIdle(string id) => id != null && id.StartsWith("idle");

        private bool Request(string id, bool mayWait = true)
        {
            if (!showing || !reactions.TryGetValue(id, out var clip) || Playing == id) return false;
            Next(clip, true, mayWait);
            return true;
        }

        /// <summary>Starts <paramref name="clip"/> on the back deck; it comes forward when its first frame is drawn. While a
        /// crossfade is still running the request waits for it, so a layer is never pulled from under a half-faded one.</summary>
        /// <remarks>A reaction over an idle clip waits a moment for the shared pose when it is near (<see cref="HandOverDelay"/>),
        /// else cuts in with the quick crossfade.</remarks>
        private void Next(VideoClip clip, bool reaction = false, bool mayWait = true)
        {
            if (Blending)
            {
                deferred = clip;
                return;
            }
            if (reaction)
            {
                var delay = HandOverDelay(Playing, front.Player.time);
                if (delay > 0 && !mayWait) delay = -1;
                if (delay > 0)
                {
                    scheduled = clip;
                    scheduledAt = front.Player.time + delay;
                    return;
                }
                quick = delay < 0;
            }
            scheduled = null;
            Begin(back, clip);
        }

        /// <summary>Plays <paramref name="clip"/> on a deck (not named Start: Unity would take that for its own message).</summary>
        private void Begin(Deck deck, VideoClip clip)
        {
            if (clip == null) return;
            if (deck == back) backState = BackState.Starting;
            deck.Player.clip = clip;
            deck.Player.Play();
        }

        /// <summary>Loads the next idle variant on the free back deck, so it can take over without a stall.</summary>
        private void Ready()
        {
            if (backState != BackState.Free) return;
            back.Player.clip = NextIdle();
            back.Player.Prepare();
            backState = BackState.Readied;
        }

        private VideoClip NextIdle()
        {
            if (idles.Count == 0) return null;
            var pick = idles[rng.Next(idles.Count)];
            if (idles.Count > 1 && pick == lastIdle && rng.NextDouble() > SameIdleChance)
                pick = idles[(idles.IndexOf(pick) + 1) % idles.Count];
            lastIdle = pick;
            return pick;
        }

        /// <summary>Test seam: this many of the next starts of the first clip are missed (the player gets ready but does not
        /// run), as a first VideoPlayer sometimes does on a busy device.</summary>
        public static int MissedStarts;

        /// <summary>A deck drew its first frame: the first clip simply appears over the still; later ones fade in over the
        /// front.</summary>
        private void Started(Deck deck)
        {
            if (MotionSettings.ReducedMotion) return;
            if (!showing)
            {
                if (deck != front) (front, back) = (back, front);
                showing = true;
                Show(front, 1f);
                ShowStill(null, false);
                fade.Snap(1f);
                return;
            }
            if (deck != back) return;
            (front, back) = (back, front);
            backState = BackState.Behind;
            Show(front, 0f);
            fade.Snap(0f);
            fade.To(1f, quick ? Quick : FeelPresets.Follow);
            quick = false;
        }

        /// <summary>The front clip reached its hand-over frame: it holds there and the readied idle variant takes over.</summary>
        private void HandOver()
        {
            front.Player.Pause();
            backState = BackState.Starting;
            back.Player.Play();
        }

        /// <summary>Fallback when a clip runs to its end: it keeps showing its last frame, the shared one, until the next starts.</summary>
        private void Ended(Deck deck)
        {
            if (deck != front || !showing) return;
            if (scheduled != null) Next(Take());
            else if (backState == BackState.Readied) HandOver();
            else if (backState == BackState.Free) Next(NextIdle());
        }

        private static void Show(Deck deck, float alpha)
        {
            foreach (var img in new[] { deck.InLens, deck.OverRim })
            {
                if (img == null) continue;
                img.gameObject.SetActive(true);
                img.transform.SetAsLastSibling();
                img.color = new Color(1f, 1f, 1f, alpha);
            }
        }

        /// <summary>The first clip not running this long after it was asked to is asked again (a first VideoPlayer
        /// sometimes misses its start, more often on a busy device): Play again, which keeps what is already prepared, and
        /// every third time Stop first. It never gives up (the still shows meanwhile); the first few are logged.</summary>
        private const float StartPatience = 1.5f;
        private const int LoggedTries = 3;
        private float firstPlayAt;
        private int tries;
        /// <summary>Times the first clip was told again (for the tests).</summary>
        public int Restarts => tries;

        private void Update()
        {
            if (MotionSettings.ReducedMotion)
            {
                if (showing || front.Player.isPlaying) Hide();
                var still = StillFor(DirectorCut.Main, DirectorCut.Clock());
                if (still != StillShown) ShowStill(still, true);
                return;
            }
            if (!showing)
            {
                seenSerial = DirectorCut.Main.Serial; // what came before the video showed is not replayed
                if (front.Player.clip == null) Restart(); // reduced motion was turned off
                if (front.Player.isPlaying && front.Player.frame > 0) Started(front); // drawn, even if its event was missed
                else if (!front.Player.isPlaying && Time.realtimeSinceStartup - firstPlayAt > StartPatience)
                {
                    tries++;
                    if (tries <= LoggedTries) Debug.Log($"Match3: the director's footage did not start, telling it again ({tries})");
                    firstPlayAt = Time.realtimeSinceStartup;
                    if (tries % 3 == 0) front.Player.Stop();
                    Kick(front.Player);
                }
                return;
            }
            Follow();
            if (!showing) return;
            fade.Step(Time.deltaTime);
            var a = Mathf.Clamp01(fade.Value);
            foreach (var img in new[] { front.InLens, front.OverRim })
                if (img != null) img.color = new Color(1f, 1f, 1f, a);
            if (Blending) return;
            fade.Snap(1f);
            foreach (var img in new[] { front.InLens, front.OverRim })
                if (img != null) img.color = Color.white;
            // The crossfade is done: the deck behind is hidden and free for the next clip.
            if (backState == BackState.Behind)
            {
                backState = BackState.Free;
                back.Player.Stop();
                back.InLens.gameObject.SetActive(false);
                if (back.OverRim != null) back.OverRim.gameObject.SetActive(false);
            }
            if (deferred != null)
            {
                var clip = deferred;
                deferred = null;
                Begin(back, clip);
                return;
            }
            // A reaction waiting for the shared pose starts as the idle clip comes round to it.
            if (scheduled != null && front.Player.time >= scheduledAt)
            {
                Next(Take());
                return;
            }
            Ready();
            var id = Playing;
            if (scheduled == null && backState == BackState.Readied && back.Player.isPrepared && id != null && Exit.TryGetValue(id, out var exit)
                && front.Player.isPlaying && front.Player.time >= exit)
                HandOver();
        }

        private VideoClip Take()
        {
            var clip = scheduled;
            scheduled = null;
            return clip;
        }

        /// <summary>Stops both decks and hides the video; the still shows instead.</summary>
        private void Hide()
        {
            showing = false;
            deferred = scheduled = null;
            backState = BackState.Free;
            foreach (var deck in new[] { front, back })
            {
                if (deck == null) continue;
                deck.Player.Stop();
                deck.Player.clip = null;
                deck.InLens.gameObject.SetActive(false);
                if (deck.OverRim != null) deck.OverRim.gameObject.SetActive(false);
            }
            fade.Snap(1f);
            ShowStill(StillShown ?? Neutral, true);
        }

        private void OnDestroy()
        {
            foreach (var deck in new[] { front, back })
                if (deck != null && deck.Texture != null) deck.Texture.Release();
        }
    }
}
