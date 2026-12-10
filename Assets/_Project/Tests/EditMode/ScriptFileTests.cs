using System;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Match3.Tests
{
    /// <summary>
    /// Unity can only save a component or asset in a scene if its class lives in a file of the same name;
    /// otherwise the reference comes back as "missing script" and every field pointing at it is null.
    /// </summary>
    public class ScriptFileTests
    {
        [Test]
        public void EveryComponentAndAsset_HasItsOwnScriptFile()
        {
            var types = typeof(Match3.Game.BoardView).Assembly.GetTypes()
                .Where(t => !t.IsAbstract && (typeof(MonoBehaviour).IsAssignableFrom(t) || typeof(ScriptableObject).IsAssignableFrom(t)))
                .ToList();
            var scripts = AssetDatabase.FindAssets("t:MonoScript", new[] { "Assets/_Project/Scripts" })
                .Select(g => AssetDatabase.LoadAssetAtPath<MonoScript>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(s => s != null)
                .ToList();
            var missing = types.Where(t => !scripts.Any(s => s.GetClass() == t)).Select(t => t.Name).ToList();
            Assert.IsEmpty(missing, "classes without a same-named file: " + string.Join(", ", missing));
        }
    }
}
