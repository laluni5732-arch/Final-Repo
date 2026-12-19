using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Coop.EditorTools
{
    /// <summary>
    /// Puts steam_appid.txt (the test App ID 480) next to built games, so a build started outside Steam still
    /// connects to Steam for testing. Remove this step once the game ships through Steam with its own App ID.
    /// Also: Tools ▸ Co-op menu.
    /// </summary>
    class CoopBuildSteps : IPostprocessBuildWithReport
    {
        public int callbackOrder => 100;

        public void OnPostprocessBuild(BuildReport report)
        {
            var target = report.summary.platform;
            if (target != BuildTarget.StandaloneWindows && target != BuildTarget.StandaloneWindows64 &&
                target != BuildTarget.StandaloneLinux64 && target != BuildTarget.StandaloneOSX) return;
            string output = report.summary.outputPath;
            string dir = target == BuildTarget.StandaloneOSX ? Path.GetDirectoryName(output) : Path.GetDirectoryName(output);
            if (string.IsNullOrEmpty(dir)) return;
            File.WriteAllText(Path.Combine(dir, "steam_appid.txt"), SteamService.AppId.ToString());
            Debug.Log("[Coop] Wrote steam_appid.txt (" + SteamService.AppId + ") next to the build.");
        }
    }

    static class CoopMenu
    {
        [MenuItem("Tools/Co-op/Open README", false, 0)]
        static void Readme()
        {
            var a = AssetDatabase.LoadAssetAtPath<Object>("Assets/Coop/README.md");
            if (a != null) { Selection.activeObject = a; EditorGUIUtility.PingObject(a); }
        }

        [MenuItem("Tools/Co-op/Create steam_appid.txt In Project", false, 20)]
        static void WriteAppId()
        {
            File.WriteAllText("steam_appid.txt", SteamService.AppId.ToString());
            Debug.Log("[Coop] steam_appid.txt = " + SteamService.AppId + " written to the project folder (the editor needs it to talk to Steam).");
        }
    }
}
