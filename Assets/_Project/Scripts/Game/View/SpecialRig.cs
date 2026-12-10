using Match3.Core;
using Match3.Motion;
using UnityEngine;
using UnityEngine.Rendering;

namespace Match3.Game
{
    /// <summary>How a flyer's moving layer moves: a rotor or a reel spins, a wing beats on its spring, a tail wags.</summary>
    public enum FlyerMove { Spin, Flap, Wag }

    /// <summary>
    /// A special's layers and what they do. The still layer stays on the piece's own renderer; the moving one (clapper arm,
    /// rotor or wings, lens, the flash pot's warning sparks) sits on a child. Without layer art the same physics runs on the
    /// single image, so a level plays the same either way: only the moving part is missing.
    /// The clapper's arm is a hinge slammed onto its rail (<see cref="Match3.Motion.Slam"/>). The lens and the warning
    /// light glow on a spring. A flyer lifts off the board, banks with its sideways speed, spins up its moving part and drops
    /// a mote every few tenths of a cell it travels. Nothing here picks a time.
    /// </summary>
    public sealed class SpecialRig : MonoBehaviour
    {
        /// <summary>
        /// How the flyer's moving layer moves. The drone special is the stunt pigeon (v10): its wing beats. Any other flyer
        /// flies the same way; only this (and its pivot and facing in PlaceholderArt) changes.
        /// </summary>
        public static FlyerMove Move = FlyerMove.Flap;

        private const float RiseCells = 0.25f; // how far above its spot a flying bird is drawn at full lift

        private const int GroupOrderFlying = 8; // over the board's pieces and the trail it leaves (FxView draws at 6)
        private const float LiftScale = 0.16f;  // lifted off the board, the flyer looks this much bigger
        private const float BankAngle = 16f;    // degrees it leans at full sideways speed
        private const float BankSpeed = 5.7f * FeelPresets.Tempo; // cells/s of sideways speed that lean it fully (flights scale with the tempo)
        private const float TrailSpacing = 0.35f; // cells between motes
        private const float IdleSpin = 180f;    // a rotor turning over on the board, degrees/s (wings and tails rest)
        private const float FlySpin = 1440f;    // rotor at full speed; wings flap 4 times a second, a tail wags 2.5
        private static readonly Color Honey = new Color(1f, 0.78f, 0.32f);

        private PieceView view;
        private SpriteRenderer main, moving, glow, shadow;
        private SortingGroup group;
        private Transform pivot, trailParent;
        private readonly System.Collections.Generic.List<Transform> rotors = new System.Collections.Generic.List<Transform>();
        private SpecialKind kind;
        private float cell = 1f;
        private Slam arm;
        private bool snapping, charging, flying;
        private Body light, lift, tilt, spin;
        private float phase, travelled;
        private Wingbeat wing;
        private Body facing;
        private Vector2 lastPos;
        private int motes;

        public bool Layered => moving != null;
        /// <summary>The layer that moves (its hinge or centre; the first rotor), or null without layer art.</summary>
        public Transform MovingPart => moving != null && rotors.Count > 0 ? rotors[0] : null;
        /// <summary>How many moving parts it has: a drone's rotors, otherwise one.</summary>
        public int MovingParts => moving != null ? rotors.Count : 0;
        public bool Struck => arm.Struck;
        public bool Rested => arm.Resting;
        public bool Boomed { get; private set; }
        public bool Flying => flying;
        /// <summary>The scale a lifted flyer is drawn at, 1 on the board.</summary>
        public float Lift => 1f + LiftScale * Mathf.Max(lift.Value, 0f);
        /// <summary>How far above its spot the flyer is drawn, world units: it rises with each wingbeat and sinks between.</summary>
        public float Rise => kind == SpecialKind.Drone ? RiseCells * cell * lift.Value : 0f;
        /// <summary>Its width's sign and share: −1..1, through 0 as it turns round to face where it flies.</summary>
        public float Facing => facing.Value;
        /// <summary>The wing's beats so far (a flapping flyer).</summary>
        public int Wingbeats => wing.Strokes;
        /// <summary>The lens or warning light, 0 dark to 1 lit.</summary>
        public float Glow => light.Value;

        /// <summary>Gives <paramref name="view"/> the rig its piece needs (or none), replacing any earlier one.</summary>
        public static SpecialRig Sync(PieceView view, SpriteRenderer main, Piece piece, float cell, SpecialRig existing)
        {
            if (existing != null) existing.Strip();
            if (!piece.IsSpecial) return null;
            var rig = existing != null ? existing : view.gameObject.AddComponent<SpecialRig>();
            rig.Build(view, main, piece, cell);
            return rig;
        }

        private void Strip()
        {
            foreach (Transform child in transform) Destroy(child.gameObject);
            moving = glow = shadow = null;
            pivot = null;
            rotors.Clear();
        }

        private void Build(PieceView v, SpriteRenderer sr, Piece piece, float cellSize)
        {
            view = v;
            main = sr;
            kind = piece.Special;
            cell = cellSize;
            if (group == null)
            {
                // Layers order among themselves inside the group; the group sorts with the other pieces.
                group = gameObject.AddComponent<SortingGroup>();
                group.sortingOrder = sr.sortingOrder;
                sr.sortingOrder = 1;
            }
            arm = default;
            if (kind == SpecialKind.Clapper) arm.Angle = PlaceholderArt.ClapperOpen; // the clapper waits open
            snapping = charging = flying = Boomed = false;
            light = new Body(FeelPresets.Swap, 0f);
            lift = new Body(FeelPresets.Lift, 0f);
            tilt = new Body(FeelPresets.Swap, 0f);
            spin = new Body(FeelPresets.SpinUp, IdleRate());
            facing = new Body(FeelPresets.Swap, 1f);
            wing = default;

            if (PlaceholderArt.SpecialLayers(kind, piece.Axis, out var still, out var mov))
            {
                sr.sprite = still;
                pivot = new GameObject("moving").transform;
                pivot.SetParent(transform, false);
                var below = PlaceholderArt.MovingLayerBelow(kind) ? 0 : 2;
                if (kind == SpecialKind.Drone && PlaceholderArt.DroneSockets.Length > 0) Sockets(still, mov, below);
                else
                {
                    var hinge = kind == SpecialKind.Clapper ? Point(still, PlaceholderArt.ClapperHinge)
                        : kind == SpecialKind.Drone ? Point(still, PlaceholderArt.FlyerPivot) : Vector2.zero;
                    pivot.localPosition = hinge;
                    moving = Child(pivot, "layer", mov, below, -hinge);
                    rotors.Add(pivot);
                    // The clapper's raised arm reaches a little past the top of its cell: no cell mask cuts it (specials
                    // never drop in from above the board, which is what the masks are for).
                    if (kind == SpecialKind.Clapper) moving.maskInteraction = SpriteMaskInteraction.None;
                }
            }
            if (kind == SpecialKind.Spotlight || kind == SpecialKind.Pyro)
            {
                // A warm glow over the lens or the pot's warning light; dark until it is lit.
                var at = moving != null ? Centre(moving.sprite) : kind == SpecialKind.Pyro ? new Vector2(0f, 0.22f) : Vector2.zero;
                glow = Child(transform, "glow", PlaceholderArt.Fx("fx_flash"), 3, at);
                glow.color = new Color(Honey.r, Honey.g, Honey.b, 0f);
            }
            if (kind == SpecialKind.Drone)
            {
                shadow = Child(transform, "shadow", PlaceholderArt.Fx("fx_flash"), 0, Vector2.zero);
                shadow.color = new Color(0.1f, 0.08f, 0.06f, 0f);
            }
            Apply();
        }

        private SpriteRenderer Child(Transform parent, string childName, Sprite sprite, int order, Vector2 at)
        {
            var go = new GameObject(childName);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            var r = go.AddComponent<SpriteRenderer>();
            r.sprite = sprite;
            r.sortingOrder = order;
            r.maskInteraction = main.maskInteraction;
            return r;
        }

        /// <summary>
        /// One rotor seen from above, put in every duct of the body: each socket squashes it to its duct's ellipse, so a turn
        /// inside it reads as a rotor lying flat. Neighbours turn opposite ways, as a drone's do.
        /// </summary>
        private void Sockets(Sprite body, Sprite rotor, int order)
        {
            var size = Size(rotor);
            var centre = Centre(rotor);
            var i = 0;
            foreach (var s in PlaceholderArt.DroneSockets)
            {
                var socket = new GameObject("socket").transform;
                socket.SetParent(pivot, false);
                socket.localPosition = Point(body, new Vector2(s.x, s.y));
                var half = Point(body, new Vector2(s.x + s.z, s.y + s.w)) - Point(body, new Vector2(s.x, s.y));
                socket.localScale = new Vector3(Mathf.Abs(half.x) * 2f / size.x, Mathf.Abs(half.y) * 2f / size.y, 1f);
                var spinner = new GameObject("rotor").transform;
                spinner.SetParent(socket, false);
                spinner.localScale = new Vector3(i % 2 == 0 ? 1f : -1f, 1f, 1f); // mirrored: turns the other way
                var r = Child(spinner, "layer", rotor, order, -centre);
                moving = r;
                rotors.Add(spinner);
                i++;
            }
        }

        /// <summary>The size of what a layer draws (its tight mesh), local units.</summary>
        private static Vector2 Size(Sprite s)
        {
            var v = s.vertices;
            if (v == null || v.Length == 0) return s.bounds.size;
            Vector2 min = v[0], max = v[0];
            foreach (var p in v)
            {
                min = Vector2.Min(min, p);
                max = Vector2.Max(max, p);
            }
            return Vector2.Max(max - min, Vector2.one * 1e-4f);
        }

        /// <summary>A point given as fractions of the image (x from the left, y from the top), in the sprite's local units.</summary>
        private static Vector2 Point(Sprite s, Vector2 fraction) =>
            new Vector2(fraction.x * s.rect.width - s.pivot.x, (1f - fraction.y) * s.rect.height - s.pivot.y) / s.pixelsPerUnit;

        /// <summary>The middle of what a layer actually draws (its tight mesh), in local units: where the lens or the light is.</summary>
        private static Vector2 Centre(Sprite s)
        {
            var v = s.vertices;
            if (v == null || v.Length == 0) return Vector2.zero;
            Vector2 min = v[0], max = v[0];
            foreach (var p in v)
            {
                min = Vector2.Min(min, p);
                max = Vector2.Max(max, p);
            }
            return (min + max) * 0.5f;
        }

        // ---- commands ----

        /// <summary>The clapper: a flick opens the arm, the hand slams it onto the rail. <see cref="Struck"/> when it lands.</summary>
        public void Snap()
        {
            Unmask();
            snapping = true;
            arm.Kick(FeelPresets.ArmFlick);
        }

        /// <summary>The spotlight switches on: its lens glows.</summary>
        public void Light()
        {
            Unmask();
            light.To(1f);
        }

        /// <summary>The flash pot: its warning light flares and it squashes; it has <see cref="Boomed"/> at the bottom of the squash.</summary>
        public void Charge()
        {
            Unmask();
            charging = true;
            light.To(1f);
            view.Punch(FeelPresets.Charge);
        }

        /// <summary>
        /// The flyer leaves the board for <paramref name="to"/>: it lifts, starts its moving part, turns to face where it is
        /// going, rises over the other pieces and drops motes under <paramref name="trail"/>.
        /// </summary>
        public void TakeOff(Transform trail, Vector2 to)
        {
            Unmask();
            // Faces its destination once, for the whole flight: the overshoot at the end does not turn it round.
            var dx = to.x - view.Position.x;
            if (PlaceholderArt.FlyerFacing != 0 && Mathf.Abs(dx) > cell * 0.3f)
                facing.To(Mathf.Sign(dx) == PlaceholderArt.FlyerFacing ? 1f : -1f);
            flying = true;
            trailParent = trail;
            lastPos = view.Position;
            travelled = 0f;
            lift.To(1f);
            spin.To(FlyRate());
            if (Move == FlyerMove.Flap && !MotionSettings.ReducedMotion)
            {
                wing.Stroke(FeelPresets.WingStroke); // it takes off on a beat
                lift.Kick(FeelPresets.WingLift);
            }
            group.sortingOrder = GroupOrderFlying;
        }

        /// <summary>
        /// A special playing its effect is drawn whole, over the board's edge: the clapper's arm opens above the top row, a
        /// glow spills past the side. On the board it stays masked like every piece (new pieces slide in from the edge).
        /// </summary>
        private void Unmask()
        {
            foreach (var r in GetComponentsInChildren<SpriteRenderer>(true)) r.maskInteraction = SpriteMaskInteraction.None;
        }

        private float IdleRate() => Move == FlyerMove.Spin ? IdleSpin : 0f;
        private float FlyRate() => Move == FlyerMove.Wag ? 900f : FlySpin;

        // ---- motion ----

        private void Update()
        {
            var dt = Time.deltaTime;
            var reduced = MotionSettings.ReducedMotion;
            if (snapping)
            {
                var wasStruck = arm.Struck;
                arm.Step(FeelPresets.Slam, PlaceholderArt.ClapperClosed, FeelPresets.ArmPress, FeelPresets.ArmBounce, dt, reduced);
                // The knock goes through the whole slate: it flattens a little and springs back.
                if (!wasStruck && arm.Struck && !reduced) view.Punch(-arm.StrikeSpeed * 0.004f);
            }
            light.Step(dt);
            if (charging && !Boomed && view.SquashVelocity >= 0f) Boomed = true;
            if (kind == SpecialKind.Drone) StepFlight(dt, reduced);
            Apply();
        }

        private void StepFlight(float dt, bool reduced)
        {
            if (flying && view.Arrived) flying = false;
            var v = view.Velocity / cell;
            tilt.To(flying ? -Mathf.Clamp(v.x / BankSpeed, -1f, 1f) * BankAngle : 0f);
            if (!flying) lift.To(0f);
            facing.Step(dt);
            tilt.Step(dt);
            if (Move == FlyerMove.Flap)
            {
                wing.Step(flying ? FeelPresets.Wingbeat : FeelPresets.Clear, flying, FeelPresets.WingRaised, FeelPresets.WingStroke, dt, reduced);
                if (wing.Downstroke) lift.Kick(FeelPresets.WingLift); // each beat lifts the bird; it sinks back between
            }
            lift.Step(dt);
            spin.Step(dt);
            if (!reduced) phase = Mathf.Repeat(phase + spin.Value * dt, 360f);
            if (!flying || reduced || trailParent == null) return;
            var pos = view.Position;
            travelled += (pos - lastPos).magnitude;
            lastPos = pos;
            while (travelled >= TrailSpacing * cell)
            {
                travelled -= TrailSpacing * cell;
                // A mote left hanging where the flyer passed, drifting back along its path.
                var back = Mathf.Atan2(-v.y, -v.x);
                FxView.Throw(trailParent, pos, 1, PlaceholderArt.Fx("fx_flash"), new Color(Honey.r, Honey.g, Honey.b, 0.7f),
                    FeelPresets.Motes, cell, 0.2f, 0.6f, 0.2f, back, 0.5f, view.Piece.Id * 7 + motes++);
            }
        }

        private void Apply()
        {
            if (pivot != null && moving != null)
            {
                if (kind == SpecialKind.Clapper) pivot.localRotation = Quaternion.Euler(0f, 0f, arm.Angle);
                else if (kind == SpecialKind.Drone) ApplyMove();
                else pivot.localScale = Vector3.one * (1f + 0.12f * Mathf.Max(light.Value, 0f)); // lens / sparks swell as they light
            }
            if (glow != null)
            {
                var g = Mathf.Max(light.Value, 0f);
                glow.transform.localScale = Vector3.one * (0.2f + 0.5f * g);
                var c = glow.color;
                c.a = Mathf.Clamp01(g) * 0.9f;
                glow.color = c;
            }
            if (kind != SpecialKind.Drone) return;
            transform.localRotation = Quaternion.Euler(0f, 0f, tilt.Value);
            if (shadow != null)
            {
                // The shadow stays on the board as the flyer rises: further down and fainter the higher it is.
                var h = Mathf.Max(lift.Value, 0f);
                shadow.transform.localPosition = new Vector3(0.04f * h, -0.08f - 0.22f * h, 0f);
                shadow.transform.localScale = Vector3.one * 0.75f;
                var c = shadow.color;
                c.a = 0.28f * Mathf.Clamp01(h);
                shadow.color = c;
            }
        }

        private void ApplyMove()
        {
            foreach (var part in rotors)
            {
                var flip = part.localScale.x < 0f ? -1f : 1f; // keeps a mirrored rotor mirrored
                switch (Move)
                {
                    case FlyerMove.Spin:
                        part.localRotation = Quaternion.Euler(0f, 0f, -phase);
                        break;
                    case FlyerMove.Flap:
                        part.localRotation = Quaternion.Euler(0f, 0f, wing.Angle * flip); // about its root
                        break;
                    default:
                        part.localRotation = Quaternion.Euler(0f, 0f, 10f * Mathf.Sin(phase * Mathf.Deg2Rad));
                        break;
                }
            }
        }
    }
}
