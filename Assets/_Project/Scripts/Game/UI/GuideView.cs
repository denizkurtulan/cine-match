using UnityEngine;
using UnityEngine.UI;

namespace Match3.Game
{
    /// <summary>
    /// The director's tip during a guided level, as a speech bubble from his monitor: it hangs under the monitor with its
    /// tail pointing up at him, in the gap between the bar and the board, and he looks up at the player as it appears
    /// (GameController.Guide). When that gap is too small for it, the bubble spans the strip under the board instead. It
    /// never covers a tile or the hint hand. There is no full-body figure during a level.
    /// </summary>
    public sealed class GuideView : MonoBehaviour
    {
        public SpringPanel panel;
        public Text text;
        /// <summary>The bubble's art, apart from the text so it can turn its tail up without turning the words.</summary>
        public RectTransform back;

        /// <summary>Where the bubble stands under the board, from the bottom of the safe area (canvas units).</summary>
        public const float BubbleBottom = 170f, Gap = 16f;
        /// <summary>How much lower it stands when the power bar under the board is off (GameController.PowersOn).</summary>
        public const float NoBarDrop = 130f;
        public const float BubbleMax = 200f, BubbleMin = 140f;
        /// <summary>
        /// How the bubble art is sliced: its 1024 px art would shrink its corners, and the tail with them, to a few canvas
        /// units; at a quarter of its pixels per unit the corners are ≈59 units and the tail reads. The tail's tip then sits
        /// ≈35 units in from the bubble's left edge (90 px into the art's 150 px corner).
        /// </summary>
        public const float Slice = 0.25f, TailInset = 35f;
        /// <summary>From the monitor: the widest the bubble gets.</summary>
        public const float FromMonitorWidth = 620f;

        /// <summary>The bubble hangs from the monitor (true) or spans the strip under the board.</summary>
        public bool FromMonitor { get; private set; }
        /// <summary>The monitor stands on the right of the bar: the bubble grows leftwards, its tail at its top right.</summary>
        public bool Mirrored { get; private set; }

        public bool IsOpen => panel != null && panel.IsOpen;

        public void Show(string tip) => Show(tip, float.NegativeInfinity, float.PositiveInfinity, null);

        /// <param name="boardTopScreenY">The board's upper edge in screen pixels.</param>
        /// <param name="boardBottomScreenY">The board's lower edge in screen pixels.</param>
        /// <param name="monitor">The director's monitor in the bar, which the bubble speaks from.</param>
        /// <summary>Longer tips than this are set on two lines.</summary>
        public const int OneLine = 28;

        /// <summary>A tip on two lines of about the same length (broken at the space nearest the middle), never one long
        /// line with a word or two left over.</summary>
        public static string Balanced(string tip)
        {
            if (string.IsNullOrEmpty(tip) || tip.Length <= OneLine || tip.Contains("\n")) return tip;
            var best = -1;
            for (var i = 0; i < tip.Length; i++)
                if (tip[i] == ' ' && (best < 0 || Mathf.Abs(i - tip.Length / 2f) < Mathf.Abs(best - tip.Length / 2f))) best = i;
            return best < 0 ? tip : tip.Substring(0, best) + "\n" + tip.Substring(best + 1);
        }

        public void Show(string tip, float boardTopScreenY, float boardBottomScreenY, RectTransform monitor)
        {
            text.text = Balanced(tip); // a long tip as two even lines, never a word left over
            Fit(boardTopScreenY, boardBottomScreenY, monitor);
            panel.Open();
        }

        /// <summary>Places the bubble for this layout (again after a new one).</summary>
        public void Fit(float boardTopScreenY, float boardBottomScreenY, RectTransform monitor)
        {
            if (back != null && back.TryGetComponent<Image>(out var art)) art.pixelsPerUnitMultiplier = Slice;
            var safe = (RectTransform)transform;
            var canvas = GetComponentInParent<Canvas>();
            var cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            float Local(float screenY) => !float.IsInfinity(screenY)
                && RectTransformUtility.ScreenPointToLocalPointInRectangle(safe, new Vector2(0f, screenY), cam, out var p) ? p.y : screenY;
            var box = panel.content;

            if (monitor != null && monitor.gameObject.activeInHierarchy)
            {
                var corners = new Vector3[4];
                monitor.GetWorldCorners(corners);
                var under = safe.InverseTransformPoint(corners[0]);      // the monitor's lower left, in the safe area
                var middle = safe.InverseTransformPoint((corners[0] + corners[3]) * 0.5f).x;
                var top = under.y - Gap;
                var room = top - Local(boardTopScreenY) - Gap;
                if (room >= BubbleMin)
                {
                    FromMonitor = true;
                    Mirrored = middle > safe.rect.center.x;
                    box.anchorMin = box.anchorMax = new Vector2(0f, 0f);
                    if (Mirrored)
                    {
                        // The monitor on the right: it grows leftwards out of its tail, under the monitor.
                        box.pivot = new Vector2(1f, 1f);
                        var right = middle + TailInset;
                        var room2 = right - (safe.rect.xMin + safe.rect.width * 0.04f);
                        box.sizeDelta = new Vector2(Mathf.Min(FromMonitorWidth, room2), Mathf.Min(room, BubbleMax));
                        box.anchoredPosition = new Vector2(right - safe.rect.xMin, top - safe.rect.yMin);
                        if (back != null) back.localScale = new Vector3(-1f, -1f, 1f); // tail up, at the top right
                        return;
                    }
                    box.pivot = new Vector2(0f, 1f); // it grows out of its tail, under the monitor
                    var left = middle - TailInset;
                    var width = Mathf.Min(FromMonitorWidth, safe.rect.xMax - safe.rect.width * 0.04f - left);
                    box.sizeDelta = new Vector2(width, Mathf.Min(room, BubbleMax));
                    box.anchoredPosition = new Vector2(left - safe.rect.xMin, top - safe.rect.yMin);
                    if (back != null) back.localScale = new Vector3(1f, -1f, 1f); // tail up, at the top left
                    return;
                }
            }

            FromMonitor = false;
            Mirrored = false;
            var below = Local(boardBottomScreenY) - safe.rect.yMin - Gap;
            var drop = GameController.PowersOn ? 0f : NoBarDrop;
            box.anchorMin = new Vector2(0.04f, 0f);
            box.anchorMax = new Vector2(0.96f, 0f);
            box.pivot = new Vector2(0.5f, 0f);
            box.anchoredPosition = new Vector2(0f, BubbleBottom - drop);
            box.sizeDelta = new Vector2(0f, Mathf.Clamp(below - (BubbleBottom - drop), BubbleMin, BubbleMax));
            if (back != null) back.localScale = Vector3.one;
        }

        public void Hide()
        {
            if (panel != null && panel.IsOpen) panel.Close();
        }
    }
}
