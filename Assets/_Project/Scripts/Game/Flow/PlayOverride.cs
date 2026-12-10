namespace Match3.Game
{
    /// <summary>The level editor's "play this level" button: remembers one level asset path for the next Play Mode start.</summary>
    public static class PlayOverride
    {
        private const string Key = "Match3.PlayOverride";

        public static string LevelAssetPath
        {
#if UNITY_EDITOR
            get => UnityEditor.EditorPrefs.GetString(Key, "");
            set => UnityEditor.EditorPrefs.SetString(Key, value ?? "");
#else
            get => "";
            set { }
#endif
        }

        public static string TakeOnce()
        {
            var path = LevelAssetPath;
            LevelAssetPath = "";
            return path;
        }
    }
}
