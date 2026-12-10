using Match3.Motion;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Match3.Game
{
    /// <summary>A panel that opens and closes on the "solid" spring: alpha 0→1, content scale 0.92→1.</summary>
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class SpringPanel : MonoBehaviour
    {
        public RectTransform content;
        private CanvasGroup group;
        private Body alpha, scale;
        private bool open;

        private void Init()
        {
            if (group != null) return;
            group = GetComponent<CanvasGroup>();
            alpha = new Body(FeelPresets.Panel, 0f);
            scale = new Body(FeelPresets.Panel, 0.92f);
        }

        public bool IsOpen => open;
        public bool Settled => group == null || (alpha.Settled && scale.Settled);

        public void Open()
        {
            Init();
            open = true;
            gameObject.SetActive(true);
            alpha.To(1f);
            scale.To(1f);
            group.blocksRaycasts = true;
            group.interactable = true;
        }

        public void Close()
        {
            Init();
            open = false;
            alpha.To(0f);
            scale.To(0.92f);
            group.blocksRaycasts = false;
            group.interactable = false;
            if (!gameObject.activeInHierarchy) Apply();
        }

        private void Update()
        {
            alpha.Step(Time.deltaTime);
            scale.Step(Time.deltaTime);
            Apply();
            if (!open && alpha.Value <= 0.01f) gameObject.SetActive(false);
        }

        private void Apply()
        {
            group.alpha = Mathf.Clamp01(alpha.Value);
            if (content != null) content.localScale = Vector3.one * scale.Value;
        }
    }
}
