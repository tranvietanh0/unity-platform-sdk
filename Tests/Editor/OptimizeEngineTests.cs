using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using VanhTran.PlatformSdk.Editor;

namespace VanhTran.PlatformSdk.Tests
{
    /// <summary>Tiers, ticks, snapshot and revert over an isolated fake target set (the host project's real settings are never touched).</summary>
    public sealed class OptimizeEngineTests
    {
        string dir;
        string snapshotPath;
        string ticksPath;
        Dictionary<string, int> store;

        [SetUp]
        public void SetUp()
        {
            dir = Path.Combine(Path.GetTempPath(), "psdk-opt-" + System.Guid.NewGuid().ToString("N"));
            snapshotPath = Path.Combine(dir, "lib", "snap.json");
            ticksPath = Path.Combine(dir, "ProjectSettings", "ticks.json");
            // a: safe 1->9 (differs); b: safe 5->5 (met); c: safe 9->2 (differs); x: aggressive 7->0 (differs); y: aggressive 3->3 (met)
            store = new Dictionary<string, int> { ["a"] = 1, ["b"] = 5, ["c"] = 9, ["x"] = 7, ["y"] = 3 };
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(dir))
            {
                Directory.Delete(dir, true);
            }
        }

        OptimizeSetting Row(string id, int target, OptimizeTier tier = OptimizeTier.Safe) =>
            OptimizeSetting.Of(id, tier, id, target, () => store[id], v => store[id] = v, "because " + id, tier == OptimizeTier.Aggressive ? "risk of " + id : null);

        OptimizeEngine Fake() => new OptimizeEngine(new List<OptimizeSetting>
        {
            Row("a", 9), Row("b", 5), Row("c", 2), Row("x", 0, OptimizeTier.Aggressive), Row("y", 3, OptimizeTier.Aggressive),
        }, snapshotPath, ticksPath);

        [Test]
        public void Diff_IsSafeRowsThatDiffer_AndNeverAnUntickedAggressiveRow()
        {
            var diffs = Fake().Diff();
            CollectionAssert.AreEqual(new[] { "a", "c" }, diffs.Select(d => d.Id).ToArray());
            Assert.AreEqual("1", diffs[0].Current);
            Assert.AreEqual("9", diffs[0].Target);
            Assert.AreEqual("because a", diffs[0].Why);
        }

        [Test]
        public void TickedAggressiveRow_JoinsTheDiffWithItsWarning_AndTheTickSurvivesInTheCommittedFile()
        {
            Fake().SetTicked("x", true);
            Assert.IsTrue(File.Exists(ticksPath), "ticks live in a ProjectSettings file");
            var diffs = Fake().Diff(); // a NEW engine: the tick is read back from disk
            CollectionAssert.AreEqual(new[] { "a", "c", "x" }, diffs.Select(d => d.Id).ToArray());
            Assert.AreEqual("risk of x", diffs.Last().Warning);
            Fake().SetTicked("x", false);
            CollectionAssert.AreEqual(new[] { "a", "c" }, Fake().Diff().Select(d => d.Id).ToArray());
        }

        [Test]
        public void Ticks_AreSortedStableJson_AndACorruptFileMeansNothingTicked()
        {
            var engine = Fake();
            engine.SetTicked("y", true);
            engine.SetTicked("x", true);
            StringAssert.Contains("\"x\",\n        \"y\"", File.ReadAllText(ticksPath).Replace("\r\n", "\n"));
            File.WriteAllText(ticksPath, "{ not json");
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("not valid JSON"));
            Assert.IsFalse(Fake().IsTicked("x"));
        }

        [Test]
        public void SafeOnlyApply_NeverTouchesAnAggressiveRow_EvenWhenTicked()
        {
            var engine = Fake();
            engine.SetTicked("x", true);
            engine.Apply(true);
            Assert.AreEqual(7, store["x"]);
            Assert.AreEqual(9, store["a"]);
        }

        [Test]
        public void Apply_MeetsEveryActiveTarget_AndRevertRestoresExactlyWhatItChanged()
        {
            var engine = Fake();
            engine.SetTicked("x", true);
            engine.Apply();
            Assert.AreEqual(0, engine.Diff().Count);
            var report = engine.Revert();
            Assert.AreEqual(3, report.Restored.Count);
            Assert.IsEmpty(report.Skipped);
            CollectionAssert.AreEqual(new[] { 1, 5, 9, 7, 3 }, new[] { store["a"], store["b"], store["c"], store["x"], store["y"] });
            Assert.IsFalse(engine.CanRevert);
        }

        [Test]
        public void Snapshot_HoldsOnlyTheRowsApplyChanged_FieldByField()
        {
            Fake().Apply();
            var snapshot = OptimizeSnapshot.Load(snapshotPath, out var error);
            Assert.IsNull(error);
            CollectionAssert.AreEqual(new[] { "a", "c" }, snapshot.entries.Select(e => e.id).ToArray());
            Assert.AreEqual("1", snapshot.entries[0].value);
            Assert.AreEqual("9", snapshot.entries[0].applied);
            Assert.IsFalse(File.Exists(snapshotPath + ".tmp"), "the atomic write leaves no temp file");
        }

        [Test]
        public void Revert_SkipsARowTheUserChangedAfterApply_AndSaysSo()
        {
            var engine = Fake();
            engine.Apply();
            store["a"] = 42; // the user edited it after Apply
            var report = engine.Revert();
            Assert.AreEqual(42, store["a"], "a later user edit must survive Revert");
            Assert.AreEqual(9, store["c"], "an untouched row is still restored");
            Assert.AreEqual(1, report.Skipped.Count);
            StringAssert.Contains("changed since apply", report.Skipped[0]);
            StringAssert.Contains("a", report.Skipped[0]);
        }

        [Test]
        public void ApplyTwice_KeepsTheOriginalValues_NotTheOptimizedOnes()
        {
            var engine = Fake();
            engine.Apply();
            store["b"] = 77; // differs again: a new snapshot entry, a and c keep their ORIGINAL values
            engine.Apply();
            engine.Revert();
            Assert.AreEqual(1, store["a"]);
            Assert.AreEqual(9, store["c"]);
            Assert.AreEqual(77, store["b"]);
        }

        [Test]
        public void CorruptSnapshot_DisablesRevert_LogsOnce_AndDoesNotThrow()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(snapshotPath));
            File.WriteAllText(snapshotPath, "{\"version\":1,\"capturedAtUtc\":\"2026-12-07\",\"entries\":[{\"id\":\"a\",\"val");
            var engine = Fake();
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("unreadable"));
            Assert.IsFalse(engine.CanRevert);
            Assert.IsFalse(engine.CanRevert, "second look does not log again");
            Assert.IsNotNull(engine.SnapshotProblem);
            Assert.AreEqual(0, engine.Revert().Restored.Count);
            File.WriteAllText(snapshotPath, "garbage");
            Assert.IsNotNull(Fake().SnapshotProblem);
            File.WriteAllText(snapshotPath, "{}");
            Assert.IsNotNull(Fake().SnapshotProblem, "valid JSON without the snapshot fields is corrupt too");
        }

        [Test]
        public void Revert_WithoutASnapshot_ChangesNothing()
        {
            Assert.AreEqual(0, Fake().Revert().Restored.Count);
            Assert.AreEqual(1, store["a"]);
        }

        [Test]
        public void Status_BadgeNamesTheDifferenceCount_AndCountsRiskyChanges()
        {
            var engine = Fake();
            Assert.AreEqual("2 settings differ", OptimizeStatus.Of(engine).Badge);
            engine.SetTicked("x", true);
            Assert.AreEqual(1, OptimizeStatus.Of(engine).RiskyCount);
            Assert.AreEqual(2, OptimizeStatus.Of(engine).Aggressive.Count);
            engine.Apply();
            Assert.AreEqual("Optimized", OptimizeStatus.Of(engine).Badge);
        }
    }
}
