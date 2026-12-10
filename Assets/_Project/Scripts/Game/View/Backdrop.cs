using Match3.Motion;
using UnityEngine;

namespace Match3.Game
{
    /// <summary>
    /// The scene behind the board: one image scaled to cover the whole view, cropped rather than letterboxed. In a level
    /// it is the stage (the phone is the cinema screen): a curtain valance hangs from the top with its swag hem just under
    /// the top bar (its plain velvet stretched as far as that takes, the hem and fringe at their size), a row of seat backs
    /// stands on the bottom, both fitted to the width, and the genre's wallpaper fills the opening between them, so its
    /// scenery bands (the top and bottom fifths) show just under the hem and just over the seats. All under the board.
    /// When a level opens the valance and seats settle in from the edges on the "solid" spring.
    /// </summary>
    public sealed class Backdrop : MonoBehaviour
    {
        private SpriteRenderer sr;
        private Vector2 center, view;
        private float share; // slid sideways, as a share of what the cover fit crops off each side (-1 … 1)
        private SpriteRenderer screen; // a flat cover over the cinema screen: dark while a level plays
        private Body dim;              // 0: the house lights up (the art's pale screen), 1: lights down
        private Sprite film, filmCut;  // the film still on the screen, and it cut to the screen's shape
        private SpriteRenderer valance, seats; // the stage in a level: curtain on top, seat backs at the bottom
        private bool stage;
        private Body settle;           // how far the valance and seats still are from their place, as a share of their height

        /// <summary>Over the wallpaper (−100), under the cinema cover (−99 is the screen) and the board's tray (−2).</summary>
        public const int StageOrder = -98;
        /// <summary>How far the valance and seats start out of place when a level opens, as a share of their height.</summary>
        public const float SettleFrom = 0.35f;
        /// <summary>
        /// Measured on bg_valance (1536×512), rows from the top as shares of its height: the plain velvet ends at 240 (it may
        /// stretch above that), the curtain is solid down to 286, and the lowest of the fringe ends at 403 (the hem).
        /// </summary>
        public const float ValancePlain = 240f / 512f, ValanceSolid = 286f / 512f, ValanceHem = 403f / 512f;
        /// <summary>Measured on bg_seats (1536×512): the seat backs' tops start at row 177, the row is solid from 221 down.</summary>
        public const float SeatsTop = 177f / 512f, SeatsSolid = 221f / 512f;
        private float swagsAt = float.NaN; // where the swags should begin (world y), under the top bar; NaN: width-fit from the top
        private Sprite valanceSliced;    // the valance as a vertical 9-slice for this width (its plain velvet stretches)
        private float slicedFor;

        /// <summary>The screen with the house lights down: a deep wine, so the cream tiles and the walnut board read on it.</summary>
        public static readonly Color HouseDark = new Color(0.17f, 0.114f, 0.122f);
        /// <summary>How much of the still's own light is kept: the board stays the brightest thing on the screen.</summary>
        public const float FilmShade = 0.72f;
        /// <summary>The film still on the screen now, or null for the plain dark screen.</summary>
        public Sprite Film => film;
        public Sprite ScreenSprite => screen != null ? screen.sprite : null;
        /// <summary>How dark the cinema screen is now (0 … 1).</summary>
        public float Dark => dim != null ? dim.Value : 0f;
        public bool ScreenShown => screen != null && screen.enabled;
        public Bounds ScreenBounds => screen.bounds;
        public SpriteRenderer ValanceRenderer => valance;
        public SpriteRenderer SeatsRenderer => seats;
        public SpriteRenderer WallRenderer => sr;
        /// <summary>Whether the stage (valance and seats) is up: in a level.</summary>
        public bool Stage => stage;
        /// <summary>How far the valance and seats are from their place now, as a share of their height (0 settled).</summary>
        public float SettleNow => settle != null ? settle.Value : 0f;

        /// <summary>A strip's height (valance and seats are 1536×512, fitted to the view's width), world units.</summary>
        private float Strip => view.x / 3f;
        private float ViewTop => center.y + view.y * 0.5f;
        private float ViewBottom => center.y - view.y * 0.5f;
        /// <summary>The valance's hem (the fringe's lowest point) when settled, world y.</summary>
        public float HemY => float.IsNaN(swagsAt) ? ViewTop - ValanceHem * Strip : swagsAt - (ValanceHem - ValanceSolid) * Strip;
        /// <summary>The seat backs' tops when settled, world y.</summary>
        public float SeatTopY => ViewBottom + (1f - SeatsTop) * Strip;
        /// <summary>The opening the wallpaper fills: from where the valance is solid down to where the seats are, world y.</summary>
        public float OpeningTop => HemY + (ValanceHem - ValanceSolid) * Strip;
        public float OpeningBottom => ViewBottom + (1f - SeatsSolid) * Strip;

        /// <summary>
        /// Hangs the valance so its swags begin at <paramref name="y"/> (world): just under the level's top bar, so the whole
        /// drape and fringe show below it (the user, 2026-12-10: the bar hid them). The plain velvet stretches above.
        /// </summary>
        public void HangValanceAt(float y)
        {
            swagsAt = y;
            if (stage && view.x > 0f) Fit(center, view);
        }

        public static float CoverScale(Vector2 sprite, Vector2 view) => Mathf.Max(view.x / sprite.x, view.y / sprite.y);

        public static Backdrop Create(Transform parent)
        {
            var go = new GameObject("backdrop");
            go.transform.SetParent(parent, false);
            var b = go.AddComponent<Backdrop>();
            b.sr = go.AddComponent<SpriteRenderer>();
            b.sr.sprite = PlaceholderArt.Backdrop();
            b.sr.sortingOrder = -100; // behind the board panel (-1) and everything on it
            b.screen = new GameObject("screen").AddComponent<SpriteRenderer>();
            b.screen.transform.SetParent(go.transform.parent, false);
            b.screen.sprite = PlaceholderArt.Square();
            b.screen.sortingOrder = -99; // over the image, under the board
            b.screen.enabled = false;
            b.dim = new Body(FeelPresets.HouseLights, 0f);
            b.valance = StagePart("valance", go.transform.parent);
            b.seats = StagePart("seats", go.transform.parent);
            b.settle = new Body(FeelPresets.Panel, 0f);
            return b;
        }

        private static SpriteRenderer StagePart(string name, Transform parent)
        {
            var r = new GameObject(name).AddComponent<SpriteRenderer>();
            r.transform.SetParent(parent, false);
            r.sortingOrder = StageOrder;
            r.enabled = false;
            return r;
        }

        /// <summary>The image shown now.</summary>
        public Sprite Current => sr != null ? sr.sprite : null;

        /// <summary>A part of the image, given as fractions of it (x from the left, y from the top), in world units as fitted.</summary>
        public Rect WorldRect(Rect part)
        {
            var size = (Vector2)sr.sprite.bounds.size * transform.localScale.x;
            var min = (Vector2)transform.position - size * 0.5f;
            return new Rect(min.x + part.xMin * size.x, min.y + (1f - part.yMax) * size.y, part.width * size.x, part.height * size.y);
        }

        /// <summary>
        /// Shows another image (a studio area, a level's wallpaper); null brings back the game's backdrop. With
        /// <paramref name="withStage"/> (a level) the valance and seats come up too and settle in from the edges.
        /// </summary>
        public void Use(Sprite sprite, bool withStage = false)
        {
            stage = withStage;
            if (stage)
            {
                settle.Snap(MotionSettings.ReducedMotion ? 0f : SettleFrom);
                settle.To(0f);
            }
            var next = sprite != null ? sprite : PlaceholderArt.Backdrop();
            if (next != sr.sprite)
            {
                share = 0f; // a new image starts centred; the same one keeps its slide
                dim.Snap(0f); // and with the house lights up
            }
            sr.sprite = next;
        }

        /// <summary>Slides the image sideways by a share of what the cover fit crops off each side (the studio's pan).</summary>
        public void Pan(float slide)
        {
            share = Mathf.Clamp(slide, -1f, 1f);
            Place();
        }

        /// <summary>Centers the image on the view and scales it until it covers the view on both axes (world units).</summary>
        public void Fit(Vector2 viewCenter, Vector2 viewSize)
        {
            center = viewCenter;
            view = viewSize;
            sr.enabled = sr.sprite != null; // without art the camera's ground colour shows, as before
            PlaceStage();
            if (!sr.enabled) return;
            Place();
        }

        private void Place()
        {
            if (sr == null || sr.sprite == null || view.x <= 0f) return;
            if (stage)
            {
                // The wallpaper fills the opening between the valance and the seats (as wide as the view at least), so
                // its scenery bands line up with the edges of the opening; its top and bottom may crop under them.
                var wall = (Vector2)sr.sprite.bounds.size;
                var open = Mathf.Max(0.01f, OpeningTop - OpeningBottom);
                var fit = Mathf.Max(open / wall.y, view.x / wall.x);
                transform.position = new Vector3(center.x, (OpeningTop + OpeningBottom) * 0.5f, 0f);
                transform.localScale = Vector3.one * fit;
                screen.enabled = false;
                return;
            }
            var k = CoverScale(sr.sprite.bounds.size, view);
            var crop = Mathf.Max(0f, (sr.sprite.bounds.size.x * k - view.x) * 0.5f);
            transform.position = new Vector3(center.x + share * crop, center.y, 0f);
            transform.localScale = Vector3.one * k;
            // The cover sits on the cinema's screen, one art pixel wider each way so no pale edge shows round it.
            screen.enabled = sr.sprite == PlaceholderArt.Cinema();
            if (!screen.enabled) return;
            var px = new Vector2(1f / 1024f, 1f / 1536f);
            var s = PlaceholderArt.CinemaScreen;
            var r = WorldRect(Rect.MinMaxRect(s.xMin - px.x, s.yMin - px.y, s.xMax + px.x, s.yMax + px.y));
            if (film != null && filmCut == null) filmCut = Cut(film, r.width / r.height);
            screen.sprite = filmCut != null ? filmCut : PlaceholderArt.Square();
            var size = screen.sprite.bounds.size;
            screen.transform.position = new Vector3(r.center.x, r.center.y, 0f);
            screen.transform.localScale = new Vector3(r.width / size.x, r.height / size.y, 1f);
            Paint();
        }

        /// <summary>
        /// The house lights go down (a level starts), on the "calm" spring, and the film plays on the screen: a still
        /// cut to the screen's shape, or the plain dark screen without one. Another film starts from the lights up.
        /// </summary>
        public void LightsDown(Sprite still = null)
        {
            if (still != film)
            {
                film = still;
                filmCut = null;
                dim.Snap(0f);
                Place();
            }
            dim.To(1f);
        }

        /// <summary>The middle of a still, cut to an aspect (width / height).</summary>
        private static Sprite Cut(Sprite s, float aspect)
        {
            var r = s.rect;
            float w = r.width, h = r.height;
            if (w / h > aspect) w = h * aspect;
            else h = w / aspect;
            var cut = new Rect(r.x + (r.width - w) * 0.5f, r.y + (r.height - h) * 0.5f, w, h);
            return Sprite.Create(s.texture, cut, new Vector2(0.5f, 0.5f), w);
        }

        /// <summary>The valance hangs from the view's top edge and the seats stand on its bottom edge, each as wide as the view.</summary>
        private void PlaceStage()
        {
            HangValance(stage ? PlaceholderArt.Valance() : null);
            Hang(seats, stage ? PlaceholderArt.Seats() : null, -1f);
        }

        /// <summary>
        /// The valance as wide as the view, its hem at <see cref="HemY"/>: drawn as a vertical 9-slice whose bottom border is
        /// the swags and fringe (kept at their size) and whose plain velvet stretches up to the view's top edge.
        /// </summary>
        private void HangValance(Sprite art)
        {
            if (valance == null) return;
            valance.enabled = art != null && view.x > 0f;
            if (!valance.enabled) return;
            var ppu = art.rect.width / view.x;
            if (valanceSliced == null || !Mathf.Approximately(slicedFor, ppu) || valanceSliced.texture != art.texture)
            {
                var border = art.rect.height * (1f - ValancePlain);
                valanceSliced = Sprite.Create(art.texture, art.rect, new Vector2(0.5f, 0f), ppu, 0, SpriteMeshType.FullRect,
                    new Vector4(0f, border, 0f, 0f));
                valanceSliced.name = art.name + " sliced";
                slicedFor = ppu;
            }
            var strip = Strip;
            var bottom = HemY - (1f - ValanceHem) * strip;
            var height = Mathf.Max(strip, ViewTop - bottom);
            var off = settle != null ? settle.Value * strip : 0f; // still up past the top by this much
            valance.sprite = valanceSliced;
            valance.drawMode = SpriteDrawMode.Sliced;
            valance.size = new Vector2(view.x, height);
            valance.transform.localScale = Vector3.one;
            valance.transform.position = new Vector3(center.x, bottom + off, 0f);
        }

        private void Hang(SpriteRenderer part, Sprite sprite, float edge)
        {
            if (part == null) return;
            part.sprite = sprite;
            part.enabled = sprite != null && view.x > 0f;
            if (!part.enabled) return;
            var size = (Vector2)sprite.bounds.size;
            var k = view.x / size.x;
            var h = size.y * k;
            var off = settle != null ? settle.Value * h : 0f; // still out past the edge by this much
            part.transform.localScale = Vector3.one * k;
            part.transform.position = new Vector3(center.x, center.y + edge * (view.y * 0.5f - h * 0.5f + off), 0f);
        }

        private void Update()
        {
            if (dim == null) return;
            dim.Step(Time.deltaTime);
            Paint();
            if (!stage || settle == null) return;
            settle.Step(Time.deltaTime);
            PlaceStage();
        }

        private void Paint()
        {
            if (screen == null) return;
            var a = Mathf.Clamp01(dim.Value);
            screen.color = filmCut != null ? new Color(FilmShade, FilmShade, FilmShade, a) : new Color(HouseDark.r, HouseDark.g, HouseDark.b, a);
        }
    }
}
