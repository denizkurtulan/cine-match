using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace Match3.EditorTools
{
    /// <summary>
    /// Exports the Xcode project for the iOS Simulator into Builds/iOS-Sim (git-ignored). Xcode then builds the app:
    /// tools/ios-sim.sh does both. Device builds need signing and are not covered here.
    /// </summary>
    public static class IosBuild
    {
        public const string OutputPath = "Builds/iOS-Sim";
        private const string BundleId = "com.match3game.prototype";

        [MenuItem("Match3/Build iOS Simulator")]
        public static void BuildSimulator()
        {
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, BundleId);
            PlayerSettings.iOS.sdkVersion = iOSSdkVersion.SimulatorSDK;
            PlayerSettings.iOS.simulatorSdkArchitecture = AppleMobileArchitectureSimulator.ARM64;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;

            var options = new BuildPlayerOptions
            {
                scenes = new[] { "Assets/_Project/Scenes/Main.unity" },
                locationPathName = OutputPath,
                target = BuildTarget.iOS,
                targetGroup = BuildTargetGroup.iOS,
                options = BuildOptions.None,
            };
            var report = BuildPipeline.BuildPlayer(options);
            Debug.Log($"Match3: iOS simulator export {report.summary.result} at {OutputPath} ({report.summary.totalErrors} errors)");
        }
    }
}
