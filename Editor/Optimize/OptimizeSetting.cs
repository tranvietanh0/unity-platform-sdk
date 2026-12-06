using System;
using System.Globalization;

namespace VanhTran.PlatformSdk.Editor
{
    /// <summary>
    /// Safe: cannot change what the game looks like or does; the one-click default and the CLI preset.
    /// Aggressive: can, so each row carries a warning and is applied only when ticked (ticks are committed in ProjectSettings).
    /// </summary>
    internal enum OptimizeTier
    {
        Safe,
        Aggressive,
    }

    /// <summary>One row of the lightest-build table: how to read it, the target, how to apply it and how to restore exactly what it changed.</summary>
    internal sealed class OptimizeSetting
    {
        public string Id;
        public string Label;
        public string Why;
        public OptimizeTier Tier;
        /// <summary>Concrete risk, shown next to the checkbox. Required for the Aggressive tier.</summary>
        public string Warning;
        /// <summary>Target as shown and compared.</summary>
        public string Target;
        /// <summary>Current state as a comparable string; equals <see cref="Target"/> when met (unless <see cref="Met"/> says otherwise).</summary>
        public Func<string> Read;
        /// <summary>Optional: "already fine" when it is not an exact match (a lower-only setting that is already low).</summary>
        public Func<bool> Met;
        public Action Apply;
        /// <summary>Only what this row changes, field by field, as text (defaults to Read).</summary>
        public Func<string> Capture;
        public Action<string> Restore;

        public bool IsMet => Met != null ? Met() : Read() == Target;

        /// <summary>Simple value setting: Read/Capture/Restore all derive from the getter and setter.</summary>
        public static OptimizeSetting Of<T>(string id, OptimizeTier tier, string label, T target, Func<T> get, Action<T> set, string why, string warning = null) => new OptimizeSetting
        {
            Id = id, Tier = tier, Label = label, Why = why, Warning = warning,
            Target = Format(target),
            Read = () => Format(get()),
            Apply = () => set(target),
            Restore = text => set(Parse<T>(text)),
        };

        public static string Format<T>(T value) => Convert.ToString(value, CultureInfo.InvariantCulture);

        public static T Parse<T>(string text) => typeof(T).IsEnum
            ? (T)Enum.Parse(typeof(T), text)
            : (T)Convert.ChangeType(text, typeof(T), CultureInfo.InvariantCulture);
    }
}
