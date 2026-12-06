using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using static VanhTran.PlatformSdk.Editor.OptimizeGroup;

namespace VanhTran.PlatformSdk.Editor
{
    /// <summary>
    /// SSOT for the lightest WebGL build: every setting the SDK knows how to tighten. The Core group is the
    /// H5 release preset (<see cref="H5ReleasePreset"/>); Extras are the template-specific ones that used to live in a game's own script.
    /// Add a setting by adding one row.
    /// </summary>
    internal static class OptimizeTable
    {
        const int InitialMemoryMb = 32;
        static readonly NamedBuildTarget Web = NamedBuildTarget.WebGL;
        static IReadOnlyList<OptimizeSetting> s_all;

        public static IReadOnlyList<OptimizeSetting> All => s_all ??= Build();

        public static IEnumerable<OptimizeSetting> InGroup(OptimizeGroup group) => All.Where(s => s.Group == group);

        static IReadOnlyList<OptimizeSetting> Build() => new List<OptimizeSetting>
        {
            OptimizeSetting.Of("backend", Core, "Scripting backend", ScriptingImplementation.IL2CPP, () => PlayerSettings.GetScriptingBackend(Web), v => PlayerSettings.SetScriptingBackend(Web, v), "IL2CPP is the only WebGL backend; kept explicit so a project cannot drift."),
            OptimizeSetting.Of("codeOpt", Core, "Code optimization", UnityEditor.WebGL.WasmCodeOptimization.DiskSizeLTO, () => UnityEditor.WebGL.UserBuildSettings.codeOptimization, v => UnityEditor.WebGL.UserBuildSettings.codeOptimization = v, "Disk Size with LTO gives the smallest wasm."),
            OptimizeSetting.Of("stripping", Core, "Managed stripping level", ManagedStrippingLevel.High, () => PlayerSettings.GetManagedStrippingLevel(Web), v => PlayerSettings.SetManagedStrippingLevel(Web, v), "Removes unused managed code from the wasm."),
            OptimizeSetting.Of("stripEngine", Core, "Strip engine code", true, () => PlayerSettings.stripEngineCode, v => PlayerSettings.stripEngineCode = v, "Drops unused Unity modules from the player."),
            OptimizeSetting.Of("exceptions", Core, "Exception support", WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly, () => PlayerSettings.WebGL.exceptionSupport, v => PlayerSettings.WebGL.exceptionSupport = v, "None aborts the player on a throw (catch never runs); explicit-only keeps try/catch working at a fraction of the full cost."),
            OptimizeSetting.Of("dataCaching", Core, "Data caching", true, () => PlayerSettings.WebGL.dataCaching, v => PlayerSettings.WebGL.dataCaching = v, "Repeat visits skip the data download."),
            OptimizeSetting.Of("hashedNames", Core, "Name files as hashes", true, () => PlayerSettings.WebGL.nameFilesAsHashes, v => PlayerSettings.WebGL.nameFilesAsHashes = v, "Cache-safe file names; Poki requires them."),
            OptimizeSetting.Of("compression", Core, "Compression format", WebGLCompressionFormat.Disabled, () => PlayerSettings.WebGL.compressionFormat, v => PlayerSettings.WebGL.compressionFormat = v, "Portals and CDNs compress; each portal build then sets its own mode."),
            OptimizeSetting.Of("devBuild", Core, "Development build", false, () => EditorUserBuildSettings.development, v => EditorUserBuildSettings.development = v, "A development build is far larger and slower."),

            OptimizeSetting.Of("il2cppGen", Extras, "IL2CPP code generation", Il2CppCodeGeneration.OptimizeSize, () => PlayerSettings.GetIl2CppCodeGeneration(Web), v => PlayerSettings.SetIl2CppCodeGeneration(Web, v), "Shares generic code instead of specializing it: smaller wasm."),
            OptimizeSetting.Of("il2cppConfig", Extras, "IL2CPP compiler configuration", Il2CppCompilerConfiguration.Master, () => PlayerSettings.GetIl2CppCompilerConfiguration(Web), v => PlayerSettings.SetIl2CppCompilerConfiguration(Web, v), "Master strips debug checks and asserts."),
            OptimizeSetting.Of("arithExc", Extras, "Wasm arithmetic exceptions", WebGLWasmArithmeticExceptions.Ignore, () => PlayerSettings.WebGL.wasmArithmeticExceptions, v => PlayerSettings.WebGL.wasmArithmeticExceptions = v, "Skips divide-by-zero trapping code."),
            OptimizeSetting.Of("debugSymbols", Extras, "Debug symbols", WebGLDebugSymbolMode.Off, () => PlayerSettings.WebGL.debugSymbolMode, v => PlayerSettings.WebGL.debugSymbolMode = v, "Symbols are not needed in a release build."),
            OptimizeSetting.Of("linker", Extras, "Linker target", WebGLLinkerTarget.Wasm, () => PlayerSettings.WebGL.linkerTarget, v => PlayerSettings.WebGL.linkerTarget = v, "WebAssembly only; asm.js is larger and legacy."),
            OptimizeSetting.Of("threads", Extras, "Threads support", false, () => PlayerSettings.WebGL.threadsSupport, v => PlayerSettings.WebGL.threadsSupport = v, "Needs SharedArrayBuffer headers portals do not send, and costs size."),
            OptimizeSetting.Of("wasm2023", Extras, "WebAssembly 2023 features", false, () => PlayerSettings.WebGL.wasm2023, v => PlayerSettings.WebGL.wasm2023 = v, "Keep it off for Safari and older mobile reach."),
            OptimizeSetting.Of("decompFallback", Extras, "Decompression fallback", false, () => PlayerSettings.WebGL.decompressionFallback, v => PlayerSettings.WebGL.decompressionFallback = v, "Embeds a JS decompressor into the loader; portals serve compressed files natively."),
            OptimizeSetting.Of("initialMemory", Extras, "Initial memory (MB)", InitialMemoryMb, () => (int)PlayerSettings.WebGL.initialMemorySize, v => PlayerSettings.WebGL.initialMemorySize = v, "A small heap boots faster; it still grows on demand."),
            OptimizeSetting.Of("splash", Extras, "Splash screen", false, () => PlayerSettings.SplashScreen.show, v => PlayerSettings.SplashScreen.show = v, "The portal shows its own loader."),
            OptimizeSetting.Of("splashLogo", Extras, "Unity logo", false, () => PlayerSettings.SplashScreen.showUnityLogo, v => PlayerSettings.SplashScreen.showUnityLogo = v, "Otherwise the 2.7 MB logo texture ships."),
            OptimizeSetting.Of("colorSpace", Extras, "Color space", ColorSpace.Gamma, () => PlayerSettings.colorSpace, v => PlayerSettings.colorSpace = v, "Gamma avoids linear-to-sRGB framebuffer work and extra shader variants."),
            OptimizeSpecials.GraphicsApis("WebGL2 only: drops the WebGL1 shader variants and code path."),
            OptimizeSetting.Of("meshComponents", Extras, "Optimize mesh data", true, () => PlayerSettings.stripUnusedMeshComponents, v => PlayerSettings.stripUnusedMeshComponents = v, "Strips vertex streams no shader uses."),
            OptimizeSetting.Of("collisionMeshes", Extras, "Prebake collision meshes", false, () => PlayerSettings.bakeCollisionMeshes, v => PlayerSettings.bakeCollisionMeshes = v, "Baked collision data adds to the build."),
            OptimizeSetting.Of("incrementalGc", Extras, "Incremental GC", false, () => PlayerSettings.gcIncremental, v => PlayerSettings.gcIncremental = v, "Not useful on single-threaded WebGL; costs code size."),
            OptimizeSetting.Of("unsafeCode", Extras, "Allow unsafe code", false, () => PlayerSettings.allowUnsafeCode, v => PlayerSettings.allowUnsafeCode = v, "Not needed; avoids unsafe-enabled assemblies."),
            OptimizeSpecials.AlwaysIncludedShaders("Always-included shaders ship in every build; shaders used by materials are included automatically."),
            OptimizeSpecials.QualityLadder("The web has no use for a quality ladder; every extra level and expensive feature costs memory and shader variants."),
        };
    }
}
