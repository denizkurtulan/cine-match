using System.Collections.Generic;
using Match3.Core;
using Match3.Motion;
using UnityEngine;
using UnityEngine.UI;

namespace Match3.Game
{
    /// <summary>
    /// The top bar seen through a camera's viewfinder (the user's reference, 2026-12-10), in front of the stage's valance:
    /// corner brackets frame it and a thin line with a crosshair runs under the goals.
    /// - Left, the moves on a smoked plate: a REC light blinking slowly beside "Moves", the count large under it. It turns
    ///   red with a pulse per move once few are left, and a "5 moves left" callout shows once.
    /// - Middle, "Target" between two gold rules, and one smoked pill per goal: its icon and the count left. A collected
    ///   goal flies from the board onto its pill and the count drops when it lands; a goal reaching 0 gets its tick with a
    ///   spring pop.
    /// - Right, the director on video in a cream-framed portrait, a sound level meter under it that kicks with the play.
    /// </summary>
    public sealed class HudView : MonoBehaviour
    {
        public Text title;
        public DirectorCamView director;
        public Text moves;
        /// <summary>The moves plate (it pulses when few moves are left).</summary>
        public RectTransform movesPlate;
        public Text movesCaption;
        /// <summary>The goal pills' row, one pill per goal, left to right.</summary>
        public RectTransform goalRow;
        public Text targetCaption;
        public Image rec;
        /// <summary>The level meter's bars, left (green) to right (red).</summary>
        public Image[] meter;
        public Button back;
        public AppFlow flow;
        public SpringPanel fewCallout;
        public Text fewLabel;

        private Match3Game game;
        /// <summary>The bar's height from the safe area's top, canvas units (the stage's valance hangs just under it).</summary>
        public const float BarHeight = 290f;
        /// <summary>At this many moves left or fewer the counter turns red and pulses on every move.</summary>
        public const int FewMoves = 5;
        /// <summary>At most this many tokens fly at once; further ones count at once (a big blast stays readable).</summary>
        public const int MaxFlying = 8;
        /// <summary>How long the few-moves callout stays up: a pause before it closes, not a motion.</summary>
        private const float CalloutHold = 1.6f;
        /// <summary>The REC light's slow blink: the pause between its turns on and off (the fade itself is a spring).</summary>
        public const float RecEvery = 0.9f;
        /// <summary>The smallest a goal's count is drawn, canvas units: readable at a glance with three goals.</summary>
        public const int CountMin = 44;
        /// <summary>The meter's resting level (the room's hum) and the kick a collected piece gives it.</summary>
        public const float MeterRest = 0.18f, MeterKick = 18f;
        /// <summary>The meter's bar colours: green, then amber, then red at the top of the scale.</summary>
        public static readonly Color MeterGreen = new Color(0.42f, 0.78f, 0.25f), MeterAmber = new Color(0.98f, 0.76f, 0.18f),
            MeterRed = new Color(0.92f, 0.30f, 0.16f), MeterOff = new Color(0.30f, 0.24f, 0.20f);

        private sealed class Pill
        {
            public RectTransform pill;
            public Image icon;
            public Text count;
            public Image tick;
            public Body pop;
            public int remaining;
            public int flying;
        }

        private sealed class Flyer
        {
            public RectTransform rt;
            public int goal;
            public Body x, y;
            public float startDistance;
        }

        private readonly List<Pill> pills = new List<Pill>();
        private readonly List<Flyer> flyers = new List<Flyer>();
        private SpringPulse movesPulse;
        private int movesShown = -1;
        private float calloutLeft;
        private Body recLight, level;
        private float recIn;
        private bool recOn;

        public bool GoalShowsCheck(int index) => index >= 0 && index < pills.Count && pills[index].tick.gameObject.activeSelf;
        public string GoalLabel(int index) => index >= 0 && index < pills.Count ? pills[index].count.text : "";
        /// <summary>The goal's count, for layout checks.</summary>
        public RectTransform GoalBadge(int index) => index >= 0 && index < pills.Count ? pills[index].count.rectTransform : null;
        /// <summary>The goal's pill: where its tokens land.</summary>
        public RectTransform GoalPill(int index) => index >= 0 && index < pills.Count ? pills[index].pill : null;
        /// <summary>How far a goal's tick has popped in (0 … 1, a little over while it swells).</summary>
        public float TickPop(int index) => index >= 0 && index < pills.Count ? pills[index].pop.Value : 0f;
        public int GoalCount => pills.Count;
        public int Flying => flyers.Count;
        /// <summary>Where the last token landed, in world space.</summary>
        public Vector3 LastLanding { get; private set; }

        public string MovesLabel => moves != null ? moves.text : "";
        /// <summary>How lit the REC light is now (0 … 1).</summary>
        public float RecLevel => rec != null ? rec.color.a : 0f;
        /// <summary>The sound level now (0 … 1), and how many of the meter's bars it lights.</summary>
        public float Level => level != null ? Mathf.Clamp01(level.Value) : 0f;
        public int MeterLit
        {
            get
            {
                if (meter == null) return 0;
                var n = 0;
                foreach (var b in meter) if (b.color != MeterOff) n++;
                return n;
            }
        }

        // The way home sits in the bottom corner of the safe area, outside the bar: it comes and goes with the bar.
        private void OnEnable() { if (back != null) back.gameObject.SetActive(true); }
        private void OnDisable() { if (back != null) back.gameObject.SetActive(false); }

        public void Show(Match3Game g, LevelAsset level)
        {
            if (back != null)
            {
                back.onClick.RemoveAllListeners();
                back.onClick.AddListener(() => flow?.OpenMenu());
            }
            game = g;
            if (director != null) director.Show();
            // With the director on his monitor the level name stays on the start card.
            if (title != null)
            {
                title.gameObject.SetActive(director == null || !director.HasArt);
                title.text = level.levelName;
            }
            movesShown = -1;
            calloutLeft = 0f;
            recOn = true;
            recIn = RecEvery;
            if (recLight == null) recLight = new Body(FeelPresets.Rec, 1f);
            recLight.Snap(1f);
            if (this.level == null) this.level = new Body(FeelPresets.Meter, MeterRest);
            this.level.Snap(MeterRest);
            this.level.To(MeterRest);
            if (fewCallout != null) fewCallout.Close();
            foreach (var f in flyers) if (f.rt != null) Destroy(f.rt.gameObject);
            flyers.Clear();
            foreach (Transform child in goalRow) Destroy(child.gameObject);
            goalRow.DetachChildren();
            pills.Clear();
            foreach (var status in g.Goals) pills.Add(MakePill(status.Goal));
            Refresh();
            PaintMeter();
        }

        /// <summary>One goal: a smoked pill with its icon and the count left; the tick pops over its corner when done.</summary>
        private Pill MakePill(Goal goal)
        {
            var pill = UiFactory.Rect("goal", goalRow, Vector2.zero, Vector2.one);
            pill.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            var plate = UiFactory.Fill(pill, Smoke);
            plate.sprite = PlaceholderArt.Panel();
            plate.type = Image.Type.Sliced;
            plate.pixelsPerUnitMultiplier = 1.2f;
            plate.raycastTarget = false;
            var iconRt = UiFactory.Rect("icon", pill, new Vector2(0.05f, 0.12f), new Vector2(0.42f, 0.88f)); // the image keeps its aspect inside
            if (DarkIcon(goal))
            {
                // A dark icon (the tape, the unlit stage) would vanish on the smoked pill: a cream disc behind it.
                var disc = UiFactory.Rect("light", pill, new Vector2(0.05f, 0.12f), new Vector2(0.42f, 0.88f));
                var d = disc.gameObject.AddComponent<Image>();
                d.sprite = PlaceholderArt.Disc();
                d.preserveAspect = true; // a circle inside the icon's place, never wider than it
                d.color = PlaceholderArt.Ground;
                d.raycastTarget = false;
                disc.SetSiblingIndex(iconRt.GetSiblingIndex());
            }
            var icon = iconRt.gameObject.AddComponent<Image>();
            icon.sprite = PlaceholderArt.GoalIcon(goal);
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            var count = UiFactory.Label("count", pill, "", 72, PlaceholderArt.Ground, TextAnchor.MiddleCenter);
            count.rectTransform.anchorMin = new Vector2(0.44f, 0f);
            count.rectTransform.offsetMax = new Vector2(-8f, 0f);
            count.resizeTextForBestFit = true;
            count.resizeTextMinSize = CountMin;
            count.resizeTextMaxSize = 72;
            count.verticalOverflow = VerticalWrapMode.Truncate;
            var tickRt = UiFactory.Rect("tick", pill, new Vector2(1f, 1f), new Vector2(1f, 1f));
            tickRt.sizeDelta = new Vector2(64f, 64f);
            tickRt.anchoredPosition = new Vector2(-14f, -12f);
            var tick = tickRt.gameObject.AddComponent<Image>();
            tick.sprite = PlaceholderArt.Check();
            tick.color = PlaceholderArt.ColorOf(PieceColor.Green);
            tick.preserveAspect = true;
            tick.raycastTarget = false;
            tickRt.gameObject.SetActive(false);
            return new Pill { pill = pill, icon = icon, count = count, tick = tick, pop = new Body(FeelPresets.Pop, 0f) };
        }

        /// <summary>Goals whose icon is dark (the tape, the unlit stage): they get a cream disc behind them on the pill.</summary>
        public static bool DarkIcon(Goal goal) => goal.Type == GoalType.CutTape || goal.Type == GoalType.LightAllDark;

        /// <summary>The smoked glass of the plates and pills: a warm near-black the valance and wallpaper show through a little.</summary>
        public static readonly Color Smoke = new Color(0.13f, 0.09f, 0.07f, 0.78f);

        public void Refresh()
        {
            if (game == null) return;
            SetMoves(game.MovesLeft);
            for (var i = 0; i < pills.Count; i++) SetGoal(i, game.Goals[i].Remaining);
        }

        public void SetMoves(int value)
        {
            moves.text = value.ToString();
            var few = value <= FewMoves;
            moves.color = few ? new Color(1f, 0.42f, 0.36f) : PlaceholderArt.Ground; // cream on the smoked plate; a bright red when few are left
            if (few && movesShown >= 0 && value != movesShown) MovesPulse.Pulse();
            // Once per level, the moment the count drops into the few: a short callout under the plate.
            if (few && value > 0 && movesShown > FewMoves && fewCallout != null)
            {
                fewLabel.text = value == 1 ? "Last move!" : $"{value} moves left";
                fewCallout.Open();
                calloutLeft = CalloutHold;
            }
            movesShown = value;
        }

        private SpringPulse MovesPulse
        {
            get
            {
                var host = movesPlate != null ? movesPlate.gameObject : moves.gameObject;
                if (movesPulse == null && !host.TryGetComponent(out movesPulse)) movesPulse = host.AddComponent<SpringPulse>();
                return movesPulse;
            }
        }

        /// <summary>The model's count for a goal; the pill shows it plus whatever is still flying in.</summary>
        public void SetGoal(int index, int remaining)
        {
            if (index < 0 || index >= pills.Count) return;
            pills[index].remaining = remaining;
            Show(index);
        }

        private void Show(int index)
        {
            var p = pills[index];
            var value = p.remaining + p.flying;
            var done = value <= 0;
            p.count.text = Mathf.Max(0, value).ToString();
            var was = p.tick.gameObject.activeSelf;
            p.tick.gameObject.SetActive(done);
            if (done && !was)
            {
                // The tick pops onto the pill ("playful" spring); at once under reduced motion.
                p.pop.Snap(MotionSettings.ReducedMotion ? 1f : 0f);
                p.pop.To(1f);
            }
            p.tick.rectTransform.localScale = Vector3.one * Mathf.Max(0f, p.pop.Value);
        }

        /// <summary>
        /// A goal advanced at <paramref name="screenPoint"/> on the board: a token of its icon flies there onto its pill and
        /// the count drops when it lands; the director's level meter kicks. Under reduced motion, or with many already
        /// flying, the count drops at once.
        /// </summary>
        public void Collect(int index, int remaining, Vector2 screenPoint)
        {
            if (index < 0 || index >= pills.Count) return;
            var p = pills[index];
            p.remaining = remaining;
            if (!MotionSettings.ReducedMotion && level != null) level.Kick(MeterKick);
            if (MotionSettings.ReducedMotion || flyers.Count >= MaxFlying || !Local(screenPoint, out var from))
            {
                Show(index);
                return;
            }
            var to = IconCentre(p);
            var rt = UiFactory.Rect("token", transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            var size = ((RectTransform)p.icon.transform).rect.height;
            rt.sizeDelta = new Vector2(size, size);
            rt.anchoredPosition = from - ((RectTransform)transform).rect.center; // a centre-anchored child counts from the bar's centre
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = p.icon.sprite;
            img.preserveAspect = true;
            img.raycastTarget = false;
            var f = new Flyer
            {
                rt = rt, goal = index,
                x = new Body(FeelPresets.Collect, from.x), y = new Body(FeelPresets.Collect, from.y),
                startDistance = Mathf.Max(1f, Vector2.Distance(from, to)),
            };
            // Tossed up off the board first (and a little sideways, never the same twice), then pulled onto its pill.
            f.x.Kick(((flyers.Count + remaining) % 3 - 1) * 260f);
            f.y.Kick(700f);
            f.x.To(to.x);
            f.y.To(to.y);
            flyers.Add(f);
            p.flying++;
            Show(index);
        }

        /// <summary>Positions are in the bar's local space, like the screen point mapped into it.</summary>
        private Vector2 IconCentre(Pill p)
        {
            var icon = (RectTransform)p.icon.transform;
            return ((RectTransform)transform).InverseTransformPoint(icon.TransformPoint(icon.rect.center));
        }

        private bool Local(Vector2 screenPoint, out Vector2 local)
        {
            var canvas = GetComponentInParent<Canvas>();
            var cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            return RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform, screenPoint, cam, out local);
        }

        private void Update()
        {
            if (calloutLeft > 0f && (calloutLeft -= Time.deltaTime) <= 0f && fewCallout != null) fewCallout.Close();
            Blink();
            if (level != null)
            {
                level.Step(Time.deltaTime);
                PaintMeter();
            }
            foreach (var p in pills)
            {
                p.pop.Step(Time.deltaTime);
                p.tick.rectTransform.localScale = Vector3.one * Mathf.Max(0f, p.pop.Value);
            }
            for (var i = flyers.Count - 1; i >= 0; i--)
            {
                var f = flyers[i];
                f.x.Step(Time.deltaTime);
                f.y.Step(Time.deltaTime);
                var at = new Vector2(f.x.Value, f.y.Value);
                var to = new Vector2(f.x.Target, f.y.Target);
                f.rt.anchoredPosition = at - ((RectTransform)transform).rect.center;
                // Shrinks onto the pill as it nears it: size from distance, not from time.
                var left = Mathf.Clamp01(Vector2.Distance(at, to) / f.startDistance);
                f.rt.localScale = Vector3.one * (1f + 0.35f * left);
                var p = pills[f.goal];
                if (Vector2.Distance(at, to) > ((RectTransform)p.icon.transform).rect.height * 0.2f) continue;
                LastLanding = f.rt.position;
                Destroy(f.rt.gameObject);
                flyers.RemoveAt(i);
                p.flying--;
                Show(f.goal);
            }
        }

        /// <summary>The meter lights its bars up to the level: green, then amber, then red at the top.</summary>
        private void PaintMeter()
        {
            if (meter == null) return;
            var lit = Mathf.RoundToInt(Level * meter.Length);
            for (var i = 0; i < meter.Length; i++)
            {
                var share = (i + 0.5f) / meter.Length;
                meter[i].color = i >= lit ? MeterOff : share < 0.6f ? MeterGreen : share < 0.8f ? MeterAmber : MeterRed;
            }
        }

        /// <summary>The REC light turns on and off slowly, fading on the "soft" spring; steady under reduced motion.</summary>
        private void Blink()
        {
            if (rec == null || recLight == null) return;
            if (MotionSettings.ReducedMotion)
            {
                recOn = true;
                recLight.Snap(1f);
            }
            else if ((recIn -= Time.deltaTime) <= 0f)
            {
                recIn = RecEvery;
                recOn = !recOn;
                recLight.To(recOn ? 1f : 0.18f);
            }
            recLight.Step(Time.deltaTime);
            var c = rec.color;
            rec.color = new Color(c.r, c.g, c.b, Mathf.Clamp01(recLight.Value));
        }
    }
}
