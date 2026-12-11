using System;
using System.IO;
using System.Linq;
using LazyKickers.Core;
using LazyKickers.UI;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LazyKickers.Editor
{
    public static class BuildProject
    {
        public static void Prepare()
        {
            if (TMPro.TMP_Settings.instance == null) throw new InvalidOperationException("先にTMP必須リソースを導入してください。");
            GameConfig.Load();
            JapaneseFontSetup.Generate();
            Directory.CreateDirectory("Assets/Scenes");
            foreach (string name in new[] { "Bootstrap", "Title", "Game" })
            {
                string path = "Assets/Scenes/" + name + ".unity";
                if (File.Exists(path)) continue;
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var camera = new GameObject("Camera", typeof(Camera));
                camera.GetComponent<Camera>().clearFlags = CameraClearFlags.SolidColor;
                camera.GetComponent<Camera>().backgroundColor = new Color(.035f,.065f,.10f);
                camera.GetComponent<Camera>().orthographic = true;
                new GameObject("Bootstrap", typeof(Bootstrap));
                EditorSceneManager.SaveScene(scene, path);
            }
            EditorBuildSettings.scenes = new[] { "Bootstrap", "Title", "Game" }.Select(n => new EditorBuildSettingsScene("Assets/Scenes/" + n + ".unity", true)).ToArray();
            if (string.IsNullOrWhiteSpace(PlayerSettings.companyName) ||
                string.IsNullOrWhiteSpace(PlayerSettings.productName) ||
                string.IsNullOrWhiteSpace(PlayerSettings.bundleVersion))
                throw new InvalidOperationException("Project SettingsのCompany Name、Product Name、Versionを設定してください。");
            if (string.IsNullOrWhiteSpace(PlayerSettings.GetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Standalone)))
                PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Standalone, "jp.lazykickers.footballidle");
            PlayerSettings.defaultScreenWidth = 1920;
            PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;
            PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
            EditorSettings.defaultBehaviorMode = EditorBehaviorMode.Mode2D;
            AssetDatabase.SaveAssets();
            EditorSceneManager.OpenScene("Assets/Scenes/Bootstrap.unity");
            Debug.Log("PREPARE_SUCCESS");
        }
        public static void Build()
        {
            var args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-buildOutput");
            string output = index >= 0 ? args[index + 1] : "Builds/M0-1.0.0/FootballIdle-1.0.0.exe";
            BuildTo(output);
        }
        public static void BuildTo(string output, bool qaHarness = false)
        {
            var dir=Path.GetDirectoryName(output);
            if(string.IsNullOrEmpty(dir))throw new ArgumentException("A new build directory is required");
            if(Directory.Exists(dir)&&Directory.EnumerateFileSystemEntries(dir).Any())throw new IOException("Existing build must be preserved: "+dir);
            Prepare();
            var inputs=BuildFingerprint.CaptureSources();
            Directory.CreateDirectory(dir);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                scenes = EditorBuildSettings.scenes.Select(s => s.path).ToArray(),
                locationPathName = output, target = BuildTarget.StandaloneWindows64, options = BuildOptions.None,
                extraScriptingDefines = qaHarness ? new[] { "LAZYKICKERS_QA" } : new string[0]
            });
            Directory.CreateDirectory("Evidence");
            File.WriteAllText("Evidence/latest-build.json", JsonUtility.ToJson(new BuildEvidence {
                output = output, result = report.summary.result.ToString(), unityVersion = Application.unityVersion,
                contentVersion = Application.version, buildNumber = GameConfig.Load().buildNumber, qaHarness = qaHarness, size = report.summary.totalSize.ToString(), seconds = report.summary.totalTime.TotalSeconds
            }, true));
            if (report.summary.result != BuildResult.Succeeded) throw new Exception("Windowsビルドに失敗しました。");
            Directory.CreateDirectory(Path.Combine(dir, "Licenses"));
            foreach (var file in Directory.GetFiles("Docs/Licenses")) File.Copy(file, Path.Combine(dir, "Licenses", Path.GetFileName(file)), true);
            File.WriteAllText(Path.Combine(dir,"build-info.txt"), "Content 1.0.0\nBuild " + GameConfig.Load().buildNumber + "\nUnity " + Application.unityVersion + "\nQA harness " + qaHarness + "\nDevelopment milestone; not a completed product.\n");
            BuildFingerprint.WriteOrigin(dir,output,GameConfig.Load().buildNumber,qaHarness,inputs);
            Debug.Log("BUILD_SUCCESS " + output);
        }
        [Serializable] sealed class BuildEvidence { public string output, result, unityVersion, contentVersion, buildNumber, size; public double seconds; public bool qaHarness; }
    }
}
