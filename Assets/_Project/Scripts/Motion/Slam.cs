namespace Match3.Motion
{
    /// <summary>
    /// A hinged arm pushed shut by a spring onto a wall: the clapper's striped arm onto its rail. The spring pulls toward a
    /// point past the wall (the hand presses it shut), so the arm arrives with speed; the wall sends it back with a share of
    /// that speed (wood on wood) until a bounce is too weak to lift it, and it rests on the wall. Degrees, positive opens.
    /// </summary>
    public struct Slam
    {
        /// <summary>
        /// A bounce that would lift the arm by less than this (degrees) against the hand's push stays down: the arm rests.
        /// A bounce of speed u rises u²/(2a), a the push's pull at the rail (ω²·press), so the test holds at any frame rate
        /// and any tempo (a fixed speed did not: at 60 fps a stiff push re-gained it every frame and the arm never rested).
        /// </summary>
        public const float RestLift = 0.1f;

        public float Angle, Velocity;
        public bool Struck, Resting;
        /// <summary>How fast the arm was going when it first met the wall, degrees/s.</summary>
        public float StrikeSpeed;
        /// <summary>How high the arm has sprung back off the rail since it first struck it, degrees: the clack.</summary>
        public float Lift;

        public void Kick(float velocity)
        {
            Velocity += velocity;
            Resting = false;
        }

        /// <summary>The longest stretch one physics step covers, seconds: a frame is cut into steps this short, so the arm
        /// meets the rail at its true speed at any frame rate (a whole 60 fps frame overshot the rail, met it slower, and the
        /// clack back was lost at a calmer tempo).</summary>
        public const float MaxStep = 1f / 240f;

        public void Step(SpringParams p, float wall, float press, float restitution, float dt, bool reduced = false)
        {
            if (Resting) return;
            if (reduced)
            {
                Angle = wall;
                Velocity = 0f;
                Struck = Resting = true;
                return;
            }
            var n = System.Math.Max(1, (int)System.Math.Ceiling(dt / MaxStep - 1e-4));
            for (var i = 0; i < n && !Resting; i++) StepOnce(p, wall, press, restitution, dt / n);
        }

        private void StepOnce(SpringParams p, float wall, float press, float restitution, float dt)
        {
            var s = SpringMath.Exact(p, Angle, Velocity, wall - press, dt);
            Angle = s.X;
            Velocity = s.V;
            if (Angle > wall)
            {
                if (Struck && Angle - wall > Lift) Lift = Angle - wall;
                return;
            }
            if (!Struck)
            {
                Struck = true;
                StrikeSpeed = -Velocity;
            }
            Angle = wall; // the rail catches it: the arm never passes through the slate
            if (Velocity < 0f) Velocity = -Velocity * restitution;
            var pull = p.Stiffness / p.Mass * press; // degrees/s² toward the rail, at the rail
            if (Velocity * Velocity < 2f * pull * RestLift)
            {
                Velocity = 0f;
                Resting = true;
            }
        }
    }
}
