using UnityEditor;
using UnityEngine;

namespace Match3.EditorTools
{
    /// <summary>
    /// Import settings for everything under Assets/_Project/Audio: effects are mono and decompressed when loaded, so they
    /// start with no delay; music streams from disk (Vorbis), so three long tracks cost little memory.
    /// </summary>
    public sealed class AudioImport : AssetPostprocessor
    {
        private const string AudioRoot = "Assets/_Project/Audio/";

        private void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith(AudioRoot)) return;
            var importer = (AudioImporter)assetImporter;
            var music = assetPath.Contains("/Music/");
            var s = importer.defaultSampleSettings;
            s.loadType = music ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.quality = music ? 0.6f : 0.8f;
            importer.defaultSampleSettings = s;
            importer.forceToMono = !music;
            importer.loadInBackground = music;
        }
    }
}
