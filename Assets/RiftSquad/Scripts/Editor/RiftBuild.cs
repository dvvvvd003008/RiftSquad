// 裂隙小队 · 开发用：命令行打包 Windows 版本（-executeMethod RiftSquad.EditorTools.RiftBuild.Build -riftout <exe路径>）
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace RiftSquad.EditorTools
{
    public static class RiftBuild
    {
        [MenuItem("RiftSquad/打包开发版（带 F8 作弊菜单）")]
        public static void BuildDevMenu()
        {
            var opts = new BuildPlayerOptions { scenes = new[] { "Assets/Scenes/Main.unity" }, locationPathName = "BuildDev/RiftSquad.exe", target = BuildTarget.StandaloneWindows64, options = BuildOptions.Development };
            var rep = BuildPipeline.BuildPlayer(opts);
            Debug.Log("[RiftBuild] dev result=" + rep.summary.result + " -> BuildDev/RiftSquad.exe");
        }
        public static void Build()
        {
            string outPath = "Build/RiftSquad.exe";
            var args = System.Environment.GetCommandLineArgs();
            bool dev = false;
            for (int i = 0; i < args.Length; i++) { if (args[i] == "-riftout" && i + 1 < args.Length) outPath = args[i + 1]; if (args[i] == "-riftdev") dev = true; }
            var opts = new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/Main.unity" },
                locationPathName = outPath,
                target = BuildTarget.StandaloneWindows64,
                options = dev ? BuildOptions.Development : BuildOptions.None   // 开发版（-riftdev）才有 F8 作弊菜单
            };
            var rep = BuildPipeline.BuildPlayer(opts);
            Debug.Log("[RiftBuild] result=" + rep.summary.result + " errors=" + rep.summary.totalErrors + " size=" + rep.summary.totalSize);
            if (Application.isBatchMode) EditorApplication.Exit(rep.summary.result == BuildResult.Succeeded ? 0 : 1);
        }
    }
}
