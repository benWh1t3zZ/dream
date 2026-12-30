# 月夜长廊 · 独立测试工程

用 Unity Hub 添加本目录，编辑器版本为 2022.3.62f3c1。首次导入后双击 Assets/Scenes/NightGallery/NightGallery.unity，点击 Play。此场景是唯一构建场景。无需合并旧工程或安装补丁。

A / D 移动，J 普攻，K 跳跃，L 闪避。R 循环切换棱镜、弓、锤，数字 1 / 2 / 3 直接选择。U 是棱镜形态的地面技能「感官着地」，需要已损失生命。基本按键配置见 Assets/StreamingAssets/controls.ini。

## 验收

- 在台阶上测试跳跃和空中闪避。靠近假人测试棱镜三段、弓五段和锤三段。锤第三段为撑杆起跳下砸，资源名 HammerA2 沿用脚本命名。
- 跑动中按 R 完成一轮切换，检查弓箭离弦、重锤砸地和闪避结束的声音与特效。
- 棱镜形态停止攻击，观察伴行。空中普攻未加入。

## 本地目录

以下路径均位于 `Assets` 下。

| 内容 | 路径 |
| --- | --- |
| 唯一场景 | `Scenes/NightGallery/NightGallery.unity` |
| 玩家、战斗、镜头与靶子 | `Scripts/MoonTrial/` |
| 视差、音效与战斗反馈 | `Scripts/NightGallery/` |
| 按键逻辑和配置 | `Scripts/GameControls.cs`、`StreamingAssets/controls.ini` |
| 场景贴图、平台和靶子 | `NightGallery/Art/` |
| 渲染材质和 2D 物理材质 | `NightGallery/LevelAssets/` |
| 场景音效和特效帧 | `NightGallery/Resources/Gallery/` |
| 角色动作、武器和技能 | `PrismFollow/`、`PrismCombat/`、`SensoryGrounding/` |

首次打开项目时，Unity 会生成 Library 缓存。脚本按名称加载 Resources 内的资源，更改相对路径时也要修改加载代码。

本地目录以 dream 的 `f3fab2bf` 为基础。[路径对照表](Docs/AssetMoves.json) 记录仓库路径与本地路径。合并更新时先匹配完整文件名，再匹配最长目录前缀，并对配套的 .meta 应用相同移动。构建场景和默认模板场景都应指向本地场景路径。
