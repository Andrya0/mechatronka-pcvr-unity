using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using UnityEngine;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace Mechatronka
{
    enum VestEffect { Shot, Hit, DroneDown, Recharge, Breach }

    sealed class VestOutput : IDisposable
    {
        const int VestDevice = 0;
        const int AutomaticRequestId = -1;

        [Serializable]
        sealed class Settings
        {
            public string workspaceId = "";
            public string sdkApiKey = "";
            public int intensity = 65;
        }

        sealed class Pattern
        {
            public readonly int Duration;
            public readonly float[] X, Y;
            public readonly int[] Strength;

            public Pattern(int duration, float[] x, float[] y, int[] strength)
            {
                Duration = duration;
                X = x;
                Y = y;
                Strength = strength;
            }
        }

        static readonly Pattern[] Patterns =
        {
            new(100, new[] { .34f, .66f }, new[] { .56f, .56f }, new[] { 48, 48 }),
            new(95, new[] { .50f }, new[] { .28f }, new[] { 42 }),
            new(215, new[] { .25f, .50f, .75f }, new[] { .47f, .68f, .47f }, new[] { 68, 61, 68 }),
            new(145, new[] { .39f, .61f }, new[] { .82f, .82f }, new[] { 31, 31 }),
            new(275, new[] { .23f, .50f, .77f }, new[] { .18f, .38f, .18f }, new[] { 80, 72, 80 })
        };

        static VestOutput instance;
        static bool checkedConfiguration;
        readonly Queue<VestEffect> pending = new();
        readonly List<(int Request, long Ends)> active = new();
        readonly object gate = new();
        readonly Thread thread;
        readonly int intensity;
        readonly int[] strength = new int[3];
        bool stop, closing;

        VestOutput(Settings settings)
        {
            intensity = Math.Clamp(settings.intensity, 0, 100);
            thread = new Thread(() => Run(settings)) { IsBackground = true, Name = "bHaptics vest" };
            thread.Start();
        }

        public static VestOutput ForGame()
        {
            if (checkedConfiguration) return instance;
            checkedConfiguration = true;
            if (Application.platform != RuntimePlatform.WindowsPlayer) return null;
            string path = Path.Combine(Path.GetDirectoryName(Application.dataPath), "bhaptics-settings.json");
            if (!File.Exists(path))
            {
                Debug.Log("bHaptics inactive: bhaptics-settings.json is missing.");
                return null;
            }
            try
            {
                var settings = new Settings();
                JsonUtility.FromJsonOverwrite(File.ReadAllText(path), settings);
                settings.workspaceId = settings.workspaceId?.Trim();
                settings.sdkApiKey = settings.sdkApiKey?.Trim();
                if (string.IsNullOrEmpty(settings.workspaceId) || string.IsNullOrEmpty(settings.sdkApiKey) || settings.intensity <= 0)
                {
                    Debug.Log("bHaptics inactive: workspace credentials or intensity are missing.");
                    return null;
                }
                instance = new VestOutput(settings);
                Application.quitting += instance.Dispose;
                return instance;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException)
            {
                Debug.LogWarning("bHaptics inactive: could not read bhaptics-settings.json.");
                return null;
            }
        }

        public void Play(VestEffect effect)
        {
            lock (gate)
            {
                if (closing || pending.Count >= 12) return;
                pending.Enqueue(effect);
                Monitor.Pulse(gate);
            }
        }

        public void Stop()
        {
            lock (gate)
            {
                if (closing) return;
                pending.Clear();
                stop = true;
                Monitor.Pulse(gate);
            }
        }

        public void Dispose()
        {
            lock (gate)
            {
                if (closing) return;
                closing = true;
                pending.Clear();
                Monitor.Pulse(gate);
            }
            thread.Join(1500);
        }

        void Run(Settings settings)
        {
            bool started = false;
            try
            {
                if (!Native.registryAndInit(settings.sdkApiKey, settings.workspaceId, ""))
                {
                    Debug.LogWarning("bHaptics SDK could not start.");
                    return;
                }
                started = true;
                Debug.Log("bHaptics SDK started. Waiting for bHaptics Player and vest.");
                while (true)
                {
                    VestEffect? effect = null;
                    lock (gate)
                    {
                        while (!closing && !stop && pending.Count == 0) Monitor.Wait(gate);
                        if (closing) break;
                        if (stop) stop = false;
                        else effect = pending.Dequeue();
                    }
                    if (effect.HasValue) PlayPattern(Patterns[(int)effect.Value]);
                    else StopPatterns();
                }
                StopPatterns();
            }
            catch (Exception error) when (error is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException)
            {
                Debug.LogWarning("bHaptics inactive: Windows x64 SDK 2.8.2 could not be loaded.");
            }
            finally
            {
                if (started) Native.bHapticsShutdown();
            }
        }

        void PlayPattern(Pattern pattern)
        {
            long now = Stopwatch.GetTimestamp();
            active.RemoveAll(item => item.Ends <= now);
            if (!Native.wsIsConnected() || !Native.isbHapticsConnected(VestDevice)) return;
            for (int i = 0; i < pattern.Strength.Length; i++)
                strength[i] = pattern.Strength[i] * intensity / 100;
            int request = Native.playPath(AutomaticRequestId, VestDevice, pattern.Duration, pattern.X, pattern.Y, strength, pattern.X.Length);
            if (request >= 0)
                active.Add((request, now + Stopwatch.Frequency * (pattern.Duration + 150) / 1000));
        }

        void StopPatterns()
        {
            if (active.Count > 0 && Native.wsIsConnected())
                foreach (var item in active) Native.stop(item.Request);
            active.Clear();
        }

        static class Native
        {
            const string Library = "bhaptics_library";
            [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
            [return: MarshalAs(UnmanagedType.I1)]
            public static extern bool registryAndInit(string sdkApiKey, string workspaceId, string initJson);
            [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
            [return: MarshalAs(UnmanagedType.I1)]
            public static extern bool wsIsConnected();
            [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
            [return: MarshalAs(UnmanagedType.I1)]
            public static extern bool isbHapticsConnected(int position);
            [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
            public static extern int playPath(int request, int position, int duration, [In] float[] x, [In] float[] y, [In] int[] strengths, int length);
            [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
            [return: MarshalAs(UnmanagedType.I1)]
            public static extern bool stop(int request);
            [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
            public static extern void bHapticsShutdown();
        }
    }
}
