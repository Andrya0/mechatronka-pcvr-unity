using System;
using System.Collections;
using UnityEngine;
using UnityEngine.XR.Management;

namespace Mechatronka
{
    public sealed class XrSession : MonoBehaviour
    {
        public static bool TryInEditor { get; set; }
        public static bool HasActivated { get; private set; }
        XRManagerSettings loader;

        internal static bool ObserveTracking(bool detected)
        {
            HasActivated |= detected;
            return HasActivated;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void StartIfRequested()
        {
            bool requested = Application.isEditor ? TryInEditor : HasFlag("-vr") || (!HasFlag("-desktop") && Application.productName.EndsWith(" PCVR", StringComparison.Ordinal));
            if (!requested) return;
            var root = new GameObject("OpenXR session");
            DontDestroyOnLoad(root);
            root.AddComponent<XrSession>();
        }

        IEnumerator Start()
        {
            loader = XRGeneralSettings.Instance?.Manager;
            if (loader == null)
            {
                Debug.LogWarning("OpenXR configuration was unavailable. Desktop controls remain available.");
                yield break;
            }
            if (loader.activeLoader == null) yield return loader.InitializeLoader();
            if (loader.activeLoader != null) loader.StartSubsystems();
            else Debug.LogWarning("An OpenXR runtime could not be initialized. Desktop controls remain available.");
        }

        void OnDestroy()
        {
            HasActivated = false;
            if (loader == null || loader.activeLoader == null) return;
            loader.StopSubsystems();
            loader.DeinitializeLoader();
        }

        static bool HasFlag(string flag) => Array.Exists(Environment.GetCommandLineArgs(),
            value => string.Equals(value, flag, StringComparison.OrdinalIgnoreCase));
    }
}
