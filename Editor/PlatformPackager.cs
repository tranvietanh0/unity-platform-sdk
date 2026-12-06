using System;
using System.IO;

namespace VanhTran.PlatformSdk.Editor
{
    internal readonly struct PackageResult
    {
        public readonly string PortalDir;
        public readonly string ZipPath;
        public readonly long TotalBytes;

        public PackageResult(string portalDir, string zipPath, long totalBytes)
        {
            PortalDir = portalDir;
            ZipPath = zipPath;
            TotalBytes = totalBytes;
        }
    }

    /// <summary>Copies one Unity build into dist/&lt;portal&gt;/, writes the portal index.html and JS, and zips it.</summary>
    internal static class PlatformPackager
    {
        /// <summary>Stages and zips in one call (tests, simple callers). The build pipeline stages, gates, then zips.</summary>
        public static PackageResult Package(string buildDir, string outDir, string gameName, string version,
            PortalProfile profile, PortalSettings portal, PlatformSdkSettings settings)
        {
            var result = Stage(buildDir, outDir, gameName, version, profile, portal, settings);
            WriteZip(result);
            return result;
        }

        public static void WriteZip(PackageResult result) => ZipWriter.CreateFromDirectory(result.PortalDir, result.ZipPath);

        /// <summary>Builds dist/&lt;portal&gt;/ and decides the zip path, without writing the zip (the size gate runs in between).</summary>
        public static PackageResult Stage(string buildDir, string outDir, string gameName, string version,
            PortalProfile profile, PortalSettings portal, PlatformSdkSettings settings)
        {
            var builtIndex = Path.Combine(buildDir, "index.html");
            if (!File.Exists(builtIndex))
            {
                throw new FileNotFoundException($"No Unity build found at '{buildDir}' (index.html missing). Run Build & Package All first.");
            }

            var adapter = PackagePaths.AdapterFile(profile.id);
            if (!File.Exists(adapter))
            {
                throw new FileNotFoundException($"Adapter for portal '{profile.id}' is missing: {adapter}");
            }

            var zipPath = Path.Combine(outDir, $"{Sanitize(gameName)}-{profile.id}-{Sanitize(version)}.zip");
            if (File.Exists(zipPath))
            {
                File.Delete(zipPath); // a stale archive of an earlier run must never survive a failed gate
            }

            var portalDir = Path.Combine(outDir, profile.id);
            if (Directory.Exists(portalDir))
            {
                Directory.Delete(portalDir, true);
            }

            CopyDirectory(buildDir, portalDir, builtIndex);
            var html = IndexHtmlGenerator.Generate(File.ReadAllText(builtIndex), profile, portal, settings);
            File.WriteAllText(Path.Combine(portalDir, "index.html"), html);
            File.Copy(PackagePaths.StorageFile, Path.Combine(portalDir, "psdk-storage.js"));
            File.Copy(PackagePaths.CoreFile, Path.Combine(portalDir, "psdk-core.js"));
            File.Copy(adapter, Path.Combine(portalDir, $"adapter-{profile.id}.js"));
            foreach (var extra in profile.extraFiles ?? Array.Empty<ExtraFile>())
            {
                File.WriteAllText(Path.Combine(portalDir, extra.name), extra.content);
            }

            if (profile.forbidSpacesInNames)
            {
                RejectSpaces(portalDir, profile.id);
            }

            if (profile.requireHashedNames)
            {
                RequireHashedNames(Path.Combine(portalDir, "Build"), profile.id);
            }

            return new PackageResult(portalDir, zipPath, DirectorySize(portalDir));
        }

        static void RequireHashedNames(string buildFolder, string portalId)
        {
            foreach (var file in Directory.GetFiles(buildFolder))
            {
                if (!System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(file), "^[0-9a-f]{32}"))
                {
                    throw new InvalidOperationException($"Portal '{portalId}' requires hashed file names but '{Path.GetFileName(file)}' is not hashed. Enable Name Files As Hashes (Tools/Platform SDK/Apply H5 Release Preset) and rebuild.");
                }
            }
        }

        static void RejectSpaces(string dir, string portalId)
        {
            foreach (var path in Directory.GetFileSystemEntries(dir, "*", SearchOption.AllDirectories))
            {
                if (Path.GetFileName(path).Contains(" "))
                {
                    throw new InvalidOperationException($"Portal '{portalId}' forbids spaces in file names: {path}");
                }
            }
        }

        public static string Sanitize(string name)
        {
            var chars = name.Trim().Replace("..", "-").ToCharArray();
            for (var i = 0; i < chars.Length; i++)
            {
                if (!char.IsLetterOrDigit(chars[i]) && chars[i] != '-' && chars[i] != '_' && chars[i] != '.')
                {
                    chars[i] = '-';
                }
            }

            return chars.Length == 0 ? "game" : new string(chars);
        }

        static void CopyDirectory(string source, string target, string skipFile)
        {
            Directory.CreateDirectory(target);
            foreach (var file in Directory.GetFiles(source))
            {
                if (file != skipFile)
                {
                    File.Copy(file, Path.Combine(target, Path.GetFileName(file)));
                }
            }

            foreach (var dir in Directory.GetDirectories(source))
            {
                CopyDirectory(dir, Path.Combine(target, Path.GetFileName(dir)), skipFile);
            }
        }

        static long DirectorySize(string dir)
        {
            long sum = 0;
            foreach (var file in Directory.GetFiles(dir, "*", SearchOption.AllDirectories))
            {
                sum += new FileInfo(file).Length;
            }

            return sum;
        }
    }
}
