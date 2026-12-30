# 月夜长廊 · 独立测试工程

用 Unity Hub 添加本目录，编辑器版本为 2022.3.62f3c1。首次导入后双击 Assets/NightGallery/NightGallery.unity，点击 Play。此场景是唯一构建场景。无需合并旧工程或安装补丁。

A / D 移动，J 普攻，K 跳跃，L 闪避。R 循环切换棱镜、弓、锤，数字 1 / 2 / 3 直接选择。U 是棱镜形态的地面技能「感官着地」，需要已损失生命。基本按键配置见 Assets/StreamingAssets/controls.ini。

## 验收

- 在台阶上测试跳跃和空中闪避。靠近假人测试棱镜三段、弓五段和锤三段。锤第三段为撑杆起跳下砸，资源名 HammerA2 沿用脚本命名。
- 跑动中按 R 完成一轮切换，检查弓箭离弦、重锤砸地和闪避结束的声音与特效。
- 棱镜形态停止攻击，观察伴行。空中普攻未加入。

## 目录

NightGallery 存放场景、美术、共享材质、假人贴图和演出反馈。MoonTrial 仅保留运行脚本。PrismFollow、PrismCombat 和 SensoryGrounding 由脚本按路径加载，请保留目录名及 .meta。旧角色、旧场景和旧动画控制器已移除。首次打开会自动生成 Library 缓存。
