using System.IO;
using UnityEditor;
using UnityEngine;

namespace VanhTran.PlatformSdk.Editor
{
    /// <summary>
    /// Unity only accepts WebGL templates from Assets/WebGLTemplates (PROJECT:) or the Editor install,
    /// never from a package path. So the package template is copied into the project; the copy is
    /// refreshed whenever the packaged file differs.
    /// </summary>
    internal static class WebTemplateInstaller
    {
        public const string TemplateName = "PlatformSdk";
        public const string TemplateSetting = "PROJECT:" + TemplateName;
        public const string InstalledFolder = "Assets/WebGLTemplates/" + TemplateName;

        public static void EnsureInstalled()
        {
            var source = File.ReadAllText(PackagePaths.TemplateFile);
            var target = Path.Combine(InstalledFolder, "index.html");
            var existing = File.Exists(target) ? File.ReadAllText(target) : null;
            if (existing != source)
            {
                Directory.CreateDirectory(InstalledFolder);
                File.WriteAllText(target, source);
                AssetDatabase.ImportAsset(target, ImportAssetOptions.ForceSynchronousImport);
                Debug.Log($"[PlatformSdk] {(existing == null ? "Installed" : "Updated")} WebGL template at {InstalledFolder}.");
            }

            if (PlayerSettings.WebGL.template != TemplateSetting)
            {
                PlayerSettings.WebGL.template = TemplateSetting;
                Debug.Log($"[PlatformSdk] WebGL template set to {TemplateSetting}.");
            }
        }
    }
}
