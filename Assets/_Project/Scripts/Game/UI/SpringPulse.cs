using Match3.Motion;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Match3.Game
{
    /// <summary>A small "playful" pulse, e.g. when a goal counter changes.</summary>
    public sealed class SpringPulse : MonoBehaviour
    {
        private Body offset;
        private Body Offset => offset ?? (offset = new Body(FeelPresets.Pop, 0f));

        public void Pulse() => Offset.Kick(1.6f);

        private void Update()
        {
            Offset.Step(Time.deltaTime);
            transform.localScale = Vector3.one * (1f + Offset.Value);
        }
    }
}
