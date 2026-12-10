using System.Collections.Generic;
using System.IO;
using Match3.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Match3.Game
{
    /// <summary>
    /// The Art Lab's panel (a developer tool): one row per piece and special, each version found in the art repository
    /// shown on a cream and an unlit tile. Tapping a version puts it on the lab board above; "Use" approves it into the
    /// game. Closing puts back the approved art.
    /// </summary>
    public sealed class ArtLabView : MonoBehaviour
    {
        /// <summary>The share of the screen height the panel takes at the bottom.</summary>
        public const float Share = 0.42f;

        // Every colour, the four specials and a band of unlit tiles; no three in a row anywhere.
        private const string Layout =
            "R Y B G P R Y\n" +
            "B G P R Y B G\n" +
            "Y H B D P X G\n" +
            "P R K G Y V R\n" +
            "G B R Y P G B\n" +
            "R! Y! B! G! P! R! Y!\n" +
            "B! G! P! R! Y! B! G!\n" +
            "Y! P! R! B! G! Y! P!";

        private sealed class Row
        {
            public ArtLab.Entry entry;
            public readonly Dictionary<int, Button> cells = new Dictionary<int, Button>();
            public readonly Dictionary<int, Outline> marks = new Dictionary<int, Outline>();
            public Text status;
            public Button use;
            public int approved, previewing;
        }

        private readonly List<Row> rows = new List<Row>();
        private AppFlow flow;
        private string root;
        private RectTransform content;
        private string prompts; // the art repository's PROMPTS.md: what each version is

        /// <summary>The lab board: every colour, all four specials and unlit tiles, with moves to spare.</summary>
        public static LevelAsset LabLevel()
        {
            var level = ScriptableObject.CreateInstance<LevelAsset>();
            level.levelName = "Art Lab";
            level.width = 7;
            level.height = 8;
            level.layout = Layout;
            level.colorCount = 5;
            level.moves = 999;
            level.machines = 0;
            level.goals = new List<GoalEntry> { new GoalEntry { type = GoalType.CollectColor, color = PieceColor.Red, target = 9999 } };
            level.seed = 7;
            return level;
        }

        public static ArtLabView Create(Transform parent)
        {
            var rt = UiFactory.Rect("Art Lab", parent, Vector2.zero, new Vector2(1f, Share));
            UiFactory.Fill(rt, new Color(PlaceholderArt.Ink.r, PlaceholderArt.Ink.g, PlaceholderArt.Ink.b, 0.96f));
            return rt.gameObject.AddComponent<ArtLabView>();
        }

        /// <summary>The cell of a version in an entry's row, or null.</summary>
        public Button Cell(ArtLab.Entry entry, int version)
        {
            foreach (var r in rows)
                if (r.entry.Id == entry.Id && r.cells.TryGetValue(version, out var b)) return b;
            return null;
        }

        public void Open(AppFlow appFlow, string repo)
        {
            flow = appFlow;
            root = repo;
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            Build();
        }

        public void Close()
        {
            PlaceholderArt.ClearOverrides();
            gameObject.SetActive(false);
            if (flow != null) flow.CloseArtLab();
        }

        private void Build()
        {
            foreach (Transform child in transform) Destroy(child.gameObject);
            rows.Clear();

            var header = UiFactory.Rect("header", transform, new Vector2(0f, 1f), new Vector2(1f, 1f));
            header.pivot = new Vector2(0.5f, 1f);
            header.sizeDelta = new Vector2(0f, 110f);
            var title = (RectTransform)UiFactory.Label("title", header, "Art Lab", UiFactory.Small, PlaceholderArt.Ground).transform;
            title.offsetMin = new Vector2(32f, 0f);
            var close = UiFactory.Button("close", header, "Close", UiFactory.Surface, PlaceholderArt.Ink, 84f);
            var crt = (RectTransform)close.transform;
            crt.anchorMin = crt.anchorMax = new Vector2(1f, 0.5f);
            crt.pivot = new Vector2(1f, 0.5f);
            crt.sizeDelta = new Vector2(200f, 84f);
            crt.anchoredPosition = new Vector2(-24f, 0f);
            close.onClick.AddListener(Close);

            // The rows scroll under the header.
            var viewport = UiFactory.Rect("viewport", transform, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(0f, -110f));
            viewport.gameObject.AddComponent<RectMask2D>();
            UiFactory.Fill(viewport, new Color(0f, 0f, 0f, 0f)); // something to drag on
            content = UiFactory.Rect("rows", viewport, new Vector2(0f, 1f), new Vector2(1f, 1f));
            content.pivot = new Vector2(0.5f, 1f);
            var column = content.gameObject.AddComponent<VerticalLayoutGroup>();
            column.spacing = 12f;
            column.padding = new RectOffset(16, 16, 8, 24);
            column.childControlHeight = true;
            column.childControlWidth = true;
            column.childForceExpandHeight = false;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.content = content;
            scroll.viewport = viewport;
            scroll.horizontal = false;

            var approvedPath = Path.Combine(root, "APPROVED.md");
            var record = File.Exists(approvedPath) ? File.ReadAllText(approvedPath) : "";
            var promptsPath = Path.Combine(root, "PROMPTS.md");
            prompts = File.Exists(promptsPath) ? File.ReadAllText(promptsPath) : "";
            foreach (var entry in ArtLab.Entries) AddRow(entry, record);
        }

        private void AddRow(ArtLab.Entry entry, string record)
        {
            var versions = ArtLab.Versions(entry, root);
            var row = new Row { entry = entry, approved = ArtLab.ApprovedVersion(record, entry.Id) };
            row.previewing = row.approved;
            rows.Add(row);

            var rt = UiFactory.Rect(entry.Id, content, Vector2.zero, Vector2.zero);
            var le = rt.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = 250f;
            UiFactory.Fill(rt, new Color(1f, 1f, 1f, 0.06f));

            // Left: what it is, what the game uses, and "Use" for the version on the board.
            var side = UiFactory.Rect("side", rt, Vector2.zero, new Vector2(0f, 1f));
            side.pivot = new Vector2(0f, 0.5f);
            side.sizeDelta = new Vector2(230f, 0f);
            var name = (RectTransform)UiFactory.Label("name", side, entry.Id.Replace("piece_", "").Replace("special_", "").Replace("_h", ""),
                UiFactory.Small, PlaceholderArt.Ground, TextAnchor.UpperLeft).transform;
            name.offsetMin = new Vector2(16f, 0f);
            name.offsetMax = new Vector2(0f, -16f);
            row.status = UiFactory.Label("status", side, "", 30, new Color(0.95f, 0.76f, 0.19f), TextAnchor.MiddleLeft);
            ((RectTransform)row.status.transform).offsetMin = new Vector2(16f, 0f);
            row.use = UiFactory.Button("use", side, "Use", PlaceholderArt.Accent, Color.white, 76f);
            var urt = (RectTransform)row.use.transform;
            urt.anchorMin = urt.anchorMax = new Vector2(0f, 0f);
            urt.pivot = new Vector2(0f, 0f);
            urt.sizeDelta = new Vector2(200f, 76f);
            urt.anchoredPosition = new Vector2(16f, 16f);
            row.use.onClick.AddListener(() => Approve(row));

            // Right: one cell per version, the piece on a cream tile over the same piece on an unlit tile.
            var cells = UiFactory.Rect("versions", rt, Vector2.zero, Vector2.one, new Vector2(240f, 8f), new Vector2(-8f, -8f));
            var line = cells.gameObject.AddComponent<HorizontalLayoutGroup>();
            line.spacing = 10f;
            line.childControlWidth = false;
            line.childControlHeight = false;
            line.childForceExpandWidth = false;
            line.childAlignment = TextAnchor.MiddleLeft;
            if (versions.Count == 0)
                UiFactory.Label("none", cells, "No versions in " + entry.RepoFolder + "/", 30, PlaceholderArt.Ground);
            // Narrower cells when there are many versions, so every one stays on the row.
            var room = ((RectTransform)transform).rect.width - 240f - 32f - 16f;
            var width = versions.Count == 0 ? 112f : Mathf.Clamp((room - line.spacing * (versions.Count - 1)) / versions.Count, 64f, 112f);
            var labels = ArtLab.Labels(prompts, entry.Id);
            foreach (var v in versions) AddCell(row, cells, v, width, labels.TryGetValue(v, out var what) ? what : null);
            Refresh(row);
        }

        private void AddCell(Row row, Transform parent, int version, float width, string what)
        {
            var sprite = ArtLab.Load(ArtLab.FileFor(row.entry, row.entry.Id, version, root));
            var cell = UiFactory.Rect("v" + version, parent, Vector2.zero, Vector2.zero);
            cell.sizeDelta = new Vector2(width, 234f);
            var hit = UiFactory.Fill(cell, new Color(1f, 1f, 1f, 0.02f));
            Tile(cell, "light", PlaceholderArt.Cell(), sprite, new Vector2(0f, 0.6f), Vector2.one);
            Tile(cell, "dark", PlaceholderArt.DarkOverlay(), sprite, new Vector2(0f, 0.2f), new Vector2(1f, 0.59f)); // the bottom fifth holds the version and its name
            var label = UiFactory.Label("label", cell, what == null ? $"v{version:00}" : $"v{version:00}\n{what}", what == null ? 26 : 20,
                PlaceholderArt.Ground, TextAnchor.LowerCenter);
            label.raycastTarget = false;
            var mark = cell.gameObject.AddComponent<Outline>();
            mark.effectColor = PlaceholderArt.Accent;
            mark.effectDistance = new Vector2(5f, -5f);
            var b = cell.gameObject.AddComponent<Button>();
            b.transition = Selectable.Transition.None;
            b.targetGraphic = hit;
            cell.gameObject.AddComponent<SpringPress>();
            b.onClick.AddListener(() => Preview(row, version));
            row.cells[version] = b;
            row.marks[version] = mark;
        }

        private static void Tile(Transform cell, string name, Sprite tile, Sprite piece, Vector2 min, Vector2 max)
        {
            // The fitter takes over its own anchors (it fills its parent), so it sits in a holder that keeps the band.
            var band = UiFactory.Rect(name, cell, min, max);
            var back = UiFactory.Stretch("tile", band);
            var square = back.gameObject.AddComponent<AspectRatioFitter>();
            square.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            var bg = back.gameObject.AddComponent<Image>();
            bg.sprite = tile;
            bg.raycastTarget = false;
            var art = UiFactory.Stretch("art", back).gameObject.AddComponent<Image>();
            art.sprite = piece;
            art.preserveAspect = true;
            art.raycastTarget = false;
        }

        private void Preview(Row row, int version)
        {
            ArtLab.Preview(row.entry, version, root);
            row.previewing = version;
            Refresh(row);
            // The board is drawn again from the game's state, now with this version.
            flow.controller.ApplyScreen(new Vector2(Screen.width, Screen.height), Screen.safeArea);
        }

        private void Approve(Row row)
        {
            if (row.previewing <= 0 || row.previewing == row.approved) return;
            ArtLab.Approve(row.entry, row.previewing, root, ArtLab.GameResources);
#if UNITY_EDITOR
            UnityEditor.AssetDatabase.Refresh();
#endif
            row.approved = row.previewing;
            Refresh(row);
        }

        private static void Refresh(Row row)
        {
            row.status.text = row.approved > 0 ? $"in game: v{row.approved:00}" : "in game: none";
            foreach (var pair in row.marks) pair.Value.enabled = pair.Key == row.previewing;
            row.use.interactable = row.previewing > 0 && row.previewing != row.approved;
            row.use.targetGraphic.color = row.use.interactable ? PlaceholderArt.Accent : new Color(1f, 1f, 1f, 0.12f);
            UiFactory.SetLabel(row.use, row.use.interactable ? $"Use v{row.previewing:00}" : "Use");
        }
    }
}
