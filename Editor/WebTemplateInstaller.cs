using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace VanhTran.PlatformSdk.Editor
{
    internal enum TemplateInstallResult
    {
        Installed,
        Updated,
        Unchanged,
        KeptLocalEdits,
        Overwritten,
    }

    /// <summary>
    /// Unity only accepts WebGL templates from Assets/WebGLTemplates (PROJECT:) or the Editor install,
    /// never from a package path. So the package template is copied into the project. A copy the user has edited
    /// is never overwritten silently: the installer remembers the hash of what it wrote and keeps edits unless forced.
    /// Line endings never count as an edit (git autocrlf rewrites them on checkout, on either side): text is compared and
    /// hashed LF-normalized and the copy is written LF. A UTF-8 BOM is dropped by File.ReadAllText.
    /// </summary>
    internal static class WebTemplateInstaller
    {
        public const string TemplateName = "PlatformSdk";
        public const string TemplateSetting = "PROJECT:" + TemplateName;
        public const string InstalledFolder = "Assets/WebGLTemplates/" + TemplateName;
        const string HashFile = ".psdk-installed-hash";

        public static void EnsureInstalled(bool force = false)
        {
            var result = Install(InstalledFolder, PackagePaths.TemplateFile, force);
            if (result == TemplateInstallResult.Installed || result == TemplateInstallResult.Updated || result == TemplateInstallResult.Overwritten)
            {
                AssetDatabase.ImportAsset(Path.Combine(InstalledFolder, "index.html"), ImportAssetOptions.ForceSynchronousImport);
                Debug.Log($"[PlatformSdk] WebGL template {result.ToString().ToLowerInvariant()} at {InstalledFolder}.");
            }

            if (PlayerSettings.WebGL.template != TemplateSetting)
            {
                PlayerSettings.WebGL.template = TemplateSetting;
                Debug.Log($"[PlatformSdk] WebGL template set to {TemplateSetting}.");
            }
        }

        internal static TemplateInstallResult Install(string folder, string sourceFile, bool force)
        {
            var source = NormalizeLineEndings(File.ReadAllText(sourceFile));
            var target = Path.Combine(folder, "index.html");
            var hashPath = Path.Combine(folder, HashFile);
            if (!File.Exists(target))
            {
                return Write(folder, target, hashPath, source, TemplateInstallResult.Installed);
            }

            var existingRaw = File.ReadAllText(target);
            var existing = NormalizeLineEndings(existingRaw);
            if (existing == source)
            {
                // Equal to the shipped copy, so known unmodified: record it for the next update. Runs on every build,
                // so write only when the record is missing or stale (a read-only/locked hash file must not fail a no-op).
                var hash = Hash(existing);
                if (!File.Exists(hashPath) || File.ReadAllText(hashPath).Trim() != hash)
                {
                    File.WriteAllText(hashPath, hash);
                }

                return TemplateInstallResult.Unchanged;
            }

            if (IsUntouched(hashPath, existingRaw, existing))
            {
                return Write(folder, target, hashPath, source, TemplateInstallResult.Updated);
            }

            if (force)
            {
                return Write(folder, target, hashPath, source, TemplateInstallResult.Overwritten);
            }

            Debug.LogWarning($"[PlatformSdk] {target} has local edits and differs from the packaged template; keeping it. Use Tools/Platform SDK/Install WebGL Template to overwrite it.");
            return TemplateInstallResult.KeptLocalEdits;
        }

        static TemplateInstallResult Write(string folder, string target, string hashPath, string source, TemplateInstallResult result)
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(target, source);
            File.WriteAllText(hashPath, Hash(source));
            return result;
        }

        // 0.2.0 hashed the text exactly as written (CRLF or LF), so a stored hash may match any of these forms.
        static bool IsUntouched(string hashPath, string raw, string normalized)
        {
            if (!File.Exists(hashPath))
            {
                return false;
            }

            var stored = File.ReadAllText(hashPath).Trim();
            return stored == Hash(normalized) || stored == Hash(raw) || stored == Hash(normalized.Replace("\n", "\r\n"));
        }

        static string NormalizeLineEndings(string text) => text.Replace("\r\n", "\n").Replace('\r', '\n');

        static string Hash(string text)
        {
            using var sha = SHA256.Create();
            return System.BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(text))).Replace("-", string.Empty);
        }
    }
}
