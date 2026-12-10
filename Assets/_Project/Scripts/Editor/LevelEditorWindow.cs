using System;
using System.Collections.Generic;
using Match3.Core;
using Match3.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Match3.EditorTools
{
    /// <summary>Match3 ▸ Level Editor: paint the selected LevelAsset's board, set goals, validate, play it.</summary>
    public sealed class LevelEditorWindow : EditorWindow
    {
        private static readonly (string label, string token)[] Brushes =
        {
            ("Hücre", "_"), ("Boşluk", "."), ("Karton 1", "1"), ("Karton 2", "2"), ("Karton 3", "3"), ("Karanlık", "!"), ("Perde", "#"), ("Film bandı", "~"), ("Film kutusu", "Q"),
            ("Kırmızı", "R"), ("Sarı", "Y"), ("Mavi", "B"), ("Yeşil", "G"), ("Mor", "P"),
            ("Jel kırmızı", "r"), ("Jel sarı", "y"), ("Jel mavi", "b"), ("Jel yeşil", "g"), ("Jel mor", "p"), ("Kum torbası", "S"),
            ("Spot —", "H"), ("Spot |", "V"), ("Drone", "D"), ("Pirotekni", "X"), ("Klaket", "K"), ("Sil", "_"),
        };

        private LevelAsset level;
        private int brush;
        private Vector2 scroll;

        [MenuItem("Match3/Level Editor")]
        public static void Open() => GetWindow<LevelEditorWindow>("Seviye Editörü");

        private void OnSelectionChange()
        {
            if (Selection.activeObject is LevelAsset selected)
            {
                level = selected;
                Repaint();
            }
        }

        private void OnGUI()
        {
            level = (LevelAsset)EditorGUILayout.ObjectField("Seviye", level, typeof(LevelAsset), false);
            if (level == null)
            {
                EditorGUILayout.HelpBox("Project penceresinde bir LevelAsset seçin.", MessageType.Info);
                return;
            }

            scroll = EditorGUILayout.BeginScrollView(scroll);
            EditorGUI.BeginChangeCheck();
            var levelName = EditorGUILayout.TextField("Ad", level.levelName);
            var width = EditorGUILayout.IntSlider("Genişlik", level.width, 1, 9);
            var height = EditorGUILayout.IntSlider("Yükseklik", level.height, 1, 11);
            var colors = EditorGUILayout.IntSlider("Renk sayısı", level.colorCount, 4, 5);
            var moves = Mathf.Max(1, EditorGUILayout.IntField("Hamle", level.moves));
            var machines = Mathf.Clamp(EditorGUILayout.IntField("Mısır makinesi hakkı", level.machines), 0, 9);
            EditorGUILayout.BeginHorizontal();
            var seed = (uint)Mathf.Max(0, EditorGUILayout.LongField("Seed", level.seed));
            if (GUILayout.Button("Yeni seed", GUILayout.Width(90))) seed = (uint)(DateTime.Now.Ticks & 0x7FFFFFFF);
            EditorGUILayout.EndHorizontal();
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(level, "Seviye ayarı");
                level.levelName = levelName;
                level.colorCount = colors;
                level.moves = moves;
                level.machines = machines;
                level.seed = seed;
                if (width != level.width || height != level.height || !Parses(level.layout, level.width, level.height))
                {
                    level.width = width;
                    level.height = height;
                    level.layout = LayoutEditing.Resize(level.layout, width, height);
                }
                EditorUtility.SetDirty(level);
            }
            if (!Parses(level.layout, level.width, level.height))
            {
                Undo.RecordObject(level, "Düzeni onar");
                level.layout = LayoutEditing.Resize(level.layout, level.width, level.height);
                EditorUtility.SetDirty(level);
            }

            DrawGoals();
            EditorGUILayout.Space();
            brush = GUILayout.SelectionGrid(brush, Array.ConvertAll(Brushes, b => b.label), 6);
            DrawGrid();
            EditorGUILayout.Space();

            var errors = LevelValidator.Validate(level.ToLevelData());
            foreach (var e in errors) EditorGUILayout.HelpBox(e, MessageType.Error);
            using (new EditorGUI.DisabledScope(errors.Count > 0 || EditorApplication.isPlayingOrWillChangePlaymode))
            {
                if (GUILayout.Button("Bu seviyeyi oyna", GUILayout.Height(32))) Play();
            }
            EditorGUILayout.EndScrollView();
        }

        private void DrawGoals()
        {
            EditorGUILayout.LabelField("Hedefler", EditorStyles.boldLabel);
            for (var i = 0; i < level.goals.Count; i++)
            {
                var g = level.goals[i];
                EditorGUILayout.BeginHorizontal();
                EditorGUI.BeginChangeCheck();
                var type = (GoalType)EditorGUILayout.EnumPopup(g.type);
                var color = g.type == GoalType.CollectColor ? (PieceColor)EditorGUILayout.EnumPopup(g.color) : g.color;
                var target = g.type == GoalType.LightAllDark ? g.target : EditorGUILayout.IntField(g.target, GUILayout.Width(60));
                var remove = GUILayout.Button("Kaldır", GUILayout.Width(60));
                if (EditorGUI.EndChangeCheck() || remove)
                {
                    Undo.RecordObject(level, "Hedef");
                    if (remove) level.goals.RemoveAt(i);
                    else
                    {
                        g.type = type;
                        g.color = color;
                        g.target = target;
                    }
                    EditorUtility.SetDirty(level);
                }
                EditorGUILayout.EndHorizontal();
                if (remove) break;
            }
            using (new EditorGUI.DisabledScope(level.goals.Count >= 3))
            {
                if (GUILayout.Button("Hedef ekle"))
                {
                    Undo.RecordObject(level, "Hedef ekle");
                    level.goals.Add(new GoalEntry());
                    EditorUtility.SetDirty(level);
                }
            }
        }

        private void DrawGrid()
        {
            const float size = 36f;
            var rect = GUILayoutUtility.GetRect(level.width * size, level.height * size, GUILayout.ExpandWidth(false));
            var board = BoardText.Parse(level.layout);
            var e = Event.current;
            for (var y = 0; y < level.height; y++)
            for (var x = 0; x < level.width; x++)
            {
                var p = new GridPos(x, y);
                var cellRect = new Rect(rect.x + x * size, rect.y + (level.height - 1 - y) * size, size - 2, size - 2);
                var cell = board[p];
                EditorGUI.DrawRect(cellRect, CellColor(cell));
                if (cell.Piece != null)
                {
                    var inner = new Rect(cellRect.x + 6, cellRect.y + 6, cellRect.width - 12, cellRect.height - 12);
                    EditorGUI.DrawRect(inner, cell.Piece.IsProp ? new Color(0.72f, 0.72f, 0.74f) : cell.Piece.IsSpecial ? PlaceholderArt.Ink : PlaceholderArt.ColorOf(cell.Piece.Color));
                    if (cell.Piece.IsSpecial || cell.Piece.IsProp) GUI.Label(inner, cell.Piece.IsProp ? "Q" : Token(cell), EditorStyles.whiteMiniLabel);
                }
                if (cell.Cardboard > 0) GUI.Label(cellRect, cell.Cardboard.ToString(), EditorStyles.centeredGreyMiniLabel);
                if (cell.Gel != null)
                {
                    // Gel: a dark frame round a sheet of its colour.
                    var sheet = new Rect(cellRect.x + 5, cellRect.y + 5, cellRect.width - 10, cellRect.height - 10);
                    EditorGUI.DrawRect(sheet, Color.Lerp(PlaceholderArt.ColorOf(cell.Gel.Value), Color.white, 0.35f));
                    GUI.Label(sheet, "J", EditorStyles.centeredGreyMiniLabel);
                }
                if (cell.Sandbag) GUI.Label(cellRect, "KT", EditorStyles.whiteMiniLabel);
                if (cell.Curtain)
                {
                    // Curtain: two red drapes down the sides of the cell.
                    var drape = new Color(0.64f, 0.1f, 0.18f);
                    EditorGUI.DrawRect(new Rect(cellRect.x, cellRect.y, 6, cellRect.height), drape);
                    EditorGUI.DrawRect(new Rect(cellRect.xMax - 6, cellRect.y, 6, cellRect.height), drape);
                }
                if (cell.Tape > 0)
                {
                    // Film tape: one dark band across the cell per layer.
                    for (var t = 0; t < cell.Tape; t++)
                        EditorGUI.DrawRect(new Rect(cellRect.x, cellRect.y + cellRect.height * (0.3f + 0.3f * t), cellRect.width, 4), PlaceholderArt.Ink);
                }
                if ((e.type == EventType.MouseDown || e.type == EventType.MouseDrag) && e.button == 0 && cellRect.Contains(e.mousePosition))
                {
                    ApplyBrush(p, e.type == EventType.MouseDrag);
                    e.Use();
                }
            }
        }

        private GridPos? lastDragCell;

        private void ApplyBrush(GridPos p, bool drag)
        {
            if (drag && lastDragCell == p) return;
            lastDragCell = p;
            Undo.RecordObject(level, "Boya");
            var token = Brushes[brush].token;
            level.layout = token == "!" ? LayoutEditing.ToggleDark(level.layout, p)
                : token == "#" ? LayoutEditing.ToggleCurtain(level.layout, p)
                : token == "~" ? LayoutEditing.ToggleTape(level.layout, p)
                : LayoutEditing.Paint(level.layout, p, token);
            EditorUtility.SetDirty(level);
            Repaint();
        }

        private static Color CellColor(Cell cell)
        {
            if (cell.Kind == CellKind.Gap) return new Color(0.2f, 0.2f, 0.2f, 0.25f);
            if (cell.Cardboard > 0) return new Color(0.66f, 0.48f, 0.31f);
            if (cell.Gel != null) return new Color(0.23f, 0.23f, 0.24f); // the gel's frame
            if (cell.Sandbag) return new Color(0.33f, 0.38f, 0.23f);
            return cell.Dark ? new Color(0.25f, 0.25f, 0.3f) : PlaceholderArt.CellTone;
        }

        private static string Token(Cell cell)
        {
            switch (cell.Piece.Special)
            {
                case SpecialKind.Spotlight: return cell.Piece.Axis == LineAxis.Horizontal ? "H" : "V";
                case SpecialKind.Drone: return "D";
                case SpecialKind.Pyro: return "X";
                default: return "K";
            }
        }

        private static bool Parses(string layout, int width, int height)
        {
            try
            {
                var b = BoardText.Parse(layout);
                return b.Width == width && b.Height == height;
            }
            catch (FormatException)
            {
                return false;
            }
        }

        private void Play()
        {
            AssetDatabase.SaveAssets();
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            PlayOverride.LevelAssetPath = AssetDatabase.GetAssetPath(level);
            EditorSceneManager.OpenScene(SceneBuilder.ScenePath);
            EditorApplication.EnterPlaymode();
        }
    }
}
