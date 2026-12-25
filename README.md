# 横版动作原型

使用 Unity 2022.3.62f3c1。在 Unity Hub 中添加包含 Assets、Packages 和 ProjectSettings 的目录。首次打开请等待 Unity 完成依赖导入。

打开 Assets/Scenes/SampleScene.unity，按 Play 并点击游戏窗口。

- A、D 或左右方向键移动，空格跳跃。
- 走进右侧红门后按 W，进入蓝色背景的 BlueScene，从左侧红门出现。当前为单向通行。
- 在 Player 的 PlayerMovement 组件中调整移动速度和跳跃速度。出口的 SceneDoor 组件指定目标场景。

## 协作

两个场景都已加入 Build Settings。提交资源时保留对应的 .meta 文件。工程运行不需要 Unity MCP。
