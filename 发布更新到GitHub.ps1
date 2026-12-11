# 裂隙小队 · 发布新版本到 GitHub（提交代码 + 推送 + 发布 Release 并上传游戏压缩包）
# 每次发新版：
#   1) 改 Assets\RiftSquad\Scripts\Updater.cs 里的 Version 版本号，重新打包出 C:\Users\chouc\Documents\RiftSquad_Game.zip
#   2) 改本目录的 更新说明.txt（这一版的更新要点）
#   3) 右键本文件 -> 使用 PowerShell 运行
#      或：powershell -ExecutionPolicy Bypass -File "C:\Users\chouc\Documents\RiftSquadUnity\发布更新到GitHub.ps1"
# 已经装了 v1.4.0 及以后版本的玩家，打开游戏会弹窗，可以点「立即更新」在游戏里直接更新。
# 参数 -Yes：跳过「确认发布？」和最后的「按回车关闭」（给自动化用）
# 注意：不能用 Stop，否则 gh / git 往错误输出里写的普通提示也会被当成出错；每一步都用退出码判断
param([switch]$Yes)
$ErrorActionPreference = 'Continue'
function Pause-End { if (-not $Yes) { Read-Host '按回车关闭' | Out-Null } }
trap { Write-Host ('出错：' + $_) -ForegroundColor Red; Pause-End; exit 1 }
Set-Location $PSScriptRoot

$gh = "$env:LOCALAPPDATA\Microsoft\WinGet\Packages\GitHub.cli_Microsoft.Winget.Source_8wekyb3d8bbwe\bin\gh.exe"
if (-not (Test-Path $gh)) { $gh = (Get-Command gh -ErrorAction SilentlyContinue).Source }
if (-not $gh) { throw '找不到 gh（GitHub 命令行工具）' }

# 从代码里读版本号
$src = [IO.File]::ReadAllText("$PSScriptRoot\Assets\RiftSquad\Scripts\Updater.cs", [Text.Encoding]::UTF8)
$m = [regex]::Match($src, 'const string Version = "([0-9.]+)"')
if (-not $m.Success) { throw 'Updater.cs 里没找到 Version 版本号' }
$ver = $m.Groups[1].Value; $tag = "v$ver"

$zip = 'C:\Users\chouc\Documents\RiftSquad_Game.zip'
if (-not (Test-Path $zip)) { throw "找不到游戏压缩包 $zip" }
# 校验文件：游戏内更新会下载它核对压缩包，不一致就不安装。每次都按当前压缩包重新生成
$sha = "$zip.sha256"
$hash = (Get-FileHash $zip -Algorithm SHA256).Hash.ToLower()
[IO.File]::WriteAllText($sha, "$hash  RiftSquad_Game.zip`n")
$notesFile = "$PSScriptRoot\更新说明.txt"
if (-not (Test-Path $notesFile)) { throw '找不到 更新说明.txt' }

$existing = & $gh release list --limit 100 --json tagName --jq '.[].tagName'
if ($LASTEXITCODE) { throw '读取 GitHub 发布列表失败（请确认 gh 已登录：gh auth status）' }
if (@($existing) -contains $tag) {
  Write-Host "GitHub 上已经有 $tag 了，不用再发布。要发新版，请先把 Updater.cs 里的版本号改大，再重新打包。" -ForegroundColor Yellow
  & $gh release view $tag --json url --jq .url
  Pause-End; exit 0
}

Write-Host "准备发布 $tag" -ForegroundColor Cyan
Write-Host ("游戏压缩包：" + $zip + "  (" + [Math]::Round((Get-Item $zip).Length / 1MB, 1) + " MB, " + (Get-Item $zip).LastWriteTime + ")")
Write-Host '更新说明：'; Get-Content $notesFile -Encoding UTF8 | ForEach-Object { Write-Host ('  ' + $_) }
Write-Host "SHA256：$hash"
if (-not $Yes) {
  $ok = Read-Host '确认发布？输入 y 回车继续，其它键取消'
  if ($ok -ne 'y') { Write-Host '已取消'; Pause-End; exit 0 }
}

# 1. 提交所有改动（.gitignore 里排除的文件不会上传，例如 docs\ref 参考视频和截图）
git add -A; if ($LASTEXITCODE) { throw 'git add 失败' }
git diff --cached --quiet
if ($LASTEXITCODE) {
  git commit -q -m "裂隙小队 $tag" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"; if ($LASTEXITCODE) { throw 'git commit 失败' }
}

# 2. 推送到 main
# 已经推送过的话 git 会显示 Everything up-to-date，直接继续
git push origin main; if ($LASTEXITCODE) { throw 'git push 失败' }

# 3. 发布 Release，附上游戏压缩包和校验文件（文件名保持 RiftSquad_Game.zip / RiftSquad_Game.zip.sha256，游戏内更新按这两个名字找）
& $gh release create $tag $zip $sha --title "裂隙小队 $tag" --notes-file $notesFile --latest; if ($LASTEXITCODE) { throw '发布 Release 失败' }

Write-Host ''
Write-Host "完成！$tag 已发布。下载链接：" -ForegroundColor Green
& $gh release view $tag --json url --jq .url
Pause-End