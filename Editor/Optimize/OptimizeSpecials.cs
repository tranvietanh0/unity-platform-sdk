using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace VanhTran.PlatformSdk.Editor
{
    /// <summary>Settings that are not one PlayerSettings value.</summary>
    internal static class OptimizeSpecials
    {
        public static OptimizeSetting InitialMemory(string why, string warning) => new OptimizeSetting
        {
            Id = "initialMemory", Tier = OptimizeTier.Aggressive, Label = "Initial memory", Why = why, Warning = warning,
            Target = OptimizeRules.InitialMemoryMb + " MB (lowered only if higher)",
            Read = () => PlayerSettings.WebGL.initialMemorySize + " MB",
            Met = () => PlayerSettings.WebGL.initialMemorySize <= OptimizeRules.InitialMemoryMb,
            Apply = () => PlayerSettings.WebGL.initialMemorySize = OptimizeRules.InitialMemoryAfter((int)PlayerSettings.WebGL.initialMemorySize),
            Capture = () => PlayerSettings.WebGL.initialMemorySize.ToString(),
            Restore = text => PlayerSettings.WebGL.initialMemorySize = int.Parse(text),
        };

        /// <summary>Pins WebGL2. Restore puts the exact "automatic" flag back, which a plain setter pair would lose.</summary>
        public static OptimizeSetting GraphicsApis(string why, string warning) => new OptimizeSetting
        {
            Id = "graphicsApi", Tier = OptimizeTier.Aggressive, Label = "Graphics API", Why = why, Warning = warning,
            Target = "OpenGLES3 only",
            Read = () => IsPinned() ? "OpenGLES3 only" : (PlayerSettings.GetUseDefaultGraphicsAPIs(BuildTarget.WebGL) ? "automatic: " : "") + string.Join(",", PlayerSettings.GetGraphicsAPIs(BuildTarget.WebGL)),
            Apply = () =>
            {
                PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.WebGL, false);
                PlayerSettings.SetGraphicsAPIs(BuildTarget.WebGL, new[] { GraphicsDeviceType.OpenGLES3 });
            },
            Capture = () => OptimizeRules.EncodeApis(PlayerSettings.GetUseDefaultGraphicsAPIs(BuildTarget.WebGL), PlayerSettings.GetGraphicsAPIs(BuildTarget.WebGL).Select(a => a.ToString())),
            Restore = RestoreApis,
        };

        static bool IsPinned()
        {
            var apis = PlayerSettings.GetGraphicsAPIs(BuildTarget.WebGL);
            return !PlayerSettings.GetUseDefaultGraphicsAPIs(BuildTarget.WebGL) && apis.Length == 1 && apis[0] == GraphicsDeviceType.OpenGLES3;
        }

        static void RestoreApis(string text)
        {
            if (!OptimizeRules.TryDecodeApis(text, out var useDefault, out var names))
            {
                throw new FormatException("Unreadable graphics API snapshot: " + text);
            }

            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.WebGL, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.WebGL, names.Select(n => (GraphicsDeviceType)Enum.Parse(typeof(GraphicsDeviceType), n)).ToArray());
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.WebGL, useDefault);
        }
    }
}
