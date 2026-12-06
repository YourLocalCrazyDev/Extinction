using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEditor.XR.OpenXR.Features;
using UnityEngine;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features;
using UnityEngine.XR.OpenXR.Features.Interactions;
using UnityEngine.XR.OpenXR.Features.MetaQuestSupport;

namespace Extinction.EditorTools
{
    /// <summary>
    /// One-click project configuration: OpenXR for PC VR and Meta Quest, Android player settings,
    /// colour space, the Player layer and TextMeshPro essentials.
    /// Menu: Extinction/Configure Project. Safe to run more than once.
    ///
    /// Note for later: pixel-art textures should use Point (no filter) filtering and no compression;
    /// set that per texture (or with an AssetPostprocessor) when the art arrives.
    /// </summary>
    public static class ProjectSetup
    {
        public const string PlayerLayerName = "Player";
        public const int PlayerLayerIndex = 8;
        const string OpenXRLoader = "UnityEngine.XR.OpenXR.OpenXRLoader";

        [MenuItem("Extinction/Configure Project")]
        public static void Configure()
        {
            EnsurePlayerLayer();
            ImportTmpEssentials();
            ConfigurePlayerSettings();
            ConfigureXR(BuildTargetGroup.Standalone);
            ConfigureXR(BuildTargetGroup.Android);
            AssetDatabase.SaveAssets();
            Debug.Log("[Extinction] Project configured.");
        }

        static void EnsurePlayerLayer()
        {
            var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layers = tagManager.FindProperty("layers");
            var slot = layers.GetArrayElementAtIndex(PlayerLayerIndex);
            if (slot.stringValue != PlayerLayerName)
            {
                if (!string.IsNullOrEmpty(slot.stringValue))
                    Debug.LogWarning($"[Extinction] Layer {PlayerLayerIndex} was '{slot.stringValue}', renaming to '{PlayerLayerName}'.");
                slot.stringValue = PlayerLayerName;
                tagManager.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        static void ImportTmpEssentials()
        {
            if (File.Exists("Assets/TextMesh Pro/Resources/TMP Settings.asset"))
                return;
            var ugui = UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/com.unity.ugui");
            string full = ugui != null
                ? Path.Combine(ugui.resolvedPath, "Package Resources", "TMP Essential Resources.unitypackage")
                : string.Empty;
            Debug.Log($"[Extinction] Importing TMP Essential Resources from '{full}'.");
            if (File.Exists(full))
                AssetDatabase.ImportPackage(full, false);
            else
                Debug.LogWarning("[Extinction] TMP Essential Resources package not found; import it from Window > TextMeshPro.");
        }

        static void ConfigurePlayerSettings()
        {
            PlayerSettings.colorSpace = ColorSpace.Linear;

            var android = NamedBuildTarget.Android;
            PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = (AndroidSdkVersions)32;

            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.IL2CPP);
        }

        static void ConfigureXR(BuildTargetGroup group)
        {
            if (!EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.k_SettingsKey, out XRGeneralSettingsPerBuildTarget perTarget) || perTarget == null)
            {
                Directory.CreateDirectory("Assets/XR");
                perTarget = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
                AssetDatabase.CreateAsset(perTarget, "Assets/XR/XRGeneralSettingsPerBuildTarget.asset");
                EditorBuildSettings.AddConfigObject(XRGeneralSettings.k_SettingsKey, perTarget, true);
            }

            if (!perTarget.HasSettingsForBuildTarget(group))
                perTarget.CreateDefaultSettingsForBuildTarget(group);
            if (!perTarget.HasManagerSettingsForBuildTarget(group))
                perTarget.CreateDefaultManagerSettingsForBuildTarget(group);

            var general = perTarget.SettingsForBuildTarget(group);
            general.InitManagerOnStart = true;

            var manager = perTarget.ManagerSettingsForBuildTarget(group);
            if (!XRPackageMetadataStore.AssignLoader(manager, OpenXRLoader, group))
                Debug.LogWarning($"[Extinction] Could not assign the OpenXR loader for {group}.");

            EditorUtility.SetDirty(perTarget);
            EditorUtility.SetDirty(general);
            EditorUtility.SetDirty(manager);

            FeatureHelpers.RefreshFeatures(group);
            var openXR = OpenXRSettings.GetSettingsForBuildTargetGroup(group);
            if (openXR == null)
            {
                Debug.LogWarning($"[Extinction] OpenXR settings for {group} not created yet; run Extinction/Configure Project again.");
                return;
            }

            EnableFeature<OculusTouchControllerProfile>(openXR);
            if (group == BuildTargetGroup.Android)
                EnableFeature<MetaQuestFeature>(openXR);

            EditorUtility.SetDirty(openXR);
        }

        static void EnableFeature<T>(OpenXRSettings settings) where T : OpenXRFeature
        {
            var feature = settings.GetFeature<T>();
            if (feature == null)
            {
                Debug.LogWarning($"[Extinction] OpenXR feature {typeof(T).Name} not found.");
                return;
            }
            feature.enabled = true;
            EditorUtility.SetDirty(feature);
        }
    }
}
