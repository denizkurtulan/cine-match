using System.IO;
using System.Linq;
using Match3.Core;
using Match3.Game;
using NUnit.Framework;
using UnityEngine;

namespace Match3.Tests
{
    /// <summary>The Art Lab: finds every version of an asset in the art repo, previews one, and approves it into the game.</summary>
    public class ArtLabTests
    {
        private string temp;

        [SetUp]
        public void SetUp()
        {
            temp = Path.Combine(Path.GetTempPath(), "artlab-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(temp);
        }

        [TearDown]
        public void TearDown()
        {
            PlaceholderArt.ClearOverrides();
            if (Directory.Exists(temp)) Directory.Delete(temp, true);
        }

        private static byte[] Png(int size, Color color)
        {
            var tex = new Texture2D(size, size);
            tex.SetPixels(Enumerable.Repeat(color, size * size).ToArray());
            tex.Apply();
            var bytes = tex.EncodeToPNG();
            Object.DestroyImmediate(tex);
            return bytes;
        }

        private string Write(string relative, int size = 8, Color? color = null)
        {
            var path = Path.Combine(temp, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path, Png(size, color ?? Color.red));
            return path;
        }

        [Test]
        public void ParseVersions_FindsOnlyThisAssetsVersions_InOrder()
        {
            var names = new[]
            {
                "piece_award_v10.png", "piece_award_v01.png", "piece_award_v02.png", "piece_award_sheet_v01.png",
                "piece_awardx_v01.png", "piece_award_v03.jpg", "pieces_sheet_v04.png",
            };
            CollectionAssert.AreEqual(new[] { 1, 2, 10 }, ArtLab.ParseVersions(names, "piece_award"));
        }

        [Test]
        public void ParseVersions_ALayerIsNotAVersion()
        {
            var names = new[] { "special_clapper_v02.png", "special_clapper_arm_v02.png", "special_clapper_base_v02.png" };
            CollectionAssert.AreEqual(new[] { 2 }, ArtLab.ParseVersions(names, "special_clapper"));
        }

        [Test]
        public void Labels_AreReadFromThePromptRecord_PerVersion()
        {
            const string record =
                "## 2026-12-09 · pieces/piece_popcorn_v08.png\n\nLabel: Director chair\n\nA chunky chair...\n" +
                "## 2026-12-09 · pieces/piece_popcorn_v09.png\nLabel: Soda cup\n" +
                "## 2026-12-09 · pieces/piece_award_v09.png\nLabel: Camera\n" +
                "## 2026-12-08 · pieces/piece_popcorn_v04.png\n\nNo label in this one.\n" +
                "## 2026-12-09 · pieces/piece_star_v07.png\nLabel: Megaphone\n";
            var labels = ArtLab.Labels(record, "piece_popcorn");
            Assert.AreEqual(2, labels.Count, "only this asset's versions, and only those with a label");
            Assert.AreEqual("Director chair", labels[8]);
            Assert.AreEqual("Soda cup", labels[9]);
            Assert.IsFalse(labels.ContainsKey(4), "a label further down belongs to its own entry");
        }

        [Test]
        public void ApprovedVersion_ReadsTheRecord()
        {
            const string record = "piece_awardx → pieces/piece_awardx_v07.png\npiece_award → pieces/piece_award_v02.png\n";
            Assert.AreEqual(2, ArtLab.ApprovedVersion(record, "piece_award"));
            Assert.AreEqual(0, ArtLab.ApprovedVersion(record, "piece_star"), "not approved yet");
        }

        [Test]
        public void WithApproved_RewritesItsLine_OrAddsOne()
        {
            const string record = "# Approved\npiece_award → pieces/piece_award_v02.png\nspecial_drone → specials/special_drone_v02.png\n";
            var changed = ArtLab.WithApproved(record, "piece_award", "pieces/piece_award_v05.png");
            Assert.AreEqual("# Approved\npiece_award → pieces/piece_award_v05.png\nspecial_drone → specials/special_drone_v02.png\n", changed);
            var added = ArtLab.WithApproved(record, "piece_star", "pieces/piece_star_v03.png");
            StringAssert.EndsWith("special_drone → specials/special_drone_v02.png\npiece_star → pieces/piece_star_v03.png\n", added);
        }

        [Test]
        public void Entries_CoverEveryPieceAndSpecial_TheSpotlightAsAPair()
        {
            var ids = ArtLab.Entries.Select(e => e.Id).ToList();
            foreach (var c in new[] { PieceColor.Red, PieceColor.Yellow, PieceColor.Blue, PieceColor.Green, PieceColor.Purple })
                CollectionAssert.Contains(ids, PlaceholderArt.ArtId(c));
            foreach (var k in new[] { SpecialKind.Drone, SpecialKind.Pyro, SpecialKind.Clapper })
                CollectionAssert.Contains(ids, PlaceholderArt.ArtId(k, LineAxis.Horizontal));
            var spot = ArtLab.Entries.Single(e => e.Id == "special_spotlight_h");
            Assert.AreEqual("special_spotlight_v", spot.Pair);
            CollectionAssert.DoesNotContain(ids, "special_spotlight_v", "it goes with the horizontal one");
        }

        [Test]
        public void Load_MakesASprite_OneUnitPer1024Pixels_NamedAfterTheFile()
        {
            var path = Write("pieces/piece_award_v02.png", 256);
            var sprite = ArtLab.Load(path);
            Assert.AreEqual("piece_award_v02", sprite.name);
            Assert.AreEqual(0.25f, sprite.bounds.size.x, 1e-4f, "the same scale as imported art (ArtImporter: 1024 px per unit)");
        }

        [Test]
        public void Override_ReplacesTheApprovedArt_UntilCleared()
        {
            var sprite = ArtLab.Load(Write("pieces/piece_award_v09.png"));
            PlaceholderArt.Override("Pieces/piece_award", sprite);
            Assert.AreSame(sprite, PlaceholderArt.Piece(PieceColor.Yellow));
            PlaceholderArt.ClearOverrides();
            Assert.AreEqual("piece_award", PlaceholderArt.Piece(PieceColor.Yellow).name);
        }

        [Test]
        public void Preview_OverridesTheAsset_ItsPair_AndItsLayers()
        {
            var root = temp;
            Write("specials/special_spotlight_h_v03.png");
            Write("specials/special_spotlight_v_v03.png");
            Write("specials/special_clapper_v03.png");
            Write("specials/special_clapper_arm_v03.png");
            var spot = ArtLab.Entries.Single(e => e.Id == "special_spotlight_h");
            ArtLab.Preview(spot, 3, root);
            Assert.AreEqual("special_spotlight_h_v03", PlaceholderArt.Special(SpecialKind.Spotlight, LineAxis.Horizontal).name);
            Assert.AreEqual("special_spotlight_v_v03", PlaceholderArt.Special(SpecialKind.Spotlight, LineAxis.Vertical).name);
            ArtLab.Preview(ArtLab.Entries.Single(e => e.Id == "special_clapper"), 3, root);
            Assert.AreEqual("special_clapper_v03", PlaceholderArt.Special(SpecialKind.Clapper, LineAxis.Horizontal).name);
            Assert.AreEqual("special_clapper_arm_v03", PlaceholderArt.Layer("Specials/special_clapper_arm")?.name);
        }

        [Test]
        public void Drone_TheMovingPart_MayBeNamedRotor_AndGoesInAsMove()
        {
            var root = Path.Combine(temp, "art");
            var resources = Path.Combine(temp, "Resources");
            void Art(string rel)
            {
                var p = Path.Combine(root, rel);
                Directory.CreateDirectory(Path.GetDirectoryName(p));
                File.WriteAllBytes(p, Png(8, Color.white));
            }
            Art("specials/special_drone_v04.png");
            Art("specials/special_drone_body_v04.png");
            Art("specials/special_drone_rotor_v04.png"); // the first drone options named it so; the later ideas say "move"
            var drone = ArtLab.Entries.Single(e => e.Id == "special_drone");
            ArtLab.Preview(drone, 4, root);
            Assert.AreEqual("special_drone_rotor_v04", PlaceholderArt.Layer("Specials/special_drone_move")?.name);
            ArtLab.Approve(drone, 4, root, resources);
            Assert.IsTrue(File.Exists(Path.Combine(resources, "Specials/special_drone_move.png")));
            StringAssert.Contains("special_drone_move → specials/special_drone_rotor_v04.png", File.ReadAllText(Path.Combine(root, "APPROVED.md")));
        }

        [Test]
        public void Approve_AVersionWithoutLayers_RemovesTheLayersOfTheOneBefore()
        {
            var root = Path.Combine(temp, "art");
            var resources = Path.Combine(temp, "Resources");
            void Art(string rel)
            {
                var p = Path.Combine(root, rel);
                Directory.CreateDirectory(Path.GetDirectoryName(p));
                File.WriteAllBytes(p, Png(8, Color.white));
            }
            Art("specials/special_spotlight_h_v04.png");
            Art("specials/special_spotlight_v_v04.png");
            Art("specials/special_spotlight_h_body_v04.png");
            Art("specials/special_spotlight_h_lens_v04.png");
            Art("specials/special_spotlight_h_v02.png");
            Art("specials/special_spotlight_v_v02.png");
            var spot = ArtLab.Entries.Single(e => e.Id == "special_spotlight_h");
            ArtLab.Approve(spot, 4, root, resources);
            File.WriteAllText(Path.Combine(resources, "Specials", "special_spotlight_h_body.png.meta"), "meta");
            ArtLab.Approve(spot, 2, root, resources);

            Assert.IsFalse(File.Exists(Path.Combine(resources, "Specials/special_spotlight_h_body.png")), "v02 has no body layer: v04's must go");
            Assert.IsFalse(File.Exists(Path.Combine(resources, "Specials/special_spotlight_h_body.png.meta")));
            Assert.IsFalse(File.Exists(Path.Combine(resources, "Specials/special_spotlight_h_lens.png")));
            var record = File.ReadAllText(Path.Combine(root, "APPROVED.md"));
            StringAssert.Contains("special_spotlight_h → specials/special_spotlight_h_v02.png", record);
            StringAssert.DoesNotContain("special_spotlight_h_body", record);
            StringAssert.DoesNotContain("special_spotlight_h_lens", record);
        }

        [Test]
        public void Approve_CopiesTheVersion_ItsPairAndLayers_AndRecordsIt()
        {
            var root = Path.Combine(temp, "art");
            var resources = Path.Combine(temp, "Resources");
            Directory.CreateDirectory(Path.Combine(resources, "Specials"));
            void Art(string rel, Color c)
            {
                var p = Path.Combine(root, rel);
                Directory.CreateDirectory(Path.GetDirectoryName(p));
                File.WriteAllBytes(p, Png(8, c));
            }
            Art("specials/special_spotlight_h_v03.png", Color.green);
            Art("specials/special_spotlight_v_v03.png", Color.blue);
            Art("specials/special_clapper_v04.png", Color.white);
            Art("specials/special_clapper_arm_v04.png", Color.gray);
            Art("specials/special_clapper_base_v04.png", Color.black);
            var approved = Path.Combine(root, "APPROVED.md");
            File.WriteAllText(approved, "special_spotlight_h → specials/special_spotlight_h_v02.png\nspecial_spotlight_v → specials/special_spotlight_v_v02.png\n");

            ArtLab.Approve(ArtLab.Entries.Single(e => e.Id == "special_spotlight_h"), 3, root, resources);
            ArtLab.Approve(ArtLab.Entries.Single(e => e.Id == "special_clapper"), 4, root, resources);

            CollectionAssert.AreEqual(File.ReadAllBytes(Path.Combine(root, "specials/special_spotlight_h_v03.png")),
                File.ReadAllBytes(Path.Combine(resources, "Specials/special_spotlight_h.png")));
            CollectionAssert.AreEqual(File.ReadAllBytes(Path.Combine(root, "specials/special_spotlight_v_v03.png")),
                File.ReadAllBytes(Path.Combine(resources, "Specials/special_spotlight_v.png")));
            Assert.IsTrue(File.Exists(Path.Combine(resources, "Specials/special_clapper.png")));
            Assert.IsTrue(File.Exists(Path.Combine(resources, "Specials/special_clapper_arm.png")));
            Assert.IsTrue(File.Exists(Path.Combine(resources, "Specials/special_clapper_base.png")));
            var record = File.ReadAllText(approved);
            StringAssert.Contains("special_spotlight_h → specials/special_spotlight_h_v03.png", record);
            StringAssert.Contains("special_spotlight_v → specials/special_spotlight_v_v03.png", record);
            StringAssert.Contains("special_clapper → specials/special_clapper_v04.png", record);
            StringAssert.Contains("special_clapper_arm → specials/special_clapper_arm_v04.png", record);
        }
    }
}
