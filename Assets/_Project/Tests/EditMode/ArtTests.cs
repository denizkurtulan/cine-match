using System.Linq;
using Match3.Core;
using Match3.Game;
using NUnit.Framework;
using UnityEngine;

namespace Match3.Tests
{
    /// <summary>Approved art (match3-art APPROVED.md) replaces the placeholder shapes, at one world unit per sprite.</summary>
    public class ArtTests
    {
        private static readonly (PieceColor color, string name)[] Pieces =
        {
            (PieceColor.Red, "piece_popcorn"), (PieceColor.Yellow, "piece_award"), (PieceColor.Blue, "piece_filmstrip"),
            (PieceColor.Green, "piece_ticket"), (PieceColor.Purple, "piece_star"),
        };

        [Test]
        public void PieceSprites_ComeFromApprovedArt()
        {
            foreach (var (color, name) in Pieces)
                Assert.AreEqual(name, PlaceholderArt.Piece(color).name, color.ToString());
        }

        [Test]
        public void PieceSprites_AreOneUnitWide()
        {
            foreach (var (color, _) in Pieces)
            {
                var size = PlaceholderArt.Piece(color).bounds.size;
                Assert.AreEqual(1f, size.x, 0.01f, color.ToString());
                Assert.AreEqual(1f, size.y, 0.01f, color.ToString());
            }
        }
        /// <summary>The Hard and Super Hard ribbons title the start card like the plain ribbon, so they keep its full
        /// resolution (a 512 px cap blurs a ribbon drawn wide across the card).</summary>
        [Test]
        public void DifficultyRibbons_ComeFromApprovedArt_AtFullResolution()
        {
            var plain = PlaceholderArt.Ribbon().texture.width;
            Assert.AreEqual("ui_ribbon_hard", PlaceholderArt.RibbonHard().name);
            Assert.AreEqual("ui_ribbon_superhard", PlaceholderArt.RibbonSuperHard().name);
            Assert.AreEqual(plain, PlaceholderArt.RibbonHard().texture.width, "Hard");
            Assert.AreEqual(plain, PlaceholderArt.RibbonSuperHard().texture.width, "Super Hard");
        }

        [Test]
        public void SpecialSprites_ComeFromApprovedArt()
        {
            Assert.AreEqual("special_spotlight_h", PlaceholderArt.Special(SpecialKind.Spotlight, LineAxis.Horizontal).name);
            Assert.AreEqual("special_spotlight_v", PlaceholderArt.Special(SpecialKind.Spotlight, LineAxis.Vertical).name);
            Assert.AreEqual("special_drone", PlaceholderArt.Special(SpecialKind.Drone, LineAxis.Horizontal).name);
            Assert.AreEqual("special_pyro", PlaceholderArt.Special(SpecialKind.Pyro, LineAxis.Horizontal).name);
            Assert.AreEqual("special_clapper", PlaceholderArt.Special(SpecialKind.Clapper, LineAxis.Horizontal).name);
            Assert.AreEqual(1f, PlaceholderArt.Special(SpecialKind.Drone, LineAxis.Horizontal).bounds.size.x, 0.01f);
        }

        [Test]
        public void BoardSprites_ComeFromApprovedArt()
        {
            Assert.AreEqual("board_tile", PlaceholderArt.Cell().name);
            Assert.AreEqual("board_dark", PlaceholderArt.DarkOverlay().name);
            for (var layers = 1; layers <= 3; layers++)
                Assert.AreEqual("board_cardboard_" + layers, PlaceholderArt.Cardboard(layers).name);
        }

        [Test]
        public void BoardSprites_AreOneCellWide()
        {
            foreach (var s in new[] { PlaceholderArt.Cell(), PlaceholderArt.DarkOverlay(), PlaceholderArt.Cardboard(1), PlaceholderArt.Cardboard(3) })
                Assert.AreEqual(1f, s.bounds.size.x, 0.01f, s.name);
        }

        [Test]
        public void GelsAndSandbags_AreOneCellWide_EachGelColourTellsApart_AndHaveGoalIcons()
        {
            var colors = (PieceColor[])System.Enum.GetValues(typeof(PieceColor));
            foreach (var c in colors)
                Assert.AreEqual(1f, PlaceholderArt.Gel(c).bounds.size.x, 0.01f, c.ToString());
            for (var i = 0; i < colors.Length; i++)
            for (var j = i + 1; j < colors.Length; j++)
                Assert.IsTrue(PlaceholderArt.Gel(colors[i]) != PlaceholderArt.Gel(colors[j]) || PlaceholderArt.GelTint(colors[i]) != PlaceholderArt.GelTint(colors[j]),
                    $"{colors[i]} and {colors[j]} gels look the same");
            Assert.AreEqual(1f, PlaceholderArt.Sandbag().bounds.size.x, 0.01f);
            Assert.AreNotSame(PlaceholderArt.Cardboard(1), PlaceholderArt.Sandbag());
            Assert.AreSame(PlaceholderArt.Sandbag(), PlaceholderArt.GoalIcon(new Goal(GoalType.ClearSandbags, 1)));
            Assert.IsNotNull(PlaceholderArt.GoalIcon(new Goal(GoalType.ClearGels, 1)));
        }

        [Test]
        public void Backdrop_ComesFromApprovedArt_AtScreenResolution()
        {
            var s = PlaceholderArt.Backdrop();
            Assert.IsNotNull(s, "no backdrop art");
            Assert.AreEqual("bg_backlot", s.name);
            Assert.GreaterOrEqual(s.texture.width, 1024, "a full-screen image must not be shrunk to piece size");
        }

        [Test]
        public void Backdrop_CoverScale_FillsEveryScreenWithoutBars()
        {
            var sprite = new Vector2(1f, 1.5f);
            foreach (var view in new[] { new Vector2(10.8f, 23.4f), new Vector2(10.8f, 19.2f), new Vector2(15.36f, 20.48f) })
            {
                var k = Backdrop.CoverScale(sprite, view);
                Assert.GreaterOrEqual(sprite.x * k, view.x - 1e-4f, view.ToString());
                Assert.GreaterOrEqual(sprite.y * k, view.y - 1e-4f, view.ToString());
                Assert.IsTrue(Mathf.Abs(sprite.x * k - view.x) < 1e-4f || Mathf.Abs(sprite.y * k - view.y) < 1e-4f, view + " should not overscale");
            }
        }

        [Test]
        public void MachineIcon_ComesFromApprovedArt()
        {
            Assert.AreEqual("ui_popcorn_machine", PlaceholderArt.MachineIcon().name);
        }

        [Test]
        public void EffectTextures_ComeFromApprovedArt()
        {
            // The code-drawn stand-ins are 128 px; the approved art is at least 256 px.
            foreach (var id in new[] { "fx_light_beam", "fx_spark", "fx_smoke", "fx_kernel", "fx_flash", "fx_confetti" })
            {
                var s = PlaceholderArt.Fx(id);
                Assert.AreEqual(id, s.name);
                Assert.GreaterOrEqual(s.texture.width, 256, id + " is still the stand-in");
            }
        }

        [Test]
        public void Curtain_ComesFromApprovedArt_OneCellWide()
        {
            var s = PlaceholderArt.Curtain();
            Assert.AreEqual("board_curtain", s.name);
            Assert.AreEqual(1f, s.bounds.size.x, 0.01f);
        }

        [Test]
        public void StarAndLock_ComeFromApprovedArt_Untinted()
        {
            Assert.AreEqual("ui_star", PlaceholderArt.StarIcon().name);
            Assert.AreEqual("ui_lock", PlaceholderArt.LockIcon().name);
            Assert.AreEqual(Color.white, PlaceholderArt.StarTint, "the star art is already gold: a tint would darken it");
        }

        [Test]
        public void BacklotTasks_ShowTheirProps()
        {
            var props = new[] { "sign", "spotlights", "carpet", "crane", "doors" };
            var tasks = Studio.Areas[0].Tasks;
            Assert.AreEqual(props.Length, tasks.Count);
            for (var i = 0; i < props.Length; i++)
                Assert.AreEqual("area_backlot_" + props[i], PlaceholderArt.TaskArt(tasks[i])?.name, tasks[i].Name);
        }

        [Test]
        public void UiKit_ComesFromApprovedArt_AndStretchesAsNineSlices()
        {
            var sliced = new[]
            {
                (PlaceholderArt.UiPanel(), "ui_panel"), (PlaceholderArt.ButtonArt(true), "ui_button_red"),
                (PlaceholderArt.ButtonArt(false), "ui_button_cream"), (PlaceholderArt.HudPlate(), "ui_hud_plate"),
                (PlaceholderArt.BoardFrame(), "board_frame"),
            };
            foreach (var (sprite, name) in sliced)
            {
                Assert.AreEqual(name, sprite?.name);
                Assert.Greater(sprite.border.x, 0f, name + " has no 9-slice border");
                Assert.AreEqual(sprite.border.x, sprite.border.z, name + " left and right borders differ");
            }
            Assert.AreEqual("ui_ribbon", PlaceholderArt.Ribbon()?.name);
            Assert.AreEqual("ui_marquee", PlaceholderArt.Marquee()?.name);
            foreach (var icon in new[] { "settings", "home", "close", "sound", "haptics" })
                Assert.AreEqual("ui_icon_" + icon, PlaceholderArt.Icon(icon)?.name);
        }

        [Test]
        public void Director_HasFourPoses_OfOneSize()
        {
            foreach (DirectorPose pose in System.Enum.GetValues(typeof(DirectorPose)))
            {
                var s = PlaceholderArt.Director(pose);
                Assert.AreEqual("char_director_" + pose.ToString().ToLowerInvariant(), s?.name);
                Assert.AreEqual(PlaceholderArt.Director(DirectorPose.Idle).rect.size, s.rect.size, pose + " must share the canvas so poses swap in place");
            }
        }

        [Test]
        public void CurtainLayers_AndNewEffects_ComeFromApprovedArt()
        {
            Assert.AreEqual("board_curtain_left", PlaceholderArt.CurtainLayer(CurtainLayer.Left)?.name);
            Assert.AreEqual("board_curtain_right", PlaceholderArt.CurtainLayer(CurtainLayer.Right)?.name);
            Assert.AreEqual("board_curtain_valance", PlaceholderArt.CurtainLayer(CurtainLayer.Valance)?.name);
            foreach (var id in new[] { "fx_sparkle", "fx_ring", "fx_cardboard_bit", "fx_velvet_bit" })
                Assert.GreaterOrEqual(PlaceholderArt.Fx(id).texture.width, 256, id + " is still the stand-in");
        }

        [Test]
        public void StudioAreas_ArePaintedOnce_WithEveryTaskAsALayer_AtFullResolution()
        {
            Assert.AreEqual(6, Studio.Areas.Count);
            foreach (var area in Studio.Areas) // AreaKey finds all six: backlot, soundstage, costume, editing, redcarpet, premiere
            {
                var empty = PlaceholderArt.AreaEmpty(area);
                Assert.IsNotNull(empty, area.Name + " has no empty painting");
                Assert.GreaterOrEqual(empty.texture.width, 1024, area.Name + ": a full-screen painting must not be shrunk");
                foreach (var task in area.Tasks)
                {
                    var layer = PlaceholderArt.AreaLayer(area, task);
                    Assert.IsNotNull(layer, task.Name + " has no layer");
                    Assert.AreEqual(empty.texture.width, layer.texture.width, task.Name + " must share the painting's canvas");
                    Assert.AreEqual(empty.texture.height, layer.texture.height, task.Name + " must share the painting's canvas");
                }
            }
        }

        [Test]
        public void TaskSpots_LieOnTheirLayers()
        {
            // The build effect bursts where the element stands: the task's spot must be inside the painting.
            foreach (var area in new[] { Studio.Areas[0], Studio.Areas[1] })
                foreach (var task in area.Tasks)
                {
                    Assert.That(task.At.x, Is.InRange(0f, 1024f), task.Name);
                    Assert.That(task.At.y, Is.InRange(0f, 1536f), task.Name);
                }
            Assert.AreEqual(new Vector2(447f, 341f), Studio.Areas[0].Tasks[0].At, "the sign, measured on area_backlot_layer_sign");
        }

        /// <summary>The approved PNG of a Resources/Areas sprite, decoded readable (the imported sprites are not).</summary>
        private static Texture2D AreaPng(string name)
        {
            var bytes = System.IO.File.ReadAllBytes("Assets/_Project/Art/Resources/Areas/" + name + ".png");
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            Assert.IsTrue(tex.LoadImage(bytes), name + " decodes");
            return tex;
        }

        [Test]
        public void NewAreas_EachTaskStandsOnItsOwnLayer_AtItsSpot_WithTheAreasPerspective()
        {
            // The four areas after the demo's two (next-prompts §36–39): every layer shares the empty painting's canvas, so
            // empty + layers build the area pixel for pixel; each task's spot (its layer's centre) is opaque on its own
            // layer and on no other.
            var keys = new[] { "costume", "editing", "redcarpet", "premiere" };
            for (var a = 2; a < 6; a++)
            {
                var area = Studio.Areas[a];
                StringAssert.StartsWith("area_" + keys[a - 2] + "_", area.Tasks[0].Art, area.Name + "'s art id");
                Assert.Greater(area.StandRow, area.Horizon + 200f, area.Name + ": the director stands well below the horizon");
                var empty = AreaPng("area_" + keys[a - 2] + "_empty");
                var layers = new Texture2D[area.Tasks.Count];
                for (var t = 0; t < area.Tasks.Count; t++)
                {
                    var task = area.Tasks[t];
                    layers[t] = AreaPng("area_" + keys[a - 2] + "_layer_" + task.Art.Substring(("area_" + keys[a - 2] + "_").Length));
                    Assert.AreEqual(empty.width, layers[t].width, task.Name + " shares the canvas");
                    Assert.AreEqual(empty.height, layers[t].height, task.Name + " shares the canvas");
                }
                for (var t = 0; t < area.Tasks.Count; t++)
                {
                    // The spot is the middle of the layer's opaque box (how the Art department measured it).
                    var at = area.Tasks[t].At;
                    var px = layers[t].GetPixels32();
                    int w = layers[t].width, h = layers[t].height, x0 = w, x1 = -1, y0 = h, y1 = -1;
                    for (var y = 0; y < h; y += 2)
                    for (var x = 0; x < w; x += 2)
                    {
                        if (px[y * w + x].a < 128) continue;
                        x0 = Mathf.Min(x0, x); x1 = Mathf.Max(x1, x);
                        y0 = Mathf.Min(y0, y); y1 = Mathf.Max(y1, y);
                    }
                    Assert.Greater(x1, x0, area.Tasks[t].Name + " has something on its layer");
                    var centre = new Vector2((x0 + x1) * 0.5f, h - 1 - (y0 + y1) * 0.5f); // rows from the top
                    Assert.Less(Vector2.Distance(centre, at), 10f, $"{area.Tasks[t].Name}: its spot {at} is its layer's centre {centre}");
                    // Each pixel belongs to one task: where a task's own layer is opaque, no other layer is.
                    int sx = Mathf.RoundToInt(at.x), sy = h - 1 - Mathf.RoundToInt(at.y);
                    if (layers[t].GetPixel(sx, sy).a <= 0.5f) continue;
                    for (var o = 0; o < layers.Length; o++)
                        if (o != t) Assert.LessOrEqual(layers[o].GetPixel(sx, sy).a, 0.5f, $"{area.Tasks[t].Name}'s spot is not covered by {area.Tasks[o].Name}");
                }
                Object.DestroyImmediate(empty);
                foreach (var l in layers) Object.DestroyImmediate(l);
            }
        }

        [Test]
        public void HomeTabs_AndAreaCards_ComeFromApprovedArt_WithTheirFallbacks()
        {
            Assert.AreEqual("ui_tab_home", PlaceholderArt.TabIcon(HomeTab.Home).name);
            Assert.AreEqual("ui_tab_areas", PlaceholderArt.TabIcon(HomeTab.Areas).name);
            Assert.AreEqual("ui_area_card_frame", PlaceholderArt.AreaCardFrame()?.name);
            Assert.AreNotEqual(Vector4.zero, PlaceholderArt.AreaCardFrame().border, "the card frame is a 9-slice");
            Assert.AreEqual("ui_area_tab", PlaceholderArt.AreaTab()?.name);
            Assert.AreEqual("ui_area_locked", PlaceholderArt.AreaLockedPlate()?.name);
            Assert.AreEqual("bg_splash", PlaceholderArt.Splash()?.name);
            Assert.AreEqual("ui_title_plate", PlaceholderArt.TitlePlate()?.name);
            try
            {
                PlaceholderArt.Override("UI/ui_tab_home", null);
                PlaceholderArt.Override("UI/ui_tab_areas", null);
                PlaceholderArt.Override("UI/ui_area_card_frame", null);
                PlaceholderArt.Override("UI/ui_area_tab", null);
                PlaceholderArt.Override("UI/ui_area_locked", null);
                PlaceholderArt.Override("Backgrounds/bg_splash", null);
                Assert.AreSame(PlaceholderArt.Icon("home"), PlaceholderArt.TabIcon(HomeTab.Home), "Home falls back to the home icon");
                Assert.AreEqual("tab-areas", PlaceholderArt.TabIcon(HomeTab.Areas).name, "Areas falls back to its drawn frames");
                Assert.IsNull(PlaceholderArt.AreaCardFrame(), "the card keeps its own cream edge");
                Assert.IsNull(PlaceholderArt.AreaTab(), "the tab is drawn");
                Assert.IsNull(PlaceholderArt.AreaLockedPlate(), "the padlock on a dimmed disc");
                Assert.IsFalse(SplashView.Available, "no splash art: launch goes straight Home");
            }
            finally
            {
                PlaceholderArt.ClearOverrides();
            }
        }

        [Test]
        public void UnlitGoal_AndSettingsIcons_ComeFromApprovedArt_WithTheirFallbacks()
        {
            var unlit = new Goal(GoalType.LightAllDark, 1);
            Assert.AreEqual("ui_goal_unlit", PlaceholderArt.GoalIcon(unlit).name, "the unlit stage's own icon");
            foreach (var n in new[] { "music", "voice", "motion" })
                Assert.AreEqual("ui_icon_" + n, PlaceholderArt.Icon(n)?.name, n + "'s settings icon");
            try
            {
                PlaceholderArt.Override("UI/ui_goal_unlit", null);
                Assert.AreSame(PlaceholderArt.DarkOverlay(), PlaceholderArt.GoalIcon(unlit), "without it, the unlit cell stands in");
                PlaceholderArt.Override("UI/ui_icon_music", null);
                Assert.IsNull(PlaceholderArt.Icon("music"), "without it, the row shows its name alone");
            }
            finally
            {
                PlaceholderArt.ClearOverrides();
            }
        }

        [Test]
        public void AppIcon_IsTheApprovedSquare_OutsideResources()
        {
            var icons = UnityEditor.PlayerSettings.GetIconsForTargetGroup(UnityEditor.BuildTargetGroup.Unknown);
            Assert.IsNotEmpty(icons);
            Assert.IsNotNull(icons[0], "a default app icon is set");
            var path = UnityEditor.AssetDatabase.GetAssetPath(icons[0]);
            Assert.AreEqual("Assets/_Project/AppIcon/app_icon.png", path, "the approved icon, kept out of Resources");
            Assert.AreEqual(1024, icons[0].width);
            Assert.AreEqual(1024, icons[0].height);
            Assert.AreEqual("bg_splash", UnityEditor.PlayerSettings.SplashScreen.background?.name, "the engine's launch screen shows the splash art");
        }

        [Test]
        public void Stage_ComesFromApprovedArt_AtItsSizes()
        {
            foreach (var genre in new[] { "western", "space", "jungle" })
            {
                var wall = Resources.Load<Sprite>("Backgrounds/bg_wall_" + genre);
                Assert.IsNotNull(wall, genre + "'s wallpaper");
                Assert.AreEqual(new Vector2(1024, 1536), wall.rect.size, genre + ": 1024×1536 portrait");
            }
            foreach (var part in new[] { PlaceholderArt.Valance(), PlaceholderArt.Seats() })
            {
                Assert.IsNotNull(part);
                Assert.AreEqual(new Vector2(1536, 512), part.rect.size, part.name + ": a 1536×512 strip");
            }
        }

        [Test]
        public void Cinema_ComesFromApprovedArt_TheDirectorIsVideoOnly()
        {
            Assert.AreEqual("bg_cinema", PlaceholderArt.Cinema()?.name);
            Assert.GreaterOrEqual(PlaceholderArt.Cinema().texture.width, 1024);
            Assert.IsTrue(DirectorFootage.Available, "the director's clips are in the game");
            Assert.IsEmpty(Resources.LoadAll<Texture2D>("Characters").Where(t => t.name.StartsWith("char_director_rig_")).Select(t => t.name),
                "no cut-out rig left: the director is shown only on video");
            foreach (var id in DirectorFootage.Reactions.Append(DirectorFootage.Neutral))
                Assert.IsNotNull(DirectorFootage.Still(id), "a still frame of " + id + " for reduced motion");
        }

        [Test]
        public void CurtainGoal_ShowsTheCurtain()
        {
            Assert.AreEqual(PlaceholderArt.Curtain().name, PlaceholderArt.GoalIcon(new Goal(GoalType.OpenCurtains, 3)).name);
        }
    }
}
