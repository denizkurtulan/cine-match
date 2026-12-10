namespace Match3.Motion
{
    /// <summary>
    /// Feel words from the feel skill's vocabulary, turned into springs. One line each on why.
    /// Frequency and damping ratio are scale-free, so the same numbers hold in world units (1 unit = 1 cell).
    /// </summary>
    public static class FeelPresets
    {
        /// <summary>
        /// The game's pace: every game motion runs at Tempo × the frequency of its feel word. 1 is the words' own speed
        /// ("brisk", asked for 2026-12-10: the earlier unhurried 0.7 made each motion ≈1.4× as long); 0.9 is a touch under
        /// it (asked the same day: "çok az yavaşlat"), each motion ≈1.1× as long. Pulls (falls, gravity
        /// on particles) scale by Tempo², drags, throws and kicks by Tempo, so every path keeps its shape at any pace and
        /// only its speed changes. UI presses and panels are not scaled: buttons must answer at once.
        /// </summary>
        public const float Tempo = 0.9f;
        /// <summary>"snappy" 3.4 Hz, ζ 0.82: 1.1% overshoot, settles ≈183 ms — a swap must answer the finger at once.</summary>
        public static readonly SpringParams Swap = SpringParams.FromFrequency(1f, 3.4f * Tempo, 0.82f);

        /// <summary>"calm, guiding" 2 Hz, ζ 0.85: the hint hand drags a piece at a pace the eye can follow (≈0.4 s, no
        /// wobble) — a demonstration, slower than the player's own snappy swap.</summary>
        public static readonly SpringParams Hint = SpringParams.FromFrequency(1f, 2f * Tempo, 0.85f);

        /// <summary>"crisp" 3.8 Hz, ζ 0.92: no visible overshoot — cleared pieces leave cleanly.</summary>
        public static readonly SpringParams Clear = SpringParams.FromFrequency(1f, 3.8f * Tempo, 0.92f);

        /// <summary>"playful" 2.6 Hz, ζ 0.45: ≈20% overshoot — special creation and the landing squash, the only bouncy motion.</summary>
        public static readonly SpringParams Pop = SpringParams.FromFrequency(1f, 2.6f * Tempo, 0.45f);

        /// <summary>"solid" mass 2, 2.2 Hz, ζ 0.88: 0.3% overshoot — panels feel weighty, never wobbly.</summary>
        public static readonly SpringParams Panel = SpringParams.FromFrequency(2f, 2.2f, 0.88f);

        /// <summary>"tight" 4.2 Hz, ζ 0.85: button press, quick and firm.</summary>
        public static readonly SpringParams Press = SpringParams.FromFrequency(1f, 4.2f, 0.85f);

        /// <summary>"airy" mass 0.35, 2.2 Hz, ζ 0.55: drone flight, light with a small overshoot at the target.</summary>
        public static readonly SpringParams Flight = SpringParams.FromFrequency(0.35f, 2.2f * Tempo, 0.55f);

        /// <summary>
        /// "snappy" 3.4 Hz, ζ 0.82: the hand on the clapper's arm. It presses the arm <see cref="ArmPress"/>° past the rail, so
        /// the arm arrives with speed instead of easing onto it.
        /// </summary>
        public static readonly SpringParams Slam = SpringParams.FromFrequency(1f, 3.4f * Tempo, 0.82f);

        /// <summary>
        /// The flick that opens the arm before it shuts, degrees/s (a throw: scales with the tempo, so the swing keeps its
        /// size): with <see cref="Slam"/> it swings 13° wider, meets the rail ≈0.11 s later at ≈340°/s, clacks twice and is
        /// down ≈0.14 s after the flick.
        /// </summary>
        public const float ArmFlick = 1000f * Tempo;

        /// <summary>Degrees past the rail the hand aims for: the bigger, the harder the arm lands (20° gives the ≈240°/s strike).</summary>
        public const float ArmPress = 20f;

        /// <summary>Share of its speed the arm keeps off the rail: wood on wood, a small double clack, no rattle.</summary>
        public const float ArmBounce = 0.3f;

        /// <summary>"quick" 3.6 Hz, ζ 0.95: a beam's head runs to the end of its line without overshoot (the board's edge is a wall), ≈0.23 s.</summary>
        public static readonly SpringParams Beam = SpringParams.FromFrequency(1f, 3.6f * Tempo, 0.95f);

        /// <summary>"light" mass 0.45, 3 Hz, ζ 0.62: a flyer lifts off the board with an 8% hop and hangs there.</summary>
        public static readonly SpringParams Lift = SpringParams.FromFrequency(0.45f, 3f * Tempo, 0.62f);

        /// <summary>
        /// "tight" 4.2 Hz with a light ζ 0.5 (between "playful" and "light"): a small wing's spring. Held
        /// <see cref="WingRaised"/>° up and struck down by <see cref="WingStroke"/> each time it tops out, it beats 5–6 times a
        /// second between −17° and +17°. Not slowed by <see cref="Tempo"/>: the unhurried tempo slows travel, a bird's wing
        /// still has to beat a few times on a half-second flight.
        /// </summary>
        public static readonly SpringParams Wingbeat = SpringParams.FromFrequency(1f, 4.2f, 0.5f);

        /// <summary>Degrees the spring holds a flying wing up: the beat swings about a raised wing, not a folded one.</summary>
        public const float WingRaised = 12f;

        /// <summary>The downstroke, degrees/s: with the damping it sets how far the wing beats (≈34° from top to bottom).</summary>
        public const float WingStroke = 1500f;

        /// <summary>Each downstroke lifts the bird (lift units/s on <see cref="Lift"/>): it rises a little on every beat and sinks between.</summary>
        public const float WingLift = 4f;

        /// <summary>"smooth" 1.8 Hz, ζ 1: a rotor or wings spin up and wind down, never past their speed.</summary>
        public static readonly SpringParams SpinUp = SpringParams.FromFrequency(1f, 1.8f * Tempo, 1f);

        /// <summary>
        /// The flash pot's charge: a downward kick (share of its height per second) on the piece's "playful" squash. The pot
        /// flattens 8% and goes off at the bottom of that squash, ≈0.08 s later: the model says when it blows. A kick, so it
        /// scales with the tempo and the squash keeps its depth.
        /// </summary>
        public const float Charge = -2.29f * Tempo;

        /// <summary>"light" mass 0.45, 3 Hz, ζ 0.62 (unhurried): a collected goal is a light token pulled into its slot, an 8% overshoot it never shows because it lands on arrival.</summary>
        public static readonly SpringParams Collect = SpringParams.FromFrequency(0.45f, 3f * Tempo, 0.62f);

        /// <summary>"soft" 1.4 Hz, ζ 1: Play's breath on the home screen, a small kick that swells it about 1.5% and settles
        /// with no wobble (≈0.66 s).</summary>
        public static readonly SpringParams Breath = SpringParams.FromFrequency(1f, 1.4f, 1f);

        /// <summary>
        /// "light, quick, settles cleanly": home's tabs (Home, Areas) slide across and the raised tab moves with them. "light"
        /// (mass 0.45, 3 Hz) and "quick" (3.6 Hz, ζ 0.95) blend to 3.3 Hz; "settles cleanly" keeps quick's damping, ζ 0.95,
        /// so a page stops at its edge with no visible overshoot (≈0.3 s). Not slowed by <see cref="Tempo"/>: a tab must
        /// answer the finger.
        /// </summary>
        public static readonly SpringParams Tab = SpringParams.FromFrequency(0.45f, 3.3f, 0.95f);

        /// <summary>
        /// "light, quick": the director's sound level meter. Each collected piece kicks it (≈0.5 of its scale) and it falls
        /// back to the room's hum on its own; "light" (mass 0.45, 3 Hz, ζ 0.62) and "quick" (3.6 Hz, ζ 0.95) blend to
        /// 3.3 Hz, ζ 0.785, so it jumps at once and settles without hanging.
        /// </summary>
        public static readonly SpringParams Meter = SpringParams.FromFrequency(0.45f, 3.3f, 0.785f);

        /// <summary>"soft" 1.4 Hz, ζ 1: the REC light beside the moves fades up and down with each slow blink.</summary>
        public static readonly SpringParams Rec = SpringParams.FromFrequency(1f, 1.4f, 1f);

        /// <summary>"light" mass 0.45, 3 Hz, ζ 0.62: an area card arrives on the Areas tab, a small 8% swell as it lands.</summary>
        public static readonly SpringParams CardIn = SpringParams.FromFrequency(0.45f, 3f, 0.62f);

        /// <summary>"calm" 1.1 Hz, ζ 1.1: the house lights go down slowly as a level starts, no flicker or bounce (≈1 s).</summary>
        public static readonly SpringParams HouseLights = SpringParams.FromFrequency(1f, 1.1f, 1.1f);

        /// <summary>
        /// "snappy" 3.4 Hz, ζ 0.82: a settings switch's knob. It answers the tap at once (≈183 ms); its 1.1% overshoot runs
        /// into the end of the track, which holds it (SpringToggle clamps the knob to the track).
        /// </summary>
        public static readonly SpringParams Toggle = SpringParams.FromFrequency(1f, 3.4f, 0.82f);

        /// <summary>
        /// "smooth" 1.8 Hz, ζ 1: a count running up to a reward and a progress bar filling to its share. Critically damped,
        /// so a number never shows more than was earned and a bar never passes its mark (≈0.5 s).
        /// </summary>
        public static readonly SpringParams Tally = SpringParams.FromFrequency(1f, 1.8f, 1f);

        /// <summary>"fizzy" sparks: drag 4/s — gone in ≈0.75 s, a spark thrown at 8 cells/s coasts 2 cells; pull −14 cells/s² so they droop as they die.</summary>
        public static readonly DragParams Sparks = new DragParams(4f * Tempo, -14f * Tempo * Tempo);

        /// <summary>"lazy" smoke: drag 2.2/s — lingers ≈1.4 s; pull +1.2 cells/s², rising at most 0.55 cells/s.</summary>
        public static readonly DragParams Smoke = new DragParams(2.2f * Tempo, 1.2f * Tempo * Tempo);

        /// <summary>"floaty" dust in a light beam: drag 2.6/s — ≈1.15 s; a faint +0.3 cells/s² lift, so motes hang in the light.</summary>
        public static readonly DragParams Motes = new DragParams(2.6f * Tempo, 0.3f * Tempo * Tempo);

        /// <summary>"tossed" popcorn: drag 1.8/s — ≈1.7 s; pull −16 cells/s², so kernels thrown up arc over and fall back.</summary>
        public static readonly DragParams Kernels = new DragParams(1.8f * Tempo, -16f * Tempo * Tempo);

        /// <summary>"fluttery" confetti: drag 2.4/s — paper catches the air and hangs ≈1.8 s; a gentle −4 cells/s² pull, drifting down at most 1.7 cells/s.</summary>
        public static readonly DragParams Confetti = new DragParams(2.4f * Tempo, -4f * Tempo * Tempo);

        /// <summary>"jolt" 7 Hz, ζ 0.3: a hard knock that wobbles a few times and is still in ≈0.3 s — the board on a combo.</summary>
        public static readonly SpringParams Jolt = SpringParams.FromFrequency(1f, 7f, 0.3f);

        /// <summary>
        /// Falling pieces, cells/s²: slowed by the tempo like every pull, then pulled 1.5× harder so cascades stay brisk
        /// (asked for 2026-12-08). A one-cell drop lands in ≈0.15 s, nine cells in ≈0.45 s.
        /// </summary>
        public const float FallGravity = 60f * Tempo * Tempo * 1.5f;

        /// <summary>
        /// "quick" 3.6 Hz, ζ 0.95: no overshoot, settles ≈233 ms — the director's eyes dart to where a move was made and stop
        /// dead, as eyes do. Not slowed by Tempo: a lazy glance would read as sleepy, not as watching.
        /// </summary>
        public static readonly SpringParams Glance = SpringParams.FromFrequency(1f, 3.6f, 0.95f);

        /// <summary>"soft" 1.4 Hz, ζ 1: no overshoot, settles ≈663 ms — his head follows the eyes a beat later and never bobs past.</summary>
        public static readonly SpringParams Follow = SpringParams.FromFrequency(1f, 1.4f, 1f);
    }
}
