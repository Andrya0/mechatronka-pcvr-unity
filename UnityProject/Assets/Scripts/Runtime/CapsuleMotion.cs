using System;

namespace Mechatronka
{
    public readonly struct CapsuleFrame
    {
        public readonly double Pitch, Roll;
        public CapsuleFrame(double pitch, double roll) { Pitch = pitch; Roll = roll; }
    }

    public sealed class CapsuleMotion
    {
        public const double MaxPitch = 2.0, MaxRoll = 1.8;
        const double RecoilDuration = .64;
        double pitch, roll, previousYaw, impulse;
        double recoilRemaining, recoilPitch, recoilRoll;
        int recoilDirection = -1;
        bool tracking;

        public CapsuleFrame Step(double azimuth, double elevation, bool fired, bool active, double elapsed, bool easePause = false,
            bool futuriftRecoil = false)
        {
            if (!active && easePause && elapsed > 0 && elapsed <= .25)
            {
                tracking = false;
                pitch = Clamp(pitch + recoilPitch, MaxPitch);
                roll = Clamp(roll + recoilRoll, MaxRoll);
                impulse = 0;
                recoilRemaining = recoilPitch = recoilRoll = 0;
                double remaining = Math.Exp(-elapsed * 10);
                pitch *= remaining;
                roll *= remaining;
                if (Math.Abs(pitch) < .01) pitch = 0;
                if (Math.Abs(roll) < .01) roll = 0;
                return new CapsuleFrame(pitch, roll);
            }

            if (!active || double.IsNaN(azimuth) || double.IsInfinity(azimuth) ||
                double.IsNaN(elevation) || double.IsInfinity(elevation) ||
                double.IsNaN(elapsed) || elapsed <= 0 || elapsed > .25)
            {
                Reset();
                return default;
            }

            double turn = tracking ? Servo.Wrap((float)(azimuth - previousYaw)) / elapsed : 0;
            tracking = true;
            previousYaw = azimuth;
            double smoothing = 1 - Math.Exp(-elapsed * 5);
            double wantPitch = -Clamp(elevation * .027, MaxPitch - .85);
            double wantRoll = Clamp(turn * .014, MaxRoll);
            if (futuriftRecoil)
            {
                if (fired) recoilDirection = -recoilDirection;
                recoilRemaining = fired ? RecoilDuration : Math.Max(0, recoilRemaining - elapsed);
                double fraction = 1 - recoilRemaining / RecoilDuration;
                double envelope = 1 - fraction;
                double phase = fraction * 2 * Math.PI;
                double recoilSmoothing = 1 - Math.Exp(-elapsed * 20);
                recoilPitch += (.95 * envelope * Math.Sin(phase) - recoilPitch) * recoilSmoothing;
                recoilRoll += (recoilDirection * 1.25 * envelope * Math.Sin(phase) - recoilRoll) * recoilSmoothing;
            }
            else
            {
                impulse = fired ? .85 : Math.Max(0, impulse - elapsed * 3);
                wantPitch += impulse;
            }
            pitch += (wantPitch - pitch) * smoothing;
            roll += (wantRoll - roll) * smoothing;
            double outputPitch = Clamp(pitch + recoilPitch, MaxPitch);
            double outputRoll = Clamp(roll + recoilRoll, MaxRoll);
            return new CapsuleFrame(outputPitch, outputRoll);
        }

        public void Reset()
        {
            pitch = roll = impulse = 0;
            recoilRemaining = recoilPitch = recoilRoll = 0;
            recoilDirection = -1;
            tracking = false;
        }

        static double Clamp(double value, double maximum) => Math.Max(-maximum, Math.Min(value, maximum));
    }
}
