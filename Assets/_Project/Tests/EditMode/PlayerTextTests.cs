using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

namespace Match3.Tests
{
    /// <summary>
    /// The game is in English (user decision, 2026-12-07). Scans string literals in
    /// player-facing code; editor-only tools (level editor, validator) are excluded and may stay Turkish.
    /// </summary>
    public class PlayerTextTests
    {
        private static readonly Regex TurkishLiteral = new Regex("\"[^\"]*[ğüşıöçĞÜŞİÖÇ][^\"]*\"");
        // Levels are called "Level", not "Scene" (user decision, 2026-12-07). Asset paths like ".../Scenes/Main" don't count.
        private static readonly Regex SceneWord = new Regex("\"[^\"]*(?<![/\\w])scenes?\\b(?!/)", RegexOptions.IgnoreCase);
        private static readonly Regex TurkishWord = new Regex("\"[^\"]*\\b(Sahne|Hamle|Tamam|Tekrar|Oynat|Seviye)");

        private static IEnumerable<string> PlayerFacingFiles()
        {
            var scripts = Path.Combine(Application.dataPath, "_Project", "Scripts");
            foreach (var f in Directory.GetFiles(Path.Combine(scripts, "Game"), "*.cs", SearchOption.AllDirectories)) yield return f;
            yield return Path.Combine(scripts, "Core", "Model", "PieceCatalog.cs");
            yield return Path.Combine(scripts, "Editor", "SceneBuilder.cs");
            yield return Path.Combine(scripts, "Editor", "DefaultLevels.cs");
        }

        [Test]
        public void PlayerFacingText_IsEnglish()
        {
            var hits = new List<string>();
            foreach (var file in PlayerFacingFiles())
            {
                var lines = File.ReadAllLines(file);
                for (var i = 0; i < lines.Length; i++)
                {
                    var line = lines[i].Trim();
                    if (line.StartsWith("//") || line.StartsWith("///")) continue;
                    if (SceneWord.IsMatch(line) && !line.Contains("Debug.Log") && !line.Contains("MenuItem"))
                        hits.Add($"{Path.GetFileName(file)}:{i + 1}: 'Scene' instead of 'Level': {line}");
                    if (TurkishLiteral.IsMatch(line) || TurkishWord.IsMatch(line))
                        hits.Add($"{Path.GetFileName(file)}:{i + 1}: {line}");
                }
            }
            Assert.IsEmpty(hits, "Turkish text in player-facing code:\n" + string.Join("\n", hits));
        }
    }
}
