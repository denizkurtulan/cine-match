using UnityEditor;
using UnityEngine;

namespace Match3.EditorTools
{
    /// <summary>
    /// The app icon (match3-art ui/app_icon_v01, approved): a 1024 px opaque square outside Resources, so it is not packed
    /// into the game's own art. Imported as a plain texture at full size and set as the default icon, which iOS and Android
    /// scale to each size they need. It also puts the splash art (bg_splash) behind Unity's own launch screen, so the
    /// engine's splash and the game's splash (SplashView) look like one.
    /// </summary>
    public static class AppIconSetup
    {
        public const string Path = "Assets/_Project/AppIcon/app_icon.png";

        public const string SplashPath = "Assets/_Project/Art/Resources/Backgrounds/bg_splash.png";

        [MenuItem("Match3/Set App Icon and Splash")]
        public static void Apply()
        {
            if (AssetImporter.GetAtPath(Path) is TextureImporter ti)
            {
                ti.textureType = TextureImporterType.Default;
                ti.npotScale = TextureImporterNPOTScale.None;
                ti.alphaSource = TextureImporterAlphaSource.None; // opaque: the stores reject transparent corners
                ti.mipmapEnabled = false;
                ti.maxTextureSize = 1024;
                ti.textureCompression = TextureImporterCompression.Uncompressed;
                ti.SaveAndReimport();
            }
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(Path);
            if (icon == null)
            {
                Debug.LogWarning("Match3: no app icon at " + Path);
                return;
            }
            PlayerSettings.SetIconsForTargetGroup(BuildTargetGroup.Unknown, new[] { icon });
            var splash = AssetDatabase.LoadAssetAtPath<Sprite>(SplashPath);
            if (splash != null)
            {
                PlayerSettings.SplashScreen.background = splash;
                PlayerSettings.SplashScreen.backgroundPortrait = splash;
                PlayerSettings.SplashScreen.backgroundColor = new Color(0.11f, 0.11f, 0.12f);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("Match3: app icon set from " + Path);
        }
    }
}
