using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TamQuoc.Editor
{
    [InitializeOnLoad]
    public static class BuildProject
    {
        private const string MainScene = "Assets/Scenes/Main.unity";

        static BuildProject()
        {
            EditorApplication.delayCall += () =>
            {
                Configure();
                if (!UnityEngine.Application.isBatchMode && !EditorApplication.isPlayingOrWillChangePlaymode
                    && string.IsNullOrEmpty(SceneManager.GetActiveScene().path)
                    && !SceneManager.GetActiveScene().isDirty)
                    EditorSceneManager.OpenScene(MainScene);
            };
        }

        private static void Configure()
        {
            PlayerSettings.companyName = "TamQuocTeam";
            PlayerSettings.productName = "Tam Quoc The Bai";
            PlayerSettings.bundleVersion = "0.1.0";
            PlayerSettings.defaultScreenWidth = 1440;
            PlayerSettings.defaultScreenHeight = 900;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;
            PlayerSettings.SetScriptingBackend(BuildTargetGroup.Standalone, ScriptingImplementation.Mono2x);
            EditorSettings.serializationMode = SerializationMode.ForceText;
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(MainScene, true) };
        }

        [MenuItem("Tam Quốc/Mở scene chính")]
        public static void OpenMainScene() { EditorSceneManager.OpenScene(MainScene); }

        [MenuItem("Tam Quốc/Mở Game View độ phân giải đầy đủ")]
        public static void OpenFullResolutionGameView()
        {
            // The built-in GameView is internal in Unity 2022.3.
            Type gameViewType = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
            if (gameViewType == null) return;

            EditorWindow gameView = EditorWindow.GetWindow(gameViewType);
            gameViewType.GetProperty("selectedSizeIndex")?.SetValue(gameView, 0); // Free Aspect
            gameViewType.GetProperty("lowResolutionForAspectRatios")?.SetValue(gameView, false);
            gameView.maximized = true;
        }

        [MenuItem("Tam Quốc/Build Windows x64")]
        public static void Windows()
            => BuildWindows(false);

        [MenuItem("Tam Quốc/Build Windows Development + Debug Menu Port")]
        public static void WindowsDevelopment()
            => BuildWindows(true);

        private static void BuildWindows(bool development)
        {
            Configure();
            string output = Path.GetFullPath(development ? "Builds/Windows-Debug/TamQuoc.exe" : "Builds/Windows/TamQuoc.exe");
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { MainScene },
                locationPathName = output,
                target = BuildTarget.StandaloneWindows64,
                options = development ? BuildOptions.Development : BuildOptions.None
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException("Build Windows thất bại: " + report.summary.result);
            Debug.Log("TAM_QUOC_BUILD_OK: " + output);
        }
    }
}
