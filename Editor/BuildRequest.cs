using System;
using System.Collections.Generic;

namespace VanhTran.PlatformSdk.Editor
{
    /// <summary>Deterministic process exit codes of the batchmode entry.</summary>
    public enum PlatformExitCode
    {
        Ok = 0,
        BadArgs = 2,
        BuildFailed = 3,
        PackageFailed = 4,
        OverBudget = 5,
        UnknownPortal = 6,
        InvalidSettings = 7,
        /// <summary>The user cancelled from the Build Window (never produced by the CLI).</summary>
        Cancelled = 8,
    }

    /// <summary>Progress sink of a run. Step advances one unit and returns true when the user asked to cancel; the run stops at the next safe point.</summary>
    internal interface IBuildProgress
    {
        void Begin(int totalSteps);

        bool Step(string message);
    }

    internal sealed class BuildRequest
    {
        public readonly List<string> Portals = new List<string>();
        public string OutDir = "dist";
        public bool PackageOnly;
        public bool ApplyPreset;
        public bool ApplyOptimize;
        public bool ListPortals;
        public IBuildProgress Progress;

        /// <summary>Parses "-portals a,b|all -out dir [-packageOnly] [-applyH5Preset] [-applyOptimize] [-listPortals]". Unknown arguments are ignored (Unity passes its own).</summary>
        public static bool TryParse(string[] args, out BuildRequest request, out string error)
        {
            request = new BuildRequest();
            error = null;
            for (var i = 0; i < args.Length; i++)
            {
                switch (args[i])
                {
                    case "-portals":
                        if (!TryValue(args, i, out var list, out error))
                        {
                            return false;
                        }

                        request.Portals.AddRange(list.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries));
                        i++;
                        break;
                    case "-out":
                        if (!TryValue(args, i, out request.OutDir, out error))
                        {
                            return false;
                        }

                        i++;
                        break;
                    case "-packageOnly":
                        request.PackageOnly = true;
                        break;
                    case "-applyH5Preset":
                        request.ApplyPreset = true;
                        break;
                    case "-applyOptimize":
                        request.ApplyOptimize = true;
                        break;
                    case "-listPortals":
                        request.ListPortals = true;
                        break;
                }
            }

            return true;
        }

        static bool TryValue(string[] args, int index, out string value, out string error)
        {
            value = index + 1 < args.Length ? args[index + 1] : null;
            error = value == null || value.StartsWith("-") ? $"{args[index]} needs a value." : null;
            return error == null;
        }
    }
}
