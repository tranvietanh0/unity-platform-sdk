using System.IO;
using System.IO.Compression;

namespace VanhTran.PlatformSdk.Editor
{
    internal static class ZipWriter
    {
        /// <summary>Zips a folder with forward-slash entry names (portals reject backslash paths) and no wrapper folder.</summary>
        public static void CreateFromDirectory(string sourceDir, string zipPath)
        {
            if (File.Exists(zipPath))
            {
                File.Delete(zipPath);
            }

            using var stream = new FileStream(zipPath, FileMode.CreateNew);
            using var archive = new ZipArchive(stream, ZipArchiveMode.Create);
            var root = Path.GetFullPath(sourceDir);
            foreach (var file in Directory.GetFiles(root, "*", SearchOption.AllDirectories))
            {
                var name = Path.GetRelativePath(root, file).Replace('\\', '/');
                var entry = archive.CreateEntry(name, CompressionLevel.Optimal);
                using var input = File.OpenRead(file);
                using var output = entry.Open();
                input.CopyTo(output);
            }
        }
    }
}
