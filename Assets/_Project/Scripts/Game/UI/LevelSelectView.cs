using UnityEngine;
using UnityEngine.UI;

namespace Match3.Game
{
    /// <summary>Where a level stands for the player: won, the one to play next, not reached yet (Locked), or not reached
    /// but playable while the locks are off (Open).</summary>
    public enum LevelState { Done, Next, Locked, Open }

    /// <summary>
    /// "Levels": one row per level on a cream card over the studio. Won levels carry a check, the next one is the red row,
    /// the ones after it are locked while <see cref="LocksOn"/> (open, plain cream rows, while it is off); any playable row
    /// opens its start card (as Play on home does), a locked one does nothing. The list opens scrolled to the next level.
    /// The way home is top left, as on every screen.
    /// </summary>
    public sealed class LevelSelectView : MonoBehaviour
    {
        public SpringPanel panel;
        public RectTransform list;
        public Button home;

        public const float RowHeight = 120f, RowGap = 20f;

        /// <summary>
        /// Levels after the next are locked. Off for now (user's call, 2026-12-08): every level can be chosen; true brings
        /// the locks back. Won levels keep their check and the next level stays the red row either way.
        /// </summary>
        public static bool LocksOn = false;

        private AppFlow flow;

        public static LevelState StateOf(int index, int completed) =>
            index < completed ? LevelState.Done : index == completed ? LevelState.Next : LocksOn ? LevelState.Locked : LevelState.Open;

        public void Show(AppFlow appFlow)
        {
            flow = appFlow;
            foreach (Transform child in list) Destroy(child.gameObject);
            list.DetachChildren();
            var next = 0;
            if (flow.catalog == null || flow.catalog.levels.Count == 0)
            {
                UiFactory.Label("empty", list, "No level catalog yet. Run Match3 ▸ Create Default Levels.", UiFactory.Small, PlaceholderArt.Ink)
                    .gameObject.AddComponent<LayoutElement>().preferredHeight = 120;
            }
            else
            {
                var completed = Progress.Completed;
                next = Mathf.Min(completed, flow.catalog.levels.Count - 1);
                for (var i = 0; i < flow.catalog.levels.Count; i++) Row(i, StateOf(i, completed));
            }
            home.onClick.RemoveAllListeners();
            home.onClick.AddListener(flow.ShowHome);
            flow.controller.ShowBackdrop();
            panel.Open();
            ScrollTo(next);
        }

        private void Row(int index, LevelState state)
        {
            var fill = state == LevelState.Next ? PlaceholderArt.Accent : state == LevelState.Locked ? UiFactory.Surface : PlaceholderArt.Ground;
            var ink = state == LevelState.Next ? Color.white : PlaceholderArt.Ink;
            var b = UiFactory.Button($"level {index + 1}", list, flow.catalog.levels[index].levelName, fill, ink, RowHeight);
            b.gameObject.AddComponent<RoundedCard>();
            var label = b.GetComponentInChildren<Text>();
            label.alignment = TextAnchor.MiddleLeft;
            label.rectTransform.offsetMin = new Vector2(40f, 0f);
            if (state == LevelState.Done || state == LevelState.Locked)
            {
                var mark = UiFactory.Rect("mark", b.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f));
                mark.pivot = new Vector2(1f, 0.5f);
                mark.sizeDelta = new Vector2(64f, 64f);
                mark.anchoredPosition = new Vector2(-32f, 0f);
                var img = mark.gameObject.AddComponent<Image>();
                img.sprite = state == LevelState.Done ? PlaceholderArt.Check() : PlaceholderArt.LockIcon();
                img.color = state == LevelState.Done ? PlaceholderArt.ColorOf(Match3.Core.PieceColor.Green) : Color.white;
                img.preserveAspect = true;
                img.raycastTarget = false;
            }
            else if (state == LevelState.Next)
            {
                UiFactory.Label("play", b.transform, "Play", UiFactory.Small, Color.white, TextAnchor.MiddleRight)
                    .rectTransform.offsetMax = new Vector2(-40f, 0f);
            }
            b.interactable = state != LevelState.Locked;
            if (state == LevelState.Locked) return;
            b.onClick.AddListener(() => flow.OpenLevelStart(index));
        }

        /// <summary>Scrolls so the next level's row sits in the upper part of the list (clamped to its ends).</summary>
        private void ScrollTo(int index)
        {
            var viewport = list.parent as RectTransform;
            if (viewport == null) return;
            LayoutRebuilder.ForceRebuildLayoutImmediate(list);
            var top = index * (RowHeight + RowGap);
            var most = Mathf.Max(0f, list.rect.height - viewport.rect.height);
            list.anchoredPosition = new Vector2(list.anchoredPosition.x, Mathf.Clamp(top - viewport.rect.height * 0.3f, 0f, most));
        }

        public void Hide() => panel.Close();
    }
}
