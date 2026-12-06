using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using VanhTran.PlatformSdk.Editor;

namespace VanhTran.PlatformSdk.Tests
{
    /// <summary>The Build Window is a view: it may call services, never touch settings, files or processes itself.</summary>
    public sealed class WindowLogicPinTests
    {
        static readonly Regex Forbidden = new Regex(@"\bEditorUtility\.(?!DisplayDialog)\w+|\b(PlayerSettings|QualitySettings|EditorUserBuildSettings|JsonUtility|File|Directory|Path|Process|BuildPipeline|AssetDatabase|SerializedObject|PlatformBuild|PortalCatalog|PortalSelection|OptimizeTable|OptimizeSetting|OptimizeEngine|OptimizeSnapshot|OptimizeTicks|OptimizeRules|SizeReportFile|EditorPrefs|BuildManifest)\b");

        /// <summary>Tokens a view must not touch: settings, files, processes, catalogs. Comments are stripped first so a note cannot trip or hide a hit.</summary>
        internal static List<string> WindowViolations(string source)
        {
            var code = Regex.Replace(Regex.Replace(source, @"/\*.*?\*/", string.Empty, RegexOptions.Singleline), @"//[^\n]*", string.Empty);
            return Forbidden.Matches(code).Cast<Match>().Select(m => m.Value).Distinct().ToList();
        }

        [Test]
        public void WindowScanner_FlagsSettingsFileAndProcessAccess_ButNotCommentsOrServiceCalls()
        {
            CollectionAssert.AreEquivalent(new[] { "PlayerSettings", "File" }, WindowViolations("PlayerSettings.x = 1; File.Delete(p);"));
            CollectionAssert.IsNotEmpty(WindowViolations("EditorUtility.RevealInFinder(p); EditorPrefs.GetString(k);"));
            CollectionAssert.IsNotEmpty(WindowViolations("OptimizeEngine.Default.Apply();"));
            Assert.IsEmpty(WindowViolations("if (EditorUtility.DisplayDialog(t, m, \"a\", \"b\")) OptimizeService.Apply();"));
            Assert.IsEmpty(WindowViolations("// PlayerSettings and File live in services\n/* Path.Combine */ BuildService.Run(dir); PortalChecklist.SetEnabled(s, id, true);"));
        }

        [Test]
        public void WindowSources_OnlyCallServices_NeverSettingsFilesOrProcessesDirectly()
        {
            var dir = Path.Combine(PackagePaths.Root, "Editor", "Window");
            var files = Directory.GetFiles(dir, "*.cs");
            Assert.GreaterOrEqual(files.Length, 4, "window sources not found at " + dir);
            foreach (var file in files)
            {
                Assert.IsEmpty(WindowViolations(File.ReadAllText(file)), Path.GetFileName(file) + " must delegate to a service");
            }
        }
    }
}
