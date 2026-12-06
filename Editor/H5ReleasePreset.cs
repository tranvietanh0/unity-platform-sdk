using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace VanhTran.PlatformSdk.Editor
{
    /// <summary>The "H5 release" PlayerSettings preset. Opt-in only: it runs from a menu item or an explicit CLI flag, never during a build.</summary>
    internal static class H5ReleasePreset
    {
        static readonly NamedBuildTarget Target = NamedBuildTarget.WebGL;

        public static IReadOnlyList<string> Describe() => new[]
        {
            "Scripting backend: IL2CPP",
            "Code optimization: Disk Size with LTO",
            "Managed stripping level: High",
            "Strip engine code: on",
            "Exception support: Explicitly Thrown Exceptions Only (None aborts the player on a throw, catch never runs)",
            "Data caching: on",
            "Name files as hashes: on",
            "Compression format: Disabled (portals/CDNs compress)",
            "Development build: off",
        };

        public static void Apply()
        {
            PlayerSettings.SetScriptingBackend(Target, ScriptingImplementation.IL2CPP);
            UnityEditor.WebGL.UserBuildSettings.codeOptimization = UnityEditor.WebGL.WasmCodeOptimization.DiskSizeLTO;
            PlayerSettings.SetManagedStrippingLevel(Target, ManagedStrippingLevel.High);
            PlayerSettings.stripEngineCode = true;
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
            PlayerSettings.WebGL.dataCaching = true;
            PlayerSettings.WebGL.nameFilesAsHashes = true;
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;
            EditorUserBuildSettings.development = false;
            AssetDatabase.SaveAssets();
            Debug.Log("[PlatformSdk] Applied H5 release preset:\n  " + string.Join("\n  ", Describe()));
        }
    }
}
