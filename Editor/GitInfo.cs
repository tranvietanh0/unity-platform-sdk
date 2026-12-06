using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using UnityEngine;

namespace VanhTran.PlatformSdk.Editor
{
    /// <summary>The commit a build was made from, for the build manifest. Empty when the project is not in a git repo or git is unavailable (never throws).</summary>
    internal static class GitInfo
    {
        static readonly Regex Sha = new Regex("^[0-9a-f]{40}$");
        const int TimeoutMs = 3000;

        public static string HeadSha() => HeadSha(Path.GetDirectoryName(Application.dataPath));

        public static string HeadSha(string workingDir)
        {
            try
            {
                var info = new ProcessStartInfo("git", "rev-parse HEAD")
                {
                    WorkingDirectory = workingDir,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                };
                using (var process = Process.Start(info))
                {
                    var output = process.StandardOutput.ReadToEnd().Trim();
                    if (!process.WaitForExit(TimeoutMs) || process.ExitCode != 0)
                    {
                        return string.Empty;
                    }

                    return Sha.IsMatch(output) ? output : string.Empty;
                }
            }
            catch (System.Exception e) when (e is System.ComponentModel.Win32Exception || e is System.InvalidOperationException || e is IOException)
            {
                return string.Empty; // no git on PATH: the manifest simply has no commit
            }
        }
    }
}
