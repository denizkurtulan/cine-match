using Match3.Game;
using UnityEditor;
using UnityEngine;
using Progress = Match3.Game.Progress;

namespace Match3.EditorTools
{
    /// <summary>
    /// Geliştirici kaydı: 14 Level kazanılmış (Play, Level 15'i gösterir), stüdyoda hiç inşaat yok, altı alanın hepsini inşa
    /// etmeye yetecek ek yıldız (DevSave.Bonus) ve Home'da bütün Level'ları açan küçük bir "Levels" düğmesi; sonra oyunu
    /// açar. Yalnızca geliştirici için: oyuncunun ekonomisi ve 15 yıldızlık demo aynı kalır, her sıfırlama bunları siler.
    /// </summary>
    public static class DevSaveMenu
    {
        /// <summary>Kazanılmış sayılan Level sayısı = harcanmamış yıldız sayısı.</summary>
        public const int WonLevels = 14;
        /// <summary>Ek yıldız: altı alanın görevleri toplam 79 yıldız; bol bol yetsin.</summary>
        public const int BonusStars = 100;

        [MenuItem("Match3/Play (Geliştirici Kaydı)")]
        public static void PlayWithDevSave()
        {
            Apply();
            SceneBuilder.OpenAndPlay();
        }

        /// <summary>Yeni oyuncu: bütün kayıt silinir (ilerleme, yıldız, stüdyo, rehberler, jeton, can, ayarlar).</summary>
        [MenuItem("Match3/Play (Sıfırdan)")]
        public static void PlayFresh()
        {
            PlayerPrefs.DeleteAll();
            PlayerPrefs.Save();
            SceneBuilder.OpenAndPlay();
        }

        public static void Apply()
        {
            Progress.Reset();
            Progress.MarkWon(WonLevels - 1);
            Studio.Reset();
            DevSave.Turn(true, BonusStars); // sıfırlamalardan sonra: onlar bunu siler
            PlayerPrefs.Save();
        }
    }
}
