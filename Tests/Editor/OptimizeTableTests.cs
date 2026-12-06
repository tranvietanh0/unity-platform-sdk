using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using VanhTran.PlatformSdk.Editor;

namespace VanhTran.PlatformSdk.Tests
{
    /// <summary>The real settings table and its pure rules. Read-only: the host project's settings are never changed by these.</summary>
    public sealed class OptimizeTableTests
    {
        [Test]
        public void Table_PinsTheSafeAndAggressiveIdentities_InBothDirections()
        {
            CollectionAssert.AreEquivalent(
                new[] { "backend", "codeOpt", "stripping", "stripEngine", "exceptions", "dataCaching", "hashedNames", "compression", "devBuild",
                        "il2cppGen", "il2cppConfig", "debugSymbols", "linker", "threads", "wasm2023", "splash", "splashLogo", "collisionMeshes", "incrementalGc" },
                OptimizeTable.InTier(OptimizeTier.Safe).Select(s => s.Id).ToArray(), "a Safe row must not be able to change visuals or behavior; moving one in or out is a design decision");
            CollectionAssert.AreEquivalent(
                new[] { "arithExc", "decompFallback", "initialMemory", "colorSpace", "graphicsApi", "quality", "unsafeCode", "meshComponents" },
                OptimizeTable.InTier(OptimizeTier.Aggressive).Select(s => s.Id).ToArray());
        }

        [Test]
        public void Table_EveryRowHasAWhy_EveryAggressiveRowAWarning_AndNoSafeRowAWarning()
        {
            var all = OptimizeTable.All;
            Assert.AreEqual(all.Count, all.Select(s => s.Id).Distinct().Count());
            Assert.IsTrue(all.All(s => !string.IsNullOrWhiteSpace(s.Why) && !string.IsNullOrWhiteSpace(s.Target)));
            Assert.IsTrue(OptimizeTable.InTier(OptimizeTier.Aggressive).All(s => !string.IsNullOrWhiteSpace(s.Warning)));
            Assert.IsTrue(OptimizeTable.InTier(OptimizeTier.Safe).All(s => s.Warning == null));
            Assert.AreEqual(OptimizeTable.InTier(OptimizeTier.Safe).Count(), H5ReleasePreset.Describe().Count, "the preset IS the Safe tier");
        }

        [Test]
        public void InitialMemory_IsOnlyEverLowered()
        {
            Assert.AreEqual(32, OptimizeRules.InitialMemoryAfter(256));
            Assert.AreEqual(16, OptimizeRules.InitialMemoryAfter(16));
            Assert.AreEqual(32, OptimizeRules.InitialMemoryAfter(32));
        }

        [Test]
        public void SnapshotFormats_RoundTrip_AndRejectGarbage()
        {
            var text = OptimizeRules.EncodeLevel(2, "High|Quality", new[] { new KeyValuePair<string, int>("shadows", 2), new KeyValuePair<string, int>("skinWeights", 4) });
            Assert.IsTrue(OptimizeRules.TryDecodeLevel(text, out var index, out var name, out var fields));
            Assert.AreEqual(2, index);
            Assert.AreEqual("High|Quality", name, "a '|' in a level name must not break the field split");
            Assert.AreEqual(4, fields["skinWeights"]);
            Assert.IsFalse(OptimizeRules.TryDecodeLevel("nonsense", out _, out _, out _));
            Assert.IsTrue(OptimizeRules.TryDecodeApis(OptimizeRules.EncodeApis(true, new[] { "OpenGLES3" }), out var useDefault, out var apis));
            Assert.IsTrue(useDefault, "the automatic flag survives the round trip");
            CollectionAssert.AreEqual(new[] { "OpenGLES3" }, apis);
            Assert.IsFalse(OptimizeRules.TryDecodeApis("maybe;x", out _, out _));
        }

        [Test]
        public void QualityLevel_WebGlDefaultIsAlwaysInsideTheLadder_ReadOnly()
        {
            var asset = UnityEditor.AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset")[0];
            var so = new UnityEditor.SerializedObject(asset);
            var index = OptimizeQuality.Index(so);
            Assert.That(index, Is.InRange(0, so.FindProperty("m_QualitySettings").arraySize - 1));
        }
    }
}
