using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using VanhTran.PlatformSdk.Editor;

namespace VanhTran.PlatformSdk.Tests
{
    /// <summary>-applyOptimize (Safe + ticked rows) versus -applyH5Preset (Safe only), on an isolated fake target set.</summary>
    public sealed class ApplyOptimizeCliTests
    {
        string dir;
        Dictionary<string, int> store;

        [SetUp]
        public void SetUp()
        {
            dir = Path.Combine(Path.GetTempPath(), "psdk-cli-" + System.Guid.NewGuid().ToString("N"));
            store = new Dictionary<string, int> { ["safe"] = 1, ["risky"] = 7 };
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(dir))
            {
                Directory.Delete(dir, true);
            }
        }

        OptimizeSetting Row(string id, OptimizeTier tier) => OptimizeSetting.Of(id, tier, id, 0, () => store[id], v => store[id] = v, "why", tier == OptimizeTier.Aggressive ? "risk" : null);

        OptimizeEngine Engine() => new OptimizeEngine(new List<OptimizeSetting> { Row("safe", OptimizeTier.Safe), Row("risky", OptimizeTier.Aggressive) },
            Path.Combine(dir, "snap.json"), Path.Combine(dir, "ticks.json"));

        [Test]
        public void ApplyOptimize_AppliesSafeAndTheTickedRow_WithASnapshot()
        {
            var engine = Engine();
            engine.SetTicked("risky", true);
            H5ReleasePreset.ApplyFor(engine, false, true);
            Assert.AreEqual(0, store["safe"]);
            Assert.AreEqual(0, store["risky"]);
            Assert.IsTrue(engine.CanRevert);
        }

        [Test]
        public void ApplyOptimize_WithTheRowUnticked_LeavesItAlone()
        {
            var engine = Engine();
            engine.SetTicked("risky", true);
            engine.SetTicked("risky", false);
            H5ReleasePreset.ApplyFor(engine, false, true);
            Assert.AreEqual(0, store["safe"]);
            Assert.AreEqual(7, store["risky"]);
        }

        [Test]
        public void ApplyH5Preset_StaysSafeOnly_EvenWhenARowIsTicked()
        {
            var engine = Engine();
            engine.SetTicked("risky", true);
            H5ReleasePreset.ApplyFor(engine, true, false);
            Assert.AreEqual(0, store["safe"]);
            Assert.AreEqual(7, store["risky"]);
        }

        [Test]
        public void NoFlag_ChangesNothing_AndBothFlagsMeanApplyOptimize()
        {
            var engine = Engine();
            engine.SetTicked("risky", true);
            H5ReleasePreset.ApplyFor(engine, false, false);
            Assert.AreEqual(1, store["safe"]);
            H5ReleasePreset.ApplyFor(engine, true, true);
            Assert.AreEqual(0, store["risky"]);
        }

        [Test]
        public void TheFlagParses_AndIsIndependentOfThePresetFlag()
        {
            Assert.IsTrue(BuildRequest.TryParse(new[] { "-applyOptimize" }, out var request, out _));
            Assert.IsTrue(request.ApplyOptimize);
            Assert.IsFalse(request.ApplyPreset);
        }
    }
}
