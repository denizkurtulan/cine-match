using System;
using System.Collections.Generic;
using Match3.Core;
using UnityEngine;

namespace Match3.Game
{
    /// <summary>The director's full-body poses outside a level (Resources/Characters/char_director_&lt;pose&gt;); in a level he
    /// is only on his monitor.</summary>
    public enum DirectorPose { Idle }

    /// <summary>The curtain's three parts, which move apart when it opens.</summary>
    public enum CurtainLayer { Left, Right, Valance }

    /// <summary>
    /// Prototype pieces: flat shapes that differ in colour and outline (spec §7.1), drawn once into textures.
    /// Real art replaces this later; nothing outside this class knows how pieces look.
    /// </summary>
    public static class PlaceholderArt
    {
        private const int Size = 128;
        private static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();

        public static readonly Color Ground = Hex(0xF4F4F2);
        public static readonly Color Ink = Hex(0x1C1C1E);
        public static readonly Color Accent = Hex(0xC8102E);
        public static readonly Color CellTone = Hex(0xE4E4DF);
        public static readonly Color BoardTone = Hex(0xD6D6CF);
        public static readonly Color Heat = Hex(0xF08A24);

        /// <summary>The popcorn machine button: its own art (Resources/UI/ui_popcorn_machine) once approved, the popcorn bucket until then.</summary>
        public static Sprite MachineIcon() => Art("UI/ui_popcorn_machine") ?? Piece(PieceColor.Red);

        public static Color ColorOf(PieceColor c)
        {
            switch (c)
            {
                case PieceColor.Red: return Hex(0xE23D3D);
                case PieceColor.Yellow: return Hex(0xF2C230);
                case PieceColor.Blue: return Hex(0x3B7BE0);
                case PieceColor.Green: return Hex(0x3DAA5C);
                default: return Hex(0x8E5BD6);
            }
        }

        public static Sprite For(Piece p) => p.IsProp ? Prop() : p.IsSpecial ? Special(p.Special, p.Axis) : Piece(p.Color);

        /// <summary>Approved art (Resources/Pieces/&lt;id&gt;) if present, otherwise the placeholder shape.</summary>
        public static Sprite Piece(PieceColor c) => Art("Pieces/" + ArtId(c)) ?? PlaceholderPiece(c);

        /// <summary>Is this sprite real art (as opposed to a generated placeholder)?</summary>
        public static bool IsArt(Sprite s) => s != null && (s.name.StartsWith("piece_") || s.name.StartsWith("special_"));

        public static string ArtId(PieceColor c)
        {
            switch (c)
            {
                case PieceColor.Red: return "piece_popcorn";
                case PieceColor.Yellow: return "piece_award";
                case PieceColor.Blue: return "piece_filmstrip";
                case PieceColor.Green: return "piece_ticket";
                default: return "piece_star";
            }
        }

        private static readonly Dictionary<string, Sprite> ArtCache = new Dictionary<string, Sprite>();

        // The project enters Play Mode without reloading the domain: these caches outlive a play session, while the sprites
        // in them are destroyed at its end. Lookups check for that; the lab's previews are dropped when a session starts.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ForgetLastSession() => Overrides.Clear();

        // The Art Lab's preview: a candidate version shown in place of the approved art, until cleared. Never saved.
        private static readonly Dictionary<string, Sprite> Overrides = new Dictionary<string, Sprite>();

        /// <summary>Shows <paramref name="sprite"/> wherever the art at <paramref name="path"/> (under Resources) is drawn.</summary>
        public static void Override(string path, Sprite sprite) => Overrides[path] = sprite;

        /// <summary>Back to the approved art; forgets what was loaded, so art approved meanwhile is read afresh.</summary>
        public static void ClearOverrides()
        {
            Overrides.Clear();
            ArtCache.Clear();
        }

        /// <summary>An animation layer of an asset (special_clapper_arm, …): approved art, the lab's preview, or null.</summary>
        public static Sprite Layer(string path) => Art(path);

        private static Sprite Art(string path)
        {
            if (Overrides.TryGetValue(path, out var preview)) return preview;
            if (ArtCache.TryGetValue(path, out var cached) && (ReferenceEquals(cached, null) || cached != null)) return cached; // no art (null) stays known; an unloaded sprite is loaded again
            var sprite = Resources.Load<Sprite>(path);
            ArtCache[path] = sprite;
            return sprite;
        }

        private static Sprite PlaceholderPiece(PieceColor c)
        {
            var col = ColorOf(c);
            switch (c)
            {
                case PieceColor.Red: return Make("p-red", (x, y) => Circle(x, y, 0.40f), col);
                case PieceColor.Yellow: return Make("p-yellow", (x, y) => Star(x, y, 5, 0.46f, 0.22f), col);
                case PieceColor.Blue: return Make("p-blue", (x, y) => Polygon(x, y, 6, 0.42f, 0f), col);
                case PieceColor.Green: return Make("p-green", (x, y) => RoundRect(x, y, 0.30f, 0.38f, 0.06f), col);
                default: return Make("p-purple", (x, y) => Polygon(x, y, 4, 0.44f, Mathf.PI / 2f), col);
            }
        }

        public static Sprite Special(SpecialKind k, LineAxis axis) => Art("Specials/" + ArtId(k, axis)) ?? PlaceholderSpecial(k, axis);

        public static string ArtId(SpecialKind k, LineAxis axis)
        {
            switch (k)
            {
                case SpecialKind.Spotlight: return axis == LineAxis.Horizontal ? "special_spotlight_h" : "special_spotlight_v";
                case SpecialKind.Drone: return "special_drone";
                case SpecialKind.Pyro: return "special_pyro";
                default: return "special_clapper";
            }
        }

        /// <summary>
        /// A special's two animation layers (Resources/Specials/&lt;id&gt;_&lt;layer&gt;): the one that stays still and the one
        /// that moves. Clapper base/arm, drone body/move (rotor, wings, tail: whatever the chosen flyer moves), spotlight
        /// body/lens, flash pot base/sparks. False unless both exist; the special then plays on its single image.
        /// </summary>
        public static bool SpecialLayers(SpecialKind k, LineAxis axis, out Sprite still, out Sprite moving)
        {
            var id = "Specials/" + ArtId(k, axis);
            switch (k)
            {
                case SpecialKind.Clapper: still = Layer(id + "_base"); moving = Layer(id + "_arm"); break;
                case SpecialKind.Drone: still = Layer(id + "_body"); moving = Layer(id + "_move"); break;
                case SpecialKind.Spotlight: still = Layer(id + "_body"); moving = Layer(id + "_lens"); break;
                default: still = Layer(id + "_base"); moving = Layer(id + "_sparks"); break;
            }
            return still != null && moving != null;
        }

        /// <summary>
        /// Drawn under the still layer: the clapper's arm (the base's hinge block covers its heel) and the drone's rotors (they
        /// show through the openings of the body's ducts).
        /// </summary>
        public static bool MovingLayerBelow(SpecialKind k) => k == SpecialKind.Clapper || (k == SpecialKind.Drone && DroneSockets.Length > 0);

        /// <summary>The clapper arm's hinge screw, as fractions of the image (x from the left, y from the top): (291, 485) on the 1024 × 1024 v04 layers.</summary>
        public static readonly Vector2 ClapperHinge = new Vector2(291f / 1024f, 485f / 1024f);

        /// <summary>Degrees between the arm as drawn and the slate's rail: the arm rises 17.4°, the rail 10.4° (measured on v04).</summary>
        public const float ClapperRailGap = 7f;

        /// <summary>The turn (degrees) that lays the arm on the slate's rail.</summary>
        public const float ClapperClosed = -ClapperRailGap;

        /// <summary>
        /// The turn the arm rests at on the board: 18° off the rail, so the striped stick reads as a raised bar at phone size
        /// (drawn 7° off, it read as a shut slate; asked for 2026-12-10). It shuts from there when the clapper is used.
        /// </summary>
        public const float ClapperOpen = 18f - ClapperRailGap;

        /// <summary>
        /// For a flyer whose move layer is one rotor seen from above (the v04 camera drone): the openings it turns in, as
        /// (centre x, centre y, half width, half height) fractions of the image, x from the left, y from the top; each squashes
        /// the rotor to its duct's ellipse. v04's four were (338, 298, 126, 52), (683, 300, 121, 52), (276, 510, 112, 52) and
        /// (748, 513, 112, 49) px. Empty: the move layer sits where it is drawn and moves about <see cref="FlyerPivot"/>.
        /// </summary>
        public static readonly Vector4[] DroneSockets = new Vector4[0];

        /// <summary>Where the flyer's move layer turns, as fractions of the image: the stunt pigeon's (v10) wing root, (530, 610) px.</summary>
        public static readonly Vector2 FlyerPivot = new Vector2(530f / 1024f, 610f / 1024f);

        /// <summary>Which way the flyer's art looks: −1 left (the stunt pigeon), +1 right, 0 either (a drone). It turns to face where it flies.</summary>
        public const int FlyerFacing = -1;

        private static Sprite PlaceholderSpecial(SpecialKind k, LineAxis axis)
        {
            switch (k)
            {
                case SpecialKind.Spotlight:
                    return axis == LineAxis.Horizontal
                        ? Make2("s-spot-h", (x, y) => RoundRect(x, y, 0.40f, 0.40f, 0.10f), Ink, (x, y) => RoundRect(x, y, 0.36f, 0.08f, 0.08f), Hex(0xFFF3C4))
                        : Make2("s-spot-v", (x, y) => RoundRect(x, y, 0.40f, 0.40f, 0.10f), Ink, (x, y) => RoundRect(x, y, 0.08f, 0.36f, 0.08f), Hex(0xFFF3C4));
                case SpecialKind.Drone:
                    return Make2("s-drone", (x, y) => RoundRect(x, y, 0.40f, 0.40f, 0.10f), Ink,
                        (x, y) => Mathf.Min(Mathf.Min(Circle(x - 0.2f, y - 0.2f, 0.11f), Circle(x + 0.2f, y - 0.2f, 0.11f)),
                            Mathf.Min(Circle(x - 0.2f, y + 0.2f, 0.11f), Circle(x + 0.2f, y + 0.2f, 0.11f))), Hex(0xF4F4F2));
                case SpecialKind.Pyro:
                    return Make2("s-pyro", (x, y) => RoundRect(x, y, 0.40f, 0.40f, 0.10f), Ink, (x, y) => Star(x, y, 8, 0.34f, 0.16f), Hex(0xF08A24));
                default:
                    return Make2("s-clapper", (x, y) => RoundRect(x, y, 0.40f, 0.40f, 0.10f), Ink,
                        (x, y) => Mathf.Max(RoundRect(x, y - 0.06f, 0.32f, 0.24f, 0.02f), -Stripes(x, y)), Hex(0xF4F4F2));
            }
        }

        /// <summary>Full-screen scene behind the board (Resources/Backgrounds/bg_backlot); null when there is no art yet.</summary>
        public static Sprite Backdrop() => Art("Backgrounds/bg_backlot");

        public static Sprite Cell() => Art("Board/board_tile") ?? Make("cell", (x, y) => RoundRect(x, y, 0.47f, 0.47f, 0.04f), CellTone);
        /// <summary>
        /// Effect textures: approved art (Resources/Fx/&lt;id&gt;) when present, otherwise soft shapes drawn here:
        /// fx_spark, fx_smoke, fx_flash (soft discs) and fx_light_beam (a horizontal shaft fading at its edges and ends).
        /// </summary>
        public static Sprite Fx(string id) => Art("Fx/" + id) ?? SoftFx(id);

        private static Sprite SoftFx(string id)
        {
            switch (id)
            {
                case "fx_light_beam":
                    return MakeSoft(id, (x, y) =>
                    {
                        var across = 1f - Mathf.Clamp01(Mathf.Abs(y) * 2f);
                        var along = 1f - Mathf.Clamp01((Mathf.Abs(x) - 0.38f) / 0.12f);
                        return across * across * along;
                    });
                case "fx_smoke":
                    return MakeSoft(id, (x, y) => { var r = 1f - Mathf.Clamp01(Mathf.Sqrt(x * x + y * y) * 2f); return r * r * 0.8f; });
                default: // fx_spark, fx_flash: a solid centre fading out
                    return MakeSoft(id, (x, y) => { var r = 1f - Mathf.Clamp01(Mathf.Sqrt(x * x + y * y) * 2f); return Mathf.Clamp01(r * r * 1.6f); });
            }
        }

        /// <summary>A white sprite whose alpha comes from a function of (x, y) in −0.5..0.5.</summary>
        private static Sprite MakeSoft(string key, System.Func<float, float, float> alpha)
        {
            if (Cache.TryGetValue(key, out var cached) && cached != null) return cached; // destroyed after a play session: make it again
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color[Size * Size];
            for (var j = 0; j < Size; j++)
            for (var i = 0; i < Size; i++)
                px[j * Size + i] = new Color(1f, 1f, 1f, Mathf.Clamp01(alpha((i + 0.5f) / Size - 0.5f, (j + 0.5f) / Size - 0.5f)));
            tex.SetPixels(px);
            tex.Apply();
            var sprite = Sprite.Create(tex, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f), Size);
            sprite.name = key;
            Cache[key] = sprite;
            return sprite;
        }

        /// <summary>
        /// The curtain over a covered piece: approved art (Resources/Board/board_curtain) when present, otherwise velvet
        /// drapes drawn here: one on each side and a valance on top, the piece showing through the middle.
        /// </summary>
        public static Sprite Curtain() => Art("Board/board_curtain") ?? Make2("curtain",
            (x, y) => Mathf.Min(Mathf.Min(RoundRect(x + 0.32f, y, 0.15f, 0.47f, 0.05f), RoundRect(x - 0.32f, y, 0.15f, 0.47f, 0.05f)),
                RoundRect(x, y - 0.38f, 0.47f, 0.09f, 0.05f)),
            Hex(0xA3192F),
            (x, y) => Mathf.Abs(Mathf.Repeat(x * 12f, 1f) - 0.5f) - 0.16f, // darker folds
            Hex(0x76101F));

        /// <summary>The icon a goal is shown with in the HUD and on the result panel.</summary>
        public static Sprite GoalIcon(Goal goal)
        {
            switch (goal.Type)
            {
                case GoalType.CollectColor: return Piece(goal.Color);
                case GoalType.ClearCardboard: return Cardboard(2);
                case GoalType.OpenCurtains: return Curtain();
                case GoalType.CutTape: return Tape(2);
                case GoalType.DropProps: return Prop();
                case GoalType.ClearGels: return Gel(PieceColor.Blue); // any colour counts: one stands for them all
                case GoalType.ClearSandbags: return Sandbag();
                default: return Art("UI/ui_goal_unlit") ?? DarkOverlay(); // the unlit stage: its own icon once drawn (next-prompts §17)
            }
        }

        /// <summary>The earned star: approved art (Resources/UI/ui_star), otherwise a five-point star with soft points.</summary>
        public static Sprite StarIcon() => Art("UI/ui_star") ?? Make("star-icon", (x, y) => Star(x, y, 5, 0.46f, 0.24f) - 0.02f, Color.white);

        /// <summary>The colour a star icon is drawn in: the art is already gold, the stand-in is white and takes the yellow.</summary>
        public static Color StarTint => Art("UI/ui_star") != null ? Color.white : ColorOf(PieceColor.Yellow);

        /// <summary>A padlock, for what is not open yet: approved art (Resources/UI/ui_lock), otherwise drawn here.</summary>
        public static Sprite LockIcon() => Art("UI/ui_lock") ?? Make("lock-icon", (x, y) => Mathf.Min(RoundRect(x, y + 0.14f, 0.3f, 0.22f, 0.07f),
            Mathf.Max(Mathf.Abs(Circle(x, y - 0.08f, 0.19f)) - 0.055f, 0.08f - y)), Color.white);

        // UI kit and board art (match3-art APPROVED.md); null when the art is not in Resources, so callers keep their
        // code-drawn fallback.
        public static Sprite UiPanel() => Art("UI/ui_panel");
        public static Sprite ButtonArt(bool red) => Art(red ? "UI/ui_button_red" : "UI/ui_button_cream");
        public static Sprite HudPlate() => Art("UI/ui_hud_plate");
        public static Sprite Ribbon() => Art("UI/ui_ribbon");

        /// <summary>
        /// Where the ribbon's flat band lies, as fractions of the image (x from the left, y from the bottom). Titles sit on
        /// this band, not on the middle of the whole image: the folded tails hang below it, so the band's middle is 4.5% of
        /// the image above the image's middle. Measured on ui_ribbon (1536×512): band rows 146–320 from the top, the folds in
        /// the outer 18% each side.
        /// </summary>
        public static readonly Rect RibbonBand = new Rect(0.18f, 0.375f, 0.64f, 0.34f);
        /// <summary>The hard levels' ribbon (next-prompts §20); null until drawn, then the red ribbon stays.</summary>
        public static Sprite RibbonHard() => Art("UI/ui_ribbon_hard");
        /// <summary>The Super Hard levels' ribbon; null until drawn, then the hard ribbon (or the red one) stands in.</summary>
        public static Sprite RibbonSuperHard() => Art("UI/ui_ribbon_superhard") ?? RibbonHard();
        public static Sprite Marquee() => Art("UI/ui_marquee");
        public static Sprite Icon(string name) => Art("UI/ui_icon_" + name);
        public static Sprite BoardFrame() => Art("Board/board_frame");
        public static Sprite CurtainLayer(CurtainLayer layer) => Art("Board/board_curtain_" + layer.ToString().ToLowerInvariant());
        public static Sprite Director(DirectorPose pose) => Art("Characters/char_director_" + pose.ToString().ToLowerInvariant());

        /// <summary>Home's tab icons (next-prompts §32): ui_tab_home and ui_tab_areas when drawn; Home falls back to the
        /// home icon, Areas to a small stack of two picture frames drawn here.</summary>
        public static Sprite TabIcon(HomeTab tab) => tab == HomeTab.Home
            ? Art("UI/ui_tab_home") ?? Icon("home") ?? Disc()
            : Art("UI/ui_tab_areas") ?? MakeLayers("tab-areas",
                ((x, y) => RoundRect(x + 0.06f, y - 0.07f, 0.3f, 0.22f, 0.06f), Hex(0xC9A66B)),
                ((x, y) => RoundRect(x - 0.06f, y + 0.07f, 0.3f, 0.22f, 0.06f), Hex(0xF2C230)),
                ((x, y) => RoundRect(x - 0.06f, y + 0.07f, 0.23f, 0.15f, 0.03f), Hex(0x3A6E8F)),
                ((x, y) => Mathf.Max(RoundRect(x - 0.06f, y + 0.07f, 0.23f, 0.15f, 0.03f), Polygon(x - 0.02f, y + 0.12f, 3, 0.16f, -Mathf.PI / 2f)), Hex(0x5B8C4A)));
        /// <summary>The Areas tab's card parts (next-prompts §32); null until drawn, then the code keeps its own shapes.</summary>
        public static Sprite AreaCardFrame() => Art("UI/ui_area_card_frame");
        public static Sprite AreaTab() => Art("UI/ui_area_tab");
        public static Sprite AreaLockedPlate() => Art("UI/ui_area_locked");

        /// <summary>What a studio task builds, as the area's prop art, or null when the area has none yet.</summary>
        public static Sprite TaskArt(StudioTask task) => task.Art == null ? null : Art("Areas/" + task.Art);


        /// <summary>The tutorial hand: approved art, otherwise a plain disc so the gesture still shows.</summary>
        public static Sprite Hand() => Art("UI/ui_hand_pointer") ?? Disc();

        public static Sprite BoosterIcon(BoosterKind kind)
        {
            switch (kind)
            {
                case BoosterKind.ClapperSnap: return Art("UI/ui_booster_clapper_snap") ?? Special(SpecialKind.Clapper, LineAxis.Horizontal);
                case BoosterKind.BoomMic: return Art("UI/ui_booster_boom_mic") ?? Special(SpecialKind.Spotlight, LineAxis.Horizontal);
                case BoosterKind.CameraDolly: return Art("UI/ui_booster_camera_dolly") ?? Special(SpecialKind.Spotlight, LineAxis.Vertical);
                default: return Art("UI/ui_booster_reshoot") ?? Special(SpecialKind.Drone, LineAxis.Horizontal);
            }
        }

        public static Sprite Coin() => Art("UI/ui_coin") ?? Make("coin", (x, y) => Circle(x, y, 0.42f), ColorOf(PieceColor.Yellow));
        public static Sprite Heart() => Art("UI/ui_heart") ?? Make("heart", (x, y) =>
            Mathf.Min(Mathf.Min(Circle(x + 0.17f, y - 0.1f, 0.2f), Circle(x - 0.17f, y - 0.1f, 0.2f)),
                Mathf.Max(Mathf.Abs(x) * 0.9f + (0.12f - y) * 0.75f - 0.33f, -0.4f - y)), Accent);
        /// <summary>The director's speech bubble (9-slice), or the panel until its art exists.</summary>
        public static Sprite Bubble() => Art("UI/ui_bubble") ?? Panel();

        /// <summary>Film tape over a cell, one or two layers; drawn here until the art exists.</summary>
        public static Sprite Tape(int layers) => Art("Board/board_tape_" + Mathf.Clamp(layers, 1, 2)) ?? Make("tape" + Mathf.Clamp(layers, 1, 2),
            (x, y) => layers >= 2 ? Mathf.Min(Mathf.Abs(x - y) * 0.7071f - 0.07f, Mathf.Abs(x + y) * 0.7071f - 0.07f) : Mathf.Abs(x - y) * 0.7071f - 0.07f,
            Ink);

        /// <summary>The lost prop (a film can): approved art, otherwise a grey disc with a red band.</summary>
        public static Sprite Prop() => Art("Pieces/piece_prop") ?? Make2("prop", (x, y) => Circle(x, y, 0.4f), Hex(0xB8B8BC),
            (x, y) => Mathf.Abs(y) - 0.08f, Hex(0xC8102E));

        /// <summary>The in-level backdrop: the cinema auditorium, the board on its screen; null until the art exists.</summary>
        public static Sprite Cinema() => Art("Backgrounds/bg_cinema");

        /// <summary>The splash at launch (bg_splash, 1024×1536: its calm band for the title plate is 28–52% down).</summary>
        public static Sprite Splash() => Art("Backgrounds/bg_splash");
        /// <summary>The empty title plate (1536×768) the game's name is written on; null until drawn.</summary>
        public static Sprite TitlePlate() => Art("UI/ui_title_plate");

        /// <summary>The film genres on the cinema screen, one per episode of five levels (Backgrounds/bg_screen_&lt;genre&gt;); the
        /// demo's three episodes show the first three.</summary>
        public static readonly string[] ScreenFilms = { "western", "space", "jungle", "noir", "pirates", "fairytale" };

        /// <summary>Levels per episode: the screen film changes after this many.</summary>
        public const int EpisodeLength = 5;

        /// <summary>
        /// The film still on the cinema screen while a level plays. Without its still the backlot stands in; null for no level (the Art Lab) or without any art.
        /// </summary>
        public static Sprite ScreenFilm(int levelIndex)
        {
            if (levelIndex < 0) return null;
            var chapter = levelIndex / EpisodeLength;
            return Art("Backgrounds/bg_screen_" + ScreenFilms[chapter % ScreenFilms.Length])
                ?? Art("Backgrounds/bg_backlot");
        }

        /// <summary>
        /// The wallpaper behind a level (the phone is the cinema screen): the genre's bg_wall_&lt;genre&gt;, the genre being
        /// the one <see cref="ScreenFilm"/> picks for the level, so it follows the episodes wherever they are defined.
        /// Without the wall, that still itself (scaled to cover); null with no art at all.
        /// </summary>
        public static Sprite Wallpaper(int levelIndex)
        {
            var still = ScreenFilm(levelIndex);
            if (still == null) return null;
            const string prefix = "bg_screen_";
            var genre = still.name.StartsWith(prefix) ? still.name.Substring(prefix.Length) : null;
            return (genre != null ? Art("Backgrounds/bg_wall_" + genre) : null) ?? still;
        }

        /// <summary>The curtain valance across the top of a level (1536×512, transparent; its swag hem ends 78% down).</summary>
        public static Sprite Valance() => Art("Backgrounds/bg_valance");
        /// <summary>The row of cinema seat backs across the bottom of a level (1536×512, transparent; the tops 34% down).</summary>
        public static Sprite Seats() => Art("Backgrounds/bg_seats");

        /// <summary>The white screen in bg_cinema, as fractions of the image (x from the left, y from the top): measured
        /// on the 1024 × 1536 art, x 38–985, y 307–1228.</summary>
        public static readonly Rect CinemaScreen = new Rect(38f / 1024f, 307f / 1536f, 948f / 1024f, 922f / 1536f);

        /// <summary>A studio area painted empty, its tasks' elements cut out as layers on the same canvas; null until they exist.</summary>
        public static Sprite AreaEmpty(StudioArea area) => AreaKey(area) == null ? null : Art($"Areas/area_{AreaKey(area)}_empty");

        public static Sprite AreaLayer(StudioArea area, StudioTask task)
        {
            var key = AreaKey(area);
            if (key == null || task.Art == null) return null;
            return Art($"Areas/area_{key}_layer_{task.Art.Substring(("area_" + key + "_").Length)}");
        }

        /// <summary>"backlot" for area_backlot_sign, "soundstage" for area_soundstage_camera; null for areas without art.</summary>
        private static string AreaKey(StudioArea area)
        {
            var art = area.Tasks.Count > 0 ? area.Tasks[0].Art : null;
            if (art == null) return null;
            var parts = art.Split('_');
            return parts.Length > 2 ? parts[1] : null;
        }

        public static Sprite DropExit() => Art("Board/board_drop_exit") ?? Make("drop-exit", (x, y) => Polygon(x, y + 0.1f, 3, 0.3f, -Mathf.PI / 2f), ColorOf(PieceColor.Yellow));

        /// <summary>A rounded check mark, for finished goals.</summary>
        public static Sprite Check() => Make("check", (x, y) =>
            Mathf.Min(Segment(x, y, -0.30f, 0.02f, -0.08f, -0.20f), Segment(x, y, -0.08f, -0.20f, 0.32f, 0.24f)) - 0.075f, Color.white);

        public static Sprite Square() => Make("square", (x, y) => RoundRect(x, y, 0.5f, 0.5f, 0f), Color.white);
        public static Sprite Disc() => Make("disc", (x, y) => Circle(x, y, 0.48f), Color.white);
        /// <summary>A stage arch: a half-round top on straight sides, softly rounded bottom corners.</summary>
        public static Sprite Arch() => Make("arch", (x, y) => Mathf.Min(Circle(x, y, 0.48f), RoundRect(x, y + 0.21f, 0.48f, 0.27f, 0.06f)), Color.white);
        /// <summary>The unlit cell. Art is opaque (a dark stage floor), so the cell view cross-fades it over the tile.</summary>
        public static Sprite DarkOverlay() => Art("Board/board_dark") ?? Make("dark", (x, y) => RoundRect(x, y, 0.47f, 0.47f, 0.04f), new Color(0.08f, 0.08f, 0.1f, 0.62f));

        public static Sprite Cardboard(int layers)
        {
            var art = Art("Board/board_cardboard_" + Mathf.Clamp(layers, 1, 3));
            if (art != null) return art;
            var key = "card" + layers;
            var inset = 0.47f - 0.07f * (3 - Mathf.Clamp(layers, 1, 3));
            return Make2(key, (x, y) => RoundRect(x, y, 0.47f, 0.47f, 0.05f), Hex(0xA87B4F),
                (x, y) => RoundRect(x, y, inset - 0.1f, inset - 0.1f, 0.03f), Hex(0xC79A68));
        }

        /// <summary>
        /// A colour gel (a lighting gel in its frame) of colour <paramref name="c"/>: approved art (Resources/Board/board_gel),
        /// drawn neutral and shown tinted with <see cref="GelTint"/>, or else a dark frame round a translucent sheet of that
        /// colour drawn here. The cell view sets the piece of that colour small on top, so the gel reads without colour.
        /// </summary>
        public static Sprite Gel(PieceColor c) => Art("Board/board_gel") ?? MakeLayers("gel-" + c,
            ((x, y) => Mathf.Max(RoundRect(x, y, 0.45f, 0.45f, 0.07f), -RoundRect(x, y, 0.34f, 0.34f, 0.03f)), Hex(0x3A3A3E)),
            ((x, y) => RoundRect(x, y, 0.34f, 0.34f, 0.03f), WithAlpha(ColorOf(c), 0.62f)),
            ((x, y) => Mathf.Max(Mathf.Abs(x + y - 0.2f) * 0.7071f - 0.035f, RoundRect(x, y, 0.34f, 0.34f, 0.03f)), new Color(1f, 1f, 1f, 0.38f))); // a sheen across the sheet

        /// <summary>The tint for <see cref="Gel"/>: the colour itself on the neutral art, none on the drawn stand-in (it has its colour).</summary>
        public static Color GelTint(PieceColor c) => Art("Board/board_gel") != null ? ColorOf(c) : Color.white;

        /// <summary>
        /// A sandbag (set ballast): approved art (Resources/Board/board_sandbag), or else a dark olive sack with a light rope
        /// tie drawn here (round, so it never reads as the square cardboard).
        /// </summary>
        public static Sprite Sandbag() => Art("Board/board_sandbag") ?? MakeLayers("sandbag",
            (SackShape, Hex(0x55603A)),
            ((x, y) => Mathf.Max(SackShape(x, y), y + 0.2f), Hex(0x47502F)), // the heavy bottom in shade
            ((x, y) => RoundRect(x, y - 0.15f, 0.16f, 0.035f, 0.03f), Hex(0xE2DCC6)));

        private static float SackShape(float x, float y) =>
            Mathf.Min(RoundRect(x, y + 0.08f, 0.38f, 0.3f, 0.2f), RoundRect(x, y - 0.24f, 0.12f, 0.1f, 0.05f));

        /// <summary>Rounded card for UI panels, nine-sliced so the corners keep their radius at any panel size.</summary>
        public static Sprite Panel()
        {
            const string key = "panel";
            if (Cache.TryGetValue(key, out var cached) && cached != null) return cached; // destroyed after a play session: make it again
            const int n = 96;
            const float radius = 28f, border = 32f;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color[n * n];
            for (var j = 0; j < n; j++)
            for (var i = 0; i < n; i++)
            {
                var d = RoundRect(i + 0.5f - n / 2f, j + 0.5f - n / 2f, n / 2f - 0.75f, n / 2f - 0.75f, radius); // in pixels
                px[j * n + i] = new Color(1f, 1f, 1f, Mathf.Clamp01(0.5f - d));
            }
            tex.SetPixels(px);
            tex.Apply();
            var sprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
                new Vector4(border, border, border, border));
            sprite.name = key;
            Cache[key] = sprite;
            return sprite;
        }

        // ---- drawing ----

        private delegate float Sdf(float x, float y); // negative inside, in units of the sprite (−0.5..0.5)

        private static Sprite Make(string key, Sdf shape, Color color) => Make2(key, shape, color, null, Color.clear);

        private static Sprite Make2(string key, Sdf outer, Color outerColor, Sdf inner, Color innerColor)
        {
            if (Cache.TryGetValue(key, out var cached) && cached != null) return cached; // destroyed after a play session: make it again
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color[Size * Size];
            var aa = 1.5f / Size;
            for (var j = 0; j < Size; j++)
            for (var i = 0; i < Size; i++)
            {
                var x = (i + 0.5f) / Size - 0.5f;
                var y = (j + 0.5f) / Size - 0.5f;
                var a = Mathf.Clamp01(0.5f - outer(x, y) / aa);
                var c = outerColor;
                if (inner != null)
                {
                    var b = Mathf.Clamp01(0.5f - inner(x, y) / aa);
                    c = Color.Lerp(outerColor, innerColor, b * innerColor.a);
                    c.a = outerColor.a;
                }
                c.a *= a;
                px[j * Size + i] = c;
            }
            tex.SetPixels(px);
            tex.Apply();
            var sprite = Sprite.Create(tex, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f), Size);
            sprite.name = key;
            Cache[key] = sprite;
            return sprite;
        }

        /// <summary>Shapes painted one over the other in order, each in its own colour; a colour's alpha lets the ones below show through.</summary>
        private static Sprite MakeLayers(string key, params (Sdf shape, Color color)[] layers)
        {
            if (Cache.TryGetValue(key, out var cached) && cached != null) return cached; // destroyed after a play session: make it again
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color[Size * Size];
            var aa = 1.5f / Size;
            for (var j = 0; j < Size; j++)
            for (var i = 0; i < Size; i++)
            {
                var x = (i + 0.5f) / Size - 0.5f;
                var y = (j + 0.5f) / Size - 0.5f;
                var c = Color.clear;
                foreach (var layer in layers)
                {
                    var a = Mathf.Clamp01(0.5f - layer.shape(x, y) / aa) * layer.color.a;
                    if (a <= 0f) continue;
                    var outA = a + c.a * (1f - a);
                    var rgb = ((Vector4)layer.color * a + (Vector4)c * c.a * (1f - a)) / outA; // "over"
                    c = new Color(rgb.x, rgb.y, rgb.z, outA);
                }
                px[j * Size + i] = c;
            }
            tex.SetPixels(px);
            tex.Apply();
            var sprite = Sprite.Create(tex, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f), Size);
            sprite.name = key;
            Cache[key] = sprite;
            return sprite;
        }

        private static Color WithAlpha(Color c, float a) => new Color(c.r, c.g, c.b, a);

        private static float Segment(float x, float y, float ax, float ay, float bx, float by)
        {
            var p = new Vector2(x - ax, y - ay);
            var d = new Vector2(bx - ax, by - ay);
            var t = Mathf.Clamp01((p.x * d.x + p.y * d.y) / d.sqrMagnitude);
            return (p - d * t).magnitude;
        }

        private static float Circle(float x, float y, float r) => Mathf.Sqrt(x * x + y * y) - r;

        private static float RoundRect(float x, float y, float hx, float hy, float r)
        {
            var qx = Mathf.Abs(x) - hx + r;
            var qy = Mathf.Abs(y) - hy + r;
            return new Vector2(Mathf.Max(qx, 0), Mathf.Max(qy, 0)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0) - r;
        }

        private static float Polygon(float x, float y, int n, float r, float rotation)
        {
            var a = Mathf.Atan2(y, x) - rotation;
            var sector = 2f * Mathf.PI / n;
            var local = Mathf.Repeat(a + sector / 2f, sector) - sector / 2f;
            var dist = Mathf.Sqrt(x * x + y * y);
            return dist * Mathf.Cos(local) - r * Mathf.Cos(sector / 2f);
        }

        private static float Star(float x, float y, int points, float outerR, float innerR)
        {
            var a = Mathf.Atan2(y, x) - Mathf.PI / 2f;
            var sector = 2f * Mathf.PI / points;
            var t = Mathf.Abs(Mathf.Repeat(a, sector) / sector - 0.5f) * 2f; // 1 at a tip, 0 between
            var radius = Mathf.Lerp(innerR, outerR, t);
            return Mathf.Sqrt(x * x + y * y) - radius;
        }

        private static float Stripes(float x, float y) => Mathf.Abs(Mathf.Repeat((x + y) * 6f, 1f) - 0.5f) - 0.25f;

        private static Color Hex(int rgb) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, 1f);
    }
}
