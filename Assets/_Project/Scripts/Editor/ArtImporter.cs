using UnityEditor;

namespace Match3.EditorTools
{
    /// <summary>
    /// Import settings for everything under Assets/_Project/Art: sprites with transparency, mipmaps for clean
    /// downscaling, and 1024 pixels per unit so a 1024 px asset is exactly one board cell wide (art spec: 1024 × 1024).
    /// Backgrounds fill the whole screen, so they keep their full resolution.
    /// </summary>
    public sealed class ArtImporter : AssetPostprocessor
    {
        private const string ArtRoot = "Assets/_Project/Art/";

        // Bumped when the rules change, so Unity re-imports the art with them (2: studio paintings at full size; 3: Hard and
        // Super Hard ribbons at full size; 4: the area card frame's 9-slice and the splash at full size).
        public override uint GetVersion() => 4;

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(ArtRoot)) return;
            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.spritePixelsPerUnit = 1024;
            ti.alphaIsTransparency = true;
            ti.mipmapEnabled = true;
            ti.filterMode = UnityEngine.FilterMode.Trilinear;
            ti.maxTextureSize = Large(assetPath) ? 2048 : 512;
            // UI kit and board frame stretch as 9-slices: the corners keep their size, the middle stretches.
            if (Borders(assetPath, out var border)) ti.spriteBorder = border;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
        }

        /// <summary>Full-screen images, the UI kit and the director keep full resolution; borders stay in source pixels.</summary>
        private static bool Large(string path) =>
            path.Contains("/Backgrounds/") || path.Contains("/Characters/") || path.EndsWith("board_frame.png")
            || path.EndsWith("_empty.png") || path.Contains("_layer_") // a studio area painted once, its tasks as layers
            || path.EndsWith("ui_panel.png") || path.Contains("ui_button_") || path.Contains("/ui_ribbon") // plain, Hard, Super Hard
            || path.EndsWith("ui_hud_plate.png") || path.EndsWith("ui_marquee.png") || path.EndsWith("ui_bubble.png")
            || path.EndsWith("ui_area_locked.png") || path.EndsWith("ui_area_card_frame.png") || path.EndsWith("ui_title_plate.png");

        /// <summary>9-slice borders (left, bottom, right, top) in pixels, measured on the approved art.</summary>
        private static bool Borders(string path, out UnityEngine.Vector4 border)
        {
            if (path.EndsWith("ui_panel.png")) border = new UnityEngine.Vector4(170, 170, 170, 170);
            else if (path.EndsWith("ui_area_card_frame.png")) border = new UnityEngine.Vector4(62, 62, 62, 62); // 6% of 1024 each side (next-prompts §34)
            else if (path.Contains("ui_button_")) border = new UnityEngine.Vector4(192, 0, 192, 0); // half-circle caps
            else if (path.EndsWith("ui_hud_plate.png")) border = new UnityEngine.Vector4(130, 130, 130, 130);
            else if (path.EndsWith("board_frame.png")) border = new UnityEngine.Vector4(150, 150, 150, 150);
            else if (path.EndsWith("ui_bubble.png")) border = new UnityEngine.Vector4(150, 150, 150, 150); // the tail sits in the bottom-left corner
            else
            {
                border = UnityEngine.Vector4.zero;
                return false;
            }
            return true;
        }
    }
}
