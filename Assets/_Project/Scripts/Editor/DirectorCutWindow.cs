using Match3.Game;
using UnityEditor;
using UnityEngine;

namespace Match3.EditorTools
{
    /// <summary>
    /// Geliştirici penceresi: oyun çalışırken yönetmen kurgusunun o anki tepkisi, kuyruğu, son 10 kararı ve nedenleri,
    /// görünen yüz ve tepki tablosu. Window ▸ Match3 ▸ Yönetmen kurgusu.
    /// </summary>
    public sealed class DirectorCutWindow : EditorWindow
    {
        private Vector2 scroll;
        private bool showTable;

        [MenuItem("Window/Match3/Yönetmen kurgusu")]
        public static void Open() => GetWindow<DirectorCutWindow>("Yönetmen kurgusu");

        private void Update()
        {
            if (Application.isPlaying) Repaint();
        }

        private void OnGUI()
        {
            var cut = DirectorCut.Main;
            var now = DirectorCut.Clock();
            scroll = EditorGUILayout.BeginScrollView(scroll);
            if (!Application.isPlaying) EditorGUILayout.HelpBox("Oyun çalışırken canlı gösterir.", MessageType.Info);

            EditorGUILayout.LabelField("Şimdi", EditorStyles.boldLabel);
            var cam = Application.isPlaying ? Object.FindFirstObjectByType<DirectorCamView>() : null;
            if (cam != null)
                EditorGUILayout.LabelField("Görünen yüz", $"{cam.Mood}   (kalıcı durum: {cam.Brain.Mood}, oyuncuya bakıyor: {cam.AtPlayer})");
            var current = cut.Current;
            EditorGUILayout.LabelField("Tepki", current == null ? "—" :
                $"{current.Event}  öncelik {current.Priority}  {Mathf.Max(0f, cut.Until - now):0.0} sn kaldı" +
                $"  yüz: {(cut.FaceShown ? current.Face.ToString() : "dinleniyor")}  klip: {cut.Clip ?? "—"}");
            EditorGUILayout.LabelField("Replik", cut.Speaking(now) ? $"{cut.Line} ({cut.LineUntil - now:0.0} sn)" : "—");
            EditorGUILayout.LabelField("Kuyruk", cut.Queued == null ? "boş" : $"{cut.Queued.Event} (öncelik {cut.Queued.Priority})");
            var footage = cam != null ? cam.Footage : null;
            if (footage != null)
                EditorGUILayout.LabelField("Video", footage.Showing ? footage.ToString() : $"durağan kare: {footage.StillShown}");

            EditorGUILayout.Space();
            EditorGUILayout.LabelField($"Son {DirectorCut.LogSize} karar", EditorStyles.boldLabel);
            for (var i = cut.Log.Count - 1; i >= 0; i--) EditorGUILayout.LabelField(cut.Log[i].ToString());

            EditorGUILayout.Space();
            showTable = EditorGUILayout.Foldout(showTable, "Tepki tablosu");
            if (showTable)
                foreach (var r in DirectorReactions.Table)
                    EditorGUILayout.LabelField(r.Event.ToString(),
                        $"öncelik {r.Priority}{(r.Interruptible ? "" : " kesilemez")}{(r.QueueOnEqual ? " eşitte kuyruk" : "")}  " +
                        $"yüz {(r.Face.HasValue ? r.Face.ToString() : "—")} {r.Hold:0.0} sn  klip {(r.Clips.Length > 0 ? r.Clips[0].Value : "—")}  " +
                        $"replik {(r.Lines.Length > 0 ? r.Lines[0].Value.ToString() : "—")}  " +
                        $"dinlenme y{r.FaceRest:0}/k{r.ClipRest:0}/r{r.LineRest:0}{(r.Group != null ? " grup " + r.Group : "")}");
            EditorGUILayout.EndScrollView();
        }
    }
}
