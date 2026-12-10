using System.Collections.Generic;
using System.Linq;
using Match3.Core;
using Match3.Game;
using UnityEditor;
using UnityEngine;

namespace Match3.EditorTools
{
    /// <summary>
    /// Writes the fifteen demo levels of docs/design/level-plan.md: three episodes of five, one film genre on the cinema
    /// screen each. Levels 1–4 stage one special each for the guided hand (spotlight, stunt pigeon, pyro, clapper) on pinned
    /// seeds; every fifth level is a Premiere with ready-made specials to swap together (Level 15, the last, is the grand
    /// finale). Levels 6–14 bring the obstacles one or two levels apart; Level 12 is Hard, Level 14 Super Hard.
    /// Obstacle goals always ask for every obstacle on the board. Runs of blocking obstacles are at most two wide (or sit
    /// on the floor) so the cells under them can refill; gaps only at the edges of a column.
    /// Collect amounts and moves come from the greedy autoplayer on tuning seeds (Seed+1000+k), set at each level's target
    /// win rate; LevelDifficultyTests keeps the curve on other seeds. Overwrites the assets; tweak them later in the level editor.
    /// </summary>
    public static class DefaultLevels
    {
        public const string Folder = "Assets/_Project/Levels";

        private sealed class Def
        {
            public string Layout;
            public int Colors, Moves;
            public GoalEntry[] Goals;
            public bool Hard, SuperHard;
            /// <summary>0 = the default (index × 7 + 1). Levels 1–4 pin one whose opening board offers exactly the staged special.</summary>
            public uint Seed;
        }

        private static GoalEntry Collect(PieceColor c, int n) => new GoalEntry { type = GoalType.CollectColor, color = c, target = n };
        private static GoalEntry Cardboard(int n) => new GoalEntry { type = GoalType.ClearCardboard, target = n };
        private static GoalEntry Dark(int n) => new GoalEntry { type = GoalType.LightAllDark, target = n };
        private static GoalEntry Curtains(int n) => new GoalEntry { type = GoalType.OpenCurtains, target = n };
        private static GoalEntry Tape(int n) => new GoalEntry { type = GoalType.CutTape, target = n };
        private static GoalEntry Props(int n) => new GoalEntry { type = GoalType.DropProps, target = n };

        private static string Rows(params string[] rows) => string.Join("\n", rows);

        private static readonly Def[] Defs =
        {
            // ---- Episode 1 (1–5), western on the screen: one special a level, then the first combo; rectangles.
            // 1 — spotlight: a staged four, the hand shows it
            new Def
            {
                Layout = Rows(
                    "_ _ _ _ _ _ _",
                    "_ _ _ _ _ _ _",
                    "_ _ _ _ _ _ _",
                    "_ R R Y R _ _",
                    "_ _ _ R _ _ _",
                    "_ _ _ _ _ _ _",
                    "_ _ _ _ _ _ _"),
                Colors = 4, Moves = 24, Goals = new[] { Collect(PieceColor.Red, 65) }, Seed = 5,
            },
            // 2 — stunt pigeon: a staged square
            new Def
            {
                Layout = Rows(
                    "_ _ _ _ _ _ _",
                    "_ _ _ _ _ _ _",
                    "_ _ _ _ _ _ _",
                    "_ _ G G _ _ _",
                    "_ _ G B G _ _",
                    "_ _ _ _ _ _ _",
                    "_ _ _ _ _ _ _",
                    "_ _ _ _ _ _ _"),
                Colors = 4, Moves = 24, Goals = new[] { Collect(PieceColor.Green, 70), Collect(PieceColor.Blue, 70) }, Seed = 36,
            },
            // 3 — pyro: a staged L
            new Def
            {
                Layout = Rows(
                    ". _ _ _ _ _ _ .",
                    "_ _ _ _ _ _ _ _",
                    "_ _ Y _ _ _ _ _",
                    "_ _ Y _ _ _ _ _",
                    "_ _ B Y Y _ _ _",
                    "_ _ Y _ _ _ _ _",
                    "_ _ _ _ _ _ _ _",
                    ". _ _ _ _ _ _ ."),
                Colors = 4, Moves = 25, Goals = new[] { Collect(PieceColor.Yellow, 100), Collect(PieceColor.Red, 100) }, Seed = 1,
            },
            // 4 — clapper: a staged five
            new Def
            {
                Layout = Rows(
                    "_ _ _ _ _ _ _ _",
                    "_ _ _ _ _ _ _ _",
                    "_ _ _ _ _ _ _ _",
                    "_ P P B P P _ _",
                    "_ _ _ P _ _ _ _",
                    "_ _ _ _ _ _ _ _",
                    "_ _ _ _ _ _ _ _",
                    "_ _ _ _ _ _ _ _"),
                Colors = 4, Moves = 25, Goals = new[] { Collect(PieceColor.Blue, 90), Collect(PieceColor.Green, 90) }, Seed = 1,
            },
            // 5 — Premiere: two spotlights crossed; cardboard flats arrive
            new Def
            {
                Layout = Rows(
                    "_ _ _ _ _ _ _ _",
                    "_ _ _ _ _ _ _ _",
                    "_ 1 1 _ _ 1 1 _",
                    "_ _ _ _ _ _ _ _",
                    "_ _ _ H V _ _ _",
                    "_ _ _ _ _ _ _ _",
                    "_ _ _ _ _ _ _ _",
                    "_ _ _ _ _ _ _ _",
                    "2 2 2 2 2 2 2 2"),
                Colors = 4, Moves = 24, Goals = new[] { Cardboard(12), Collect(PieceColor.Red, 70) },
            },
            // ---- Episode 2 (6–10), space on the screen: unlit stage, thick cardboard, curtains; octagons and diamonds.
            // 6 — unlit stage: a dark block in an octagon
            new Def
            {
                Layout = Rows(
                    ". _ _ _ _ _ _ .",
                    "_ _ _ _ _ _ _ _",
                    "_ _ _! _! _! _! _ _",
                    "_ _ _! _! _! _! _ _",
                    "_ _ _! _! _! _! _ _",
                    "_ _ _! _! _! _! _ _",
                    "_ _ _ _ _ _ _ _",
                    ". _ _ _ _ _ _ ."),
                Colors = 4, Moves = 26, Goals = new[] { Dark(16), Collect(PieceColor.Red, 105) },
            },
            // 7 — three-layer cardboard round an unlit diamond; the popcorn machine arrives
            new Def
            {
                Layout = Rows(
                    ". . . _ _ _ . . .",
                    ". . _ _ _ _ _ . .",
                    ". _ _ _ _ _ _ _ .",
                    "_ _ _ 3 _ 3 _ _ _",
                    "_ _! _! _ _ _ _! _! _",
                    "_ _ _ 3 _ 3 _ _ _",
                    ". _ _ _ _ _ _ _ .",
                    ". . _ _ _ _ _ . .",
                    ". . . _ _ _ . . ."),
                Colors = 4, Moves = 25, Goals = new[] { Cardboard(4), Dark(4), Collect(PieceColor.Blue, 105) },
            },
            // 8 — curtains, a spotlight and a pyro behind two of them
            new Def
            {
                Layout = Rows(
                    ". _ _ _ _ _ _ .",
                    "_ _ _ _ _ _ _ _",
                    "_ _# _# _ _ _# _# _",
                    "_ _ _ _ _ _ _ _",
                    "_ _ H# _ _ _ X# _",
                    "_ _ _ _ _ _ _ _",
                    "_ _# _# _ _ _# _# _",
                    "_ _ _ _ _ _ _ _",
                    ". _ _ _ _ _ _ ."),
                Colors = 4, Moves = 25, Goals = new[] { Curtains(10), Collect(PieceColor.Green, 140) },
            },
            // 9 — curtains round an unlit core, five colours
            new Def
            {
                Layout = Rows(
                    ". . _ _ _ _ . .",
                    ". _ _ _ _ _ _ .",
                    "_ _ _# _ _ _# _ _",
                    "_ _! _! _ _ _! _! _",
                    "_ _! _! _ _ _! _! _",
                    "_ _ _# _ _ _# _ _",
                    ". _ _ _ _ _ _ .",
                    ". . _ _ _ _ . ."),
                Colors = 5, Moves = 24, Goals = new[] { Curtains(4), Dark(8), Collect(PieceColor.Yellow, 30) },
            },
            // 10 — Premiere: a stunt pigeon carries a pyro
            new Def
            {
                Layout = Rows(
                    ". _ _ _ _ _ _ .",
                    "_ _ _ _ _ _ _ _",
                    "_ _ _ _ _ _ _ _",
                    "_ _ _ D X _ _ _",
                    "_ _ _ _ _ _ _ _",
                    "_ _ _ _ _ _ _ _",
                    "_ _ H _ _ V _ _",
                    "_ _ _ _ _ _ _ _",
                    ". _ _ _ _ _ _ ."),
                Colors = 4, Moves = 22, Goals = new[] { Collect(PieceColor.Red, 100), Collect(PieceColor.Blue, 100) },
            },
            // ---- Episode 3 (11–15), jungle on the screen: film tape and lost props; stepped boards and notches.
            // 11 — film tape: single knots under a stepped canopy
            new Def
            {
                Layout = Rows(
                    ". . _ _ _ _ . .",
                    ". _ _ _ _ _ _ .",
                    "_ _ _ _ _ _ _ _",
                    "_ _~ _ _ _ _ _~ _",
                    "_ _ _ _ _ _ _ _",
                    "_ _ _ _~ _~ _ _ _",
                    "_ _ _ _ _ _ _ _",
                    "_ _~ _ _ _ _ _~ _",
                    "_ _ _ _ _ _ _ _"),
                Colors = 4, Moves = 25, Goals = new[] { Tape(6), Collect(PieceColor.Red, 120) },
            },
            // 12 — Hard: double tape and curtains round a notch
            new Def
            {
                Layout = Rows(
                    "_ _ _ . . _ _ _",
                    "_ _ _ _ _ _ _ _",
                    "_ _= _ _ _ _ _= _",
                    "_ _ _# _ _ _# _ _",
                    "_ _ _ _ _ _ _ _",
                    "_ _ _ _ _ _ _ _",
                    "_ _ _ _= _= _ _ _",
                    "_ _ _ _ _ _ _ _",
                    "_ _# _ _ _ _ _# _",
                    "_ _ _ _ _ _ _ _"),
                Colors = 5, Moves = 22, Goals = new[] { Tape(8), Curtains(4), Collect(PieceColor.Purple, 60) }, Hard = true,
            },
            // 13 — lost props: two film cans down the steps
            new Def
            {
                Layout = Rows(
                    "_ _ _ _ _ _ _ _",
                    "_ _ Q _ _ Q _ _",
                    "_ _ _ _ _ _ _ _",
                    "_ _ _ _ _ _ _ _",
                    "_ _ _ _ _ _ _ _",
                    "_ _ _ _ _ _ _ _",
                    ". _ _ _ _ _ _ .",
                    ". . _ _ _ _ . ."),
                Colors = 4, Moves = 24, Goals = new[] { Props(2), Collect(PieceColor.Yellow, 105) },
            },
            // 14 — Super Hard: cans over double tape into an unlit pit
            new Def
            {
                Layout = Rows(
                    "_ _ Q _ _ _ Q _ _",
                    "_ _ _ _ _ _ _ _ _",
                    "_ _= _ _ _ _ _ _= _",
                    "_ _ _ _ _= _ _ _ _",
                    "_ _ _ _ _ _ _ _ _",
                    "_ _ _ _ _ _ _ _ _",
                    "_! _ _ _ _ _ _ _ _!",
                    "_! _! _ _ _ _ _ _! _!",
                    ". _! _! _! _! _! _! _! .",
                    ". . _! _! _! _! _! . ."),
                Colors = 5, Moves = 24, Goals = new[] { Props(2), Tape(6), Dark(18) }, SuperHard = true,
            },
            // 15 — the grand finale: every special on set, three cans to bring home
            new Def
            {
                Layout = Rows(
                    "_ _ _ _ _ _ _ _ _",
                    "_ Q _ _ Q _ _ Q _",
                    "_ _ _ _ _ _ _ _ _",
                    "_ _ H V _ D D _ _",
                    "_ _ _ _ _ _ _ _ _",
                    "_ _ _ _ K _ _ _ _",
                    "_ _ _ _ X _ _ _ _",
                    "_ _ _ _ _ _ _ _ _",
                    ". _ _ _ _ _ _ _ .",
                    ". . _ _ _ _ _ . ."),
                Colors = 4, Moves = 21, Goals = new[] { Props(3), Collect(PieceColor.Red, 130), Collect(PieceColor.Blue, 130) },
            },
        };


        [MenuItem("Match3/Create Default Levels")]
        public static void CreateAll()
        {
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/_Project", "Levels");
            var levels = new List<LevelAsset>();
            for (var i = 0; i < Defs.Length; i++)
            {
                var d = Defs[i];
                var path = $"{Folder}/Level{i + 1:00}.asset";
                var asset = AssetDatabase.LoadAssetAtPath<LevelAsset>(path);
                if (asset == null)
                {
                    asset = ScriptableObject.CreateInstance<LevelAsset>();
                    AssetDatabase.CreateAsset(asset, path);
                }
                var board = BoardText.Parse(d.Layout);
                asset.levelName = $"Level {i + 1}";
                asset.width = board.Width;
                asset.height = board.Height;
                asset.layout = d.Layout;
                asset.colorCount = d.Colors;
                asset.moves = d.Moves;
                asset.machines = i < 6 ? 0 : 1; // one popcorn machine per level from level 7 (its New on set card comes there while the power bar is on)
                asset.hard = d.Hard;
                asset.superHard = d.SuperHard;
                asset.goals = d.Goals.ToList();
                asset.seed = d.Seed != 0 ? d.Seed : (uint)(i * 7 + 1);
                EditorUtility.SetDirty(asset);
                var errors = LevelValidator.Validate(asset.ToLevelData());
                if (errors.Count > 0) Debug.LogError($"Match3: {asset.levelName} is invalid: {string.Join(" ", errors)}");
                levels.Add(asset);
            }

            var catalog = AssetDatabase.LoadAssetAtPath<LevelCatalog>(SceneBuilder.CatalogPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<LevelCatalog>();
                AssetDatabase.CreateAsset(catalog, SceneBuilder.CatalogPath);
            }
            catalog.levels = levels;
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            Debug.Log($"Match3: {levels.Count} levels written to {Folder}");
            SceneBuilder.BuildMainScene(); // wire the catalog into the scene
        }
    }
}
