using Match3.Core;
using Match3.Motion;
using UnityEngine;

namespace Match3.Game
{
    public sealed class CellView : MonoBehaviour
    {
        private SpriteRenderer cardboard, dark, curtain, tape;
        private Body tapeScale;
        private int tapeLayers;
        private SpriteRenderer drapeLeft, drapeRight, valance; // the curtain in three parts, when that art is there
        private Body curtainOpen;
        private Body darkAlpha;
        private Body cardboardScale;
        private int layers;
        private SpriteRenderer gel, gelIcon, sandbag;
        private Body gelScale, sandbagScale;

        public void Init(float cellSize, int cardboardLayers, bool isDark, bool hasCurtain = false, int tapeLayerCount = 0,
            PieceColor? gelColor = null, bool hasSandbag = false)
        {
            // No tile of its own: the cell sits on the board's one tray (BoardTray), only its overlays are drawn here.
            cardboard = Child("cardboard", 2);
            dark = Child("dark", 1);
            dark.sprite = PlaceholderArt.DarkOverlay();
            transform.localScale = Vector3.one * cellSize;
            darkAlpha = new Body(FeelPresets.Clear, isDark ? 1f : 0f);
            cardboardScale = new Body(FeelPresets.Pop, 1f);
            layers = cardboardLayers;
            curtain = Child("curtain", 4); // in front of the piece (pieces draw at 3)
            curtain.sprite = PlaceholderArt.Curtain();
            var left = PlaceholderArt.CurtainLayer(CurtainLayer.Left);
            var right = PlaceholderArt.CurtainLayer(CurtainLayer.Right);
            var top = PlaceholderArt.CurtainLayer(CurtainLayer.Valance);
            if (left != null && right != null && top != null)
            {
                // The three parts stack into the whole curtain; the single sprite stays as a hidden stand-in.
                curtain.sprite = null;
                drapeLeft = Child("drape left", 4);
                drapeLeft.sprite = left;
                drapeRight = Child("drape right", 4);
                drapeRight.sprite = right;
                valance = Child("valance", 5);
                valance.sprite = top;
            }
            curtainOpen = new Body(FeelPresets.Clear, hasCurtain ? 0f : 1f);
            tape = Child("tape", 4); // over the piece, like the curtain
            tapeScale = new Body(FeelPresets.Pop, 1f);
            tapeLayers = tapeLayerCount;
            RefreshTape();
            RefreshCardboard();
            gel = Child("gel", 2);
            if (gelColor.HasValue)
            {
                gel.sprite = PlaceholderArt.Gel(gelColor.Value);
                gel.color = PlaceholderArt.GelTint(gelColor.Value);
                // The piece of the gel's colour, small on the sheet: the gel reads without colour too.
                gelIcon = new GameObject("gel icon").AddComponent<SpriteRenderer>();
                gelIcon.transform.SetParent(gel.transform, false);
                gelIcon.transform.localScale = Vector3.one * 0.42f;
                gelIcon.sortingOrder = 3;
                gelIcon.sprite = PlaceholderArt.Piece(gelColor.Value);
            }
            gelScale = new Body(FeelPresets.Clear, gelColor.HasValue ? 1f : 0f);
            sandbag = Child("sandbag", 2);
            if (hasSandbag) sandbag.sprite = PlaceholderArt.Sandbag();
            sandbagScale = new Body(FeelPresets.Clear, hasSandbag ? 1f : 0f);
            Apply();
        }

        public bool Settled => darkAlpha.Settled && cardboardScale.Settled && curtainOpen.Settled && tapeScale.Settled
            && gelScale.Settled && sandbagScale.Settled;

        /// <summary>The gel breaks: it shrinks away on the "crisp" spring, without overshoot, as a cleared piece leaves.</summary>
        public void BreakGel() => gelScale.To(0f);

        /// <summary>The sandbag breaks: it shrinks away on the "crisp" spring, like the gel.</summary>
        public void BreakSandbag() => sandbagScale.To(0f);

        public int TapeShown => tape != null && tape.enabled ? tapeLayers : 0;

        /// <summary>A layer of tape is cut: the rest gives a playful hop, or the tape is gone.</summary>
        public void SetTape(int remaining)
        {
            tapeLayers = remaining;
            RefreshTape();
            tapeScale.Snap(remaining > 0 ? 0.86f : 1f);
            tapeScale.To(1f, FeelPresets.Pop);
        }

        private void RefreshTape()
        {
            tape.enabled = tapeLayers > 0;
            if (tapeLayers > 0) tape.sprite = PlaceholderArt.Tape(tapeLayers);
        }

        public bool CurtainShown => drapeLeft != null ? drapeLeft.enabled : curtain != null && curtain.enabled;

        /// <summary>How far the drapes have moved apart, in cell widths (0 closed).</summary>
        public float CurtainSpread => drapeLeft != null
            ? drapeRight.transform.localPosition.x - drapeLeft.transform.localPosition.x
            : curtain.transform.localScale.x - 1f;

        /// <summary>
        /// The drapes part on the "crisp" spring: the two drapes slide out to the sides and the valance lifts, all fading,
        /// then the piece is in play. (Single-sprite stand-in: it widens and fades.)
        /// </summary>
        public void OpenCurtain() => curtainOpen.To(1f);

        public void SetDark(bool on) => darkAlpha.To(on ? 1f : 0f);

        public void SetCardboard(int remaining)
        {
            layers = remaining;
            RefreshCardboard();
            cardboardScale.Snap(remaining > 0 ? 0.86f : 1f);
            cardboardScale.To(1f, FeelPresets.Pop);
        }

        private void RefreshCardboard()
        {
            cardboard.enabled = layers > 0;
            if (layers > 0) cardboard.sprite = PlaceholderArt.Cardboard(layers);
        }

        private SpriteRenderer Child(string childName, int order)
        {
            var go = new GameObject(childName);
            go.transform.SetParent(transform, false);
            var r = go.AddComponent<SpriteRenderer>();
            r.sortingOrder = order;
            return r;
        }

        private void Update()
        {
            darkAlpha.Step(Time.deltaTime);
            cardboardScale.Step(Time.deltaTime);
            curtainOpen.Step(Time.deltaTime);
            tapeScale.Step(Time.deltaTime);
            gelScale.Step(Time.deltaTime);
            sandbagScale.Step(Time.deltaTime);
            Apply();
        }

        private void Apply()
        {
            dark.color = new Color(1f, 1f, 1f, Mathf.Clamp01(darkAlpha.Value));
            dark.enabled = darkAlpha.Value > 0.01f;
            cardboard.transform.localScale = Vector3.one * Mathf.Max(cardboardScale.Value, 0f);
            tape.transform.localScale = Vector3.one * Mathf.Max(tapeScale.Value, 0f);
            gel.enabled = gel.sprite != null && gelScale.Value > 0.01f;
            gel.transform.localScale = Vector3.one * Mathf.Max(gelScale.Value, 0f);
            if (gelIcon != null) gelIcon.enabled = gel.enabled;
            sandbag.enabled = sandbag.sprite != null && sandbagScale.Value > 0.01f;
            sandbag.transform.localScale = Vector3.one * Mathf.Max(sandbagScale.Value, 0f);
            var open = Mathf.Clamp01(curtainOpen.Value);
            var shown = open < 0.98f;
            var fade = new Color(1f, 1f, 1f, 1f - open);
            if (drapeLeft != null)
            {
                curtain.enabled = false;
                drapeLeft.enabled = drapeRight.enabled = valance.enabled = shown;
                drapeLeft.transform.localPosition = new Vector3(-0.5f * open, 0f, 0f);
                drapeRight.transform.localPosition = new Vector3(0.5f * open, 0f, 0f);
                valance.transform.localPosition = new Vector3(0f, 0.35f * open, 0f);
                drapeLeft.color = drapeRight.color = valance.color = fade;
                return;
            }
            curtain.enabled = shown;
            curtain.transform.localScale = new Vector3(1f + 0.6f * open, 1f, 1f);
            curtain.color = fade;
        }
    }
}
