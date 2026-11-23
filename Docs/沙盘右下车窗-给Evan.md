> 2026-11-19 更新：PR #70 的真实玩家相机现已调用 `SetWindowCamera(camera, true)` 接入天空/天气，点击小窗交换主次；输入通过 `CabinFocusChanged` 交接。车内按住右键转头、松开操作 UI。`SandboxWindowEnvironment` 提供最多 16 个独立室内避雪范围；默认按五节 Body 与四段过道量测。天空接管远裁面和背景，解绑时恢复；位姿、FOV、近裁面继续由玩家控制。[当前接线和试玩说明](列车与沙盘整合-2026-11-19.md)。下文是旧接口演进记录。

# 沙盘右下车窗：接 Evan 的相机

在 `SandboxMap` 找到挂着 `SandboxSceneEntry` 的「沙盘正式入口」，把**已经由你控制的 Camera**拖到 `Window Camera`。留空时按 `Resources/Sandbox/Cabin.asset` 接入 Evan 车厢近景；关闭该资产的 enabledCabin 后才恢复轨旁占位视角。资源缓存不需要重新生成。

- 你的 `CameraModeSwitcher.targetCamera` 要指向同一台副相机；如果已经设置好，只拖一次即可。不要留空让它回退到 `Camera.main`，那会和沙盘抢主镜头。`CameraTarget` 是人物的眼睛锚点，不是要拖进窗口的 Camera。
- 如果相机是在 Play 后才生成的，生成后调用 `entry.SetWindowCamera(camera)`。换摄像机时再调用一次；`entry.SetWindowCamera(null)` 或销毁当前外部相机会恢复默认车窗。当前支持场景中已激活物体上的常规屏幕输出相机。
- 沙盘接管右下角输出矩形、绘制顺序、显示器和监听器交接，暂时排除沙盘桌面层 30。外部相机保有位置、朝向、投影、FOV、近远裁面、背景及自身控制器；不会被占位车窗的景深和天空效果覆盖。不要同时用这台相机给另一块 RenderTexture 持续供图，绑定期间它输出到屏幕。
- 地区景物、世界灯光和天气来自同一个沙盘。角色行走、人物/车外模式、眼点与输入仍由列车组实现。窗口不创建玩家，也不切换 Core 场景。

核对来源：[标题为「123」的 PR #64](https://github.com/libiwolve/snowrail/pull/64) 是 `main → evan_train` 的同步；实际阅读并验证的是 [evan_train 的相机驱动（8809d90）](https://github.com/libiwolve/snowrail/blob/8809d90a6113aa87616e34b433075fd6b827f19c/Project/snowrail/Assets/Scripts/Camera/CameraModeSwitcher.cs)。在原 SandboxMap Play 中，用该版驱动和临时眼点验证了人物跟随、车外切换、主图独立缩放、运行中换回和相机销毁回退，以上为此前接口验证记录。本轮接入见下节；整套车内行走仍未验证。


## 2026-11-18：车厢近景接入现况

用户要求以 Evan 的方案和 intro 近景为共同基准。本轮从 `origin/evan_train` 的 `86ce1845860fbf3ab29ab5aecc844f7521372135` 导入原版 `CameraModeSwitcher.cs`、`CameraRigConfig.cs` 与 `Resources/CameraRigConfig.asset`，三份均与远端字节一致。来源仍是上面的标题「123」的 PR #64 所在分支，不存在本轮新发的 PR。

`SandboxCabinView` 只做适配：沿用原 `TrainConvoy` 与车厢根节点，头节视觉换为 Evan `[列车].prefab` 中 Car_0 的内饰派生体 `Art/SandboxCabin/EvanCabin.prefab`；其余车厢仍是原外观。派生体剥离运动、玩家生成、相机和交互脚本，避免重复启动系统。原 intro、原玻璃材质没有为这次调色改写；减轻窗霜使用独立 `WindowFrost.mat`。

相机目标使用派生体内 `CameraTarget`，由 Evan 原驱动人物模式跟随；`SetExterior(bool)` 可切换原驱动的车外模式。当前是固定窗边眼点，未宣称人物行走、车内交互、点击主副画面互换已经完成。沙盘自己的 Tab 快捷键保持原用途。未来接真实玩家眼点或替换外部相机时，仍走 `entry.SetWindowCamera(camera)`。

天气从同一个 GameState 读取：两镜头采用相同雪片、风速/行驶相对运动、雪层空气衰减和世界坐标云场，各自只渲染固定预算的局部粒子体积。不是同一批粒子逐个在两镜头间复用。内置车厢相机自动接天气；用户另外提供的相机保留自己的镜头、天空及裁面控制，沙盘仍共享环境灯光和局部雪。若要完全沿用车厢天气的后处理，可复用 `SandboxWeatherView`，由相机所有方决定生命周期。

配置入口：`Resources/Sandbox/Cabin.asset` 调派生预制体、缩放、眼点、室内无雪范围；`Resources/Sandbox/Atmosphere.asset` 调雪和云。此轮本地验证与实际图见 [近景统一风雪](沙盘近景统一风雪-2026-11-18.md)。本轮没有自动推送。


### 编辑态预览同步

11月18日第二十九轮：SandboxCabinView 抽出共用的视觉/眼点创建，编辑态不挂 CameraModeSwitcher、不启动输入或Core。Play仍使用Evan原驱动；外部相机替换槽保持。Scene预览复用同一Atmosphere，提供时刻和天气选择，关闭时恢复环境。详见 [预览说明](沙盘编辑态预览-2026-11-18.md)。
