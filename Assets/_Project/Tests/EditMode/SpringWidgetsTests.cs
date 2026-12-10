using Match3.Game;
using NUnit.Framework;
using UnityEngine;

namespace Match3.Tests
{
    /// <summary>Widgets must work even if Unity calls into them before Awake (seen when Play starts during editor startup).</summary>
    public class SpringWidgetsTests
    {
        [Test]
        public void SpringPress_WorksWithoutAwake()
        {
            var go = new GameObject("press");
            var press = go.AddComponent<SpringPress>(); // edit mode: Awake is not called
            Assert.DoesNotThrow(() => press.OnPointerDown(null));
            Assert.DoesNotThrow(() => press.OnPointerUp(null));
            Object.DestroyImmediate(go);
        }

        [Test]
        public void SpringPulse_WorksWithoutAwake()
        {
            var go = new GameObject("pulse");
            var pulse = go.AddComponent<SpringPulse>();
            Assert.DoesNotThrow(() => pulse.Pulse());
            Object.DestroyImmediate(go);
        }
    }
}
