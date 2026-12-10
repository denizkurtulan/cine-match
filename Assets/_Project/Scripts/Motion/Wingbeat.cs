namespace Match3.Motion
{
    /// <summary>
    /// A wing on a spring, beating by itself. While driven, the spring holds the wing raised; each time the wing tops out
    /// (its upward speed runs out) it gets a downstroke kick, and the spring brings it back up. Nothing counts time: the
    /// beat rate is the spring's own, its size comes from the kick against the damping. Undriven, the wing folds back to
    /// how it is drawn. Degrees, positive raises the wing.
    /// </summary>
    public struct Wingbeat
    {
        public float Angle, Velocity;
        /// <summary>Downstrokes so far.</summary>
        public int Strokes;
        /// <summary>A downstroke began on the last step: the moment the wing pushes the bird up.</summary>
        public bool Downstroke;

        /// <summary>A downstroke now (the first beat of a take-off).</summary>
        public void Stroke(float stroke)
        {
            Velocity -= stroke;
            Strokes++;
        }

        public void Step(SpringParams p, bool driven, float raised, float stroke, float dt, bool reduced = false)
        {
            Downstroke = false;
            if (reduced)
            {
                Angle = 0f; // still wings: the bird glides
                Velocity = 0f;
                return;
            }
            var rising = Velocity > 0f;
            var s = SpringMath.Exact(p, Angle, Velocity, driven ? raised : 0f, dt);
            Angle = s.X;
            Velocity = s.V;
            if (!driven || !rising || Velocity > 0f) return;
            Velocity -= stroke;
            Strokes++;
            Downstroke = true;
        }
    }
}
