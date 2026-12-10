using Match3.Motion;
using UnityEngine;
using UnityEngine.UI;

namespace Match3.Game
{
    /// <summary>
    /// The studio: the area itself fills the screen (StudioScene places each built task's prop on the backdrop) and a
    /// compact card at the bottom shows the area, its progress and the next task with Build. A built prop drops in on
    /// the "playful" spring. Finishing an area plays a fanfare and the card offers the next one. The card's bar fills to
    /// the area's share built (the "smooth" spring), the task row shows the prop it builds, and Build sends a star from
    /// the star count down into the row (the "light" collect spring) as the prop goes up.
    /// </summary>
    public sealed class StudioView : MonoBehaviour
    {
        public SpringPanel panel;
        public Text areaTitle;
        public Text areaProgress;
        public Text stars;
        public RectTransform list;
        public Button home;
        public StudioScene scene;
        /// <summary>The area's progress bar: the fill's right edge is the share of its tasks built.</summary>
        public RectTransform progressFill;
        /// <summary>Where a spent star leaves from (the star count).</summary>
        public RectTransform starChip;
        /// <summary>The build card (area, progress, the next task with Build).</summary>
        public RectTransform card;
        /// <summary>The director, full body, standing in the area on the home screen (hidden on the build screen).</summary>
        public Image director;
        /// <summary>Where the director's feet stand on the home screen: just over the Play row (canvas units from the safe area's bottom).</summary>
        public const float DirectorOnHome = HomeView.PlayTop + 12f;
        /// <summary>How tall a person is in the area painting, in metres, and how many painting pixels a metre is for every
        /// pixel below the horizon (measured on the Backlot and the Sound Stage, which share one camera).</summary>
        public const float PersonHeight = 1.8f, MetrePerRowBelowHorizon = 0.625f;
        /// <summary>The director's art (1024×1536): his head's top at row 136, his feet at row 1445, from x 217 to 858.</summary>
        private const float ArtHeadRow = 136f, ArtFeetRow = 1445f, ArtLeft = 217f, ArtW = 1024f, ArtH = 1536f;
        /// <summary>How far in from the safe area's left edge his figure starts, canvas units: at the frame's edge.</summary>
        public const float DirectorInset = 12f;

        private Body bar;
        private Body Bar => bar ?? (bar = new Body(FeelPresets.Tally, 0f));
        /// <summary>The bar's target share (0…1).</summary>
        public float ProgressShare => Bar.Target;

        private sealed class Flyer { public RectTransform rt; public Body x, y; public RectTransform to; }
        private readonly System.Collections.Generic.List<Flyer> flyers = new System.Collections.Generic.List<Flyer>();
        public int StarsFlying => flyers.Count;

        private AppFlow flow;
        private RectTransform ownStars;
        private StudioArea placedArea; // where the director was stood, and for which screen size
        private Vector3 placedFor;  // the scene's size and the safe area's bottom he was stood for

        private Vector3 PlacementKey()
        {
            var sceneSize = ((RectTransform)scene.transform).rect.size;
            var parent = (RectTransform)director.rectTransform.parent;
            return new Vector3(sceneSize.x, sceneSize.y, parent.anchorMin.y * 10000f + parent.offsetMin.y);
        }

        public bool IsOpen => panel != null && panel.IsOpen;

        public void Show(AppFlow appFlow) => Show(appFlow, null);

        /// <summary>
        /// The studio as the home screen's picture: the area and what is built, the director standing in it, but no build
        /// card, no way home and no star count of its own (home has Build, its top bar has the stars). Without
        /// <paramref name="homeStars"/> it is the build screen: the card, the star count and the way back home.
        /// </summary>
        public void Show(AppFlow appFlow, RectTransform homeStars)
        {
            var onHome = homeStars != null;
            if (home != null) home.gameObject.SetActive(!onHome);
            if (stars != null) stars.transform.parent.gameObject.SetActive(!onHome);
            if (ownStars == null) ownStars = starChip;
            starChip = onHome ? homeStars : ownStars;
            if (card != null) card.gameObject.SetActive(!onHome);
            if (director != null)
            {
                // At home he stands in the area just above the Play row, watching over it; the build screen is the card's.
                if (onHome)
                {
                    ResultPanel.ShowDirector(director, DirectorPose.Idle);
                    PlaceDirector(Studio.CurrentArea);
                }
                else director.gameObject.SetActive(false);
            }
            flow = appFlow;
            home.onClick.RemoveAllListeners();
            home.onClick.AddListener(flow.ShowHome);
            if (scene != null) scene.Panned = share => flow.controller.PanBackdrop(share);
            Refresh(-1);
            panel.Open();
            Sfx.Play(SoundId.PanelOpen);
        }

        /// <summary>
        /// The director on home: as tall as a 1.8 m person of the area painting is on its floor row (the painting's
        /// perspective, fitted to the screen as the painting is), standing in the bottom left corner in front of it, his
        /// figure at the frame's edge and his feet just over the Play row, so he never touches Play or the tab bar.
        /// Without a measured painting he keeps his art's own size there.
        /// </summary>
        private void PlaceDirector(StudioArea area)
        {
            placedArea = area;
            placedFor = scene != null ? PlacementKey() : Vector3.zero;
            var rt = director.rectTransform;
            var painting = PlaceholderArt.AreaEmpty(area);
            if (painting != null && area.Horizon > 0f && scene != null)
            {
                var view = ((RectTransform)scene.transform).rect.size;
                var fit = Backdrop.CoverScale(painting.rect.size, view);
                var person = PersonHeight * MetrePerRowBelowHorizon * (area.StandRow - area.Horizon) * fit;
                var h = person * ArtH / (ArtFeetRow - ArtHeadRow);
                rt.sizeDelta = new Vector2(h * ArtW / ArtH, h);
            }
            var width = rt.sizeDelta.x;
            var height = rt.sizeDelta.y;
            // Pivot at the rect's bottom left: the feet are (1536 − 1445) / 1536 of its height above its bottom.
            rt.anchoredPosition = new Vector2(DirectorInset - width * ArtLeft / ArtW, DirectorOnHome - height * (ArtH - ArtFeetRow) / ArtH);
        }

        public void Hide()
        {
            if (panel != null) panel.Close();
        }

        private void Clear()
        {
            foreach (Transform child in list) Destroy(child.gameObject);
            list.DetachChildren();
        }

        private void Update()
        {
            // A new screen size (rotation, split screen, a late safe area) moves the painting's floor: stand him again.
            if (placedArea != null && director != null && director.gameObject.activeInHierarchy && scene != null
                && PlacementKey() != placedFor)
                PlaceDirector(placedArea);
            Bar.Step(Time.deltaTime);
            if (progressFill != null) progressFill.anchorMax = new Vector2(Mathf.Clamp01(Bar.Value), 1f);
            for (var i = flyers.Count - 1; i >= 0; i--)
            {
                var f = flyers[i];
                f.x.Step(Time.deltaTime);
                f.y.Step(Time.deltaTime);
                if (f.rt == null || f.to == null)
                {
                    if (f.rt != null) Destroy(f.rt.gameObject);
                    flyers.RemoveAt(i);
                    continue;
                }
                var parent = (RectTransform)f.rt.parent;
                var target = (Vector2)parent.InverseTransformPoint(f.to.TransformPoint(f.to.rect.center));
                f.x.To(target.x); // the row may move while the star is on its way
                f.y.To(target.y);
                var at = new Vector2(f.x.Value, f.y.Value);
                f.rt.anchoredPosition = at;
                if (Vector2.Distance(at, target) > 24f) continue;
                Destroy(f.rt.gameObject);
                flyers.RemoveAt(i);
            }
        }

        /// <summary>A spent star flies from the star count into the card (none under reduced motion).</summary>
        private void SendStar()
        {
            if (MotionSettings.ReducedMotion || starChip == null || panel == null || panel.content == null) return;
            var parent = panel.content;
            var from = (Vector2)parent.InverseTransformPoint(starChip.TransformPoint(starChip.rect.center));
            var rt = UiFactory.Rect("star", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            rt.sizeDelta = new Vector2(84f, 84f);
            rt.anchoredPosition = from;
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = PlaceholderArt.StarIcon();
            img.color = PlaceholderArt.StarTint;
            img.preserveAspect = true;
            img.raycastTarget = false;
            var f = new Flyer { rt = rt, x = new Body(FeelPresets.Collect, from.x), y = new Body(FeelPresets.Collect, from.y), to = list };
            f.y.Kick(500f); // tossed up off the count first, then pulled down into the card
            flyers.Add(f);
        }

        private RectTransform Row()
        {
            var row = UiFactory.Rect("task", list, Vector2.zero, Vector2.zero);
            UiFactory.Fill(row, PlaceholderArt.Ground);
            row.gameObject.AddComponent<RoundedCard>();
            var le = row.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = 132;
            le.minHeight = 132;
            return row;
        }

        private void Refresh(int justBuilt)
        {
            var area = Studio.CurrentArea;
            var built = Studio.BuiltInArea;
            Header(area, built);
            if (flow != null) flow.controller.ShowBackdrop(PlaceholderArt.AreaEmpty(area));
            if (scene != null) scene.Show(area, built, justBuilt);
            Clear();
            if (built >= area.Tasks.Count)
            {
                var done = Row();
                UiFactory.Label("name", done, "All done here. More of the studio is coming soon.", UiFactory.Small, PlaceholderArt.Ink, TextAnchor.MiddleCenter);
                return;
            }
            var task = area.Tasks[built];
            var row = Row();
            // The prop this task builds, as a small picture at the row's left (when its art exists).
            var art = PlaceholderArt.TaskArt(task);
            var left = 32f;
            if (art != null)
            {
                var thumb = UiFactory.Rect("prop", row, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f));
                thumb.pivot = new Vector2(0f, 0.5f);
                thumb.sizeDelta = new Vector2(112f, 112f);
                thumb.anchoredPosition = new Vector2(16f, 0f);
                var img = thumb.gameObject.AddComponent<Image>();
                img.sprite = art;
                img.preserveAspect = true;
                img.raycastTarget = false;
                left = 140f;
            }
            var name = (RectTransform)UiFactory.Label("name", row, task.Name, UiFactory.Small, PlaceholderArt.Ink, TextAnchor.MiddleLeft).transform;
            name.offsetMin = new Vector2(left, 0);
            name.offsetMax = new Vector2(-270, 0);
            var can = Studio.CanBuild;
            var b = UiFactory.Button("build", row, $"Build  {task.Cost}", can ? PlaceholderArt.Accent : UiFactory.Surface, can ? Color.white : PlaceholderArt.Ink, 96f);
            b.gameObject.AddComponent<RoundedCard>();
            var brt = (RectTransform)b.transform;
            brt.anchorMin = brt.anchorMax = new Vector2(1f, 0.5f);
            brt.pivot = new Vector2(1f, 0.5f);
            brt.sizeDelta = new Vector2(240, 96);
            brt.anchoredPosition = new Vector2(-18, 0);
            var star = UiFactory.Rect("star", brt, new Vector2(0.72f, 0.2f), new Vector2(0.92f, 0.8f)).gameObject.AddComponent<Image>();
            star.sprite = PlaceholderArt.StarIcon();
            star.color = PlaceholderArt.StarTint;
            star.preserveAspect = true;
            star.raycastTarget = false;
            ((RectTransform)b.GetComponentInChildren<Text>().transform).offsetMax = new Vector2(-60, 0);
            b.interactable = can;
            var index = built;
            b.onClick.AddListener(() => BuildNext(index));
        }

        private void Header(StudioArea area, int built)
        {
            areaTitle.text = area.Name;
            areaProgress.text = $"{built}/{area.Tasks.Count} tasks";
            stars.text = Studio.Stars.ToString();
            Bar.To(area.Tasks.Count > 0 ? (float)built / area.Tasks.Count : 0f);
        }

        private void BuildNext(int index)
        {
            var areaBefore = Studio.AreaIndex;
            if (!Studio.Build()) return;
            SendStar();
            Sfx.Play(SoundId.Build);
            Sfx.Play(SoundId.PropPlace);
            if (Studio.AreaIndex == areaBefore)
            {
                Refresh(index);
                return;
            }
            // The last task of an area: show it finished, with a fanfare, and offer the next area.
            var finished = Studio.Areas[areaBefore];
            Header(finished, finished.Tasks.Count);
            if (scene != null) scene.Show(finished, finished.Tasks.Count, index);
            Sfx.Play(SoundId.AreaComplete);
            DirectorCut.Main.Raise(DirectorEvent.AreaBuilt);
            Clear();
            var row = Row();
            var label = (RectTransform)UiFactory.Label("name", row, $"{finished.Name} complete!", UiFactory.Small, PlaceholderArt.Ink, TextAnchor.MiddleLeft).transform;
            label.offsetMin = new Vector2(32, 0);
            var next = UiFactory.Button("next area", row, "Next area", PlaceholderArt.Accent, Color.white, 96f);
            next.gameObject.AddComponent<RoundedCard>();
            var nrt = (RectTransform)next.transform;
            nrt.anchorMin = nrt.anchorMax = new Vector2(1f, 0.5f);
            nrt.pivot = new Vector2(1f, 0.5f);
            nrt.sizeDelta = new Vector2(260, 96);
            nrt.anchoredPosition = new Vector2(-18, 0);
            next.onClick.AddListener(() => Refresh(-1));
        }
    }
}
