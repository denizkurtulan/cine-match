using Match3.Motion;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Match3.Game
{
    /// <summary>Keeps a RectTransform inside Screen.safeArea (notches, home indicator).</summary>
    public sealed class SafeAreaFitter : MonoBehaviour
    {
        private Rect last;

        private void Update()
        {
            var sa = Screen.safeArea;
            if (sa == last || Screen.width == 0) return;
            last = sa;
            var rt = (RectTransform)transform;
            rt.anchorMin = new Vector2(sa.xMin / Screen.width, sa.yMin / Screen.height);
            rt.anchorMax = new Vector2(sa.xMax / Screen.width, sa.yMax / Screen.height);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }
    }
}
