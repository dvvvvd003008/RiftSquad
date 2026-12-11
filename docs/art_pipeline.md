# 角色模型管线（以凯恩为例）

两套来源，各管各的：

| 用途 | 原始文件（Art/Kane/src，只读） | 脚本 | 输出（Unity 自动读） |
|---|---|---|---|
| 展示：选择界面 / 商店预览 | 凯恩新模型.glb（举枪姿势，带 PBR 贴图，272 万面） | Tools/bake_lods.py | Assets/RiftSquad/Resources/Kane/Show/LOD0..3 |
| 游戏：第三人称、队友、PVP | 凯恩1.glb（T-pose 整体）+ 凯恩2.glb（同一个 T-pose 拆成 7 块） | Tools/bake_game.py | Assets/RiftSquad/Resources/Kane/Game/LOD0..3 + rig_game.json |

- 原始文件只放在这台电脑上（太大，.gitignore 里排除了 Art/*/src/），**请另外备份一份**；以后想放进 git 需要开 Git LFS。
- Art/Kane/manifest.json 记着每个原始文件的字节数和 SHA256，两个脚本开跑前都会核对，对不上就停，不会覆盖任何东西。
- 每一级 LOD 都直接从原始高模减面，不从上一级再减。

## 升级精度 / 换新模型
1. 把新的高模放进 Art/Kane/src（文件名可以换），更新 manifest.json 里的文件名、字节数、SHA256（PowerShell：Get-FileHash 文件 -Algorithm SHA256）。
2. 改 Art/Kane/lods.json：面数（bodyTris / gunTris / tris）和贴图尺寸（tex）。比如 LOD0 改成 100000 面、4096 贴图。
3. 运行（需要 Python 3 + trimesh、xatlas、fast-simplification、scipy、pillow、numpy）：
   - python Tools/bake_lods.py Art/Kane     （展示模型，约 1 分钟）
   - python Tools/bake_game.py Art/Kane     （游戏模型，约 2 分钟）
4. 打开 Unity / 重新打包即可：贴图导入设置由 Scripts/Editor/CharTexImport.cs 自动设好（法线贴图、线性金属光滑度、mipmap），网格和蒙皮权重在游戏运行时按 rig_game.json 计算，动画代码不用改。
5. QA（游戏启动自检）会检查：4 级 LOD 共用同一套骨骼、每级高度一致、头 / 身体命中框位置在合理范围内。

## rig.json（Art/Kane/rig.json）
- gun：展示模型里巨型左轮的范围（模型空间盒子），烘焙时拆成单独的网格。游戏里凯恩拿的左轮就是它，按握把缩到和原来那把枪一样长。
- game.parts：凯恩2 的 7 块分别是什么部位、用哪种材质；rules 按高度 / 内外侧再细分（腰带、靴子、风衣内衬等）。
- game.palette：每种材质的颜色、金属度、光滑度（颜色取自展示模型的贴图）。
- game.coat：风衣下摆的弹簧骨（4 条链 × 3 段，刚度 / 阻尼 / 和腿的碰撞半径）。
- game.jointOverride：关节位置是脚本从 T-pose 自动测的，哪个不准就在这里写死覆盖。

## 运行时（Scripts/CharHD.cs）
- 骨骼挂在原来 PlayerView 的枢轴上（身体 / 腿 / 头 / 瞄准），所以走、跑、蹲、俯仰、挥刀这些程序动画原样生效；蹲下时膝盖会弯。
- 蒙皮权重按部位约束：手臂只跟手臂骨，头帽只跟头，风衣上半（含袖子）跟躯干和手臂，风衣下摆跟弹簧骨链。
- 手臂是两段 IK，去握当前武器的握把和护木（PVP 换枪时跟着换）。
- 命中框（头球 / 躯干盒 / 两条腿）挂在枢轴上，和网格、LOD 无关。
- LODGroup 按屏幕占比切换，切换时屏幕抖动淡入淡出（RiftCharPBR 着色器），远处 LOD2/3 风衣降频模拟、不投影子。
- 材质参数所有 LOD 共用：_Boost 提亮（暗图也看得清）、_Rim 轮廓补光；PVP 红色描边和角色补光同样生效。
- 设置 Models.HDKane = false 就回到原来的程序化凯恩。

## 给其他角色套用
1. 准备展示模型（带贴图）和 T-pose 模型（最好再给一份按部位拆开的版本）放进 Art/<角色>/src，写 manifest.json。
2. 复制 Art/Kane 的 lods.json、rig.json 改文件名、部位表、配色、输出目录（Resources/<角色>/...）。
3. 跑两个脚本。
4. CharHD.cs 里目前只认凯恩（HDAvailable 判断 cid）：把资源路径做成按角色查表，再在 HDAvailable 里加上这个角色。
## 第三人称凯恩骨架动作（v1.3.1，Tools/bake_kane_rig.py）

- 输入：带骨架的凯恩 GLB（60 根骨、20 个动作）+ 已有的高模 `Resources/Kane/Game/LOD0-3/body.bytes`。
- 对齐：用两边的关节点做相似变换拟合（只允许绕竖轴转），误差约 3.6 cm。
- 权重：高模每个顶点找 GLB 最近 6 个顶点，按距离反比混合，留最大的 4 根骨。
- 动作：30 帧/秒采样成本地四元数 + 胯部位置；去掉胯部水平位移（根运动）。
- 输出 `Resources/Kane/Rig/`：skel.json、LOD{n}_skin.bytes（RSK1）、anim.bytes（RSA2）。
- 运行时 `KaneRig.cs` 的 KaneAnimRig：按速度混合走/跑/冲刺、后退、蹲走、跳、受击、死亡；上半身对准星；两骨 IK 握枪/托护木；手指弯曲；刀和双刀跟着手。
- 没用 Unity Mecanim：不需要编辑器导入，效果相同，也方便命令行构建。
- 没做：外套/围巾弹簧骨（外套跟着动作骨走）；展示用的 272 万面模型没有权重，所以没有胜利动作。
