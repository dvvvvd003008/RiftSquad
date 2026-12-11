# v1.3.0 进度记录（2026-12-11 暂停，等电脑重启后继续）

任务（用户 04:00）：凯恩手模用到第一人称；凯恩拿手枪 / PVP 枪显示不出来；换弹弹出一堆弹壳；刀握持手腕反着。
补充（04:06）：朋友 PVP 里看凯恩是直立模型、只有脚动、枪不显示。

## 已完成（代码都已保存，未提交、未推送）
- 新模型存档：Art/Kane/src/凯恩骨架动作.glb（manifest.json 有 SHA256）
- Tools/bake_arms.py → Resources/Kane/Arms/（armR/armL.bytes、arms.json、3 张贴图）；上臂只保留离肘 12 cm
- Scripts/KaneArms.cs：凯恩第一人称蒙皮手（前臂 + 手 + 五指），Hands.cs / Guns.cs / Melee.cs / Chars.cs 接入
- 远端不拿枪根因：Game.cs 发状态时没带 slot → 已修。5 人联机复测：远端凯恩 slot2 手枪 gunOn=True、刀 slot1，RemoteKane BAD = 0
- 刀握持：Melee.cs GripDir / GripBack / ElbowOfs 按 MeleeAudit.GripSearch 结果重设；左手 pn 符号修正；双刀左手不再下垂
  - GripAudit：5 角色 × 9 刀全部 OK（50 行，含双刀左手），手腕弯曲 ≤35°
  - 长刀（太刀 / 激光剑）挥砍：WristLimit 在四元数空间限位（wristQuat，检视时不用）→ WristAudit bad = 0
- 弹壳：Fx.cs Shells 池 40→18，寿命 2.5→1.6 s，落地后 0.7 s 缩小消失
- 版本 1.3.0（Updater.cs + ProjectSettings），更新说明.txt 已写
- 回归：QA 498/0 PASS；WristAudit 0；GripAudit 全 OK；pvptest 9 个客户端 errors=0、ShellAudit BAD=0

## 未完成 / 下一步
1. ✓ 已打包 v1.3.0：Documents\RiftSquad_Game(.zip, 84.4 MB)；旧包在 RiftSquad_Game_old_20261210_2103；截图在 Screenshots_v130
2. 第三人称凯恩：现在能拿枪（手到握把 handErr=0），但手指是张开的（高模没有手指骨）。要握拳需要用新带骨架模型做第三人称（Mecanim，方案 B，工作量大）→ 询问用户
3. 文档：docs/research_knives.md（握持指标、根因）、docs/art_pipeline.md（bake_arms.py）
4. 对照图 docs/ref/round6/knife_grip_*.png（可选）
5. 汇报（中文）：各刀数值、根因（slot 没发 / 手腕折 90°+）、截图路径；不推送 GitHub，由用户运行 发布更新到GitHub.ps1

## 测试脚本（scratchpad，重启后可能被清掉）
C:\Users\chouc\AppData\Local\Temp\claude\s\949538365671\scratchpad：qa.ps1、lab.ps1、pvptest.ps1、pvpshot.ps1


## v1.3.1（2026-12-10 21:44 打包，未推 GitHub）
- 第三人称凯恩换成骨架动作（Tools/bake_kane_rig.py + Scripts/KaneRig.cs），见 docs/art_pipeline.md
- 刀待机和参考并排图：docs/ref/round6/knife_grip_*.png
- 包：Documents\RiftSquad_Game(.zip 85.7 MB)；旧包在 RiftSquad_Game_old_20261210_2144；截图 Screenshots_v131
- 待办：外套弹簧骨、胜利/展示动作（展示模型没权重）


## 进行中（2026-12-10 22:20 暂停，用户要重启）：第一人称持刀握法重做
用户反馈：持刀手像反握、手背朝屏幕（几乎每把刀）。原因：前臂几乎竖直、刀柄和前臂垂直，镜头看到拳头顶上的指背。
已改（未提交，未打包）：
- Melee.cs：HoldSpec(id)（指节方向 + 手背朝向 + tilt），AnatomicHr 新模式；刀在手里斜放 tilt 度（反手刀 165+tilt，爪子刀 tilt=绕刀柄滚转）；
  ElbowOfs 新值 (0.1,0.3,0.1)/爪子刀 (0.12,0.42,0.18)；IdleRp 新值（手往前 0.12）；oldHold 开关可回到旧握法。
- MeleeAudit.cs GripAudit：新增 foreUp<0.6、foreFwd>0.4、正握刀 bladeZ>-0.15；爪子刀放宽 backDot/thumbUp。
- Lab.cs：gripview 实验（读 scratchpad\grip_cands.txt：名字 刀号 角色 指节xyz 手背xyz 肘偏移xyz tilt [rp xyz]）。
下一步：编译 → wristaudit/gripaudit（上次斧 bladeZ、反手刀 tipOff、爪子刀 thumbUp 已调，待验证）→ knifeall 看挥刀帧
→ scratchpad\compare.py 重做 docs\ref\round6 对比图 → QA/pvptest → 重新打包 v1.3.1（旧包挪 _old_）→ 汇报。


## v1.3.2（2026-12-10 22:28 打包，未推 GitHub）：第一人称持刀握法重做完成
- 上一节「进行中」已做完：GripAudit 50 项全过（含 foreUp/foreFwd/bladeZ 新检查），WristAudit 0，KaneTP 0，QA 511/0，pvptest 0 报错。
- 检视时手腕幅度收到 55%（长刀 30%），GripAudit 打印 inspBend。
- 包：Documents\RiftSquad_Game(.zip 85.7 MB)；v1.3.1 包备份在 RiftSquad_Game_old_20261210_2228；截图 Screenshots_v132。
- 已知不足：爪子刀照 CS2 手掌朝下，但弯刃大部分被拳头挡住，只露刀尖；反手刀刀身朝下，画面里露得不多。
