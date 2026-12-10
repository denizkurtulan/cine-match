using UnityEngine;
using UnityEngine.UI;

namespace Match3.Game
{
    /// <summary>
    /// Builds plain uGUI pieces in the house style: flat fills, square corners, one ink, one accent, no lines,
    /// no shadows, no gradients. Used by the scene builder and by views that make rows at runtime.
    /// </summary>
    public static class UiFactory
    {
        public static readonly Color Surface = new Color(0.898f, 0.898f, 0.875f); // one tone step below the ground
        public const int Large = 88;
        public const int Small = 40;

        private static Font font;
        /// <summary>Fredoka SemiBold (OFL, Art/Resources/Fonts): one rounded family for every label; Unity's built-in face without it.</summary>
        public static Font Font => font != null ? font
            : (font = Resources.Load<Font>("Fonts/Fredoka-SemiBold") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));

        public static RectTransform Rect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 offsetMin = default, Vector2 offsetMax = default)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
            return rt;
        }

        public static RectTransform Stretch(string name, Transform parent) => Rect(name, parent, Vector2.zero, Vector2.one);

        public static Image Fill(RectTransform rt, Color color)
        {
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            return img;
        }

        public static Text Label(string name, Transform parent, string text, int size, Color color, TextAnchor anchor = TextAnchor.MiddleLeft)
        {
            var rt = Stretch(name, parent);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = Font;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = anchor;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        public static Button Button(string name, Transform parent, string label, Color fill, Color ink, float height = 132f)
        {
            var rt = Rect(name, parent, new Vector2(0, 1), new Vector2(1, 1));
            rt.sizeDelta = new Vector2(0, height);
            var img = Fill(rt, fill);
            var b = rt.gameObject.AddComponent<Button>();
            b.transition = Selectable.Transition.None;
            b.targetGraphic = img;
            // Adding the Button already drew its state with the default colour tint: made under a group that is not
            // interactable (a panel closing and reopening in one frame), that left the disabled tint, half transparent,
            // which no later state clears once transitions are off. Undo it; our buttons show state by their fill.
            img.canvasRenderer.SetColor(Color.white);
            var le = rt.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = height;
            le.minHeight = height;
            Label("label", rt, label, Small, ink, TextAnchor.MiddleCenter);
            rt.gameObject.AddComponent<SpringPress>();
            rt.gameObject.AddComponent<ClickSound>();
            return b;
        }

        /// <summary>
        /// Grows what a button answers to, not what it shows: an invisible child at least <paramref name="size"/> units
        /// square, centred on it (presses on a child reach the button).
        /// </summary>
        public static void HitArea(Button b, float size)
        {
            var rt = (RectTransform)b.transform;
            var hit = Rect("hit", rt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            hit.sizeDelta = new Vector2(Mathf.Max(size, rt.rect.width), Mathf.Max(size, rt.rect.height));
            Fill(hit, Color.clear);
        }

        public static void SetLabel(Button b, string text) => b.GetComponentInChildren<Text>().text = text;

        public static VerticalLayoutGroup Column(RectTransform rt, float spacing)
        {
            var v = rt.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = spacing;
            v.childControlHeight = true;
            v.childControlWidth = true;
            v.childForceExpandHeight = false;
            v.childForceExpandWidth = true;
            return v;
        }
    }
}
