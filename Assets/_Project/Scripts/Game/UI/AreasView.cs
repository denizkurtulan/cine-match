using System.Collections.Generic;
using Match3.Motion;
using UnityEngine;
using UnityEngine.UI;

namespace Match3.Game
{
    public enum AreaCardState { Finished, Current, Locked }

    /// <summary>One card on the Areas tab: which studio area, and how far the player is with it.</summary>
    public readonly struct AreaCard
    {
        public readonly int Index;
        public readonly AreaCardState State;
        public AreaCard(int index, AreaCardState state) { Index = index; State = state; }
    }

    /// <summary>
    /// Home's Areas tab: the studio's areas as a column of cards, newest on top: the next area, locked; the one being
    /// built, with "Complete Area ★ N" (N, the stars its remaining tasks cost, read from Studio) that opens the build
    /// screen; then the finished ones below, each as its finished painting. Every card has an "Area N" tab and the area's
    /// name on a ribbon. An area without its painting yet never shows more than the locked card. The cards come in one
    /// after the other, each on a small "light" spring that starts when the one above is half way in.
    /// </summary>
    public sealed class AreasView : MonoBehaviour
    {
        public RectTransform list;
        public ScrollRect scroll;

        /// <summary>The card's parts, canvas units: the band above the frame (tab and ribbon), the frame's inset, the picture's height.</summary>
        public const float TopBand = 136f, Inset = 22f, PictureHeight = 560f, Gap = 64f;
        /// <summary>The ribbon's widest: a little wider than a phone's card, no wider on a tablet (its band would cover the tab).</summary>
        public const float RibbonMax = 1040f;
        public const float CardHeight = TopBand + PictureHeight + 2f * Inset;

        private readonly List<AreaCard> shown = new List<AreaCard>();
        public IReadOnlyList<AreaCard> Shown => shown;
        /// <summary>The current area's "Complete Area" button, when one is shown.</summary>
        public Button Complete { get; private set; }

        private sealed class Entry { public RectTransform body; public CanvasGroup group; public Body spring; public bool started; }
        private readonly List<Entry> entries = new List<Entry>();
        /// <summary>How far in each card is (0 … 1, a little over while it swells), top first.</summary>
        public float Arrived(int card) => card < entries.Count ? entries[card].spring.Value : 0f;

        /// <summary>The cards, top to bottom: the next locked area, the current one, then the finished ones.</summary>
        public static List<AreaCard> Cards()
        {
            var cards = new List<AreaCard>();
            var areas = Studio.Areas;
            var allBuilt = Studio.NextTask == null;
            var current = Studio.AreaIndex;
            if (allBuilt)
            {
                for (var i = areas.Count - 1; i >= 0; i--) cards.Add(new AreaCard(i, AreaCardState.Finished));
                return cards;
            }
            if (HasPainting(areas[current]))
            {
                if (current + 1 < areas.Count) cards.Add(new AreaCard(current + 1, AreaCardState.Locked));
                cards.Add(new AreaCard(current, AreaCardState.Current));
            }
            else cards.Add(new AreaCard(current, AreaCardState.Locked)); // no painting yet: it stays behind its lock
            for (var i = current - 1; i >= 0; i--) cards.Add(new AreaCard(i, AreaCardState.Finished));
            return cards;
        }

        /// <summary>The stars the area's tasks still to build cost together (0 once it is finished).</summary>
        public static int StarsToFinish(int areaIndex)
        {
            var area = Studio.Areas[areaIndex];
            var built = areaIndex < Studio.AreaIndex ? area.Tasks.Count : areaIndex > Studio.AreaIndex ? 0 : Studio.BuiltInArea;
            var n = 0;
            for (var i = built; i < area.Tasks.Count; i++) n += area.Tasks[i].Cost;
            return n;
        }

        public static bool HasPainting(StudioArea area) => PlaceholderArt.AreaEmpty(area) != null;

        /// <summary>Lays the cards out afresh from Studio and lets them come in from the top.</summary>
        public void Show(AppFlow flow)
        {
            foreach (Transform child in list) Destroy(child.gameObject);
            list.DetachChildren();
            entries.Clear();
            shown.Clear();
            Complete = null;
            shown.AddRange(Cards());
            var width = list.rect.width;
            foreach (var card in shown) Card(card, width, flow);
            if (scroll != null) scroll.verticalNormalizedPosition = 1f;
            Step(0f);
        }

        private void Update() => Step(Time.deltaTime);

        /// <summary>Each card starts when the one above it is half way in (all at once under reduced motion).</summary>
        private void Step(float dt)
        {
            for (var i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                if (!e.started && (i == 0 || entries[i - 1].spring.Value >= 0.5f))
                {
                    e.started = true;
                    if (MotionSettings.ReducedMotion) e.spring.Snap(1f);
                    e.spring.To(1f);
                }
                e.spring.Step(dt);
                var v = e.spring.Value;
                e.body.localScale = Vector3.one * Mathf.Lerp(0.9f, 1f, v);
                e.body.anchoredPosition = new Vector2(0f, -40f * (1f - v));
                e.group.alpha = Mathf.Clamp01(v);
            }
        }

        private void Card(AreaCard card, float width, AppFlow flow)
        {
            var area = Studio.Areas[card.Index];
            var root = UiFactory.Rect($"card {card.Index + 1} {card.State}", list, Vector2.zero, Vector2.zero);
            var le = root.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = le.minHeight = CardHeight;
            var body = UiFactory.Stretch("body", root);
            var group = body.gameObject.AddComponent<CanvasGroup>();
            entries.Add(new Entry { body = body, group = group, spring = new Body(FeelPresets.CardIn, 0f) });

            // The frame and the picture in it.
            var frame = UiFactory.Rect("frame", body, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(0f, -TopBand));
            UiFactory.Fill(frame, PlaceholderArt.Ground).raycastTarget = false;
            frame.gameObject.AddComponent<RoundedCard>();
            var picture = UiFactory.Rect("picture", frame, Vector2.zero, Vector2.one, new Vector2(Inset, Inset), new Vector2(-Inset, -Inset));
            UiFactory.Fill(picture, PlaceholderArt.Ink).raycastTarget = false;
            picture.gameObject.AddComponent<RectMask2D>();
            var size = new Vector2(width - 2f * Inset, PictureHeight);
            var built = card.State == AreaCardState.Finished ? area.Tasks.Count : card.State == AreaCardState.Current ? Studio.BuiltInArea : 0;
            Painting(picture, area, built, size, card.State == AreaCardState.Locked);
            if (card.State == AreaCardState.Locked) Lock(picture);
            Rim(frame);

            // The "Area N" tab, then the ribbon with the name over the frame's top edge.
            Tab(body, card.Index + 1);
            Ribbon(body, area.Name, width);

            if (card.State == AreaCardState.Current) Complete = CompleteButton(picture, size.x, StarsToFinish(card.Index), flow);
        }

        /// <summary>
        /// The area's painting, covering the picture: the empty painting with the layers of what is built on top (all on
        /// one canvas, so they line up), framed around the area's scenery. Dimmed for a locked area.
        /// </summary>
        private static void Painting(RectTransform picture, StudioArea area, int built, Vector2 size, bool locked)
        {
            var empty = PlaceholderArt.AreaEmpty(area);
            if (empty == null) return; // the dark plate stays
            var p = empty.rect.size;
            var scale = Mathf.Max(size.x / p.x, size.y / p.y);
            var focus = area.Horizon > 0f ? area.Horizon + 60f : p.y * 0.5f; // a row from the top, painting pixels
            var y = Mathf.Clamp((focus - p.y * 0.5f) * scale, -(p.y * scale - size.y) * 0.5f, (p.y * scale - size.y) * 0.5f);
            var tint = locked ? new Color(0.28f, 0.28f, 0.3f, 1f) : Color.white;
            void Layer(string name, Sprite sprite)
            {
                var rt = UiFactory.Rect(name, picture, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
                rt.sizeDelta = sprite.rect.size * scale;
                rt.anchoredPosition = new Vector2(0f, y);
                var img = rt.gameObject.AddComponent<Image>();
                img.sprite = sprite;
                img.color = tint;
                img.raycastTarget = false;
            }
            Layer("painting", empty);
            for (var i = 0; i < built && i < area.Tasks.Count; i++)
            {
                var layer = PlaceholderArt.AreaLayer(area, area.Tasks[i]);
                if (layer != null) Layer(area.Tasks[i].Art, layer);
            }
        }

        /// <summary>
        /// The card frame's art (ui_area_card_frame, a 9-slice with an open window) laid over the picture's edge, its
        /// corners <see cref="RimCorner"/> units; without it the cream card's own rounded edge is the frame.
        /// </summary>
        private static void Rim(RectTransform frame)
        {
            var art = PlaceholderArt.AreaCardFrame();
            if (art == null) return;
            var rim = UiFactory.Stretch("rim", frame);
            var img = rim.gameObject.AddComponent<Image>();
            img.sprite = art;
            img.type = Image.Type.Sliced;
            img.raycastTarget = false;
            img.pixelsPerUnitMultiplier = art.border.x / art.pixelsPerUnit * 100f / RimCorner; // canvas reference: 100 px a unit
        }

        /// <summary>The card frame art's corner size, canvas units.</summary>
        public const float RimCorner = 44f;

        /// <summary>The locked plate over a locked picture: its own art (a barred studio door) cropped to cover it, otherwise
        /// a padlock on a dimmed disc.</summary>
        private static void Lock(RectTransform picture)
        {
            var plate = PlaceholderArt.AreaLockedPlate();
            if (plate != null)
            {
                var full = UiFactory.Rect("locked", picture, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
                var fit = full.gameObject.AddComponent<AspectRatioFitter>();
                fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                fit.aspectRatio = plate.rect.width / plate.rect.height;
                var img = full.gameObject.AddComponent<Image>();
                img.sprite = plate;
                img.raycastTarget = false;
                return;
            }
            var disc = UiFactory.Rect("lock disc", picture, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            disc.sizeDelta = new Vector2(240f, 240f);
            var d = disc.gameObject.AddComponent<Image>();
            d.sprite = PlaceholderArt.Disc();
            d.color = new Color(0f, 0f, 0f, 0.45f);
            d.raycastTarget = false;
            var icon = UiFactory.Rect("lock", disc, new Vector2(0.18f, 0.18f), new Vector2(0.82f, 0.82f));
            var i = icon.gameObject.AddComponent<Image>();
            i.sprite = PlaceholderArt.LockIcon();
            i.preserveAspect = true;
            i.raycastTarget = false;
        }

        private static void Tab(RectTransform body, int number)
        {
            var tab = UiFactory.Rect("area tab", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));
            tab.pivot = new Vector2(0.5f, 1f);
            tab.sizeDelta = new Vector2(300f, 84f);
            tab.anchoredPosition = Vector2.zero;
            var art = PlaceholderArt.AreaTab();
            var img = UiFactory.Fill(tab, art != null ? Color.white : PlaceholderArt.Ground);
            img.raycastTarget = false;
            if (art != null) img.sprite = art;
            else tab.gameObject.AddComponent<RoundedCard>().skin = CardSkin.Flat;
            var label = UiFactory.Label("label", tab, $"Area {number}", 42, PlaceholderArt.Ink, TextAnchor.MiddleCenter);
            label.rectTransform.offsetMax = new Vector2(0f, -4f);
            label.rectTransform.offsetMin = new Vector2(0f, 22f); // above the ribbon's top edge, which tucks under it
        }

        /// <summary>The red ribbon across the frame's top edge, the area's name centred on its flat band.</summary>
        private static void Ribbon(RectTransform body, string name, float width)
        {
            var art = PlaceholderArt.Ribbon();
            var band = PlaceholderArt.RibbonBand;
            var ribbonWidth = Mathf.Min(width + 40f, RibbonMax);
            var rt = UiFactory.Rect("ribbon", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));
            Text title;
            if (art != null)
            {
                var h = ribbonWidth * art.rect.height / art.rect.width;
                rt.sizeDelta = new Vector2(ribbonWidth, h);
                rt.pivot = new Vector2(0.5f, band.center.y); // the band's middle on the frame's top edge
                rt.anchoredPosition = new Vector2(0f, -TopBand);
                var img = rt.gameObject.AddComponent<Image>();
                img.sprite = art;
                img.raycastTarget = false;
                title = UiFactory.Label("name", rt, name, 72, Color.white, TextAnchor.MiddleCenter);
                var trt = title.rectTransform;
                trt.anchorMin = new Vector2(band.xMin, band.yMin);
                trt.anchorMax = new Vector2(band.xMax, band.yMax);
                trt.offsetMin = trt.offsetMax = Vector2.zero;
            }
            else
            {
                rt.sizeDelta = new Vector2(width - 80f, 108f);
                rt.anchoredPosition = new Vector2(0f, -TopBand + 54f);
                UiFactory.Fill(rt, PlaceholderArt.Accent).raycastTarget = false;
                rt.gameObject.AddComponent<RoundedCard>().skin = CardSkin.Flat;
                title = UiFactory.Label("name", rt, name, 72, Color.white, TextAnchor.MiddleCenter);
            }
            title.resizeTextForBestFit = true;
            title.resizeTextMaxSize = 72;
            title.resizeTextMinSize = 28;
            title.verticalOverflow = VerticalWrapMode.Truncate;
        }

        /// <summary>"Complete Area ★ N" across the picture's foot: the red action, to the build screen.</summary>
        private static Button CompleteButton(RectTransform picture, float pictureWidth, int stars, AppFlow flow)
        {
            var b = UiFactory.Button("complete", picture, "Complete Area", PlaceholderArt.Accent, Color.white, 128f);
            b.gameObject.AddComponent<RoundedCard>();
            var rt = (RectTransform)b.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.sizeDelta = new Vector2(Mathf.Min(680f, pictureWidth - 80f), 128f);
            rt.anchoredPosition = new Vector2(0f, 36f);
            var label = b.GetComponentInChildren<Text>();
            label.fontSize = 50;
            label.rectTransform.offsetMin = new Vector2(44f, 0f);
            label.rectTransform.offsetMax = new Vector2(-190f, 0f);
            var star = UiFactory.Rect("star", rt, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f)).gameObject.AddComponent<Image>();
            star.rectTransform.sizeDelta = new Vector2(72f, 72f);
            star.rectTransform.anchoredPosition = new Vector2(-140f, 0f);
            star.sprite = PlaceholderArt.StarIcon();
            star.color = PlaceholderArt.StarTint;
            star.preserveAspect = true;
            star.raycastTarget = false;
            var count = UiFactory.Label("stars", rt, stars.ToString(), 50, Color.white, TextAnchor.MiddleCenter);
            count.rectTransform.anchorMin = new Vector2(1f, 0f);
            count.rectTransform.anchorMax = new Vector2(1f, 1f);
            count.rectTransform.offsetMin = new Vector2(-96f, 0f);
            count.rectTransform.offsetMax = new Vector2(-24f, 0f);
            if (flow != null) b.onClick.AddListener(flow.ShowStudio);
            return b;
        }
    }
}
