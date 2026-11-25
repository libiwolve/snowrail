# Snowrail

Unity 工程位于 `Project/snowrail`，使用工程记录的 Unity 2022.3.62f3c1。首次拉取先安装 Git LFS 并执行 `git lfs pull`。

## 试玩

- 完整开场：**Snowrail → 试玩 → 从开场开始**。
- 首站预览：**Snowrail → 探险 → 打开工业区起点**。
- 湖畔预览：**Snowrail → 探险 → 打开湖畔第一站**。
- 沙盘入口：`Assets/Scenes/SandboxMap.unity`。

首次缺少地图时由共享 Atlas 和配方生成本机内容；已生成内容会保留。需要重生成时先退出 Play，再使用 **Snowrail → 沙盘 → 两站演示 → 重新生成本机内容**。不要上传 Local 缓存，不要手改世界编号或删除校验。

## 协作

规则见根目录 `AGENTS.md`。卡牌配置、贴图、材质和预制体分别使用现有公共目录，登记到 `Assets/Resources/EventData/CardCatalog.asset`。

[地图与探险数据契约](Docs/沙盘与探险PCG数据契约-v1.md) · [文档保留范围](Docs/README.md)
