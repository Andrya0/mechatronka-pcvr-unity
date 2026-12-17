using System;
using System.Numerics;

namespace Mechatronka
{
    public readonly struct FlightPath
    {
        static readonly float[][] headings = {
            new[] {-19f, 14, -9, 26}, new[] {-33f, 31, 8, -42, 45, -12},
            new[] {37f, -54, 12, 58, -18, -35, 69}, new[] {-54f, 24, 74, -85, -19, 37, 13, -69, 58},
            new[] {-37f, 88, -117, 37, 123, -81, 0, 61, -52, 81, -22}
        };
        public const float PulseVelocity = 194, PulseLife = .92f, PulseRadius = .26f;
        static readonly Vector3 origin = new(0, 0, -.6f);
        readonly Vector3 forward, tangent;
        readonly float phase, amplitude, altitude, weave, verticalSwing;
        readonly bool practice;
        public float Duration { get; }
        public Vector3 Bearing => forward;

        public FlightPath(DroneKind kind, int wave, int index, bool training)
        {
            float angle = (training ? -5 : headings[wave - 1][index]) * MathF.PI / 180;
            forward = new Vector3(MathF.Sin(angle), 0, MathF.Cos(angle));
            tangent = new Vector3(forward.Z, 0, -forward.X);
            phase = index * 1.31f + wave * .72f;
            practice = training;
            Duration = training ? 3f : (kind == DroneKind.Atlas ? 27 : kind == DroneKind.Wasp ? 21 : 17.2f) - wave * .72f;
            amplitude = kind == DroneKind.Atlas ? 9 : kind == DroneKind.Wasp ? 16 : 19;
            weave = kind == DroneKind.Atlas ? 1.2f : kind == DroneKind.Wasp ? 2.1f : 2.62f;
            altitude = training ? 11 : 23 + index % 3 * 8 + (kind == DroneKind.Atlas ? 6 : 0);
            verticalSwing = kind == DroneKind.Atlas ? 2 : 4.5f;
        }

        public Vector3 Sample(float t)
        {
            if (practice)
                return origin + forward * (38 + MathF.Cos(t * 3.1f) * 4) + tangent * MathF.Sin(t * 2.2f) * 7.5f
                    + Vector3.UnitY * (altitude + 1.65f * MathF.Sin(t * 2.3f));
            t = Math.Clamp(t, 0, 1);
            float approach = 116 * (1 - t) + 14;
            float side = amplitude * MathF.Sin(t * MathF.PI * weave + phase) * (1 - t * .42f);
            float height = altitude + (15 - altitude) * t + MathF.Sin(t * 9f + phase) * verticalSwing;
            return origin + forward * approach + tangent * side + Vector3.UnitY * height;
        }

        public static int Integrity(DroneKind kind) => kind == DroneKind.Atlas ? 15 : kind == DroneKind.Wasp ? 9 : 6;
        public static float Scale(DroneKind kind) => kind == DroneKind.Atlas ? 1.67f : kind == DroneKind.Wasp ? 1.22f : .97f;
        public static float HitRadius(DroneKind kind) => Scale(kind) * 2.15f + .65f;
    }
}
