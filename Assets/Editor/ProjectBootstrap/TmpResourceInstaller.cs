using System.IO;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEngine;

namespace LazyKickers.Editor
{
    public static class TmpResourceInstaller
    {
        static double deadline;
        public static void Install()
        {
            // TMP 2.6のヘルパーは物理Packagesディレクトリを探索するため、
            // builtin UPMでは解決済み実パスから同じ非対話インポートAPIを呼ぶ。
            var package = UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/com.unity.ugui");
            var path = Path.Combine(package.resolvedPath, "Package Resources/TMP Essential Resources.unitypackage");
            if (!File.Exists(path)) { Debug.LogError("TMP resource package missing: " + path); EditorApplication.Exit(1); return; }
            deadline = EditorApplication.timeSinceStartup + 180;
            AssetDatabase.importPackageCompleted += Completed;
            AssetDatabase.importPackageFailed += Failed;
            EditorApplication.update += Poll;
            UnityEditor.AssetPackage.Package.Import(path, false);
        }
        static void Completed(string name)
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            Debug.Log("TMP_RESOURCES_IMPORTED " + name);
            EditorApplication.Exit(0);
        }
        static void Failed(string name, string error) { Debug.LogError(name + ": " + error); EditorApplication.Exit(1); }
        static void Poll() { if (EditorApplication.timeSinceStartup > deadline) { Debug.LogError("TMP import timeout"); EditorApplication.Exit(2); } }
    }
}
