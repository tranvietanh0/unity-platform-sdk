using System.IO;

namespace VanhTran.PlatformSdk.Editor
{
    /// <summary>Write to a temp file, then swap it in, so a crash mid-write never leaves a half-written file.</summary>
    internal static class AtomicFile
    {
        public static void Write(string path, string text)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var temp = path + ".tmp";
            File.WriteAllText(temp, text);
            if (File.Exists(path))
            {
                File.Replace(temp, path, null);
            }
            else
            {
                File.Move(temp, path);
            }
        }
    }
}
