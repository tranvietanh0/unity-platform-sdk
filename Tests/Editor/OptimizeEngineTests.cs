using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using VanhTran.PlatformSdk.Editor;

namespace VanhTran.PlatformSdk.Tests
{
    /// <summary>The lightest-build settings table and its diff/apply/revert engine.</summary>
    public sealed class OptimizeEngineTests
    {
        string snapshotPath;
        Dictionary<string, int> store;

        [SetUp]
        public void SetUp()
        {
            snapshotPath = Path.Combine(Path.GetTempPath(), "psdk-opt-" + System.Guid.NewGuid().ToString("N"), "snap.json");
            store = new Dictionary<string, int> { ["a"] = 1, ["b"] = 5, ["c"] = 9 };
        }

        [TearDown]
        public void TearDown()
        {
            var dir = Path.GetDirectoryName(snapshotPath);
            if (Directory.Exists(dir))
            {
                Directory.Delete(dir, true);
            }
        }

        // a: current 1 -> target 9 (differs). b: 5 -> 5 (met). c: 9 -> 2 (differs).
        OptimizeEngine Fake() => new OptimizeEngine(new List<OptimizeSetting>
        {
            Fakes("a", 9), Fakes("b", 5), Fakes("c", 2),
        }, snapshotPath);

        OptimizeSetting Fakes(string id, int target) => OptimizeSetting.Of(id, OptimizeGroup.Core, id, target, () => store[id], v => store[id] = v, "because " + id);

        [Test]
        public void Diff_ListsOnlyTheSettingsThatDiffer_WithCurrentTargetAndWhy()
        {
            var diffs = Fake().Diff();
            CollectionAssert.AreEqual(new[] { "a", "c" }, diffs.Select(d => d.Id).ToArray());
            Assert.AreEqual("1", diffs[0].Current);
            Assert.AreEqual("9", diffs[0].Target);
            Assert.AreEqual("because a", diffs[0].Why);
        }

        [Test]
        public void Apply_MeetsEveryTarget_AndDiffIsEmptyAfterwards()
        {
            var engine = Fake();
            engine.Apply();
            Assert.AreEqual(0, engine.Diff().Count);
            Assert.AreEqual(9, store["a"]);
            Assert.AreEqual(2, store["c"]);
        }

        [Test]
        public void Revert_RestoresTheExactPreviousValues_AndRemovesTheSnapshot()
        {
            var engine = Fake();
            engine.Apply();
            Assert.IsTrue(engine.CanRevert);
            Assert.AreEqual(2, engine.Revert());
            Assert.AreEqual(1, store["a"]);
            Assert.AreEqual(5, store["b"]);
            Assert.AreEqual(9, store["c"]);
            Assert.IsFalse(engine.CanRevert);
        }

        [Test]
        public void ApplyTwice_KeepsTheOriginalValues_NotTheOptimizedOnes()
        {
            var engine = Fake();
            engine.Apply();
            store["b"] = 77; // changed between the two applies: new snapshot entry, originals of a and c untouched
            engine.Apply();
            engine.Revert();
            Assert.AreEqual(1, store["a"]);
            Assert.AreEqual(9, store["c"]);
            Assert.AreEqual(77, store["b"], "b was restored to its value at the second apply");
        }

        [Test]
        public void Apply_WhenNothingDiffers_WritesNoSnapshot()
        {
            store["a"] = 9;
            store["c"] = 2;
            var engine = Fake();
            Assert.AreEqual(0, engine.Apply().Count);
            Assert.IsFalse(engine.CanRevert);
        }

        [Test]
        public void Revert_WithoutASnapshot_ChangesNothing()
        {
            Assert.AreEqual(0, Fake().Revert());
            Assert.AreEqual(1, store["a"]);
        }

        [Test]
        public void Status_BadgeNamesTheDifferenceCount_LiveFromTheTable()
        {
            var engine = Fake();
            Assert.AreEqual("2 settings differ", OptimizeStatus.Of(engine).Badge);
            engine.Apply();
            Assert.AreEqual("Optimized", OptimizeStatus.Of(engine).Badge);
            store["a"] = 0;
            Assert.AreEqual("1 setting differs", OptimizeStatus.Of(engine).Badge);
        }

        [Test]
        public void Table_HasUniqueIds_AWhyForEveryRow_AndTheNineCorePresetSettings()
        {
            var all = OptimizeTable.All;
            Assert.AreEqual(all.Count, all.Select(s => s.Id).Distinct().Count());
            Assert.IsTrue(all.All(s => !string.IsNullOrWhiteSpace(s.Why) && !string.IsNullOrWhiteSpace(s.Target)));
            CollectionAssert.AreEquivalent(
                new[] { "backend", "codeOpt", "stripping", "stripEngine", "exceptions", "dataCaching", "hashedNames", "compression", "devBuild" },
                OptimizeTable.InGroup(OptimizeGroup.Core).Select(s => s.Id).ToArray(), "the Core group IS the H5 release preset (CLI -applyH5Preset)");
            Assert.AreEqual(OptimizeTable.InGroup(OptimizeGroup.Core).Count(), H5ReleasePreset.Describe().Count);
        }

        [Test]
        public void RealTable_ApplyMeetsEveryTarget_AndRevertRestoresEverySettingExactly()
        {
            var table = OptimizeTable.All;
            var before = table.ToDictionary(s => s.Id, s => (s.Capture ?? s.Read)());
            var engine = new OptimizeEngine(table, snapshotPath);
            try
            {
                engine.Apply();
                var unmet = table.Where(s => !s.IsMet).Select(s => s.Id + "=" + s.Read()).ToList();
                Assert.IsEmpty(unmet, "targets not met after apply");
                engine.Revert();
                foreach (var setting in table)
                {
                    Assert.AreEqual(before[setting.Id], (setting.Capture ?? setting.Read)(), "not restored exactly: " + setting.Id);
                }
            }
            finally
            {
                foreach (var setting in table.Where(s => (s.Capture ?? s.Read)() != before[s.Id]))
                {
                    setting.Restore(before[setting.Id]); // never leave the host project optimized if an assert fired
                }
            }
        }
    }
}
