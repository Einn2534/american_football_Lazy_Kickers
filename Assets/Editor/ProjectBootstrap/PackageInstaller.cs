using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEngine;

namespace LazyKickers.Editor
{
    public static class PackageInstaller
    {
        static AddAndRemoveRequest request;
        static double deadline;
        public static void Install()
        {
            request = Client.AddAndRemove(new[] { "com.unity.ugui@2.6.0", "com.unity.test-framework@1.8.0", "com.unity.pipeline@1.0.0" }, new[] { "com.unity.ide.rider", "com.unity.ide.visualstudio" });
            deadline = EditorApplication.timeSinceStartup + 600;
            EditorApplication.update += Poll;
        }
        static void Poll()
        {
            if (!request.IsCompleted && EditorApplication.timeSinceStartup < deadline) return;
            EditorApplication.update -= Poll;
            if (request.Status != StatusCode.Success)
            {
                Debug.LogError("Package setup failed: " + request.Error?.message);
                EditorApplication.Exit(1);
                return;
            }
            Directory.CreateDirectory("Evidence");
            File.WriteAllLines("Evidence/packages-resolved.txt", request.Result.Select(p => p.name + "@" + p.version));
            Debug.Log("PACKAGE_SETUP_SUCCESS");
            EditorApplication.Exit(0);
        }
    }
}
