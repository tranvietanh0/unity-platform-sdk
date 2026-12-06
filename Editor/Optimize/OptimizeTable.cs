using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using static VanhTran.PlatformSdk.Editor.OptimizeTier;

namespace VanhTran.PlatformSdk.Editor
{
    /// <summary>
    /// SSOT for the lightest WebGL build. SAFE rows cannot change what a game looks like or does: they are the one-click default and the
    /// H5 release preset (<see cref="H5ReleasePreset"/>, CLI -applyH5Preset). AGGRESSIVE rows can, so each has a warning and runs only when ticked.
    /// Add a setting by adding one row; an Aggressive row without a warning fails the table test.
    /// </summary>
    internal static class OptimizeTable
    {
        static readonly NamedBuildTarget Web = NamedBuildTarget.WebGL;
        static IReadOnlyList<OptimizeSetting> s_all;

        public static IReadOnlyList<OptimizeSetting> All => s_all ??= Build();

        public static IEnumerable<OptimizeSetting> InTier(OptimizeTier tier) => All.Where(s => s.Tier == tier);

        static IReadOnlyList<OptimizeSetting> Build() => new List<OptimizeSetting>
        {
            OptimizeSetting.Of("backend", Safe, "Scripting backend", ScriptingImplementation.IL2CPP, () => PlayerSettings.GetScriptingBackend(Web), v => PlayerSettings.SetScriptingBackend(Web, v), "IL2CPP is the only WebGL backend; kept explicit so a project cannot drift."),
            OptimizeSetting.Of("codeOpt", Safe, "Code optimization", UnityEditor.WebGL.WasmCodeOptimization.DiskSizeLTO, () => UnityEditor.WebGL.UserBuildSettings.codeOptimization, v => UnityEditor.WebGL.UserBuildSettings.codeOptimization = v, "Disk Size with LTO gives the smallest wasm."),
            OptimizeSetting.Of("stripping", Safe, "Managed stripping level", ManagedStrippingLevel.High, () => PlayerSettings.GetManagedStrippingLevel(Web), v => PlayerSettings.SetManagedStrippingLevel(Web, v), "Removes unused managed code from the wasm."),
            OptimizeSetting.Of("stripEngine", Safe, "Strip engine code", true, () => PlayerSettings.stripEngineCode, v => PlayerSettings.stripEngineCode = v, "Drops unused Unity modules from the player."),
            OptimizeSetting.Of("exceptions", Safe, "Exception support", WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly, () => PlayerSettings.WebGL.exceptionSupport, v => PlayerSettings.WebGL.exceptionSupport = v, "None aborts the player on a throw (catch never runs); explicit-only keeps try/catch working at a fraction of the full cost."),
            OptimizeSetting.Of("dataCaching", Safe, "Data caching", true, () => PlayerSettings.WebGL.dataCaching, v => PlayerSettings.WebGL.dataCaching = v, "Repeat visits skip the data download."),
            OptimizeSetting.Of("hashedNames", Safe, "Name files as hashes", true, () => PlayerSettings.WebGL.nameFilesAsHashes, v => PlayerSettings.WebGL.nameFilesAsHashes = v, "Cache-safe file names; Poki requires them."),
            OptimizeSetting.Of("compression", Safe, "Compression format", WebGLCompressionFormat.Disabled, () => PlayerSettings.WebGL.compressionFormat, v => PlayerSettings.WebGL.compressionFormat = v, "Portals and CDNs compress; each portal build then sets its own mode."),
            OptimizeSetting.Of("devBuild", Safe, "Development build", false, () => EditorUserBuildSettings.development, v => EditorUserBuildSettings.development = v, "A development build is far larger and slower."),
            OptimizeSetting.Of("il2cppGen", Safe, "IL2CPP code generation", Il2CppCodeGeneration.OptimizeSize, () => PlayerSettings.GetIl2CppCodeGeneration(Web), v => PlayerSettings.SetIl2CppCodeGeneration(Web, v), "Shares generic code instead of specializing it: smaller wasm."),
            OptimizeSetting.Of("il2cppConfig", Safe, "IL2CPP compiler configuration", Il2CppCompilerConfiguration.Master, () => PlayerSettings.GetIl2CppCompilerConfiguration(Web), v => PlayerSettings.SetIl2CppCompilerConfiguration(Web, v), "Master strips debug checks and asserts."),
            OptimizeSetting.Of("debugSymbols", Safe, "Debug symbols", WebGLDebugSymbolMode.Off, () => PlayerSettings.WebGL.debugSymbolMode, v => PlayerSettings.WebGL.debugSymbolMode = v, "Symbols are not needed in a release build."),
            OptimizeSetting.Of("linker", Safe, "Linker target", WebGLLinkerTarget.Wasm, () => PlayerSettings.WebGL.linkerTarget, v => PlayerSettings.WebGL.linkerTarget = v, "WebAssembly only; asm.js is larger and legacy."),
            OptimizeSetting.Of("threads", Safe, "Threads support", false, () => PlayerSettings.WebGL.threadsSupport, v => PlayerSettings.WebGL.threadsSupport = v, "Needs SharedArrayBuffer headers portals do not send, and costs size."),
            OptimizeSetting.Of("wasm2023", Safe, "WebAssembly 2023 features", false, () => PlayerSettings.WebGL.wasm2023, v => PlayerSettings.WebGL.wasm2023 = v, "Keep it off for Safari and older mobile reach."),
            OptimizeSetting.Of("splash", Safe, "Splash screen", false, () => PlayerSettings.SplashScreen.show, v => PlayerSettings.SplashScreen.show = v, "The portal shows its own loader."),
            OptimizeSetting.Of("splashLogo", Safe, "Unity logo", false, () => PlayerSettings.SplashScreen.showUnityLogo, v => PlayerSettings.SplashScreen.showUnityLogo = v, "Otherwise the 2.7 MB logo texture ships."),
            OptimizeSetting.Of("collisionMeshes", Safe, "Prebake collision meshes", false, () => PlayerSettings.bakeCollisionMeshes, v => PlayerSettings.bakeCollisionMeshes = v, "Baked collision data adds to the build."),
            OptimizeSetting.Of("incrementalGc", Safe, "Incremental GC", false, () => PlayerSettings.gcIncremental, v => PlayerSettings.gcIncremental = v, "Not useful on single-threaded WebGL; costs code size."),

            OptimizeSetting.Of("arithExc", Aggressive, "Wasm arithmetic exceptions", WebGLWasmArithmeticExceptions.Ignore, () => PlayerSettings.WebGL.wasmArithmeticExceptions, v => PlayerSettings.WebGL.wasmArithmeticExceptions = v, "Skips divide-by-zero trapping code.",
                "Changes behavior: integer division by zero no longer traps, so a bug that used to throw now yields a wrong value silently."),
            OptimizeSetting.Of("decompFallback", Aggressive, "Decompression fallback", false, () => PlayerSettings.WebGL.decompressionFallback, v => PlayerSettings.WebGL.decompressionFallback = v, "Embeds a JS decompressor into the loader; portals that serve compressed files natively do not need it.",
                "A compressed build then loads ONLY where the host sends Content-Encoding (gzip/br) headers. On itch.io, a plain static host or a file:// test it will not start."),
            OptimizeSpecials.InitialMemory("A small heap boots faster; it still grows on demand.",
                "Lowered only when the current value is above 32 MB. A game that really needs the memory then pays repeated heap growth stalls, and low-memory phones (mobile Safari) can run out."),
            OptimizeSetting.Of("colorSpace", Aggressive, "Color space", ColorSpace.Gamma, () => PlayerSettings.colorSpace, v => PlayerSettings.colorSpace = v, "Gamma skips linear-to-sRGB framebuffer work and some shader variants.",
                "Visual change: a project authored in Linear (most URP/PBR) looks different in Gamma, and switching triggers a full texture and shader reimport that can take 30+ minutes."),
            OptimizeSpecials.GraphicsApis("WebGL2 only: drops the WebGL1 shader variants and code path.",
                "Pins the build to WebGL2 and opts out of WebGPU. Revert restores the automatic/manual flag and API list exactly."),
            OptimizeQuality.Row("The web has no use for expensive quality features on the level it starts on.",
                "Changes the look of the WebGL quality level (shadows, anti-aliasing, pixel lights, soft particles, reflection probes off; 2-bone skinning). Levels are never deleted or renamed. Under URP, shadows and anti-aliasing live in the pipeline asset, which this does NOT change."),
            OptimizeSetting.Of("unsafeCode", Aggressive, "Allow unsafe code", false, () => PlayerSettings.allowUnsafeCode, v => PlayerSettings.allowUnsafeCode = v, "Avoids unsafe-enabled assemblies.",
                "Compile break: any script or package that uses `unsafe` stops compiling when this is off."),
            OptimizeSetting.Of("meshComponents", Aggressive, "Optimize mesh data", true, () => PlayerSettings.stripUnusedMeshComponents, v => PlayerSettings.stripUnusedMeshComponents = v, "Strips vertex streams no material in the build uses.",
                "Visual change: a shader or material assigned at runtime that needs normals, tangents or colors the build stripped renders wrong."),
        };
    }
}
