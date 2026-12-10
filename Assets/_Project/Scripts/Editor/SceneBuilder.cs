using Match3.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem.UI;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Match3.EditorTools
{
    /// <summary>Builds Assets/_Project/Scenes/Main.unity from code, so the scene is reviewable and reproducible. Rebuilding overwrites it.</summary>
    public static class SceneBuilder
    {
        public const string ScenePath = "Assets/_Project/Scenes/Main.unity";
        public const string CatalogPath = "Assets/_Project/Levels/LevelCatalog.asset";

        private const string PlayRequested = "Match3.PlayRequested";

        /// <summary>Opens Main.unity and enters Play Mode (also usable from the command line with -executeMethod).</summary>
        [MenuItem("Match3/Play")]
        public static void OpenAndPlay()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(ScenePath);
            GameViewSize.SetPortrait();
            // A freshly started editor often recompiles and reloads its domain right after this, which drops any pending
            // delayCall. The request is kept in SessionState (it survives the reload) and picked up again after it.
            SessionState.SetBool(PlayRequested, true);
            EnterPlayWhenReady();
        }

        [InitializeOnLoadMethod]
        private static void EnterPlayWhenReady()
        {
            if (!SessionState.GetBool(PlayRequested, false)) return;
            // Wait until the editor has finished starting up and loading the scene before entering Play Mode.
            EditorApplication.delayCall += () => EditorApplication.delayCall += () =>
            {
                if (!SessionState.GetBool(PlayRequested, false) || EditorApplication.isPlayingOrWillChangePlaymode) return;
                if (EditorApplication.isCompiling || EditorApplication.isUpdating)
                {
                    EnterPlayWhenReady(); // still busy: ask again on a later editor tick
                    return;
                }
                SessionState.SetBool(PlayRequested, false);
                EditorApplication.EnterPlaymode();
            };
        }

        [MenuItem("Match3/Build Main Scene")]
        public static void BuildMainScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            camGo.AddComponent<AudioListener>();
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = PlaceholderArt.Ground;
            camGo.transform.position = new Vector3(5.4f, 11.7f, -10f);
            cam.orthographicSize = 11.7f;

            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<InputSystemUIInputModule>();

            var root = new GameObject("Game");
            var boardView = new GameObject("Board").AddComponent<BoardView>();
            boardView.transform.SetParent(root.transform, false);
            var input = new GameObject("Input").AddComponent<BoardInput>();
            input.transform.SetParent(root.transform, false);
            var controller = root.AddComponent<GameController>();
            controller.boardView = boardView;
            controller.input = input;
            controller.cam = cam;

            var flow = new GameObject("App").AddComponent<AppFlow>();
            flow.controller = controller;
            flow.catalog = AssetDatabase.LoadAssetAtPath<LevelCatalog>(CatalogPath);

            UiBuilder.Build(flow, controller);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            Debug.Log("Match3: Main scene built at " + ScenePath);
        }
    }

    /// <summary>Builds the UI canvas: HUD in the safe area, level list, result panel.</summary>
    internal static class UiBuilder
    {
        public static void Build(AppFlow flow, GameController controller)
        {
            var canvasGo = new GameObject("Canvas", typeof(RectTransform));
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 2340);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();
            var root = canvasGo.transform;

            controller.hud = BuildHud(root, flow);
            controller.machine = BuildMachine(root);
            controller.boosters = BuildBoosterBar(root);
            controller.guide = BuildGuide(root);
            controller.boardView.notice = BuildNotice(root);
            flow.levelSelect = BuildLevelSelect(root);
            flow.studio = BuildStudio(root); // first: the studio area is drawn under home's buttons
            flow.home = BuildHome(root);
            flow.home.studioView = flow.studio;
            flow.levelStart = BuildLevelStart(root);
            flow.newOnSet = BuildNewOnSet(root);
            flow.result = BuildResult(root);
            flow.menu = BuildSettings(root, inLevel: true);
            flow.leave = BuildLeave(root);
            flow.splash = BuildSplash(root); // last: over everything at launch
        }

        /// <summary>
        /// The splash: bg_splash covering the screen (cropped at the sides on tall phones, as the art allows for) and the
        /// title plate in the art's calm band (28–52% down, the middle 70% wide), "Cine Match" written on it.
        /// </summary>
        private static SplashView BuildSplash(Transform root)
        {
            var screen = UiFactory.Stretch("Splash", root);
            UiFactory.Fill(screen, PlaceholderArt.Ink); // behind the art while it covers
            var group = screen.gameObject.AddComponent<CanvasGroup>();
            var view = screen.gameObject.AddComponent<SplashView>();
            view.group = group;
            var art = UiFactory.Rect("art", screen, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            var cover = art.gameObject.AddComponent<AspectRatioFitter>();
            cover.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            cover.aspectRatio = 1024f / 1536f;
            var image = art.gameObject.AddComponent<Image>();
            image.sprite = PlaceholderArt.Splash();
            image.raycastTarget = false;
            var plate = UiFactory.Rect("title plate", art, new Vector2(0.15f, 0.48f), new Vector2(0.85f, 0.72f));
            var plateImage = plate.gameObject.AddComponent<Image>();
            plateImage.sprite = PlaceholderArt.TitlePlate();
            plateImage.preserveAspect = true;
            plateImage.raycastTarget = false;
            plateImage.enabled = plateImage.sprite != null;
            // The name on the plate's cream window (the middle of the 2:1 plate; preserveAspect centres it in this band).
            var name = UiFactory.Label("name", plate, SplashView.GameName, 150, PlaceholderArt.Ink, TextAnchor.MiddleCenter);
            name.rectTransform.anchorMin = new Vector2(0.16f, 0.30f);
            name.rectTransform.anchorMax = new Vector2(0.84f, 0.70f);
            name.resizeTextForBestFit = true;
            name.resizeTextMinSize = 40;
            name.resizeTextMaxSize = 120; // one line on the window: two at this size would not fit its height
            name.verticalOverflow = VerticalWrapMode.Truncate;
            view.plate = plate;
            view.title = name;
            screen.gameObject.SetActive(false);
            return view;
        }

        /// <summary>
        /// The four in-level boosters under the board, two either side of the popcorn machine (closed up around the
        /// middle when a level has no machine). Each carries its count, or its coin price when empty, on a corner badge.
        /// </summary>
        private static BoosterBarView BuildBoosterBar(Transform root)
        {
            var safe = UiFactory.Stretch("BoosterArea", root);
            safe.gameObject.AddComponent<SafeAreaFitter>();
            var view = safe.gameObject.AddComponent<BoosterBarView>();
            for (var i = 0; i < 4; i++)
            {
                var b = UiFactory.Button($"booster {i + 1}", safe, "", PlaceholderArt.Ground, PlaceholderArt.Ink, 124f);
                b.gameObject.AddComponent<RoundedCard>();
                var rt = (RectTransform)b.transform;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
                rt.pivot = new Vector2(0.5f, 0f);
                rt.sizeDelta = new Vector2(124, 124);
                rt.anchoredPosition = new Vector2(BoosterBarView.WithMachine[i], 18);
                Object.DestroyImmediate(rt.Find("label").gameObject);
                var icon = UiFactory.Rect("icon", rt, new Vector2(0.14f, 0.14f), new Vector2(0.86f, 0.86f)).gameObject.AddComponent<Image>();
                icon.raycastTarget = false;
                var count = CountBadge(rt, out var coin);
                view.buttons[i] = b;
                view.cards[i] = b.GetComponent<Image>();
                view.icons[i] = icon;
                view.counts[i] = count;
                view.coins[i] = coin;
            }
            // While a booster waits for its tile: a cream pill above the bar says so (the Reshoot never waits).
            var hint = UiFactory.Rect("hint", safe, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f));
            hint.pivot = new Vector2(0.5f, 0f);
            hint.sizeDelta = new Vector2(440, 72);
            hint.anchoredPosition = new Vector2(0, 160);
            UiFactory.Fill(hint, PlaceholderArt.Ground).raycastTarget = false;
            hint.gameObject.AddComponent<RoundedCard>().skin = CardSkin.Flat;
            UiFactory.Label("text", hint, "Tap a tile to use it", UiFactory.Small, PlaceholderArt.Ink, TextAnchor.MiddleCenter);
            hint.gameObject.SetActive(false);
            view.hint = hint.gameObject;
            safe.gameObject.SetActive(false);
            return view;
        }

        /// <summary>A charcoal badge on a button's top right corner that hugs its content: a count, or a coin and a price.</summary>
        private static Text CountBadge(RectTransform button, out Image coin)
        {
            var badge = UiFactory.Rect("badge", button, new Vector2(1f, 1f), new Vector2(1f, 1f));
            badge.pivot = new Vector2(0.7f, 0.7f);
            badge.anchoredPosition = new Vector2(-10, -10);
            UiFactory.Fill(badge, PlaceholderArt.Ink).raycastTarget = false;
            badge.gameObject.AddComponent<RoundedCard>().skin = CardSkin.Flat;
            var h = badge.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.padding = new RectOffset(14, 14, 4, 4);
            h.spacing = 4;
            h.childAlignment = TextAnchor.MiddleCenter;
            h.childControlWidth = true;
            h.childControlHeight = true;
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = false;
            var hug = badge.gameObject.AddComponent<ContentSizeFitter>();
            hug.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            hug.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            coin = UiFactory.Rect("coin", badge, Vector2.zero, Vector2.zero).gameObject.AddComponent<Image>();
            coin.sprite = PlaceholderArt.Coin();
            coin.preserveAspect = true;
            coin.raycastTarget = false;
            var coinSize = coin.gameObject.AddComponent<LayoutElement>();
            coinSize.preferredWidth = coinSize.preferredHeight = 34;
            coin.gameObject.SetActive(false);
            var count = UiFactory.Label("count", badge, "3", 36, PlaceholderArt.Ground, TextAnchor.MiddleCenter);
            count.horizontalOverflow = HorizontalWrapMode.Overflow;
            var countSize = count.gameObject.AddComponent<LayoutElement>();
            countSize.minWidth = 24;
            countSize.preferredHeight = 44;
            return count;
        }

        /// <summary>The director's tip on guided levels: a speech bubble from his monitor, or under the board (GuideView places it).</summary>
        private static GuideView BuildGuide(Transform root)
        {
            var safe = UiFactory.Stretch("Guide", root);
            safe.gameObject.AddComponent<SafeAreaFitter>();
            var box = UiFactory.Rect("bubble", safe, new Vector2(0.04f, 0f), new Vector2(0.84f, 0f)); // clear of the way home in the corner
            box.pivot = new Vector2(0.5f, 0f);
            box.sizeDelta = new Vector2(0, GuideView.BubbleMax);
            box.anchoredPosition = new Vector2(0, GuideView.BubbleBottom);
            box.gameObject.AddComponent<CanvasGroup>();
            // The bubble's art on its own layer, behind the text, so GuideView can turn its tail up at the monitor.
            var back = UiFactory.Stretch("back", box);
            var bubble = back.gameObject.AddComponent<Image>();
            bubble.sprite = PlaceholderArt.Bubble();
            bubble.type = Image.Type.Sliced;
            bubble.raycastTarget = false;
            var panel = box.gameObject.AddComponent<SpringPanel>();
            panel.content = box;
            var view = safe.gameObject.AddComponent<GuideView>();
            view.panel = panel;
            view.back = back;
            view.text = UiFactory.Label("tip", box, "", UiFactory.Small, PlaceholderArt.Ink, TextAnchor.MiddleCenter);
            ((RectTransform)view.text.transform).offsetMin = new Vector2(48, 24);
            ((RectTransform)view.text.transform).offsetMax = new Vector2(-48, -24);
            box.gameObject.SetActive(false); // SpringPanel.Open brings it in
            return view;
        }

        /// <summary>
        /// The "New on set" card: dim screen, "New on set" on the red ribbon like the other cards, the new thing's name,
        /// icon and one line, Got it. No full-body director: during a level he is only on his monitor.
        /// </summary>
        private static NewOnSetView BuildNewOnSet(Transform root)
        {
            const float height = 900f;
            var screen = UiFactory.Stretch("NewOnSet", root);
            UiFactory.Fill(screen, new Color(PlaceholderArt.Ink.r, PlaceholderArt.Ink.g, PlaceholderArt.Ink.b, 0.6f));
            screen.gameObject.AddComponent<CanvasGroup>();
            var panel = screen.gameObject.AddComponent<SpringPanel>();
            var card = UiFactory.Rect("card", screen, new Vector2(0.08f, 0.5f), new Vector2(0.92f, 0.5f));
            card.sizeDelta = new Vector2(0, height);
            UiFactory.Fill(card, PlaceholderArt.Ground);
            card.gameObject.AddComponent<RoundedCard>();
            panel.content = card;
            var view = screen.gameObject.AddComponent<NewOnSetView>();
            view.panel = panel;
            RibbonTitle(card).text = "New on set";
            view.title = UiFactory.Label("title", card, "", UiFactory.Large, PlaceholderArt.Ink, TextAnchor.UpperCenter);
            view.title.rectTransform.offsetMax = new Vector2(0, -176);
            var icon = UiFactory.Rect("icon", card, new Vector2(0.5f, 0.52f), new Vector2(0.5f, 0.52f));
            icon.sizeDelta = new Vector2(220, 220);
            view.icon = icon.gameObject.AddComponent<Image>();
            view.icon.raycastTarget = false;
            icon.gameObject.AddComponent<SpringPulse>();
            view.body = UiFactory.Label("body", card, "", UiFactory.Small, PlaceholderArt.Ink, TextAnchor.UpperCenter);
            view.body.rectTransform.anchorMax = new Vector2(1f, 0.36f);
            view.body.rectTransform.offsetMin = new Vector2(56, 0);
            view.body.rectTransform.offsetMax = new Vector2(-56, 0);
            view.gotIt = UiFactory.Button("got it", card, "Got it", PlaceholderArt.Accent, Color.white);
            view.gotIt.gameObject.AddComponent<RoundedCard>();
            var g = (RectTransform)view.gotIt.transform;
            g.anchorMin = new Vector2(0, 0);
            g.anchorMax = new Vector2(1, 0);
            g.pivot = new Vector2(0.5f, 0f);
            g.offsetMin = new Vector2(56, 48);
            g.offsetMax = new Vector2(-56, 0);
            g.sizeDelta = new Vector2(g.sizeDelta.x, 132);
            screen.gameObject.SetActive(false);
            return view;
        }

        /// <summary>"Leave this take?" before quitting a level from the top bar: it costs a life. Keep playing is the red action.</summary>
        private static LeaveView BuildLeave(Transform root)
        {
            var screen = UiFactory.Stretch("Leave", root);
            UiFactory.Fill(screen, new Color(PlaceholderArt.Ink.r, PlaceholderArt.Ink.g, PlaceholderArt.Ink.b, 0.6f));
            screen.gameObject.AddComponent<CanvasGroup>();
            var panel = screen.gameObject.AddComponent<SpringPanel>();
            var card = UiFactory.Rect("card", screen, new Vector2(0.08f, 0.5f), new Vector2(0.92f, 0.5f));
            card.sizeDelta = new Vector2(0, 640);
            UiFactory.Fill(card, PlaceholderArt.Ground);
            card.gameObject.AddComponent<RoundedCard>();
            panel.content = card;
            var view = screen.gameObject.AddComponent<LeaveView>();
            view.panel = panel;
            RibbonTitle(card).text = "Leave this take?";
            ((RectTransform)UiFactory.Label("body", card, "Leaving now costs a life.", UiFactory.Small, PlaceholderArt.Ink, TextAnchor.UpperCenter).transform)
                .offsetMax = new Vector2(0, -190);
            var buttons = UiFactory.Rect("buttons", card, new Vector2(0, 0), new Vector2(1, 0), new Vector2(56, 56), new Vector2(-56, 56 + 2 * 132 + 20));
            UiFactory.Column(buttons, 20).childAlignment = TextAnchor.LowerCenter;
            view.stay = UiFactory.Button("stay", buttons, "Keep playing", PlaceholderArt.Accent, Color.white);
            view.stay.gameObject.AddComponent<RoundedCard>();
            view.leave = UiFactory.Button("leave", buttons, "Leave", UiFactory.Surface, PlaceholderArt.Ink);
            view.leave.gameObject.AddComponent<RoundedCard>();
            screen.gameObject.SetActive(false);
            return view;
        }

        /// <summary>A square cream button that shows an icon from the UI kit (the text label when the icon art is missing).</summary>
        private static Button IconButton(string name, Transform parent, string icon, string fallback, float size)
        {
            var b = UiFactory.Button(name, parent, fallback, PlaceholderArt.Ground, PlaceholderArt.Ink, size);
            b.gameObject.AddComponent<RoundedCard>();
            var rt = (RectTransform)b.transform;
            rt.sizeDelta = new Vector2(size, size);
            var art = PlaceholderArt.Icon(icon);
            if (art == null) return b;
            Object.DestroyImmediate(rt.Find("label").gameObject);
            var img = UiFactory.Rect("icon", rt, new Vector2(0.16f, 0.16f), new Vector2(0.84f, 0.84f)).gameObject.AddComponent<Image>();
            img.sprite = art;
            img.preserveAspect = true;
            img.raycastTarget = false;
            return b;
        }

        /// <summary>A red ribbon straddling the top edge of a card, carrying its title in white (plain title without the art).</summary>
        private static Text RibbonTitle(RectTransform card)
        {
            var art = PlaceholderArt.Ribbon();
            if (art == null)
            {
                var plain = UiFactory.Label("title", card, "", UiFactory.Large, PlaceholderArt.Ink, TextAnchor.UpperCenter);
                ((RectTransform)plain.transform).offsetMax = new Vector2(0, -64);
                return plain;
            }
            var ribbon = UiFactory.Rect("ribbon", card, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));
            ribbon.sizeDelta = new Vector2(960, 320);
            ribbon.anchoredPosition = new Vector2(0, -24);
            var img = ribbon.gameObject.AddComponent<Image>();
            img.sprite = art;
            img.preserveAspect = true;
            img.raycastTarget = false;
            var title = UiFactory.Label("title", ribbon, "", UiFactory.Large, Color.white, TextAnchor.MiddleCenter);
            OnRibbonBand(title, UiFactory.Large); // short titles keep the large size, long ones shrink to the band's width
            title.resizeTextMinSize = 24;
            return title;
        }

        /// <summary>
        /// Puts a title on the ribbon art's flat band (PlaceholderArt.RibbonBand) instead of the whole image, so it is centred
        /// on the red, not dropped toward the tails: as wide as the band, centred on its middle, one line tall at the largest
        /// size. Best fit then only shrinks a long title to the band's width; it never wraps.
        /// </summary>
        private static void OnRibbonBand(Text label, int largest)
        {
            var band = PlaceholderArt.RibbonBand;
            var rt = label.rectTransform;
            rt.anchorMin = new Vector2(band.xMin, band.center.y);
            rt.anchorMax = new Vector2(band.xMax, band.center.y);
            rt.sizeDelta = new Vector2(0f, Mathf.Ceil(largest * 1.25f)); // Fredoka's line is 1.21 em
            rt.anchoredPosition = Vector2.zero;
            label.resizeTextForBestFit = true;
            label.resizeTextMaxSize = largest;
            label.verticalOverflow = VerticalWrapMode.Truncate;
        }

        /// <summary>The director, standing (feet on the rect's bottom edge); hidden when the art is missing.</summary>
        private static Image Director(Transform parent, Vector2 anchor, Vector2 pivot, Vector2 size, Vector2 position)
        {
            var rt = UiFactory.Rect("director", parent, anchor, anchor);
            rt.pivot = pivot;
            rt.sizeDelta = size;
            rt.anchoredPosition = position;
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = PlaceholderArt.Director(DirectorPose.Idle);
            img.preserveAspect = true;
            img.raycastTarget = false;
            rt.gameObject.AddComponent<SpringPulse>();
            rt.gameObject.SetActive(img.sprite != null);
            return img;
        }

        /// <summary>The popcorn machine button, centred in the strip the board leaves free at the bottom of the safe area.</summary>
        private static MachineView BuildMachine(Transform root)
        {
            var safe = UiFactory.Stretch("MachineArea", root);
            safe.gameObject.AddComponent<SafeAreaFitter>();
            var b = UiFactory.Button("machine", safe, "", PlaceholderArt.Ground, PlaceholderArt.Ink, 132f);
            b.gameObject.AddComponent<RoundedCard>();
            b.gameObject.AddComponent<CanvasGroup>();
            var rt = (RectTransform)b.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.sizeDelta = new Vector2(132, 132);
            rt.anchoredPosition = new Vector2(0, 14);
            Object.DestroyImmediate(rt.Find("label").gameObject); // the icon and the count speak for it

            var view = b.gameObject.AddComponent<MachineView>();
            view.button = b;
            view.card = b.GetComponent<Image>();
            var iconRt = UiFactory.Rect("icon", rt, new Vector2(0.12f, 0.12f), new Vector2(0.88f, 0.88f));
            view.icon = iconRt.gameObject.AddComponent<Image>();
            view.icon.raycastTarget = false;
            view.count = CountBadge(rt, out _); // the charges on the same corner badge as the boosters' counts

            // Inside the button (so it hides with it), sitting to its right.
            var hint = UiFactory.Rect("hint", rt, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f));
            hint.pivot = new Vector2(0f, 0.5f);
            hint.sizeDelta = new Vector2(380, 72);
            hint.anchoredPosition = new Vector2(16, 0);
            UiFactory.Fill(hint, PlaceholderArt.Ground).raycastTarget = false;
            hint.gameObject.AddComponent<RoundedCard>();
            UiFactory.Label("text", hint, "Tap a tile to heat it", UiFactory.Small, PlaceholderArt.Ink, TextAnchor.MiddleCenter);
            hint.gameObject.SetActive(false);
            view.hint = hint.gameObject;
            b.gameObject.SetActive(false);
            return view;
        }

        /// <summary>The top bar's height in canvas units; the board keeps at least this much clear on every screen tried.</summary>
        private const float HudHeight = HudView.BarHeight;

        private static HudView BuildHud(Transform root, AppFlow flow)
        {
            var safe = UiFactory.Stretch("SafeArea", root);
            safe.gameObject.AddComponent<SafeAreaFitter>();
            // No fill: the backlot shows through. Counters sit on opaque plates so they stay readable on it.
            // A fixed height from the top of the safe area, so phones and tablets get the same bar.
            var bar = UiFactory.Rect("HUD", safe, new Vector2(0, 1), new Vector2(1, 1));
            bar.pivot = new Vector2(0.5f, 1f);
            bar.sizeDelta = new Vector2(0, HudHeight);
            var hud = bar.gameObject.AddComponent<HudView>();
            hud.flow = flow;

            // No band of its own: the stage's curtain valance (Backdrop) hangs behind the counters across the top.

            // The gear, in the bottom right corner of the safe area where the thumb is and the power bar left room (HudView
            // shows and hides it with the bar): mid-level it opens the settings card with "Leave level" (the board waits).
            var back = IconButton("back", safe, "settings", "Menu", 104f);
            var brt = (RectTransform)back.transform;
            brt.anchorMin = new Vector2(1, 0);
            brt.anchorMax = new Vector2(1, 0);
            brt.pivot = new Vector2(1, 0);
            brt.anchoredPosition = new Vector2(-24, 24);
            UiFactory.HitArea(back, 132f); // 104 shown, 132 (≈48 pt) answered
            back.gameObject.SetActive(false);
            hud.back = back;

            hud.title = UiFactory.Label("title", bar, "", UiFactory.Small, PlaceholderArt.Ink, TextAnchor.UpperCenter);
            ((RectTransform)hud.title.transform).offsetMax = new Vector2(0, -36);

            // Seen through a camera's viewfinder (the user's reference, 2026-12-10): corner brackets round the bar, the moves
            // on a smoked plate (left), "Target" between gold rules over one smoked pill per goal (middle), the director in a
            // cream-framed portrait with a sound level meter under it (right), a crosshair line under the goals.
            var cream = PlaceholderArt.Ground;
            var gold = new Color(0.95f, 0.76f, 0.19f);
            Image Plate(RectTransform rt, Color c)
            {
                var img = UiFactory.Fill(rt, c);
                img.raycastTarget = false;
                rt.gameObject.AddComponent<RoundedCard>().skin = CardSkin.Flat;
                return img;
            }
            void Bar(string barName, RectTransform parent, Vector2 anchor, Vector2 pivot, Vector2 size, Vector2 at, Color c)
            {
                var rt = UiFactory.Rect(barName, parent, anchor, anchor);
                rt.pivot = pivot;
                rt.sizeDelta = size;
                rt.anchoredPosition = at;
                UiFactory.Fill(rt, c).raycastTarget = false;
            }

            // ---- the viewfinder's corner brackets ----
            var frame = UiFactory.Rect("viewfinder", bar, Vector2.zero, Vector2.one, new Vector2(18f, 14f), new Vector2(-18f, -2f));
            const float arm = 54f, thick = 5f;
            var bracket = new Color(cream.r, cream.g, cream.b, 0.9f);
            foreach (var (cx, cy) in new[] { (0f, 0f), (1f, 0f), (0f, 1f), (1f, 1f) })
            {
                var corner = new Vector2(cx, cy);
                Bar("bracket h", frame, corner, corner, new Vector2(arm, thick), Vector2.zero, bracket);
                Bar("bracket v", frame, corner, corner, new Vector2(thick, arm), Vector2.zero, bracket);
            }

            // ---- the moves plate: REC light and "Moves" on top, the count large under them ----
            var movesPlate = UiFactory.Rect("moves", bar, new Vector2(0.045f, 0f), new Vector2(0.265f, 0f));
            movesPlate.pivot = new Vector2(0.5f, 0f);
            movesPlate.sizeDelta = new Vector2(0f, 214f);
            movesPlate.anchoredPosition = new Vector2(0f, 40f);
            Plate(movesPlate, HudView.Smoke);
            hud.movesPlate = movesPlate;
            var recDot = UiFactory.Rect("rec", movesPlate, new Vector2(0f, 1f), new Vector2(0f, 1f));
            recDot.sizeDelta = new Vector2(24f, 24f);
            recDot.anchoredPosition = new Vector2(34f, -38f);
            hud.rec = recDot.gameObject.AddComponent<Image>();
            hud.rec.sprite = PlaceholderArt.Disc();
            hud.rec.color = new Color(0.92f, 0.16f, 0.14f);
            hud.rec.raycastTarget = false;
            hud.movesCaption = UiFactory.Label("caption", movesPlate, "Moves", 40, cream, TextAnchor.MiddleLeft);
            var mc = hud.movesCaption.rectTransform;
            mc.anchorMin = new Vector2(0f, 1f);
            mc.anchorMax = new Vector2(1f, 1f);
            mc.pivot = new Vector2(0.5f, 1f);
            mc.sizeDelta = new Vector2(-62f, 56f);
            mc.anchoredPosition = new Vector2(27f, -10f);
            hud.moves = UiFactory.Label("value", movesPlate, "", 132, cream, TextAnchor.MiddleCenter);
            hud.moves.rectTransform.offsetMin = new Vector2(8f, 4f);
            hud.moves.rectTransform.offsetMax = new Vector2(-8f, -62f);
            hud.moves.resizeTextForBestFit = true;
            hud.moves.resizeTextMinSize = 60;
            hud.moves.resizeTextMaxSize = 140;
            hud.moves.verticalOverflow = VerticalWrapMode.Truncate;

            // Few moves: a red pill under the plate, once per level (HudView opens and closes it).
            var callout = UiFactory.Rect("few moves", bar, new Vector2(0.03f, 0f), new Vector2(0.38f, 0f));
            callout.pivot = new Vector2(0.5f, 1f);
            callout.sizeDelta = new Vector2(0f, 72f);
            callout.anchoredPosition = new Vector2(0f, 30f);
            UiFactory.Fill(callout, PlaceholderArt.Accent).raycastTarget = false;
            callout.gameObject.AddComponent<RoundedCard>().skin = CardSkin.Flat;
            callout.gameObject.AddComponent<CanvasGroup>();
            hud.fewCallout = callout.gameObject.AddComponent<SpringPanel>();
            hud.fewCallout.content = callout;
            hud.fewLabel = UiFactory.Label("text", callout, "", UiFactory.Small, Color.white, TextAnchor.MiddleCenter);
            callout.gameObject.SetActive(false);

            // ---- the goals: "Target" between gold rules, a pill per goal, the crosshair line under them ----
            var target = UiFactory.Rect("target", bar, new Vector2(0.285f, 0f), new Vector2(0.705f, 1f), new Vector2(0f, 24f), new Vector2(0f, -22f));
            hud.targetCaption = UiFactory.Label("caption", target, "Target", 46, cream, TextAnchor.MiddleCenter);
            var tc = hud.targetCaption.rectTransform;
            tc.anchorMin = new Vector2(0f, 1f);
            tc.anchorMax = new Vector2(1f, 1f);
            tc.pivot = new Vector2(0.5f, 1f);
            tc.sizeDelta = new Vector2(0f, 60f);
            tc.anchoredPosition = Vector2.zero;
            Bar("rule left", target, new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(96f, 5f), new Vector2(14f, -30f), gold);
            Bar("rule right", target, new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(96f, 5f), new Vector2(-14f, -30f), gold);
            var row = UiFactory.Rect("goals", target, Vector2.zero, Vector2.one, new Vector2(0f, 34f), new Vector2(0f, -72f));
            var h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.childAlignment = TextAnchor.MiddleCenter;
            h.spacing = 14;
            h.childControlWidth = true;
            h.childControlHeight = true;
            h.childForceExpandWidth = true;
            h.childForceExpandHeight = true;
            hud.goalRow = row;
            var line = new Color(cream.r, cream.g, cream.b, 0.55f);
            var cross = UiFactory.Rect("crosshair", target, new Vector2(0f, 0f), new Vector2(1f, 0f));
            cross.pivot = new Vector2(0.5f, 0.5f);
            cross.sizeDelta = new Vector2(-40f, 2f);
            cross.anchoredPosition = new Vector2(0f, 12f);
            UiFactory.Fill(cross, line).raycastTarget = false;
            Bar("cross tick", cross, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(3f, 24f), Vector2.zero, line);
            Bar("cross bar", cross, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(24f, 3f), Vector2.zero, line);

            // ---- the director: on video in a cream-framed portrait, the sound level meter under it ----
            var portrait = UiFactory.Rect("director", bar, new Vector2(0.725f, 0f), new Vector2(0.955f, 0f));
            portrait.pivot = new Vector2(0.5f, 0f);
            portrait.sizeDelta = new Vector2(0f, 206f);
            portrait.anchoredPosition = new Vector2(0f, 62f);
            var frameImage = Plate(portrait, cream);
            var lens = UiFactory.Rect("screen", portrait, Vector2.zero, Vector2.one, new Vector2(7f, 7f), new Vector2(-7f, -7f));
            var window = lens.gameObject.AddComponent<Image>();
            window.color = DirectorCamView.StageLight; // warm studio light behind him, so his dark jacket and grey hair read
            window.raycastTarget = false;
            lens.gameObject.AddComponent<RoundedCard>().skin = CardSkin.Flat; // rounded at run time (the shape is drawn then)
            lens.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            // The clips' 512 px square: his hair at the frame's top, his shoulders running out of its foot. Screen height
            // 206 − 14 = 192; the square is 1.5 of that, its top 18% empty.
            const float screenHeight = 192f, rigSize = screenHeight * 1.5f;
            RectTransform Square(string squareName)
            {
                var rt = UiFactory.Rect(squareName, lens, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f));
                rt.pivot = new Vector2(0.5f, 0f);
                rt.sizeDelta = new Vector2(rigSize, rigSize);
                rt.anchoredPosition = new Vector2(0f, screenHeight * 0.99f - 0.82f * rigSize);
                return rt;
            }
            var view = portrait.gameObject.AddComponent<DirectorCamView>();
            view.lens = window;
            view.frame = frameImage;
            view.stage = Square("stage");
            view.overRim = Square("over rim"); // inside the frame too: nothing leaves a portrait
            hud.director = view;
            var meter = UiFactory.Rect("meter", bar, new Vector2(0.84f, 0f), new Vector2(0.84f, 0f));
            meter.pivot = new Vector2(0.5f, 0f);
            meter.sizeDelta = new Vector2(190f, 38f);
            meter.anchoredPosition = new Vector2(0f, 22f);
            Plate(meter, HudView.Smoke);
            const int bars = 14;
            var meterBars = new Image[bars];
            for (var i = 0; i < bars; i++)
            {
                var b = UiFactory.Rect("bar " + i, meter, new Vector2(0f, 0f), new Vector2(0f, 0f));
                b.pivot = new Vector2(0f, 0f);
                b.sizeDelta = new Vector2(9f, Mathf.Lerp(12f, 24f, i / (bars - 1f)));
                b.anchoredPosition = new Vector2(16f + i * 11.4f, 7f);
                meterBars[i] = UiFactory.Fill(b, HudView.MeterOff);
                meterBars[i].raycastTarget = false;
            }
            hud.meter = meterBars;
            bar.gameObject.SetActive(false);
            return hud;
        }

        private static NoticeView BuildNotice(Transform root)
        {
            var band = UiFactory.Rect("Notice", root, new Vector2(0, 0.46f), new Vector2(1, 0.54f));
            UiFactory.Fill(band, new Color(PlaceholderArt.Ink.r, PlaceholderArt.Ink.g, PlaceholderArt.Ink.b, 0.92f));
            band.gameObject.AddComponent<CanvasGroup>();
            var panel = band.gameObject.AddComponent<SpringPanel>();
            panel.content = band;
            var notice = band.gameObject.AddComponent<NoticeView>();
            notice.panel = panel;
            notice.label = UiFactory.Label("label", band, "", UiFactory.Small, Color.white, TextAnchor.MiddleCenter);
            band.gameObject.SetActive(false);
            return notice;
        }

        /// <summary>
        /// "Levels": the studio backdrop shows (no fill), the way home top left as on every screen, and the list on a cream
        /// card in a clamped scroll view (any number of levels fits any screen, no elastic overshoot to tune).
        /// </summary>
        private static LevelSelectView BuildLevelSelect(Transform root)
        {
            var screen = UiFactory.Stretch("LevelSelect", root);
            screen.gameObject.AddComponent<CanvasGroup>();
            var panel = screen.gameObject.AddComponent<SpringPanel>();
            var content = UiFactory.Stretch("safe", screen);
            content.gameObject.AddComponent<SafeAreaFitter>();
            panel.content = content;
            var view = screen.gameObject.AddComponent<LevelSelectView>();
            view.panel = panel;

            var home = IconButton("home", content, "home", "Home", 104f);
            var hrt = (RectTransform)home.transform;
            hrt.anchorMin = hrt.anchorMax = new Vector2(0f, 1f);
            hrt.pivot = new Vector2(0f, 1f);
            hrt.anchoredPosition = new Vector2(24, -8);
            UiFactory.HitArea(home, 132f);
            view.home = home;

            var card = UiFactory.Rect("card", content, new Vector2(0.05f, 0.03f), new Vector2(0.95f, 1f), Vector2.zero, new Vector2(0f, -200f));
            UiFactory.Fill(card, PlaceholderArt.Ground);
            card.gameObject.AddComponent<RoundedCard>();
            RibbonTitle(card).text = "Levels";

            var viewport = UiFactory.Rect("list", card, new Vector2(0, 0), new Vector2(1, 1), new Vector2(40, 40), new Vector2(-40, -150));
            UiFactory.Fill(viewport, Color.clear); // drags between buttons still scroll
            viewport.gameObject.AddComponent<RectMask2D>();
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.viewport = viewport;
            var list = UiFactory.Rect("items", viewport, new Vector2(0, 1), new Vector2(1, 1));
            list.pivot = new Vector2(0.5f, 1f);
            UiFactory.Column(list, LevelSelectView.RowGap).childAlignment = TextAnchor.UpperLeft;
            list.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.content = list;
            view.list = list;

            screen.gameObject.SetActive(false);
            return view;
        }

        /// <summary>
        /// Home, in two tabs on a bar at the bottom (Areas left, Home). The Home tab has no fill, so the studio area shows
        /// (StudioView in its home mode, the director in the bottom left corner): the counters along the top (coins, lives
        /// with the refill clock, stars, then the gear), Play centred above the bar. The Areas tab is a dark page with the
        /// area cards (AreasView). TabBarView slides the two pages and raises the selected tab.
        /// </summary>
        private static HomeView BuildHome(Transform root)
        {
            var screen = UiFactory.Stretch("Home", root);
            screen.gameObject.AddComponent<CanvasGroup>();
            var panel = screen.gameObject.AddComponent<SpringPanel>();
            var safe = UiFactory.Stretch("safe", screen);
            safe.gameObject.AddComponent<SafeAreaFitter>();
            panel.content = safe;
            var view = screen.gameObject.AddComponent<HomeView>();
            view.panel = panel;

            // ---- the Home tab's page ----
            var page = UiFactory.Stretch("home page", safe);
            view.settings = IconButton("settings", page, "settings", "Settings", 104f);
            var srt = (RectTransform)view.settings.transform;
            srt.anchorMin = srt.anchorMax = new Vector2(1f, 1f);
            srt.pivot = new Vector2(1f, 1f);
            srt.anchoredPosition = new Vector2(-24, -8);
            UiFactory.HitArea(view.settings, 132f);

            // The counters share the width left of the gear: coins, lives, stars.
            var counters = UiFactory.Rect("counters", page, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(24f, -108f), new Vector2(-148f, -12f));
            view.coinCount = Counter("coins", counters, 0, PlaceholderArt.Coin(), Color.white, out _);
            view.lifeTimer = Counter("lives", counters, 1, PlaceholderArt.Heart(), Color.white, out var lives);
            view.lifeTimer.text = "Full";
            view.lifeTimer.fontSize = 36;
            ((RectTransform)view.lifeTimer.transform).anchorMin = new Vector2(0.42f, 0f);
            view.lifeCount = UiFactory.Label("count", lives.Find("icon"), "5", 40, Color.white, TextAnchor.MiddleCenter);
            // Stars: a button to the build screen, with a red number badge when tasks can be built.
            view.starCount = Counter("stars", counters, 2, PlaceholderArt.StarIcon(), PlaceholderArt.StarTint, out var stars);
            view.starChip = stars;
            var starButton = stars.gameObject.AddComponent<Button>();
            starButton.transition = Selectable.Transition.None;
            starButton.targetGraphic = stars.GetComponent<Image>();
            stars.gameObject.AddComponent<SpringPress>();
            stars.gameObject.AddComponent<SpringPulse>();
            stars.gameObject.AddComponent<ClickSound>();
            view.stars = starButton;
            var badge = UiFactory.Rect("badge", stars, new Vector2(1f, 1f), new Vector2(1f, 1f));
            badge.sizeDelta = new Vector2(56, 56);
            badge.anchoredPosition = new Vector2(-6, -6);
            var disc = badge.gameObject.AddComponent<Image>();
            disc.sprite = PlaceholderArt.Disc();
            disc.color = PlaceholderArt.Accent;
            disc.raycastTarget = false;
            view.starBadgeCount = UiFactory.Label("count", badge, "1", 34, Color.white, TextAnchor.MiddleCenter);
            badge.gameObject.SetActive(false);
            view.starBadge = badge.gameObject;

            // The developer save's small "Levels" button under the counters (hidden in the demo; HomeView shows it).
            view.levels = UiFactory.Button("levels", page, "Levels", PlaceholderArt.Ground, PlaceholderArt.Ink, 80f);
            view.levels.gameObject.AddComponent<RoundedCard>();
            var lv = (RectTransform)view.levels.transform;
            lv.anchorMin = lv.anchorMax = new Vector2(0f, 1f);
            lv.pivot = new Vector2(0f, 1f);
            lv.sizeDelta = new Vector2(200f, 80f);
            lv.anchoredPosition = new Vector2(24f, -128f);
            view.levels.gameObject.SetActive(false);

            // Play: the one big red action, centred above the tab bar, saying the level it plays.
            var breath = UiFactory.Rect("play breath", page, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f));
            breath.pivot = new Vector2(0.5f, 0f);
            breath.sizeDelta = new Vector2(HomeView.PlayWidth, HomeView.PlayHeight);
            breath.anchoredPosition = new Vector2(0, HomeView.PlayBottom);
            view.playBreath = breath;
            view.play = UiFactory.Button("play", breath, "Level 1", PlaceholderArt.Accent, Color.white, HomeView.PlayHeight);
            view.play.gameObject.AddComponent<RoundedCard>();
            var prt = (RectTransform)view.play.transform;
            prt.anchorMin = Vector2.zero;
            prt.anchorMax = Vector2.one;
            prt.offsetMin = prt.offsetMax = Vector2.zero;
            view.playLabel = view.play.GetComponentInChildren<Text>();
            view.playLabel.fontSize = UiFactory.Large;

            // ---- the Areas tab's page: dark, its title, the cards in a scrolling column ----
            var areasPage = UiFactory.Stretch("areas page", safe);
            var ground = UiFactory.Rect("ground", areasPage, Vector2.zero, Vector2.one, new Vector2(0f, -600f), new Vector2(0f, 600f));
            UiFactory.Fill(ground, PlaceholderArt.Ink); // runs on under the notch and the home indicator
            var title = UiFactory.Label("title", areasPage, "Areas", UiFactory.Large, Color.white, TextAnchor.MiddleCenter);
            var trt = title.rectTransform;
            trt.anchorMin = new Vector2(0f, 1f);
            trt.anchorMax = new Vector2(1f, 1f);
            trt.pivot = new Vector2(0.5f, 1f);
            trt.sizeDelta = new Vector2(0f, 150f);
            trt.anchoredPosition = Vector2.zero;
            var viewport = UiFactory.Rect("cards", areasPage, Vector2.zero, Vector2.one, new Vector2(40f, HomeView.TabBarHeight + 8f), new Vector2(-40f, -150f));
            UiFactory.Fill(viewport, Color.clear); // drags between buttons still scroll
            viewport.gameObject.AddComponent<RectMask2D>();
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.viewport = viewport;
            var list = UiFactory.Rect("items", viewport, new Vector2(0, 1), new Vector2(1, 1));
            list.pivot = new Vector2(0.5f, 1f);
            var column = UiFactory.Column(list, AreasView.Gap);
            column.childAlignment = TextAnchor.UpperCenter;
            column.padding = new RectOffset(0, 0, 24, 48);
            list.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.content = list;
            var areas = areasPage.gameObject.AddComponent<AreasView>();
            areas.list = list;
            areas.scroll = scroll;
            view.areas = areas;

            // ---- the tab bar: Areas, Home ----
            var bar = UiFactory.Rect("tab bar", safe, new Vector2(0f, 0f), new Vector2(1f, 0f));
            bar.pivot = new Vector2(0.5f, 0f);
            bar.sizeDelta = new Vector2(0f, HomeView.TabBarHeight);
            var plate = UiFactory.Rect("plate", bar, Vector2.zero, Vector2.one, new Vector2(-48f, -600f), new Vector2(48f, 0f)); // its rounded corners off screen
            UiFactory.Fill(plate, PlaceholderArt.Ink).raycastTarget = true; // taps on the bar stay on the bar
            plate.gameObject.AddComponent<RoundedCard>().skin = CardSkin.Plate;
            var tabs = bar.gameObject.AddComponent<TabBarView>();
            var highlight = UiFactory.Rect("raised", bar, Vector2.zero, Vector2.zero);
            UiFactory.Fill(highlight, PlaceholderArt.Ground).raycastTarget = false;
            highlight.gameObject.AddComponent<RoundedCard>().skin = CardSkin.Panel;
            tabs.highlight = highlight;
            tabs.areasTab = Tab("areas tab", bar, HomeTab.Areas, "Areas", out tabs.areasIcon, out tabs.areasLabel);
            tabs.homeTab = Tab("home tab", bar, HomeTab.Home, "Home", out tabs.homeIcon, out tabs.homeLabel);
            tabs.homePage = page;
            tabs.areasPage = areasPage;
            view.tabs = tabs;
            areasPage.anchoredPosition = new Vector2(-1080f, 0f); // off to the left until its tab is chosen (TabBarView lays it out)

            view.settingsView = BuildSettings(screen);
            screen.gameObject.SetActive(false);
            return view;
        }

        /// <summary>One counter in home's top row: a cream chip filling slot <paramref name="slot"/> of three, its icon on the left.</summary>
        private static Text Counter(string name, RectTransform row, int slot, Sprite icon, Color tint, out RectTransform chip)
        {
            chip = UiFactory.Rect(name, row, new Vector2(slot / 3f, 0f), new Vector2((slot + 1) / 3f, 1f),
                new Vector2(slot == 0 ? 0f : 8f, 0f), new Vector2(slot == 2 ? 0f : -8f, 0f));
            UiFactory.Fill(chip, PlaceholderArt.Ground);
            chip.gameObject.AddComponent<RoundedCard>().skin = CardSkin.Panel;
            var image = UiFactory.Rect("icon", chip, new Vector2(0f, 0.14f), new Vector2(0f, 0.86f)).gameObject.AddComponent<Image>();
            image.rectTransform.pivot = new Vector2(0f, 0.5f);
            image.rectTransform.sizeDelta = new Vector2(72f, 0f);
            image.rectTransform.anchoredPosition = new Vector2(12f, 0f);
            image.sprite = icon;
            image.color = tint;
            image.preserveAspect = true;
            image.raycastTarget = false;
            var count = UiFactory.Label("count", chip, "0", UiFactory.Small, PlaceholderArt.Ink, TextAnchor.MiddleCenter);
            ((RectTransform)count.transform).anchorMin = new Vector2(0.4f, 0f);
            return count;
        }

        /// <summary>A tab on the bar: its icon (TabBarView raises it when selected) and its name under it.</summary>
        private static Button Tab(string name, RectTransform bar, HomeTab tab, string label, out RectTransform icon, out Text text)
        {
            var b = UiFactory.Button(name, bar, label, Color.clear, PlaceholderArt.Ink, HomeView.TabBarHeight);
            Object.DestroyImmediate(b.GetComponent<LayoutElement>());
            text = b.GetComponentInChildren<Text>();
            text.fontSize = 36;
            text.rectTransform.anchorMin = new Vector2(0f, 0f);
            text.rectTransform.anchorMax = new Vector2(1f, 0f);
            text.rectTransform.pivot = new Vector2(0.5f, 0f);
            text.rectTransform.sizeDelta = new Vector2(0f, 56f);
            text.rectTransform.anchoredPosition = new Vector2(0f, 14f);
            icon = UiFactory.Rect("icon", b.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            icon.sizeDelta = new Vector2(112f, 112f);
            var img = icon.gameObject.AddComponent<Image>();
            img.sprite = PlaceholderArt.TabIcon(tab);
            img.preserveAspect = true;
            img.raycastTarget = false;
            return b;
        }

        /// <summary>
        /// The studio: the area name and progress at the top, the star count, the area's tasks as rows with Build.
        /// No fill above the list, so the studio backdrop shows (area art comes later).
        /// </summary>
        private static StudioView BuildStudio(Transform root)
        {
            var screen = UiFactory.Stretch("Studio", root);
            screen.gameObject.AddComponent<CanvasGroup>();
            var panel = screen.gameObject.AddComponent<SpringPanel>();
            var safe = UiFactory.Stretch("safe", screen);
            safe.gameObject.AddComponent<SafeAreaFitter>();
            panel.content = safe;
            var view = screen.gameObject.AddComponent<StudioView>();
            view.panel = panel;
            var area = UiFactory.Stretch("area", screen); // the whole screen, like the backdrop it stands on
            area.SetAsFirstSibling();
            view.scene = area.gameObject.AddComponent<StudioScene>();

            view.home = IconButton("home", safe, "home", "Home", 104f);
            var hRt = (RectTransform)view.home.transform;
            hRt.anchorMin = hRt.anchorMax = new Vector2(0f, 1f);
            hRt.pivot = new Vector2(0f, 1f);
            hRt.anchoredPosition = new Vector2(24, -8);

            var stars = UiFactory.Rect("stars", safe, new Vector2(1f, 1f), new Vector2(1f, 1f));
            stars.pivot = new Vector2(1f, 1f);
            stars.sizeDelta = new Vector2(200, 96);
            stars.anchoredPosition = new Vector2(-24, -12);
            UiFactory.Fill(stars, PlaceholderArt.Ground);
            stars.gameObject.AddComponent<RoundedCard>();
            var icon = UiFactory.Rect("icon", stars, new Vector2(0.06f, 0.14f), new Vector2(0.44f, 0.86f)).gameObject.AddComponent<Image>();
            icon.sprite = PlaceholderArt.StarIcon();
            icon.color = PlaceholderArt.StarTint;
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            view.stars = UiFactory.Label("count", stars, "0", UiFactory.Small, PlaceholderArt.Ink, TextAnchor.MiddleCenter);
            ((RectTransform)view.stars.transform).anchorMin = new Vector2(0.4f, 0f);
            view.starChip = stars;

            // The director (home only): drawn before the card, so the card hides his legs; StudioView places him.
            view.director = Director(safe, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(300, 450), new Vector2(12, 0));
            view.director.gameObject.SetActive(false);

            // One height on every screen: title, progress bar, then the task row (132) and a margin.
            var card = UiFactory.Rect("card", safe, new Vector2(0.04f, 0f), new Vector2(0.96f, 0f));
            card.pivot = new Vector2(0.5f, 0f);
            card.sizeDelta = new Vector2(0f, 364f);
            card.anchoredPosition = new Vector2(0f, 40f);
            UiFactory.Fill(card, PlaceholderArt.Ground);
            card.gameObject.AddComponent<RoundedCard>();
            view.areaTitle = UiFactory.Label("area", card, "", UiFactory.Large, PlaceholderArt.Ink, TextAnchor.UpperLeft);
            ((RectTransform)view.areaTitle.transform).offsetMax = new Vector2(-220, -40); // clear of "n/5 tasks" on the right
            view.areaTitle.resizeTextForBestFit = true; // a long name ("Costume Department") shrinks to fit, never wraps under it
            view.areaTitle.resizeTextMinSize = 40;
            view.areaTitle.resizeTextMaxSize = UiFactory.Large;
            view.areaTitle.verticalOverflow = VerticalWrapMode.Truncate;
            ((RectTransform)view.areaTitle.transform).offsetMin = new Vector2(48, 364f - 40f - 110f); // one line tall
            view.areaProgress = UiFactory.Label("progress", card, "", UiFactory.Small, PlaceholderArt.Ink, TextAnchor.UpperRight);
            ((RectTransform)view.areaProgress.transform).offsetMax = new Vector2(-48, -64);
            // The area's progress: a rounded track whose ink fill runs to the share built (StudioView drives it on a spring).
            var bar = UiFactory.Rect("bar", card, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(48f, 0f), new Vector2(-48f, 0f));
            bar.pivot = new Vector2(0.5f, 1f);
            bar.sizeDelta = new Vector2(bar.sizeDelta.x, 20f);
            bar.anchoredPosition = new Vector2(0f, -150f);
            UiFactory.Fill(bar, SpringToggle.OffTone).raycastTarget = false;
            bar.gameObject.AddComponent<RoundedCard>().skin = CardSkin.Flat;
            var fill = UiFactory.Rect("fill", bar, Vector2.zero, new Vector2(0f, 1f));
            UiFactory.Fill(fill, PlaceholderArt.Ink).raycastTarget = false;
            fill.gameObject.AddComponent<RoundedCard>().skin = CardSkin.Flat;
            view.progressFill = fill;
            var list = UiFactory.Rect("tasks", card, new Vector2(0, 0), new Vector2(1, 1), new Vector2(32, 32), new Vector2(-32, -194));
            UiFactory.Column(list, 16).childAlignment = TextAnchor.UpperCenter;
            view.list = list;
            view.card = card;
            screen.gameObject.SetActive(false);
            return view;
        }

        /// <summary>
        /// The card before a level: title ribbon and a large Hard / Super Hard tag, the goals, three locked booster slots (only while the
        /// powers are on), Play, and ×. Laid out from the top (ribbon, tag, goals) and from the bottom (Play, slots), so the
        /// card can be shorter without the slots (LevelStartView sets its height).
        /// </summary>
        private static LevelStartView BuildLevelStart(Transform root)
        {
            var screen = UiFactory.Stretch("LevelStart", root);
            UiFactory.Fill(screen, new Color(PlaceholderArt.Ink.r, PlaceholderArt.Ink.g, PlaceholderArt.Ink.b, 0.6f));
            screen.gameObject.AddComponent<CanvasGroup>();
            var panel = screen.gameObject.AddComponent<SpringPanel>();
            var card = UiFactory.Rect("card", screen, new Vector2(0.08f, 0.5f), new Vector2(0.92f, 0.5f));
            card.sizeDelta = new Vector2(0, LevelStartView.HeightPlain);
            UiFactory.Fill(card, PlaceholderArt.Ground);
            card.gameObject.AddComponent<RoundedCard>();
            panel.content = card;
            var view = screen.gameObject.AddComponent<LevelStartView>();
            view.panel = panel;

            view.title = RibbonTitle(card);
            view.ribbon = view.title.transform.parent != card ? view.title.transform.parent.GetComponent<Image>() : null;
            var hard = UiFactory.Rect("hard", card, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));
            hard.sizeDelta = new Vector2(220, 84);
            hard.anchoredPosition = new Vector2(0, -196);
            UiFactory.Fill(hard, PlaceholderArt.Accent);
            hard.gameObject.AddComponent<RoundedCard>();
            view.hardLabel = UiFactory.Label("label", hard, "Hard", 52, Color.white, TextAnchor.MiddleCenter);
            hard.gameObject.SetActive(false);
            view.hardTag = hard.gameObject;

            UiFactory.Label("goalsCaption", card, "Goals", UiFactory.Small, PlaceholderArt.Ink, TextAnchor.UpperCenter)
                .rectTransform.offsetMax = new Vector2(0, -296);
            var goals = UiFactory.Rect("goals", card, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));
            goals.anchoredPosition = new Vector2(0, -440);
            var row = goals.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.spacing = 24;
            row.childAlignment = TextAnchor.MiddleCenter;
            row.childControlWidth = false;
            row.childControlHeight = false;
            row.childForceExpandWidth = false;
            row.childForceExpandHeight = false;
            var fit = goals.gameObject.AddComponent<ContentSizeFitter>();
            fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            view.goalRow = goals;

            // Pre-level boosters: three slots above Play, locked until there is a way to earn them.
            var slots = UiFactory.Rect("boosters", card, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f));
            slots.sizeDelta = new Vector2(540, 150);
            slots.anchoredPosition = new Vector2(0, 56 + 132 + 40 + 75);
            view.boosterSlots = slots.gameObject;
            for (var i = 0; i < 3; i++)
            {
                var slot = UiFactory.Rect($"booster {i + 1}", slots, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
                slot.sizeDelta = new Vector2(150, 150);
                slot.anchoredPosition = new Vector2((i - 1) * 180, 0);
                UiFactory.Fill(slot, UiFactory.Surface);
                slot.gameObject.AddComponent<RoundedCard>();
                var lockIcon = UiFactory.Rect("lock", slot, new Vector2(0.24f, 0.24f), new Vector2(0.76f, 0.76f)).gameObject.AddComponent<Image>();
                lockIcon.sprite = PlaceholderArt.LockIcon();
                lockIcon.preserveAspect = true;
                lockIcon.raycastTarget = false;
            }

            view.play = UiFactory.Button("play", card, "Play", PlaceholderArt.Accent, Color.white);
            view.play.gameObject.AddComponent<RoundedCard>();
            var pRt = (RectTransform)view.play.transform;
            pRt.anchorMin = new Vector2(0, 0);
            pRt.anchorMax = new Vector2(1, 0);
            pRt.pivot = new Vector2(0.5f, 0f);
            pRt.offsetMin = new Vector2(56, 56);
            pRt.offsetMax = new Vector2(-56, 0);
            pRt.sizeDelta = new Vector2(pRt.sizeDelta.x, 132);

            view.close = IconButton("close", card, "close", "×", 96f);
            var cRt = (RectTransform)view.close.transform;
            cRt.anchorMin = cRt.anchorMax = new Vector2(1f, 1f);
            cRt.pivot = new Vector2(1f, 1f);
            cRt.anchoredPosition = new Vector2(-20, -132);
            UiFactory.HitArea(view.close, 132f); // 96 shown, 132 (≈48 pt) answered
            screen.gameObject.SetActive(false);
            return view;
        }

        /// <summary>
        /// The settings card: a dimmed backdrop, the red ribbon title and × like the other cards, one row per setting (icon,
        /// name, a spring switch on the right; the whole row answers), and Done. In a level (<paramref name="inLevel"/>) it
        /// also has "Leave level" above Done, and Done reads "Keep playing".
        /// </summary>
        private static SettingsView BuildSettings(Transform parent, bool inLevel = false)
        {
            const float row = 112f, gap = 16f, button = 132f, pad = 56f, top = 200f;
            var rows = 5;
            var height = top + rows * row + (rows - 1) * gap + 40f + button + (inLevel ? button + 20f : 0f) + pad;
            var screen = UiFactory.Stretch(inLevel ? "Menu" : "Settings", parent);
            UiFactory.Fill(screen, new Color(PlaceholderArt.Ink.r, PlaceholderArt.Ink.g, PlaceholderArt.Ink.b, 0.6f));
            screen.gameObject.AddComponent<CanvasGroup>();
            var panel = screen.gameObject.AddComponent<SpringPanel>();
            var card = UiFactory.Rect("card", screen, new Vector2(0.08f, 0.5f), new Vector2(0.92f, 0.5f));
            card.sizeDelta = new Vector2(0, height);
            UiFactory.Fill(card, PlaceholderArt.Ground);
            card.gameObject.AddComponent<RoundedCard>();
            panel.content = card;
            var view = screen.gameObject.AddComponent<SettingsView>();
            view.panel = panel;
            RibbonTitle(card).text = "Settings";

            view.close = IconButton("close", card, "close", "×", 96f);
            var cRt = (RectTransform)view.close.transform;
            cRt.anchorMin = cRt.anchorMax = new Vector2(1f, 1f);
            cRt.pivot = new Vector2(1f, 1f);
            cRt.anchoredPosition = new Vector2(-20, -132);
            UiFactory.HitArea(view.close, 132f);

            var list = UiFactory.Rect("rows", card, new Vector2(0, 1), new Vector2(1, 1));
            list.pivot = new Vector2(0.5f, 1f);
            list.offsetMin = new Vector2(pad, 0f);
            list.offsetMax = new Vector2(-pad, 0f);
            list.sizeDelta = new Vector2(list.sizeDelta.x, rows * row + (rows - 1) * gap);
            list.anchoredPosition = new Vector2(0f, -top);
            UiFactory.Column(list, gap).childAlignment = TextAnchor.UpperCenter;
            view.soundToggle = SettingRow(list, "sound", "Sound", row);
            view.musicToggle = SettingRow(list, "music", "Music", row);
            view.voiceToggle = SettingRow(list, "voice", "Voice", row);
            view.hapticsToggle = SettingRow(list, "haptics", "Haptics", row);
            view.motionToggle = SettingRow(list, "motion", "Reduce motion", row);

            var buttons = UiFactory.Rect("buttons", card, new Vector2(0, 0), new Vector2(1, 0), new Vector2(pad, pad),
                new Vector2(-pad, pad + button + (inLevel ? button + 20f : 0f)));
            UiFactory.Column(buttons, 20).childAlignment = TextAnchor.LowerCenter;
            if (inLevel)
            {
                view.leave = UiFactory.Button("leave", buttons, "Leave level", UiFactory.Surface, PlaceholderArt.Ink, button);
                view.leave.gameObject.AddComponent<RoundedCard>();
            }
            view.done = UiFactory.Button("done", buttons, inLevel ? "Keep playing" : "Done", PlaceholderArt.Accent, Color.white, button);
            view.done.gameObject.AddComponent<RoundedCard>();
            screen.gameObject.SetActive(false);
            return view;
        }

        /// <summary>
        /// One setting: a cream row (a tone step under the card) that answers as a whole, its icon on the left (its slot kept
        /// empty until the icon art exists, so the names line up), its name, and a <see cref="SpringToggle"/> on the right.
        /// </summary>
        private static Button SettingRow(Transform parent, string icon, string name, float height)
        {
            var b = UiFactory.Button(icon, parent, name, UiFactory.Surface, PlaceholderArt.Ink, height);
            b.gameObject.AddComponent<RoundedCard>();
            var label = b.GetComponentInChildren<Text>();
            label.alignment = TextAnchor.MiddleLeft;
            label.rectTransform.offsetMin = new Vector2(132f, 0f);
            var art = PlaceholderArt.Icon(icon);
            if (art != null)
            {
                var rt = UiFactory.Rect("icon", b.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f));
                rt.pivot = new Vector2(0f, 0.5f);
                rt.sizeDelta = new Vector2(80f, 80f);
                rt.anchoredPosition = new Vector2(32f, 0f);
                var img = rt.gameObject.AddComponent<Image>();
                img.sprite = art;
                img.preserveAspect = true;
                img.raycastTarget = false;
            }
            // The switch: a rounded track with a cream knob on a rail inset by the track's padding.
            var track = UiFactory.Rect("switch", b.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f));
            track.pivot = new Vector2(1f, 0.5f);
            track.sizeDelta = new Vector2(132f, 72f);
            track.anchoredPosition = new Vector2(-28f, 0f);
            var trackImage = UiFactory.Fill(track, SpringToggle.OffTone);
            trackImage.raycastTarget = false;
            track.gameObject.AddComponent<RoundedCard>().skin = CardSkin.Flat;
            var rail = UiFactory.Rect("rail", track, Vector2.zero, Vector2.one, new Vector2(8f, 8f), new Vector2(-8f, -8f));
            var knob = UiFactory.Rect("knob", rail, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f));
            knob.sizeDelta = new Vector2(56f, 56f);
            var knobImage = UiFactory.Fill(knob, PlaceholderArt.Ground);
            knobImage.sprite = PlaceholderArt.Disc();
            knobImage.raycastTarget = false;
            var toggle = track.gameObject.AddComponent<SpringToggle>();
            toggle.track = trackImage;
            toggle.knob = knob;
            return b;
        }

        /// <summary>
        /// The end-of-level card: title (hops in), subtitle, a gold "+1 ★" badge for a first win or the goals still
        /// left after a loss, two buttons, and confetti thrown up around the card on a win.
        /// </summary>
        private static ResultPanel BuildResult(Transform root)
        {
            var screen = UiFactory.Stretch("Result", root);
            UiFactory.Fill(screen, new Color(PlaceholderArt.Ink.r, PlaceholderArt.Ink.g, PlaceholderArt.Ink.b, 0.6f));
            screen.gameObject.AddComponent<CanvasGroup>();
            var panel = screen.gameObject.AddComponent<SpringPanel>();
            // Confetti first: the cannons throw it up around the card, never over its buttons.
            var confetti = UiFactory.Stretch("confetti", screen).gameObject.AddComponent<UiConfetti>();
            // The card has one height per outcome on every screen (its buttons never spill out on a tablet), centred. No
            // full-body director: during a level he is only in the viewfinder.
            const float height = ResultPanel.LoseHeight;
            var card = UiFactory.Rect("card", screen, new Vector2(0.08f, 0.5f), new Vector2(0.92f, 0.5f));
            card.sizeDelta = new Vector2(0, height);
            UiFactory.Fill(card, PlaceholderArt.Ground);
            card.gameObject.AddComponent<RoundedCard>();
            panel.content = card;
            var result = screen.gameObject.AddComponent<ResultPanel>();
            result.panel = panel;
            result.title = RibbonTitle(card);
            result.title.gameObject.AddComponent<SpringPulse>();
            result.subtitle = UiFactory.Label("subtitle", card, "", UiFactory.Small, PlaceholderArt.Ink, TextAnchor.UpperCenter);
            ((RectTransform)result.subtitle.transform).offsetMax = new Vector2(0, -176);

            // A first win: a badge with the gold star and its count; the coins beside it. Large: they are the reward.
            var badge = UiFactory.Rect("star", card, new Vector2(0.5f, 0.6f), new Vector2(0.5f, 0.6f));
            badge.sizeDelta = new Vector2(340, 170);
            badge.gameObject.AddComponent<SpringPulse>();
            UiFactory.Fill(badge, UiFactory.Surface);
            badge.gameObject.AddComponent<RoundedCard>();
            var starRt = UiFactory.Rect("icon", badge, new Vector2(0.08f, 0.12f), new Vector2(0.5f, 0.88f));
            var star = starRt.gameObject.AddComponent<Image>();
            star.sprite = PlaceholderArt.StarIcon();
            star.color = PlaceholderArt.StarTint;
            star.preserveAspect = true;
            star.raycastTarget = false;
            result.starLabel = UiFactory.Label("label", badge, "+1", UiFactory.Large, PlaceholderArt.Ink, TextAnchor.MiddleCenter);
            ((RectTransform)result.starLabel.transform).anchorMin = new Vector2(0.42f, 0f);
            ((RectTransform)result.starLabel.transform).offsetMax = new Vector2(-12f, 0f);
            result.starLabel.resizeTextForBestFit = true; // "+10" stays on one line: smaller, never wrapped
            result.starLabel.resizeTextMinSize = UiFactory.Small;
            result.starLabel.resizeTextMaxSize = UiFactory.Large;
            badge.gameObject.SetActive(false);
            result.starBadge = badge.gameObject;
            badge.anchoredPosition = new Vector2(-187, 0);
            var coins = UiFactory.Rect("coins", card, new Vector2(0.5f, 0.6f), new Vector2(0.5f, 0.6f));
            coins.sizeDelta = new Vector2(340, 170);
            coins.anchoredPosition = new Vector2(187, 0);
            coins.gameObject.AddComponent<SpringPulse>();
            UiFactory.Fill(coins, UiFactory.Surface);
            coins.gameObject.AddComponent<RoundedCard>();
            var coin = UiFactory.Rect("icon", coins, new Vector2(0.08f, 0.12f), new Vector2(0.5f, 0.88f)).gameObject.AddComponent<Image>();
            coin.sprite = PlaceholderArt.Coin();
            coin.preserveAspect = true;
            coin.raycastTarget = false;
            result.coinLabel = UiFactory.Label("label", coins, "+10", UiFactory.Large, PlaceholderArt.Ink, TextAnchor.MiddleCenter);
            ((RectTransform)result.coinLabel.transform).anchorMin = new Vector2(0.42f, 0f);
            ((RectTransform)result.coinLabel.transform).offsetMax = new Vector2(-12f, 0f);
            result.coinLabel.resizeTextForBestFit = true; // "+10" stays on one line: smaller, never wrapped
            result.coinLabel.resizeTextMinSize = UiFactory.Small;
            result.coinLabel.resizeTextMaxSize = UiFactory.Large;
            coins.gameObject.SetActive(false);
            result.coinBadge = coins.gameObject;

            // A loss: the goals that were left, one chip each, centred.
            var goals = UiFactory.Rect("goals", card, new Vector2(0.5f, 0.6f), new Vector2(0.5f, 0.6f));
            var row = goals.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.spacing = 24;
            row.childAlignment = TextAnchor.MiddleCenter;
            row.childControlWidth = false;
            row.childControlHeight = false;
            row.childForceExpandWidth = false;
            row.childForceExpandHeight = false;
            var fit = goals.gameObject.AddComponent<ContentSizeFitter>();
            fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            goals.gameObject.SetActive(false);
            result.goalRow = goals;

            // Three buttons at most, from the bottom up.
            const float buttonHeight = 132f, buttonGap = 20f, pad = 56f;
            var buttons = UiFactory.Rect("buttons", card, new Vector2(0, 0), new Vector2(1, 0), new Vector2(pad, pad),
                new Vector2(-pad, pad + 3 * buttonHeight + 2 * buttonGap));
            UiFactory.Column(buttons, buttonGap).childAlignment = TextAnchor.LowerCenter;
            result.primary = UiFactory.Button("primary", buttons, "", PlaceholderArt.Accent, Color.white);
            result.primary.gameObject.AddComponent<RoundedCard>();
            CostTag(result.primary, Color.white);
            result.secondary = UiFactory.Button("secondary", buttons, "", UiFactory.Surface, PlaceholderArt.Ink);
            result.secondary.gameObject.AddComponent<RoundedCard>();
            CostTag(result.secondary, PlaceholderArt.Ink);
            result.tertiary = UiFactory.Button("tertiary", buttons, "", UiFactory.Surface, PlaceholderArt.Ink);
            result.tertiary.gameObject.AddComponent<RoundedCard>();
            CostTag(result.tertiary, PlaceholderArt.Ink);
            result.tertiary.gameObject.SetActive(false);

            // On a loss: the coins in hand, just above the buttons, next to the offer that spends them.
            var balance = UiFactory.Rect("coins in hand", card, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f));
            balance.pivot = new Vector2(0.5f, 0f);
            balance.sizeDelta = new Vector2(240, 72);
            balance.anchoredPosition = new Vector2(0, pad + 3 * buttonHeight + 2 * buttonGap + 24f);
            UiFactory.Fill(balance, UiFactory.Surface);
            balance.gameObject.AddComponent<RoundedCard>();
            var balanceCoin = UiFactory.Rect("icon", balance, new Vector2(0.06f, 0.12f), new Vector2(0.36f, 0.88f)).gameObject.AddComponent<Image>();
            balanceCoin.sprite = PlaceholderArt.Coin();
            balanceCoin.preserveAspect = true;
            balanceCoin.raycastTarget = false;
            result.coinBalanceLabel = UiFactory.Label("count", balance, "0", UiFactory.Small, PlaceholderArt.Ink, TextAnchor.MiddleCenter);
            ((RectTransform)result.coinBalanceLabel.transform).anchorMin = new Vector2(0.34f, 0f);
            balance.gameObject.SetActive(false);
            result.coinBalance = balance.gameObject;

            result.confetti = confetti;
            screen.gameObject.SetActive(false);
            return result;
        }

        /// <summary>
        /// A price tag at a button's right end: an icon (coin or heart) and a short text ("90", "-1"). The result card sets
        /// it per offer (ResultPanel.Set) and hides it on a free action, so the cost is read where the choice is made.
        /// </summary>
        private static void CostTag(Button b, Color ink)
        {
            var tag = UiFactory.Rect("cost", b.transform, new Vector2(1f, 0f), new Vector2(1f, 1f));
            tag.pivot = new Vector2(1f, 0.5f);
            tag.sizeDelta = new Vector2(170f, 0f);
            tag.anchoredPosition = new Vector2(-36f, 0f);
            var icon = UiFactory.Rect("icon", tag, new Vector2(0f, 0.2f), new Vector2(0.44f, 0.8f)).gameObject.AddComponent<Image>();
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            var text = UiFactory.Label("text", tag, "", UiFactory.Small, ink, TextAnchor.MiddleLeft);
            text.rectTransform.anchorMin = new Vector2(0.48f, 0f);
            tag.gameObject.SetActive(false);
        }
    }
}
