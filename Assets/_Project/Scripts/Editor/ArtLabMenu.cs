using Match3.Game;
using UnityEditor;

namespace Match3.EditorTools
{
    /// <summary>Art Lab menüsü: oyunu açar ve doğrudan karşılaştırma ekranını gösterir; sanat deposunun yerini değiştirir.</summary>
    public static class ArtLabMenu
    {
        [MenuItem("Match3/Art Lab")]
        public static void Open()
        {
            ArtLab.Requested = true;
            SceneBuilder.OpenAndPlay();
        }

        [MenuItem("Match3/Art Lab Klasörünü Seç…")]
        public static void ChooseRoot()
        {
            var chosen = EditorUtility.OpenFolderPanel("match3-art klasörü", ArtLab.Root, "");
            if (!string.IsNullOrEmpty(chosen)) EditorPrefs.SetString("Match3.ArtRoot", chosen);
        }
    }
}
