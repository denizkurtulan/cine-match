using System;

namespace Match3.Motion
{
    /// <summary>A damped spring: mass, stiffness, damping. Every motion in the game comes from one of these.</summary>
    public readonly struct SpringParams
    {
        public readonly float Mass, Stiffness, Damping;

        public SpringParams(float mass, float stiffness, float damping)
        {
            Mass = mass;
            Stiffness = stiffness;
            Damping = damping;
        }

        /// <summary>k = m(2πf)², c = 2ζ√(km).</summary>
        public static SpringParams FromFrequency(float mass, float hz, float zeta)
        {
            var w = 2f * (float)Math.PI * hz;
            var k = mass * w * w;
            return new SpringParams(mass, k, 2f * zeta * (float)Math.Sqrt(k * mass));
        }

        public float NaturalFrequency => (float)Math.Sqrt(Stiffness / Mass);
        public float DampingRatio => Damping / (2f * (float)Math.Sqrt(Stiffness * Mass));
    }

    public struct SpringState
    {
        public float X, V;
        public SpringState(float x, float v) { X = x; V = v; }
    }
}
