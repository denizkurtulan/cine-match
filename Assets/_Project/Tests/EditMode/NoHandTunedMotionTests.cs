using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

namespace Match3.Tests
{
    /// <summary>The user's motion rule: no hand-picked durations or easing in game code. Motion comes from Match3.Motion.</summary>
    public class NoHandTunedMotionTests
    {
        private static readonly Regex[] Forbidden =
        {
            new Regex(@"\bDOTween\b|\.DO[A-Z]\w*\(", RegexOptions.IgnoreCase),
            new Regex(@"AnimationCurve", RegexOptions.IgnoreCase),
            new Regex(@"Mathf\.Smooth(Step|Damp)", RegexOptions.IgnoreCase),
            new Regex(@"WaitForSeconds", RegexOptions.IgnoreCase),
            new Regex(@"\bduration\b", RegexOptions.IgnoreCase),
            new Regex(@"Lerp\([^)]*(Time\.|elapsed|duration)", RegexOptions.IgnoreCase),
            new Regex(@"\bEase\.", RegexOptions.IgnoreCase),
            new Regex(@"cubic-bezier", RegexOptions.IgnoreCase),
        };

        [Test]
        public void NoHandTunedMotion()
        {
            var root = Path.Combine(Application.dataPath, "_Project", "Scripts");
            var hits = new List<string>();
            foreach (var file in Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories))
            {
                var lines = File.ReadAllLines(file);
                for (var i = 0; i < lines.Length; i++)
                    foreach (var re in Forbidden)
                        if (re.IsMatch(lines[i]))
                            hits.Add($"{file.Substring(root.Length + 1)}:{i + 1}: {lines[i].Trim()}");
            }
            Assert.IsEmpty(hits, "hand-tuned motion found:\n" + string.Join("\n", hits));
        }
    }
}
