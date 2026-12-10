using System;
using UnityEngine;

namespace Match3.Game
{
    /// <summary>
    /// The board as one tray: the playable cells side by side in two very close cream tones, one outline that follows the
    /// board's real shape (gaps, notches, holes and one-cell spurs included) and one walnut rim around it.
    ///
    /// The shape comes from a box filter over the cell grid, computed exactly (each filled cell adds the area it shares
    /// with a box around the point). Where the box is half covered is the outline: straight edges stay on the cell
    /// borders, outer corners round off and inner corners fill in softly, with no special cases. The rim is the same
    /// filter with a wider box and a lower threshold, which moves the edge out by <see cref="RimWidth"/> on straight runs
    /// and rounds its corners more. Coordinates are in cells, the grid's lower left corner at (0, 0).
    /// </summary>
    public static class BoardTray
    {
        /// <summary>Half the tray's box, in cells: how soft its corners are.</summary>
        public const float Round = 0.24f;
        /// <summary>The rim's thickness outside the tray on straight edges, in cells.</summary>
        public const float RimWidth = 0.16f;
        /// <summary>Half the rim's box, in cells: its corners are rounder than the tray's.</summary>
        public const float RimRound = 0.42f;
        /// <summary>The coverage where the rim's edge lies, so that it runs <see cref="RimWidth"/> outside a straight edge.</summary>
        public static readonly float RimThreshold = 0.5f * (1f - RimWidth / RimRound);

        /// <summary>The two cell tones, close enough that the pieces stay the most legible thing on the board.</summary>
        public static readonly Color Light = new Color(0.877f, 0.859f, 0.820f);
        public static readonly Color Dark = new Color(0.826f, 0.797f, 0.744f);
        /// <summary>The rim: walnut, like the board frame's wood.</summary>
        public static readonly Color Rim = new Color(0.36f, 0.24f, 0.16f);

        /// <summary>The share of a box of half size <paramref name="b"/> around (x, y) that filled cells cover (0 … 1).</summary>
        public static float Coverage(Func<int, int, bool> filled, float x, float y, float b)
        {
            var area = 0f;
            for (var cx = Mathf.FloorToInt(x - b); cx <= Mathf.FloorToInt(x + b); cx++)
            {
                var ox = Mathf.Min(cx + 1, x + b) - Mathf.Max(cx, x - b);
                if (ox <= 0f) continue;
                for (var cy = Mathf.FloorToInt(y - b); cy <= Mathf.FloorToInt(y + b); cy++)
                {
                    if (!filled(cx, cy)) continue;
                    var oy = Mathf.Min(cy + 1, y + b) - Mathf.Max(cy, y - b);
                    if (oy > 0f) area += ox * oy;
                }
            }
            return area / (4f * b * b);
        }

        /// <summary>Whether a point lies on the tray (its cells, rounded and filleted).</summary>
        public static bool OnTray(Func<int, int, bool> filled, float x, float y) => Coverage(filled, x, y, Round) >= 0.5f;

        /// <summary>Whether a point lies on the tray or its rim.</summary>
        public static bool OnRim(Func<int, int, bool> filled, float x, float y) => Coverage(filled, x, y, RimRound) >= RimThreshold;

        /// <summary>How far past the grid the picture reaches on every side, in cells (the rim's box with a little air).</summary>
        public const float Margin = RimRound + 0.1f;

        /// <summary>
        /// Paints the tray for a <paramref name="width"/> × <paramref name="height"/> grid at <paramref name="pixelsPerCell"/>,
        /// with <see cref="Margin"/> cells round it. Edges are antialiased over about one pixel.
        /// </summary>
        public static Texture2D Bake(int width, int height, Func<int, int, bool> filled, int pixelsPerCell)
        {
            bool Inside(int cx, int cy) => cx >= 0 && cy >= 0 && cx < width && cy < height && filled(cx, cy);
            var w = Mathf.CeilToInt((width + 2f * Margin) * pixelsPerCell);
            var h = Mathf.CeilToInt((height + 2f * Margin) * pixelsPerCell);
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = "board tray" };
            var px = new Color32[w * h];
            var step = 1f / pixelsPerCell;
            // The coverage changes by 1 / (2b) per cell across a straight edge: this turns it into about one pixel of blend.
            var trayRamp = 2f * Round * pixelsPerCell;
            var rimRamp = 2f * RimRound * pixelsPerCell;
            for (var j = 0; j < h; j++)
            {
                var y = (j + 0.5f) * step - Margin;
                for (var i = 0; i < w; i++)
                {
                    var x = (i + 0.5f) * step - Margin;
                    var rimA = Mathf.Clamp01((Coverage(Inside, x, y, RimRound) - RimThreshold) * rimRamp + 0.5f);
                    if (rimA <= 0f)
                    {
                        px[j * w + i] = new Color32(0, 0, 0, 0);
                        continue;
                    }
                    var trayA = Mathf.Clamp01((Coverage(Inside, x, y, Round) - 0.5f) * trayRamp + 0.5f);
                    var tone = ((Mathf.FloorToInt(x) + Mathf.FloorToInt(y)) & 1) == 0 ? Dark : Light;
                    var a = trayA + rimA * (1f - trayA);
                    var c = (tone * trayA + Rim * rimA * (1f - trayA)) / Mathf.Max(a, 1e-4f);
                    c.a = a;
                    px[j * w + i] = c;
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }
    }
}
