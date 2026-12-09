using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.Callbacks;
using UnityEngine;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace Csound.Unity
{
    /// <summary>Selects the native library variant for the Apple SDK used by the build.</summary>
    [InitializeOnLoad]
    internal sealed class CsoundUnityApplePluginSelection : AssetPostprocessor, IPreprocessBuildWithReport
    {
        private static readonly Dictionary<string, bool> Libraries = new Dictionary<string, bool>(StringComparer.Ordinal)
        {
            { "iOS/libCsoundLib-device.a", false },
            { "iOS/libCsoundLib.a", true },
            { "iOS/libsndfile-device.a", false },
            { "iOS/libsndfile.a", true },
            { "iOS/libCsoundNativeInput.a", false },
            { "iOS/libCsoundNativeInput-simulator.a", true },
            { "visionOS/libcsound.a", false },
            { "visionOS/libcsound-simulator.a", true },
            { "visionOS/libsndfile.a", false },
            { "visionOS/libsndfile-simulator.a", true },
            { "visionOS/libCsoundNativeInput.a", false },
            { "visionOS/libCsoundNativeInput-simulator.a", true }
        };

        public int callbackOrder => int.MinValue;

        static CsoundUnityApplePluginSelection()
        {
            EditorApplication.delayCall += Register;
        }

        public void OnPreprocessBuild(BuildReport report)
        {
            Register();
        }

        private static void OnPostprocessAllAssets(string[] importedAssets, string[] deletedAssets,
            string[] movedAssets, string[] movedFromAssetPaths)
        {
            foreach (var path in importedAssets)
            {
                if (path.EndsWith(".a", StringComparison.Ordinal))
                {
                    Register();
                    return;
                }
            }
        }

        private static void Register()
        {
            var package = PackageInfo.FindForAssembly(typeof(CsoundUnityApplePluginSelection).Assembly);
            if (package == null) return;
            var root = package.assetPath.TrimEnd('/') + "/Runtime/";
            foreach (var importer in PluginImporter.GetAllImporters())
            {
                var path = importer.assetPath;
                if (!path.StartsWith(root, StringComparison.Ordinal)) continue;
                var relativePath = path.Substring(root.Length);
                if (!Libraries.TryGetValue(relativePath, out var simulator)) continue;
                var visionOS = relativePath.StartsWith("visionOS/", StringComparison.Ordinal);
                importer.SetIncludeInBuildDelegate(_ => IsSimulatorSdk(visionOS) == simulator);
            }
        }

        // Unity registers every library that declares the platform in the generated Xcode
        // project, while the delegate above copies only the variant the SDK needs. A reference
        // without a file makes Xcode ask the linker for the library by name, and the build stops
        // at "Library 'sndfile' not found".
        [PostProcessBuild(2)]
        public static void RemoveReferencesToLibrariesLeftOut(BuildTarget target, string path)
        {
            if (target != BuildTarget.iOS && !string.Equals(target.ToString(), "VisionOS", StringComparison.Ordinal))
                return;
            if (string.IsNullOrEmpty(path) || !Directory.Exists(path))
                return;

            string projectPath = null;
            foreach (var directory in Directory.GetDirectories(path, "*.xcodeproj"))
            {
                var candidate = Path.Combine(directory, "project.pbxproj");
                if (File.Exists(candidate)) { projectPath = candidate; break; }
            }

            if (projectPath == null) return;

            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (var key in Libraries.Keys)
            {
                names.Add(key.Substring(key.IndexOf('/') + 1));
            }

            var text = File.ReadAllText(projectPath);
            var guids = new HashSet<string>(StringComparer.Ordinal);
            var removed = new List<string>();

            foreach (Match reference in Regex.Matches(text,
                @"([0-9A-Fa-f]{24}) /\* [^*]+ \*/ = \{isa = PBXFileReference;[^\n]*?path = ""?([^"";\n]+?)""?;"))
            {
                var file = reference.Groups[2].Value;
                if (!names.Contains(Path.GetFileName(file))) continue;
                if (File.Exists(Path.Combine(path, file))) continue;
                guids.Add(reference.Groups[1].Value);
                removed.Add(Path.GetFileName(file));
            }

            if (removed.Count == 0) return;

            foreach (Match buildFile in Regex.Matches(text,
                @"([0-9A-Fa-f]{24}) /\* [^*]+ \*/ = \{isa = PBXBuildFile; fileRef = ([0-9A-Fa-f]{24})"))
            {
                if (guids.Contains(buildFile.Groups[2].Value)) guids.Add(buildFile.Groups[1].Value);
            }

            var kept = new List<string>();
            foreach (var line in text.Split('\n'))
            {
                var drop = false;
                foreach (var guid in guids)
                {
                    if (line.Contains(guid)) { drop = true; break; }
                }

                if (!drop) kept.Add(line);
            }

            File.WriteAllText(projectPath, string.Join("\n", kept));
            Debug.Log("CsoundUnity: the Xcode project no longer links " + string.Join(", ", removed) +
                      ", which this SDK does not use. " + removed.Count + " reference(s) removed.");
        }

        private static bool IsSimulatorSdk(bool visionOS)
        {
            if (!visionOS)
            {
                return PlayerSettings.iOS.sdkVersion == iOSSdkVersion.SimulatorSDK;
            }

            // The visionOS API is absent from earlier supported Unity editor versions.
            var settings = typeof(PlayerSettings).GetNestedType("VisionOS", BindingFlags.Public);
            var sdk = settings?.GetProperty("sdkVersion", BindingFlags.Public | BindingFlags.Static);
            return sdk != null && string.Equals(sdk.GetValue(null)?.ToString(), "Simulator", StringComparison.Ordinal);
        }
    }
}
