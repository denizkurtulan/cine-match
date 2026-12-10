using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Match3.Core;
using UnityEngine;

namespace Match3.Game
{
    /// <summary>
    /// A developer tool, in the editor only: every version of a piece or special in the art repository (match3-art,
    /// files named &lt;id&gt;_vNN.png) can be previewed on a real board and approved into the game. Approving copies the
    /// version (with the other half of a pair and any animation layers) under Resources and records it in the art
    /// repository's APPROVED.md, as "id → folder/id_vNN.png".
    /// </summary>
    public static class ArtLab
    {
        /// <summary>One asset the lab offers versions of.</summary>
        public sealed class Entry
        {
            public readonly string Id;            // piece_award, special_spotlight_h …
            public readonly string RepoFolder;    // pieces / specials in the art repository
            public readonly string ResourceFolder; // Pieces / Specials under Resources
            public readonly string Pair;          // the vertical spotlight goes with the horizontal one
            public readonly string[] Layers;      // animation layers: "arm" → special_clapper_arm; "move|rotor" also reads id_rotor_vNN

            public Entry(string id, string repoFolder, string resourceFolder, string pair = null, params string[] layers)
            {
                Id = id;
                RepoFolder = repoFolder;
                ResourceFolder = resourceFolder;
                Pair = pair;
                Layers = layers;
            }

            /// <summary>The asset, its pair and its layers: each part's name in the game and the names its files may have
            /// in the art repository.</summary>
            public IEnumerable<(string name, string[] sources)> Sources()
            {
                yield return (Id, new[] { Id });
                if (Pair != null) yield return (Pair, new[] { Pair });
                foreach (var layer in Layers)
                {
                    var names = layer.Split('|');
                    var all = new string[names.Length];
                    for (var i = 0; i < names.Length; i++) all[i] = Id + "_" + names[i];
                    yield return (all[0], all);
                }
            }
        }

        public static readonly IReadOnlyList<Entry> Entries = new[]
        {
            Piece(PieceColor.Red), Piece(PieceColor.Yellow), Piece(PieceColor.Blue), Piece(PieceColor.Green), Piece(PieceColor.Purple),
            new Entry("special_spotlight_h", "specials", "Specials", "special_spotlight_v", "body", "lens"),
            new Entry("special_drone", "specials", "Specials", null, "body", "move|rotor"), // the drone or what replaces it
            new Entry("special_pyro", "specials", "Specials", null, "base", "sparks"),
            new Entry("special_clapper", "specials", "Specials", null, "arm", "base"),
        };

        private static Entry Piece(PieceColor c) => new Entry(PlaceholderArt.ArtId(c), "pieces", "Pieces");

        private const string RootKey = "Match3.ArtRoot";
        private const string RequestKey = "Match3.ArtLabRequested";

        /// <summary>The art repository; by default ~/Documents/ChatGPT/match3-art, changeable in the editor's prefs.</summary>
        public static string Root
        {
            get
            {
                var fallback = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Documents", "ChatGPT", "match3-art");
#if UNITY_EDITOR
                return UnityEditor.EditorPrefs.GetString(RootKey, fallback);
#else
                return fallback;
#endif
            }
        }

        /// <summary>Set by the Match3 ▸ Art Lab menu: the next Play Mode start opens the lab.</summary>
        public static bool Requested
        {
#if UNITY_EDITOR
            get => UnityEditor.EditorPrefs.GetBool(RequestKey, false);
            set => UnityEditor.EditorPrefs.SetBool(RequestKey, value);
#else
            get => false;
            set { }
#endif
        }

        public static bool TakeRequest()
        {
            var asked = Requested;
            Requested = false;
            return asked;
        }

        /// <summary>The version numbers of <paramref name="id"/> among file names, lowest first (id_vNN.png only).</summary>
        public static List<int> ParseVersions(IEnumerable<string> fileNames, string id)
        {
            var pattern = new Regex("^" + Regex.Escape(id) + @"_v(\d+)\.png$");
            var found = new List<int>();
            foreach (var name in fileNames)
            {
                var m = pattern.Match(Path.GetFileName(name));
                if (m.Success) found.Add(int.Parse(m.Groups[1].Value));
            }
            found.Sort();
            return found;
        }

        public static List<int> Versions(Entry entry, string root)
        {
            var folder = Path.Combine(root, entry.RepoFolder);
            return Directory.Exists(folder) ? ParseVersions(Directory.GetFiles(folder, "*.png"), entry.Id) : new List<int>();
        }

        public static string RelativePath(Entry entry, string id, int version) => $"{entry.RepoFolder}/{id}_v{version:00}.png";

        public static string FileFor(Entry entry, string id, int version, string root) => Path.Combine(root, RelativePath(entry, id, version));

        // Each file is read once per change: the lab's cells and every preview share the same texture, so tapping through
        // versions does not pile up copies (that ran the editor out of memory).
        private static readonly Dictionary<string, (DateTime written, Sprite sprite)> Loaded = new Dictionary<string, (DateTime, Sprite)>();

        /// <summary>A PNG from disk as a sprite at the imported art's scale (1024 px per unit), named after the file.</summary>
        public static Sprite Load(string path)
        {
            var written = File.GetLastWriteTimeUtc(path);
            if (Loaded.TryGetValue(path, out var known) && known.written == written && known.sprite != null) return known.sprite;
            var sprite = Read(path);
            Loaded[path] = (written, sprite);
            return sprite;
        }

        private static Sprite Read(string path)
        {
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, true);
            tex.LoadImage(File.ReadAllBytes(path));
            tex.filterMode = FilterMode.Trilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            var name = Path.GetFileNameWithoutExtension(path);
            tex.name = name;
            var sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 1024f);
            sprite.name = name;
            return sprite;
        }

        /// <summary>The file a part of this version has, under any of its names; null if it has none.</summary>
        private static string Existing(Entry entry, string[] sources, int version, string root, out string id)
        {
            foreach (var source in sources)
            {
                var file = FileFor(entry, source, version, root);
                if (!File.Exists(file)) continue;
                id = source;
                return file;
            }
            id = null;
            return null;
        }

        /// <summary>Shows a version (and its pair and layers, where that version has them) in place of the approved art.</summary>
        public static void Preview(Entry entry, int version, string root)
        {
            foreach (var (name, sources) in entry.Sources())
            {
                var file = Existing(entry, sources, version, root, out _);
                if (file != null) PlaceholderArt.Override(entry.ResourceFolder + "/" + name, Load(file));
            }
        }

        /// <summary>Short names of <paramref name="id"/>'s versions from the art repository's PROMPTS.md, by version.</summary>
        public static Dictionary<int, string> Labels(string record, string id)
        {
            // Each entry starts "## <date> · <folder>/<id>_vNN.png"; its "Label: …" line, if any, comes before the next "## ".
            var labels = new Dictionary<int, string>();
            var heading = new Regex(@"^## .*?/" + Regex.Escape(id) + @"_v(\d+)\.png\s*$");
            var version = 0;
            foreach (var raw in (record ?? "").Replace("\r", "").Split('\n'))
            {
                if (raw.StartsWith("## "))
                {
                    var m = heading.Match(raw);
                    version = m.Success ? int.Parse(m.Groups[1].Value) : 0;
                    continue;
                }
                if (version > 0 && raw.StartsWith("Label:") && !labels.ContainsKey(version))
                    labels[version] = raw.Substring("Label:".Length).Trim();
            }
            return labels;
        }

        /// <summary>The approved version of <paramref name="id"/> in an APPROVED.md text; 0 if it has none.</summary>
        public static int ApprovedVersion(string record, string id)
        {
            var m = Regex.Match(record ?? "", "^" + Regex.Escape(id) + @" → \S*?" + Regex.Escape(id) + @"_v(\d+)\.png\s*$", RegexOptions.Multiline);
            return m.Success ? int.Parse(m.Groups[1].Value) : 0;
        }

        /// <summary>The record with <paramref name="id"/>'s line pointing at <paramref name="relative"/> (added at the end if new).</summary>
        public static string WithApproved(string record, string id, string relative)
        {
            var line = id + " → " + relative;
            var lines = (record ?? "").Replace("\r", "").Split('\n').ToList();
            var at = lines.FindIndex(l => l.StartsWith(id + " → "));
            if (at >= 0)
            {
                lines[at] = line;
                return string.Join("\n", lines);
            }
            var text = string.Join("\n", lines);
            if (text.Length > 0 && !text.EndsWith("\n")) text += "\n";
            return text + line + "\n";
        }

        /// <summary>The record without <paramref name="id"/>'s line.</summary>
        public static string WithoutApproved(string record, string id)
        {
            var lines = (record ?? "").Replace("\r", "").Split('\n').ToList();
            lines.RemoveAll(l => l.StartsWith(id + " → "));
            return string.Join("\n", lines);
        }

        /// <summary>
        /// Puts a version in the game: copies it, its pair and its layers (those this version has) under
        /// <paramref name="resources"/>, and records each in the art repository's APPROVED.md.
        /// </summary>
        public static void Approve(Entry entry, int version, string root, string resources)
        {
            var approved = Path.Combine(root, "APPROVED.md");
            var record = File.Exists(approved) ? File.ReadAllText(approved) : "";
            foreach (var (part, sources) in entry.Sources())
            {
                var source = Existing(entry, sources, version, root, out var sourceId);
                var target = Path.Combine(resources, entry.ResourceFolder, part + ".png");
                if (source == null)
                {
                    // A layer this version lacks must not stay from the version before: it would belong to another design.
                    if (part == entry.Id || part == entry.Pair) continue;
                    if (File.Exists(target)) File.Delete(target);
                    if (File.Exists(target + ".meta")) File.Delete(target + ".meta");
                    record = WithoutApproved(record, part);
                    continue;
                }
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                File.Copy(source, target, true);
                record = WithApproved(record, part, RelativePath(entry, sourceId, version));
            }
            File.WriteAllText(approved, record);
        }

        /// <summary>The game's own Resources folder for approved art.</summary>
        public static string GameResources => Path.Combine(Application.dataPath, "_Project", "Art", "Resources");
    }
}
