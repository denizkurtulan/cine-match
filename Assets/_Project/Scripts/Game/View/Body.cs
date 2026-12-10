using Match3.Motion;
using UnityEngine;

namespace Match3.Game
{
    /// <summary>One spring-driven value. Commands only move the target; position and velocity carry on (interruptible).</summary>
    public sealed class Body
    {
        private SpringState state;
        private float moveSize = 1f;

        public SpringParams Params;
        public float Target { get; private set; }
        public float Value => state.X;
        public float Velocity => state.V;

        public Body(SpringParams p, float value)
        {
            Params = p;
            state = new SpringState(value, 0f);
            Target = value;
        }

        public void To(float target)
        {
            moveSize = Mathf.Max(Mathf.Abs(target - state.X), 0.05f);
            Target = target;
        }

        public void To(float target, SpringParams p)
        {
            Params = p;
            To(target);
        }

        public void Kick(float velocity) => state.V += velocity;

        public void Snap(float value)
        {
            state = new SpringState(value, 0f);
            Target = value;
        }

        public void Step(float dt)
        {
            if (MotionSettings.ReducedMotion)
            {
                state = new SpringState(Target, 0f);
                return;
            }
            state = SpringMath.Step(Params, state, Target, dt);
        }

        public bool Settled => SpringMath.IsSettled(state, Target, moveSize);
    }
}
