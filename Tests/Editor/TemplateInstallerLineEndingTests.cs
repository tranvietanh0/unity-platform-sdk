using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine.TestTools;
using VanhTran.PlatformSdk.Editor;

namespace VanhTran.PlatformSdk.Tests
{
    /// <summary>
    /// git autocrlf turns a committed installed template into CRLF (and the packaged one too); that must
    /// never read as a local edit, and the installer writes LF.
    /// </summary>
    public sealed class TemplateInstallerLineEndingTests
    {
        const string Lf = "<html>\n<body>\nv1\n</body>\n</html>\n";

        string _tmp;
        string _folder;
        string _source;

        [SetUp]
        public void SetUp()
        {
            _tmp = Path.Combine(Path.GetTempPath(), "psdk-eol-" + System.Guid.NewGuid().ToString("N"));
            _folder = Path.Combine(_tmp, "tpl");
            _source = Path.Combine(_tmp, "src.html");
            Directory.CreateDirectory(_tmp);
        }

        [TearDown]
        public void TearDown() => Directory.Delete(_tmp, true);

        string Installed => Path.Combine(_folder, "index.html");

        static string ToCrlf(string text) => text.Replace("\n", "\r\n");

        static string LegacyHash(string text)
        {
            using var sha = SHA256.Create();
            return System.BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(text))).Replace("-", string.Empty);
        }

        void WriteSource(string text) => File.WriteAllBytes(_source, new UTF8Encoding(false).GetBytes(text));

        [Test]
        public void CrlfCopyOfAnInstalledTemplate_IsUnmodified_AndUpdates()
        {
            WriteSource(Lf);
            Assert.AreEqual(TemplateInstallResult.Installed, WebTemplateInstaller.Install(_folder, _source, false));
            File.WriteAllText(Installed, ToCrlf(Lf));
            WriteSource(Lf.Replace("v1", "v2"));

            Assert.AreEqual(TemplateInstallResult.Updated, WebTemplateInstaller.Install(_folder, _source, false), "CRLF-only difference is not a local edit");
            Assert.AreEqual(Lf.Replace("v1", "v2"), File.ReadAllText(Installed));
        }

        [Test]
        public void CrlfPackagedTemplate_IsInstalledAsLf()
        {
            WriteSource(ToCrlf(Lf));
            Assert.AreEqual(TemplateInstallResult.Installed, WebTemplateInstaller.Install(_folder, _source, false));
            Assert.AreEqual(Lf, File.ReadAllText(Installed), "installed copy is LF");
            StringAssert.DoesNotContain("\r", File.ReadAllText(Installed));
        }

        [Test]
        public void CrlfCopyEqualToSourceByContent_IsUnchanged_WithoutWarning()
        {
            WriteSource(Lf);
            WebTemplateInstaller.Install(_folder, _source, false);
            File.WriteAllText(Installed, ToCrlf(Lf));
            Assert.AreEqual(TemplateInstallResult.Unchanged, WebTemplateInstaller.Install(_folder, _source, false));
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void RealEditInCrlfCopy_IsKeptWithWarning()
        {
            WriteSource(Lf);
            WebTemplateInstaller.Install(_folder, _source, false);
            var edited = ToCrlf(Lf.Replace("v1", "my own edit"));
            File.WriteAllText(Installed, edited);
            WriteSource(Lf.Replace("v1", "v2"));

            LogAssert.Expect(UnityEngine.LogType.Warning, new Regex("local edits"));
            Assert.AreEqual(TemplateInstallResult.KeptLocalEdits, WebTemplateInstaller.Install(_folder, _source, false));
            Assert.AreEqual(edited, File.ReadAllText(Installed), "the edited copy is untouched");
        }

        [Test]
        public void HashFileWrittenByThePreviousVersion_StillCountsAsUntouched()
        {
            // 0.2.0 stored the hash of the raw (CRLF) text it wrote.
            Directory.CreateDirectory(_folder);
            File.WriteAllText(Installed, ToCrlf(Lf));
            File.WriteAllText(Path.Combine(_folder, ".psdk-installed-hash"), LegacyHash(ToCrlf(Lf)));
            WriteSource(Lf.Replace("v1", "v2"));
            Assert.AreEqual(TemplateInstallResult.Updated, WebTemplateInstaller.Install(_folder, _source, false));
        }

        [Test]
        public void MissingHashFile_ForACopyEqualToSource_IsRecorded_SoTheNextUpdateInstalls()
        {
            Directory.CreateDirectory(_folder);
            File.WriteAllText(Installed, ToCrlf(Lf));
            WriteSource(Lf);
            Assert.AreEqual(TemplateInstallResult.Unchanged, WebTemplateInstaller.Install(_folder, _source, false));
            WriteSource(Lf.Replace("v1", "v2"));
            Assert.AreEqual(TemplateInstallResult.Updated, WebTemplateInstaller.Install(_folder, _source, false));
        }

        [Test]
        public void UnchangedWithMatchingStoredHash_DoesNotWriteTheHashFile()
        {
            // Every build runs the installer; a no-op must not touch a read-only/locked hash file.
            WriteSource(Lf);
            WebTemplateInstaller.Install(_folder, _source, false);
            var hashPath = Path.Combine(_folder, ".psdk-installed-hash");
            var mtime = new System.DateTime(2020, 1, 1, 0, 0, 0, System.DateTimeKind.Utc);
            File.SetLastWriteTimeUtc(hashPath, mtime);
            File.SetAttributes(hashPath, FileAttributes.ReadOnly);
            try
            {
                Assert.AreEqual(TemplateInstallResult.Unchanged, WebTemplateInstaller.Install(_folder, _source, false));
                Assert.AreEqual(mtime, File.GetLastWriteTimeUtc(hashPath), "hash file was rewritten on a no-op");
            }
            finally
            {
                File.SetAttributes(hashPath, FileAttributes.Normal);
            }
        }

        [Test]
        public void LegacyLfHash_WithCrlfCopyOnDisk_Updates()
        {
            Directory.CreateDirectory(_folder);
            File.WriteAllText(Installed, ToCrlf(Lf));
            File.WriteAllText(Path.Combine(_folder, ".psdk-installed-hash"), LegacyHash(Lf));
            WriteSource(Lf.Replace("v1", "v2"));
            Assert.AreEqual(TemplateInstallResult.Updated, WebTemplateInstaller.Install(_folder, _source, false));
            Assert.AreEqual(Lf.Replace("v1", "v2"), File.ReadAllText(Installed));
        }

        [Test]
        public void LegacyHash_WithARealEdit_IsKept()
        {
            Directory.CreateDirectory(_folder);
            var edited = ToCrlf(Lf.Replace("v1", "my own edit"));
            File.WriteAllText(Installed, edited);
            File.WriteAllText(Path.Combine(_folder, ".psdk-installed-hash"), LegacyHash(ToCrlf(Lf)));
            WriteSource(Lf.Replace("v1", "v2"));
            LogAssert.Expect(UnityEngine.LogType.Warning, new Regex("local edits"));
            Assert.AreEqual(TemplateInstallResult.KeptLocalEdits, WebTemplateInstaller.Install(_folder, _source, false));
            Assert.AreEqual(edited, File.ReadAllText(Installed), "the edited copy is untouched");
        }

        [Test]
        public void Utf8Bom_IsNotAnEdit()
        {
            WriteSource(Lf);
            WebTemplateInstaller.Install(_folder, _source, false);
            File.WriteAllText(Installed, ToCrlf(Lf), new UTF8Encoding(true));
            WriteSource(Lf.Replace("v1", "v2"));
            Assert.AreEqual(TemplateInstallResult.Updated, WebTemplateInstaller.Install(_folder, _source, false));
        }
    }
}
