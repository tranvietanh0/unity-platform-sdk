using System;
using System.IO;
using UnityEditor.PackageManager;

namespace VanhTran.PlatformSdk.Editor
{
    /// <summary>Locates the package folder and its non-imported "Web~" payload (JS, template, portals.json).</summary>
    internal static class PackagePaths
    {
        public const string WebFolderName = "Web~";

        static PackageInfo Info
        {
            get
            {
                var info = PackageInfo.FindForAssembly(typeof(PackagePaths).Assembly);
                if (info == null)
                {
                    throw new InvalidOperationException("Platform SDK is not inside a UPM package; cannot locate Web~.");
                }

                return info;
            }
        }

        public static string Root => Info.resolvedPath;

        public static string Version => Info.version;

        public static string WebDir => Path.Combine(Root, WebFolderName);

        public static string AdapterFile(string portalId) => Path.Combine(WebDir, "adapters", $"adapter-{portalId}.js");

        public static string StorageFile => Path.Combine(WebDir, "psdk-storage.js");

        public static string CoreFile => Path.Combine(WebDir, "psdk-core.js");

        public static string TemplateFile => Path.Combine(WebDir, "template", "index.html");
    }
}
