using UnityEngine;
using UnityEngine.UI;

namespace Match3.Game
{
    /// <summary>What a rounded card wears: decided by the card itself (Auto), a panel, the dark counter plate, or a plain rounded fill in its own colour (Flat).</summary>
    public enum CardSkin { Auto, Panel, Plate, Flat }

    /// <summary>
    /// Gives a UI card its skin at runtime. With the UI kit art: buttons wear the red pill (cinema-red fill) or the cream
    /// pill (any other fill, which tints it), other cards wear the gold-rimmed panel, plates the charcoal plate; all as
    /// 9-slices whose corners are sized to the card. Without the art, the code-drawn rounded shape in the card's colour.
    /// The scene cannot store the shapes, so the card applies them when it wakes and again when its size changes.
    /// </summary>
    [RequireComponent(typeof(Image))]
    public sealed class RoundedCard : MonoBehaviour
    {
        public CardSkin skin;

        private Image img;
        private Sprite art;
        private bool pill;

        private void Awake()
        {
            img = GetComponent<Image>();
            var fill = img.color;
            pill = skin == CardSkin.Auto && GetComponent<Button>() != null;
            if (pill)
            {
                var red = Near(fill, PlaceholderArt.Accent);
                art = PlaceholderArt.ButtonArt(red);
                if (art != null) img.color = red || Near(fill, PlaceholderArt.Ground) ? Color.white : fill;
            }
            else if (skin == CardSkin.Flat)
            {
                art = null; // the code-drawn rounded shape, tinted by the card's colour
            }
            else if (skin == CardSkin.Plate)
            {
                art = PlaceholderArt.HudPlate();
                if (art != null) img.color = Color.white;
            }
            else
            {
                art = PlaceholderArt.UiPanel();
                if (art != null) img.color = Near(fill, PlaceholderArt.Ground) ? Color.white : fill;
            }
            img.sprite = art != null ? art : PlaceholderArt.Panel();
            img.type = Image.Type.Sliced;
            Fit();
        }

        private void OnRectTransformDimensionsChange() => Fit();

        /// <summary>Sizes the 9-slice corners: half the height for a pill (round caps), a fixed radius for cards.</summary>
        private void Fit()
        {
            if (img == null || art == null || img.sprite != art) return;
            var r = ((RectTransform)transform).rect;
            var side = Mathf.Min(r.width, r.height);
            if (side <= 0f) return;
            var refPpu = img.canvas != null ? img.canvas.referencePixelsPerUnit : 100f;
            var borderUnits = art.border.x * refPpu / art.pixelsPerUnit;
            var want = pill ? side * 0.5f : skin == CardSkin.Plate ? Mathf.Min(40f, side * 0.3f) : Mathf.Min(48f, side * 0.32f);
            img.pixelsPerUnitMultiplier = borderUnits / want;
        }

        private static bool Near(Color a, Color b) =>
            Mathf.Abs(a.r - b.r) < 0.02f && Mathf.Abs(a.g - b.g) < 0.02f && Mathf.Abs(a.b - b.b) < 0.02f;
    }
}
