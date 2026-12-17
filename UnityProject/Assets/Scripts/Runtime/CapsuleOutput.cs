using System;
using System.IO;
using System.Net.Sockets;
using UnityEngine;

namespace Mechatronka
{
    public sealed class CapsuleOutput : IDisposable
    {
        public const string FuturiftProductName = "Мехатронка FutuRift PCVR";
        public const string FuturiftExecutableName = "Mechatronka-FutuRift";
        const double Interval = .02;
        readonly CapsuleMotion motion = new();
        readonly bool requireTrackedVr;
        readonly bool futurift;
        CapsuleTransport transport;
        double lastFrame, nextSend;
        bool active;

        CapsuleOutput(CapsuleTransport transport, CapsuleProfile profile, bool requireTrackedVr)
        {
            this.transport = transport;
            this.requireTrackedVr = requireTrackedVr;
            futurift = profile == CapsuleProfile.FuturiftUdp;
            lastFrame = Time.realtimeSinceStartupAsDouble;
        }

        public static CapsuleOutput OpenForGame()
        {
            bool dedicatedFuturift = Application.productName == FuturiftProductName
                || string.Equals(Path.GetFileName(Application.dataPath), FuturiftExecutableName + "_Data", StringComparison.OrdinalIgnoreCase);
            CapsuleProfile profile = CapsuleProfile.Off;
            bool requireTrackedVr = dedicatedFuturift;
            foreach (string arg in Environment.GetCommandLineArgs())
            {
                if (string.Equals(arg, "-capsule-require-vr", StringComparison.OrdinalIgnoreCase))
                {
                    requireTrackedVr = true;
                    continue;
                }
                CapsuleProfile requested = arg.ToLowerInvariant() switch
                {
                    "-capsule-preview" => CapsuleProfile.Preview,
                    "-capsule-xdof2" => CapsuleProfile.Xdof2,
                    "-capsule-xdof4" => CapsuleProfile.Xdof4,
                    "-capsule-futurift" => CapsuleProfile.FuturiftUdp,
                    _ => CapsuleProfile.Off
                };
                if (requested == CapsuleProfile.Off) continue;
                if (profile != CapsuleProfile.Off && profile != requested)
                {
                    Debug.LogWarning("Capsule output disabled: select one profile.");
                    return null;
                }
                profile = requested;
            }

            if (profile == CapsuleProfile.Off && dedicatedFuturift) profile = CapsuleProfile.FuturiftUdp;
            if (profile == CapsuleProfile.Off) return null;
            try
            {
                var transport = new CapsuleTransport(profile);
                try { transport.Send(default); }
                catch { transport.Dispose(); throw; }
                var output = new CapsuleOutput(transport, profile, requireTrackedVr);
                Debug.Log($"Capsule telemetry started: {profile}.");
                return output;
            }
            catch (Exception error) when (TransportError(error))
            {
                Debug.LogWarning("Capsule output unavailable: " + error.Message);
                return null;
            }
        }

        public void Step(float yaw, float pitch, bool fired, bool live, bool vrTracked, double now, bool pausedInFocus)
        {
            bool trackingReady = !requireTrackedVr || vrTracked;
            live &= trackingReady;
            var latest = motion.Step(yaw, pitch, fired, live, now - lastFrame, futurift && pausedInFocus && trackingReady, futurift);
            lastFrame = now;
            bool neutralNow = active && !live;
            active = live;
            if (!neutralNow && now < nextSend) return;
            nextSend = now + Interval;
            Write(latest);
        }

        public void Neutral()
        {
            motion.Reset();
            active = false;
            lastFrame = Time.realtimeSinceStartupAsDouble;
            Write(default);
        }

        void Write(CapsuleFrame frame)
        {
            try { transport?.Send(frame); }
            catch (Exception error) when (TransportError(error))
            {
                Debug.LogWarning("Capsule telemetry stopped: " + error.Message);
                Dispose();
            }
        }

        public void Dispose()
        {
            var current = transport;
            transport = null;
            try { current?.Dispose(); }
            catch (Exception error) when (TransportError(error))
            {
                Debug.LogWarning("Capsule telemetry stop: " + error.Message);
            }
        }

        static bool TransportError(Exception error) => error is IOException or SocketException
            or UnauthorizedAccessException or PlatformNotSupportedException or ArgumentException;
    }
}
