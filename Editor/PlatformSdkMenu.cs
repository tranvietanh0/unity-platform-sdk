using UnityEditor;
using UnityEngine;

namespace VanhTran.PlatformSdk.Editor
{
    internal static class PlatformSdkMenu
    {
        const string Root = "Tools/Platform SDK/";

        [MenuItem(Root + "Build & Package All", priority = 10)]
        static void BuildAndPackageAll() => RunAndReport(new BuildRequest());

        [MenuItem(Root + "Package Only (last build)", priority = 11)]
        static void PackageOnly() => RunAndReport(new BuildRequest { PackageOnly = true });

        [MenuItem(Root + "Apply H5 Release Preset", priority = 30)]
        static void ApplyPreset()
        {
            var message = "This changes Player Settings for WebGL:\n\n- " + string.Join("\n- ", H5ReleasePreset.Describe());
            if (EditorUtility.DisplayDialog("Apply H5 Release Preset", message, "Apply", "Cancel"))
            {
                H5ReleasePreset.Apply();
            }
        }

        [MenuItem(Root + "Select Settings", priority = 40)]
        static void SelectSettings()
        {
            var settings = SettingsAsset.GetOrCreate();
            Selection.activeObject = settings;
            EditorGUIUtility.PingObject(settings);
        }

        [MenuItem(Root + "Install WebGL Template", priority = 41)]
        static void InstallTemplate() => WebTemplateInstaller.EnsureInstalled(true);

        static void RunAndReport(BuildRequest request)
        {
            var code = PlatformBuild.Run(request);
            if (code == PlatformExitCode.Ok)
            {
                Debug.Log($"[PlatformSdk] Done. Output: {System.IO.Path.GetFullPath(request.OutDir)}");
                return;
            }

            EditorUtility.DisplayDialog("Platform SDK", $"Failed: {code}. See the Console.", "OK");
        }
    }
}
