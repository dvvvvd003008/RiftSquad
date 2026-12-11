// 裂隙小队 · 版本号与游戏内更新
// 启动时查一次 GitHub 最新发布，有新版本就在主菜单弹窗。
// v1.4.0 起支持「立即更新」：从本仓库的 Release 下载 RiftSquad_Game.zip 和 .sha256 → 校验 → 解压到临时目录 →
// 写一个 PowerShell 小脚本，等游戏退出后备份旧目录、覆盖新文件（失败自动还原）、重新打开游戏。
// 存档和设置在注册表（PlayerPrefs）和 AppData 里，不在游戏目录，更新不会动到。
// 安装目录不可写（例如 Program Files）时不请求管理员权限，只提示手动下载。网络失败时什么都不显示，不影响游戏。
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

namespace RiftSquad
{
    public partial class Game
    {
        // 每次发新版：改这里的版本号，再运行项目根目录的「发布更新到GitHub.ps1」
        public const string Version = "1.4.0";
        const string ReleaseApi = "https://api.github.com/repos/dvvvvd003008/RiftSquad/releases/latest";
        const string ReleasePage = "https://github.com/dvvvvd003008/RiftSquad/releases/latest";
        public const string AssetPrefix = "https://github.com/dvvvvd003008/RiftSquad/releases/download/";
        public const string ZipName = "RiftSquad_Game.zip";

        [System.Serializable] class GhAsset { public string name, browser_download_url; public long size; }
        [System.Serializable] class GhRelease { public string tag_name, name, body, html_url; public GhAsset[] assets; }
        GhRelease newRelease; bool updateDismissed; GUIStyle sWrap;

        // 更新状态
        enum Upd { Idle, Downloading, Verifying, Extracting, Installing, Failed }
        Upd upd = Upd.Idle; float updProgress; string updMsg = "";
        // 测试用：-riftupdapi http://127.0.0.1:端口/latest.json（只接受本机地址）、-riftupdauto 自动点「立即更新」、
        // -riftupdreport 文件 记录过程、-riftupdated 文件 更新完重启后写入版本号并退出
        static string updApi = ReleaseApi; static bool updLocal, updAuto; static string updReport;

        IEnumerator CheckUpdate()
        {
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "-riftupdtest")
                {
                    // 开发用：假装有新版本，截一张弹窗图后退出
                    newRelease = new GhRelease { tag_name = "v9.9.9", body = "· 测试用更新说明第一行\n· 第二行：新地图、新怪物\n· 第三行：修复若干问题" };
                    yield return new WaitForSecondsRealtime(4); ScreenCapture.CaptureScreenshot(args[i + 1]);
                    yield return new WaitForSecondsRealtime(1); Application.Quit(); yield break;
                }
                if (args[i] == "-riftupdated")
                {
                    // 更新脚本重启游戏后（测试模式）：记下现在的版本和存档里的金币，然后退出
                    try { Save.Load(); File.WriteAllText(args[i + 1], "updated v" + Version + " coins=" + Save.D.coins + " exe=" + Application.dataPath); } catch { }
                    yield return new WaitForSecondsRealtime(0.5f); Application.Quit(); yield break;
                }
                if (args[i] == "-riftupdapi" && args[i + 1].StartsWith("http://127.0.0.1:")) { updApi = args[i + 1]; updLocal = true; }
                if (args[i] == "-riftupdreport") updReport = args[i + 1];
            }
            foreach (var a in args) if (a == "-riftupdauto") updAuto = true;
            if (!updLocal) foreach (var a in args) if (a.StartsWith("-rift")) yield break;   // 自动测试不联网
            using (var req = UnityWebRequest.Get(updApi))
            {
                req.SetRequestHeader("User-Agent", "RiftSquad-Updater");
                req.SetRequestHeader("Accept", "application/vnd.github+json");
                req.timeout = 5;
                yield return req.SendWebRequest();
                if (req.result != UnityWebRequest.Result.Success) { UpdLog("check failed: " + req.error); if (updAuto) Application.Quit(); yield break; }
                GhRelease r = null;
                try { r = JsonUtility.FromJson<GhRelease>(req.downloadHandler.text); } catch { }
                if (r != null && !string.IsNullOrEmpty(r.tag_name) && NewerThan(r.tag_name, Version)) newRelease = r;
            }
            UpdLog(newRelease != null ? "found " + newRelease.tag_name : "no update");
            if (newRelease != null && updAuto) StartCoroutine(DoUpdate());
        }

        static void UpdLog(string s)
        {
            if (string.IsNullOrEmpty(updReport)) return;
            try { File.AppendAllText(updReport, System.DateTime.Now.ToString("HH:mm:ss") + " " + s + "\n"); } catch { }
        }

        // 只接受本仓库 Release 的下载地址（测试模式下另外接受本机地址）
        public static bool UpdateUrlOk(string u, bool localTest)
        {
            if (string.IsNullOrEmpty(u) || u.Contains("..") || u.Contains("@")) return false;
            if (u.StartsWith(AssetPrefix)) return true;
            return localTest && u.StartsWith("http://127.0.0.1:");
        }
        // .sha256 文件内容（"哈希  文件名" 或只有哈希）里取出 64 位十六进制
        public static string ParseSha(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            var m = System.Text.RegularExpressions.Regex.Match(text, "[0-9a-fA-F]{64}");
            return m.Success ? m.Value.ToLowerInvariant() : null;
        }
        public static string FileSha256(string path)
        {
            using (var s = File.OpenRead(path)) using (var h = System.Security.Cryptography.SHA256.Create())
                return System.BitConverter.ToString(h.ComputeHash(s)).Replace("-", "").ToLowerInvariant();
        }
        static string Asset(GhRelease r, string name)
        {
            if (r == null || r.assets == null) return null;
            foreach (var a in r.assets) if (a != null && a.name == name) return a.browser_download_url;
            return null;
        }
        public static bool DirWritable(string dir)
        {
            try { var f = Path.Combine(dir, "riftsquad_write_test.tmp"); File.WriteAllText(f, "x"); File.Delete(f); return true; }
            catch { return false; }
        }

        void UpdFail(string msg)
        {
            upd = Upd.Failed; updMsg = msg; UpdLog("FAIL " + msg);
            try { var tmp = Path.Combine(Path.GetTempPath(), "RiftSquadUpdate"); if (Directory.Exists(tmp)) Directory.Delete(tmp, true); } catch { }   // 失败不留下半截的更新包
        }

        IEnumerator DoUpdate()
        {
            updMsg = ""; updProgress = 0;
            if (Application.platform != RuntimePlatform.WindowsPlayer) { UpdFail("只有 Windows 版支持游戏内更新，请打开下载页手动下载。"); yield break; }
            string install = Directory.GetParent(Application.dataPath).FullName;
            if (!DirWritable(install)) { UpdFail("游戏所在的文件夹不能写入（比如放在 Program Files 里），请点「打开下载页」手动下载，解压到别的文件夹。"); if (updAuto) Application.Quit(); yield break; }
            string zipUrl = Asset(newRelease, ZipName), shaUrl = Asset(newRelease, ZipName + ".sha256");
            if (!UpdateUrlOk(zipUrl, updLocal) || !UpdateUrlOk(shaUrl, updLocal)) { UpdFail("这个版本没有可用的更新包或校验文件，请打开下载页手动下载。"); if (updAuto) Application.Quit(); yield break; }
            string tmp = Path.Combine(Path.GetTempPath(), "RiftSquadUpdate");
            try { if (Directory.Exists(tmp)) Directory.Delete(tmp, true); Directory.CreateDirectory(tmp); } catch (System.Exception e) { UpdFail("临时文件夹创建失败：" + e.Message); yield break; }
            string zip = Path.Combine(tmp, ZipName), stage = Path.Combine(tmp, "new");

            // 1. 校验文件
            string want;
            using (var req = UnityWebRequest.Get(shaUrl))
            {
                req.SetRequestHeader("User-Agent", "RiftSquad-Updater"); req.timeout = 20;
                yield return req.SendWebRequest();
                if (req.result != UnityWebRequest.Result.Success) { UpdFail("下载失败（网络）：" + req.error); if (updAuto) Application.Quit(); yield break; }
                want = ParseSha(req.downloadHandler.text);
            }
            if (want == null) { UpdFail("校验文件格式不对，已取消更新。"); if (updAuto) Application.Quit(); yield break; }

            // 2. 更新包
            upd = Upd.Downloading; UpdLog("downloading " + zipUrl);
            using (var req = new UnityWebRequest(zipUrl, UnityWebRequest.kHttpVerbGET))
            {
                req.downloadHandler = new DownloadHandlerFile(zip) { removeFileOnAbort = true };
                req.SetRequestHeader("User-Agent", "RiftSquad-Updater");
                var op = req.SendWebRequest();
                while (!op.isDone) { updProgress = req.downloadProgress; yield return null; }
                if (req.result != UnityWebRequest.Result.Success) { UpdFail("下载失败（网络）：" + req.error); if (updAuto) Application.Quit(); yield break; }
            }
            updProgress = 1;

            // 3. 校验 SHA256（不一致就删掉，不安装）
            upd = Upd.Verifying;
            var tHash = System.Threading.Tasks.Task.Run(() => FileSha256(zip));
            while (!tHash.IsCompleted) yield return null;
            string got = tHash.IsFaulted ? "" : tHash.Result;
            UpdLog("sha want " + want + " got " + got);
            if (got != want) { try { File.Delete(zip); } catch { } UpdFail("更新包校验不通过（文件损坏或被改动），已删除，没有安装。"); if (updAuto) Application.Quit(); yield break; }

            // 4. 解压到暂存目录，里面必须有 RiftSquad.exe
            upd = Upd.Extracting;
            var tEx = System.Threading.Tasks.Task.Run(() => System.IO.Compression.ZipFile.ExtractToDirectory(zip, stage));
            while (!tEx.IsCompleted) yield return null;
            if (tEx.IsFaulted || !File.Exists(Path.Combine(stage, "RiftSquad.exe")) || !Directory.Exists(Path.Combine(stage, "RiftSquad_Data")))
            { UpdFail("更新包内容不对（找不到 RiftSquad.exe），已取消更新。"); if (updAuto) Application.Quit(); yield break; }

            // 5. 写更新脚本，启动后退出游戏
            upd = Upd.Installing;
            string relaunch = "";
            if (!string.IsNullOrEmpty(updReport)) relaunch = "-riftupdated \"" + updReport + ".done\"";
            string script = Path.Combine(Path.GetTempPath(), "RiftSquadUpdate.ps1");
            try
            {
                File.WriteAllText(script, UpdateScript(System.Diagnostics.Process.GetCurrentProcess().Id, stage, install, Path.Combine(tmp, "..", "RiftSquadUpdate.log"), relaunch, tmp), new System.Text.UTF8Encoding(true));
                var psi = new System.Diagnostics.ProcessStartInfo("powershell.exe", "-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"" + script + "\"") { UseShellExecute = false, CreateNoWindow = true };
                System.Diagnostics.Process.Start(psi);
            }
            catch (System.Exception e) { UpdFail("启动更新程序失败：" + e.Message); if (updAuto) Application.Quit(); yield break; }
            UpdLog("installer started, quitting");
            yield return new WaitForSecondsRealtime(0.6f);
            Application.Quit();
        }

        static string Q(string s) { return "'" + s.Replace("'", "''") + "'"; }
        // 等游戏退出 → 整个目录备份到 <目录>_backup → 覆盖新文件 → 失败就从备份还原 → 重新打开游戏 → 清理
        public static string UpdateScript(int pid, string stage, string install, string log, string relaunchArgs, string tmp)
        {
            string bak = install.TrimEnd('\\', '/') + "_backup";
            return
"$ErrorActionPreference = 'Continue'\r\n" +
"$log = " + Q(log) + "; $src = " + Q(stage) + "; $dst = " + Q(install) + "; $bak = " + Q(bak) + "; $tmp = " + Q(tmp) + "\r\n" +
"function L($m) { Add-Content -LiteralPath $log -Value ((Get-Date -Format 'HH:mm:ss') + ' ' + $m) -Encoding UTF8 }\r\n" +
"L 'update start'\r\n" +
"for ($i = 0; $i -lt 300 -and (Get-Process -Id " + pid + " -ErrorAction SilentlyContinue); $i++) { Start-Sleep -Milliseconds 200 }\r\n" +
"Start-Sleep -Milliseconds 500\r\n" +
"$ok = $true\r\n" +
"if (Test-Path -LiteralPath $bak) { Remove-Item -LiteralPath $bak -Recurse -Force -ErrorAction SilentlyContinue }\r\n" +
"robocopy $dst $bak /E /R:2 /W:1 /NFL /NDL /NJH /NJS /NP | Out-Null\r\n" +
"if ($LASTEXITCODE -ge 8) { L ('backup failed ' + $LASTEXITCODE); $ok = $false }\r\n" +
"if ($ok) {\r\n" +
"  robocopy $src $dst /E /R:5 /W:1 /NFL /NDL /NJH /NJS /NP | Out-Null\r\n" +
"  if ($LASTEXITCODE -ge 8) { L ('copy failed ' + $LASTEXITCODE + ', restoring'); robocopy $bak $dst /MIR /R:5 /W:1 /NFL /NDL /NJH /NJS /NP | Out-Null; $ok = $false }\r\n" +
"}\r\n" +
"L ('result ' + $ok)\r\n" +
"$exe = Join-Path $dst 'RiftSquad.exe'\r\n" +
(string.IsNullOrEmpty(relaunchArgs) ? "Start-Process -FilePath $exe -WorkingDirectory $dst\r\n" : "Start-Process -FilePath $exe -WorkingDirectory $dst -ArgumentList " + Q(relaunchArgs) + "\r\n") +
"if ($ok) { Remove-Item -LiteralPath $bak -Recurse -Force -ErrorAction SilentlyContinue }\r\n" +
"Remove-Item -LiteralPath $tmp -Recurse -Force -ErrorAction SilentlyContinue\r\n" +
"L 'done'\r\n";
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
            if (sWrap == null) sWrap = new GUIStyle(sSmall) { wordWrap = true, richText = false };
            if (upd == Upd.Idle || upd == Upd.Failed)
            {
                string body = upd == Upd.Failed ? updMsg : (newRelease.body ?? "").Replace("\r", "");
                if (body.Length > 420) body = body.Substring(0, 420) + "…";
                GUI.Label(new Rect(x, y, w, 190), body, sWrap); y = r.yMax - 66;
                float bw = (w - 28) / 3;
                bool canAuto = upd == Upd.Idle && Application.platform == RuntimePlatform.WindowsPlayer;
                if (canAuto && Btn(new Rect(x, y, bw, 46), "立即更新", true, true)) StartCoroutine(DoUpdate());
                if (Btn(new Rect(x + (bw + 14) * (canAuto ? 1 : 0), y, bw, 46), "打开下载页"))
                { Application.OpenURL(string.IsNullOrEmpty(newRelease.html_url) || !newRelease.html_url.StartsWith("https://github.com/dvvvvd003008/RiftSquad/") ? ReleasePage : newRelease.html_url); updateDismissed = true; }
                if (Btn(new Rect(x + (bw + 14) * (canAuto ? 2 : 1), y, bw, 46), upd == Upd.Failed ? "关闭" : "稍后")) { updateDismissed = true; upd = Upd.Idle; }
            }
            else
            {
                string st = upd == Upd.Downloading ? "正在下载 " + (updProgress * 100).ToString("0") + "%" : upd == Upd.Verifying ? "正在校验文件…" : upd == Upd.Extracting ? "正在解压…" : "正在安装，游戏马上会自动关闭并重新打开…";
                Label(new Rect(x, y + 40, w, 26), st, sText);
                var bar = new Rect(x, y + 80, w, 16); Fill(bar, new Color(1, 1, 1, 0.1f));
                Fill(new Rect(bar.x, bar.y, bar.width * Mathf.Clamp01(upd == Upd.Downloading ? updProgress : 1), bar.height), GameData.Hex(0x3dffb0));
                Label(new Rect(x, y + 110, w, 40), "存档和设置不在游戏文件夹里，更新不会影响。", sSmall, GameData.Hex(0x8890a4));
            }
        }
    }
}
