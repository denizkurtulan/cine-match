using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Match3.Game
{
    /// <summary>
    /// A tick when a button is pressed. It listens to the pointer and submit events directly, not to onClick, because
    /// screens clear their buttons' onClick listeners when they rewire them.
    /// </summary>
    public sealed class ClickSound : MonoBehaviour, IPointerClickHandler, ISubmitHandler
    {
        private Selectable target;

        public void OnPointerClick(PointerEventData e)
        {
            if (e.button == PointerEventData.InputButton.Left) Click();
        }

        public void OnSubmit(BaseEventData e) => Click();

        public void Click()
        {
            if (target == null) target = GetComponent<Selectable>();
            if (target != null && !target.IsInteractable()) return;
            Sfx.Play(SoundId.Tap);
        }
    }
}
