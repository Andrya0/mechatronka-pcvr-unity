using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEditor.XR.OpenXR.Features;
using UnityEngine;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features.Interactions;

namespace Mechatronka
{
    public static class Delivery
    {
        const BuildTargetGroup Windows = BuildTargetGroup.Standalone;
        const string Loader = "UnityEngine.XR.OpenXR.OpenXRLoader";
        const string SettingsPath = "Assets/Settings/XRGeneralSettings.asset";
        static readonly string[] Scenes = { "Assets/Scenes/Menu.unity", "Assets/Scenes/Station.unity" };

        [InitializeOnLoadMethod]
        static void ScheduleSetup()
        {
            if (Application.isBatchMode) return;
            EditorApplication.delayCall += () =>
            {
                if (!EditorApplication.isPlayingOrWillChangePlaymode && !EditorUtility.scriptCompilationFailed)
                    Setup();
            };
        }

        [MenuItem("Mechatronka/Configure Unity and Windows OpenXR")]
        public static void Setup()
        {
            if (PlayerSettings.GetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64))
            {
                PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
                PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { UnityEngine.Rendering.GraphicsDeviceType.Direct3D11 });
            }
            if (!EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.k_SettingsKey, out XRGeneralSettingsPerBuildTarget settings))
            {
                settings = AssetDatabase.LoadAssetAtPath<XRGeneralSettingsPerBuildTarget>(SettingsPath);
                if (!settings)
                {
                    settings = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
                    AssetDatabase.CreateAsset(settings, SettingsPath);
                }
                EditorBuildSettings.AddConfigObject(XRGeneralSettings.k_SettingsKey, settings, true);
            }
            if (!settings.HasSettingsForBuildTarget(Windows)) settings.CreateDefaultSettingsForBuildTarget(Windows);
            if (!settings.HasManagerSettingsForBuildTarget(Windows)) settings.CreateDefaultManagerSettingsForBuildTarget(Windows);
            var general = settings.SettingsForBuildTarget(Windows);
            var serialized = new SerializedObject(general);
            var initializeOnStartup = serialized.FindProperty("m_InitManagerOnStart");
            if (initializeOnStartup != null && initializeOnStartup.boolValue)
            {
                initializeOnStartup.boolValue = false;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
            if (!general.Manager.activeLoaders.Any(item => item && item.GetType().FullName == Loader)
                && !XRPackageMetadataStore.AssignLoader(general.Manager, Loader, Windows))
            {
                Debug.LogWarning("OpenXR could not be assigned to the Windows build target.");
                return;
            }

            FeatureHelpers.RefreshFeatures(Windows);
            var xr = OpenXRSettings.GetSettingsForBuildTargetGroup(Windows);
            if (!xr) return;
            if (xr.renderMode != OpenXRSettings.RenderMode.SinglePassInstanced)
            {
                xr.renderMode = OpenXRSettings.RenderMode.SinglePassInstanced;
                EditorUtility.SetDirty(xr);
            }
            foreach (var feature in xr.GetFeatures())
            {
                if (!feature.enabled && feature is OculusTouchControllerProfile or ValveIndexControllerProfile
                    or MicrosoftMotionControllerProfile or HTCViveControllerProfile or KHRSimpleControllerProfile)
                {
                    feature.enabled = true;
                    EditorUtility.SetDirty(feature);
                }
            }
            AssetDatabase.SaveAssets();
        }

        [MenuItem("Mechatronka/Start menu scene")]
        public static void OpenMenu() => UnityEditor.SceneManagement.EditorSceneManager.OpenScene(Scenes[0]);

        [MenuItem("Mechatronka/Play menu in OpenXR")]
        public static void PlayVr()
        {
            Setup();
            OpenMenu();
            SessionState.SetBool("Mechatronka.Vr", true);
            EditorApplication.isPlaying = true;
        }

        [InitializeOnLoadMethod]
        static void ObservePlayMode()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.ExitingEditMode || state == PlayModeStateChange.EnteredPlayMode)
                    XrSession.TryInEditor = SessionState.GetBool("Mechatronka.Vr", false);
                if (state == PlayModeStateChange.EnteredEditMode)
                {
                    SessionState.EraseBool("Mechatronka.Vr");
                    XrSession.TryInEditor = false;
                }
            };
            XrSession.TryInEditor = SessionState.GetBool("Mechatronka.Vr", false);
        }

        [MenuItem("Mechatronka/Build Windows Desktop")]
        public static void BuildDesktop() => Build("Desktop", "Mechatronka.exe", "Мехатронка", false);

        [MenuItem("Mechatronka/Build Windows PCVR")]
        public static void BuildPcVr() => Build("PCVR", "Mechatronka-PCVR.exe", "Мехатронка PCVR", true);

        [MenuItem("Mechatronka/Build Windows FutuRift")]
        public static void BuildFutuRift() => Build("FutuRift", CapsuleOutput.FuturiftExecutableName + ".exe", CapsuleOutput.FuturiftProductName, true);

        public static void BuildWindowsPlayers()
        {
            BuildDesktop();
            BuildPcVr();
        }

        public static void BuildFutuRiftDelivery()
        {
            BuildFutuRift();
            BuildDesktop();
        }

        static void Build(string folder, string file, string name, bool xrEnabled)
        {
            Setup();
            string output = Environment.GetEnvironmentVariable("MECHATRONKA_BUILD_OUTPUT");
            if (string.IsNullOrEmpty(output)) output = Path.Combine("..", "Builds");
            var path = Path.GetFullPath(Path.Combine(output, folder, file));
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string oldName = PlayerSettings.productName;
            XRManagerSettings manager = XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(Windows).Manager;
            bool disableOpenXr = !xrEnabled && manager.activeLoaders.Any(item => item && item.GetType().FullName == Loader);
            try
            {
                if (disableOpenXr && !XRPackageMetadataStore.RemoveLoader(manager, Loader, Windows))
                    throw new InvalidOperationException("Could not disable OpenXR for the Desktop player.");
                PlayerSettings.productName = name;
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                    scenes = Scenes, locationPathName = path, target = BuildTarget.StandaloneWindows64,
                    options = BuildOptions.StrictMode
                });
                if (report.summary.result != BuildResult.Succeeded)
                    throw new InvalidOperationException("Windows build failed: " + report.summary.result);
                File.Copy("../ASSETS.md", Path.Combine(Path.GetDirectoryName(path), "ASSETS.md"), true);
                File.Copy("Assets/UI/OFL.txt", Path.Combine(Path.GetDirectoryName(path), "Exo2-OFL.txt"), true);
                Debug.Log("Mechatronka build complete: " + path);
            }
            finally
            {
                PlayerSettings.productName = oldName;
                if (disableOpenXr)
                {
                    var settings = XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(Windows);
                    if (!XRPackageMetadataStore.AssignLoader(settings.Manager, Loader, Windows))
                        throw new InvalidOperationException("Could not restore OpenXR in the Unity project.");
                }
                AssetDatabase.SaveAssets();
            }
        }
    }
}
