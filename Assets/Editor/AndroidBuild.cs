using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace LazyKickers.Editor
{
    public static class AndroidBuild
    {
        [MenuItem("Build/Lazy Kickers/Android APK")]
        public static void BuildApk() => Build("Builds/Android/Shibamachi.apk", false, false);

        [MenuItem("Build/Lazy Kickers/Local verification AAB")]
        public static void BuildVerificationBundle() => Build("Builds/Android/Shibamachi-local.aab", true, false);

        [MenuItem("Build/Lazy Kickers/Google Play release AAB")]
        public static void BuildReleaseBundle() => Build("Builds/Android/Shibamachi-release.aab", true, true);

        static void Build(string defaultOutput, bool bundle, bool release)
        {
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                throw new BuildFailedException("Androidへ切り替えてからビルドしてください。");
            if ((int)PlayerSettings.Android.targetSdkVersion < 36 || PlayerSettings.Android.bundleVersionCode < 6)
                throw new BuildFailedException("Androidの対象APIを36以上、バージョンコードを6以上に設定してください。");

            if (release)
            {
                string defines = PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.Android) ?? string.Empty;
                bool hasQaDefine = defines
                    .Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries)
                    .Any(symbol => string.Equals(symbol.Trim(), "LAZYKICKERS_QA", StringComparison.Ordinal));
                if (hasQaDefine)
                    throw new BuildFailedException("リリースビルドではスクリプト定義シンボル LAZYKICKERS_QA を無効にしてください。");

                if (PlayerSettings.GetScriptingBackend(NamedBuildTarget.Android) != ScriptingImplementation.IL2CPP)
                    throw new BuildFailedException("リリースビルドではAndroidのScripting BackendをIL2CPPに設定してください。");
                if ((PlayerSettings.Android.targetArchitectures & AndroidArchitecture.ARM64) == 0)
                    throw new BuildFailedException("リリースビルドではAndroidのTarget ArchitecturesにARM64を含めてください。");
                if (!PlayerSettings.Android.minifyRelease)
                    throw new BuildFailedException("リリースビルドではPublishing SettingsのMinify Releaseを有効にしてください。");

                if (!PlayerSettings.Android.useCustomKeystore ||
                    string.IsNullOrWhiteSpace(PlayerSettings.Android.keystoreName) ||
                    string.IsNullOrWhiteSpace(PlayerSettings.Android.keyaliasName) ||
                    string.Equals(PlayerSettings.Android.keyaliasName, "androiddebugkey", StringComparison.OrdinalIgnoreCase) ||
                    string.IsNullOrWhiteSpace(PlayerSettings.Android.keystorePass) ||
                    string.IsNullOrWhiteSpace(PlayerSettings.Android.keyaliasPass))
                    throw new BuildFailedException("Publishing Settingsで所有するアップロード鍵を選び、キーストアおよびエイリアスのパスワードを入力してください。");
            }

            var args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-buildOutput");
            string output = index >= 0 && index + 1 < args.Length
                ? args[index + 1]
                : defaultOutput;
            if (!string.Equals(Path.GetExtension(output), Path.GetExtension(defaultOutput), StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("出力ファイルの拡張子を確認してください。");

            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output)));
            bool previousBundle = EditorUserBuildSettings.buildAppBundle;
            bool previousExport = EditorUserBuildSettings.exportAsGoogleAndroidProject;
            bool previousDevelopment = EditorUserBuildSettings.development;
            AndroidCreateSymbols previousCreateSymbols = EditorUserBuildSettings.androidCreateSymbols;
            bool previousCustomKeystore = PlayerSettings.Android.useCustomKeystore;
            const string app = "SHIBA_BUILD_AD_APP", unit = "SHIBA_BUILD_AD_UNIT", key = "SHIBA_BUILD_BILLING_KEY";
            string oldApp = Environment.GetEnvironmentVariable(app);
            string oldUnit = Environment.GetEnvironmentVariable(unit);
            string oldKey = Environment.GetEnvironmentVariable(key);
            string appId = release ? Environment.GetEnvironmentVariable("SHIBAMACHI_ADMOB_APP_ID") : null;
            string adUnit = release ? Environment.GetEnvironmentVariable("SHIBAMACHI_REWARDED_ID") : null;
            string publicKey = Environment.GetEnvironmentVariable("SHIBAMACHI_PLAY_LICENSE_PUBLIC_KEY");
            if (release)
            {
                if (!Regex.IsMatch(appId ?? "", @"^ca-app-pub-[0-9]{16}~[0-9]{10}$") ||
                    !Regex.IsMatch(adUnit ?? "", @"^ca-app-pub-[0-9]{16}/[0-9]{10}$") ||
                    appId.StartsWith("ca-app-pub-3940256099942544") ||
                    appId.Split('~')[0] != adUnit.Split('/')[0])
                    throw new BuildFailedException("所有者のAdMobアプリIDとリワード広告ユニットIDを設定してください。");
                if (string.IsNullOrEmpty(publicKey) || !Regex.IsMatch(publicKey, @"^[A-Za-z0-9+/]{300,}={0,2}$"))
                    throw new BuildFailedException("このアプリのGoogle Playライセンス公開鍵を設定してください。");
            }
            try
            {
                Environment.SetEnvironmentVariable(app, appId);
                Environment.SetEnvironmentVariable(unit, adUnit);
                Environment.SetEnvironmentVariable(key, publicKey);
                if (release)
                {
                    EditorUserBuildSettings.development = false;
                    EditorUserBuildSettings.androidCreateSymbols = AndroidCreateSymbols.Public;
                }
                else
                {
                    PlayerSettings.Android.useCustomKeystore = false;
                }
                EditorUserBuildSettings.buildAppBundle = bundle;
                EditorUserBuildSettings.exportAsGoogleAndroidProject = false;
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray(),
                    locationPathName = output,
                    target = BuildTarget.Android,
                    options = release ? BuildOptions.CleanBuildCache : BuildOptions.None
                });
                if (report.summary.result != BuildResult.Succeeded)
                    throw new BuildFailedException("Androidビルドに失敗しました。");
            }
            finally
            {
                Environment.SetEnvironmentVariable(app, oldApp);
                Environment.SetEnvironmentVariable(unit, oldUnit);
                Environment.SetEnvironmentVariable(key, oldKey);
                if (PlayerSettings.Android.useCustomKeystore != previousCustomKeystore)
                    PlayerSettings.Android.useCustomKeystore = previousCustomKeystore;
                EditorUserBuildSettings.development = previousDevelopment;
                EditorUserBuildSettings.androidCreateSymbols = previousCreateSymbols;
                EditorUserBuildSettings.buildAppBundle = previousBundle;
                EditorUserBuildSettings.exportAsGoogleAndroidProject = previousExport;
            }
        }
    }

    internal sealed class MobileLicenseFiles : BuildPlayerProcessor
    {
        public override void PrepareForBuild(BuildPlayerContext context)
        {
            if (context.BuildPlayerOptions.target == BuildTarget.Android || context.BuildPlayerOptions.target == BuildTarget.iOS)
                context.AddAdditionalPathToStreamingAssets("Docs/Licenses", "Licenses");
        }
    }
}
