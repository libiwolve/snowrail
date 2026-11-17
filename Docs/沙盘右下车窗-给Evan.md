# 沙盘右下车窗：接 Evan 的相机

在 `SandboxMap` 找到挂着 `SandboxSceneEntry` 的「沙盘正式入口」，把**已经由你控制的 Camera**拖到 `Window Camera`。留空时显示默认的轨旁视角。资源缓存不需要重新生成。

- 你的 `CameraModeSwitcher.targetCamera` 要指向同一台副相机；如果已经设置好，只拖一次即可。不要留空让它回退到 `Camera.main`，那会和沙盘抢主镜头。`CameraTarget` 是人物的眼睛锚点，不是要拖进窗口的 Camera。
- 如果相机是在 Play 后才生成的，生成后调用 `entry.SetWindowCamera(camera)`。换摄像机时再调用一次；`entry.SetWindowCamera(null)` 或销毁当前外部相机会恢复默认车窗。当前支持场景中已激活物体上的常规屏幕输出相机。
- 沙盘接管右下角输出矩形、绘制顺序、显示器和监听器交接，暂时排除沙盘桌面层 30。外部相机保有位置、朝向、投影、FOV、近远裁面、背景及自身控制器；不会被占位车窗的景深和天空效果覆盖。不要同时用这台相机给另一块 RenderTexture 持续供图，绑定期间它输出到屏幕。
- 地区景物、世界灯光和天气来自同一个沙盘。角色行走、人物/车外模式、眼点与输入仍由列车组实现。窗口不创建玩家，也不切换 Core 场景。

核对来源：[标题为「123」的 PR #64](https://github.com/libiwolve/snowrail/pull/64) 是 `main → evan_train` 的同步；实际阅读并验证的是 [evan_train 的相机驱动（8809d90）](https://github.com/libiwolve/snowrail/blob/8809d90a6113aa87616e34b433075fd6b827f19c/Project/snowrail/Assets/Scripts/Camera/CameraModeSwitcher.cs)。在原 SandboxMap Play 中，用该版驱动和临时眼点验证了人物跟随、车外切换、主图独立缩放、运行中换回和相机销毁回退，没有移植组员脚本或验证整套车内行走。
