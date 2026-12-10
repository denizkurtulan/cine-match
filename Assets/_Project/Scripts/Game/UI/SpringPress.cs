using Match3.Motion;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Match3.Game
{
    /// <summary>Button press on a "tight" spring: down to 0.94, back to 1, interruptible.</summary>
    public sealed class SpringPress : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        private Body scale;
        private Body Scale => scale ?? (scale = new Body(FeelPresets.Press, 1f)); // never depends on Awake having run

        public void OnPointerDown(PointerEventData e) => Scale.To(0.94f);
        public void OnPointerUp(PointerEventData e) => Scale.To(1f);
        public void OnPointerExit(PointerEventData e) => Scale.To(1f);

        private void Update()
        {
            Scale.Step(Time.deltaTime);
            transform.localScale = Vector3.one * Scale.Value;
        }
    }
}
