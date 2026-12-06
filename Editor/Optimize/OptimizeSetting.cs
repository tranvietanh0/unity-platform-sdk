using System;
using System.Globalization;

namespace VanhTran.PlatformSdk.Editor
{
    /// <summary>"Core" is the opt-in H5 release preset (CLI -applyH5Preset); "Extras" only runs from the Build Window's max optimize.</summary>
    internal enum OptimizeGroup
    {
        Core,
        Extras,
    }

    /// <summary>One row of the lightest-build table: how to read it, the target, how to apply it and how to restore the exact previous state.</summary>
    internal sealed class OptimizeSetting
    {
        public string Id;
        public string Label;
        public string Why;
        public OptimizeGroup Group;
        /// <summary>Target as shown and compared.</summary>
        public string Target;
        /// <summary>Current state as a comparable string; equals <see cref="Target"/> when met.</summary>
        public Func<string> Read;
        public Action Apply;
        /// <summary>Exact restorable state (defaults to Read).</summary>
        public Func<string> Capture;
        public Action<string> Restore;

        public bool IsMet => Read() == Target;

        /// <summary>Simple value setting: Read/Capture/Restore all derive from the getter and setter.</summary>
        public static OptimizeSetting Of<T>(string id, OptimizeGroup group, string label, T target, Func<T> get, Action<T> set, string why) => new OptimizeSetting
        {
            Id = id, Group = group, Label = label, Why = why,
            Target = Format(target),
            Read = () => Format(get()),
            Apply = () => set(target),
            Restore = text => set(Parse<T>(text)),
        };

        static string Format<T>(T value) => Convert.ToString(value, CultureInfo.InvariantCulture);

        static T Parse<T>(string text) => typeof(T).IsEnum
            ? (T)Enum.Parse(typeof(T), text)
            : (T)Convert.ChangeType(text, typeof(T), CultureInfo.InvariantCulture);
    }
}
