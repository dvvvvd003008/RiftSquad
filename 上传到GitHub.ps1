# 把裂隙小队上传到 GitHub（公开仓库 RiftSquad）并发布 v1.0
# 用法：右键本文件 →「使用 PowerShell 运行」，或在 PowerShell 里运行：
#   powershell -ExecutionPolicy Bypass -File "C:\Users\chouc\Documents\RiftSquadUnity\上传到GitHub.ps1"
$ErrorActionPreference = 'Stop'
trap { Write-Host ('出错：' + $_) -ForegroundColor Red; Read-Host '按回车关闭'; exit 1 }
Set-Location $PSScriptRoot
$gh = "$env:LOCALAPPDATA\Microsoft\WinGet\Packages\GitHub.cli_Microsoft.Winget.Source_8wekyb3d8bbwe\bin\gh.exe"

# 1. 本地提交（源码已经暂存好；组织名已在上传版本中清空）
git commit -q -m "裂隙小队 v1.0：肉鸽合作 + PVP 对战 + 房间码联机" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"; if ($LASTEXITCODE) { throw "git commit 失败" }

# 2. 创建公开仓库并推送
& $gh repo create RiftSquad --public --source . --remote origin --push --description "裂隙小队：第一人称肉鸽合作 + PVP 射击小游戏（Unity）"; if ($LASTEXITCODE) { throw "创建仓库/推送失败" }

# 3. 发布 v1.0，附上游戏压缩包
& $gh release create v1.0 "C:\Users\chouc\Documents\RiftSquad_Game.zip" --title "裂隙小队 v1.0" --notes "下载下面的 RiftSquad_Game.zip，解压后双击 RiftSquad.exe。联机：房主创建房间后把房间码发给朋友，朋友在主菜单输入房间码点「房间码加入」。Windows 提示「已保护你的电脑」时点「更多信息 → 仍要运行」。"; if ($LASTEXITCODE) { throw "发布 Release 失败" }

Write-Host ""
Write-Host "完成！把下面的链接发给朋友：" -ForegroundColor Green
& $gh release view v1.0 --json url --jq .url


Read-Host '按回车关闭'
