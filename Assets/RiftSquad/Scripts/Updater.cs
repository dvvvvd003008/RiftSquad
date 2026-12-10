// 裂隙小队 · 版本号与更新提示：启动时查一次 GitHub 最新发布，有新版本就在主菜单弹窗提示去下载。
// 只打开下载页面，不会自动下载或覆盖任何文件；网络失败时什么都不显示，不影响游戏。
using System.Collections;
using UnityEngine;
using UnityEngine.Networking;

namespace RiftSquad
{
    public partial class Game
    {
        // 每次发新版：改这里的版本号，再运行项目根目录的「发布更新到GitHub.ps1」
        public const string Version = "1.1.0";
        const string ReleaseApi = "https://api.github.com/repos/dvvvvd003008/RiftSquad/releases/latest";

        [System.Serializable] class GhRelease { public string tag_name, name, body, html_url; }
        GhRelease newRelease; bool updateDismissed; GUIStyle sWrap;

        IEnumerator CheckUpdate()
        {
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-riftupdtest")
                {
                    // 开发用：假装有新版本，截一张弹窗图后退出
                    newRelease = new GhRelease { tag_name = "v9.9.9", body = "· 测试用更新说明第一行\n· 第二行：新地图、新怪物\n· 第三行：修复若干问题" };
                    yield return new WaitForSecondsRealtime(4); ScreenCapture.CaptureScreenshot(args[i + 1]);
                    yield return new WaitForSecondsRealtime(1); Application.Quit(); yield break;
                }
            foreach (var a in args) if (a.StartsWith("-rift")) yield break;   // 自动测试不联网
            using (var req = UnityWebRequest.Get(ReleaseApi))
            {
                req.SetRequestHeader("User-Agent", "RiftSquad-Updater");
                req.SetRequestHeader("Accept", "application/vnd.github+json");
                req.timeout = 5;
                yield return req.SendWebRequest();
                if (req.result != UnityWebRequest.Result.Success) yield break;
                GhRelease r = null;
                try { r = JsonUtility.FromJson<GhRelease>(req.downloadHandler.text); } catch { }
                if (r != null && !string.IsNullOrEmpty(r.tag_name) && NewerThan(r.tag_name, Version)) newRelease = r;
            }
        }

        // 语义化版本比较："v1.2.0" > "1.1.0"；缺的位按 0 算，非数字部分忽略
        public static bool NewerThan(string a, string b)
        {
            int[] pa = ParseVer(a), pb = ParseVer(b);
            for (int i = 0; i < 3; i++) if (pa[i] != pb[i]) return pa[i] > pb[i];
            return false;
        }
        static int[] ParseVer(string s)
        {
            var r = new int[3]; s = (s ?? "").Trim().TrimStart('v', 'V');
            int dash = s.IndexOfAny(new[] { '-', '+', ' ' }); if (dash >= 0) s = s.Substring(0, dash);
            var parts = s.Split('.');
            for (int i = 0; i < 3 && i < parts.Length; i++) int.TryParse(parts[i], out r[i]);
            return r;
        }

        void DrawVersionAndUpdate()
        {
            Label(new Rect(VW - 330, VH - 30, 310, 22), "v" + Version + (TestBuild ? "  测试版 · F8 开发者菜单" : ""), sSmall, GameData.Hex(0x7c849a));
            if (newRelease == null || updateDismissed) return;
            Fill(new Rect(0, 0, VW, VH), new Color(0, 0, 0, 0.55f));
            var r = new Rect(VW / 2 - 300, VH / 2 - 190, 600, 380);
            Fill(r, new Color(0.05f, 0.06f, 0.09f, 0.97f)); Fill(new Rect(r.x, r.y, r.width, 3), GameData.Hex(0x3dffb0));
            float x = r.x + 28, y = r.y + 22, w = r.width - 56;
            Label(new Rect(x, y, w, 32), "<b>发现新版本 " + newRelease.tag_name + "</b>", sH2); y += 38;
            Label(new Rect(x, y, w, 24), "当前版本 v" + Version, sText, GameData.Hex(0x8890a4)); y += 34;
            string body = (newRelease.body ?? "").Replace("\r", "");
            if (body.Length > 420) body = body.Substring(0, 420) + "…";
            if (sWrap == null) sWrap = new GUIStyle(sSmall) { wordWrap = true, richText = false };
            GUI.Label(new Rect(x, y, w, 190), body, sWrap); y = r.yMax - 66;
            if (Btn(new Rect(x, y, (w - 14) * 0.6f, 46), "下载新版本", true, true))
            {
                Application.OpenURL(string.IsNullOrEmpty(newRelease.html_url) ? "https://github.com/dvvvvd003008/RiftSquad/releases/latest" : newRelease.html_url);
                updateDismissed = true;
            }
            if (Btn(new Rect(x + (w - 14) * 0.6f + 14, y, (w - 14) * 0.4f, 46), "稍后")) updateDismissed = true;
        }
    }
}
