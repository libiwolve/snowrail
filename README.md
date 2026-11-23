# Snowrail

核冬天里的列车远征。当前演示从 Intro 开场进入工业区逐格探险，经独立站台登车，沿沙盘铁路抵达湖畔，再返回列车。

## 从这里开始

- Unity 原工程：[`Project/snowrail`](Project/snowrail)，版本 **2022.3.62f3c1**。
- 当前试玩与接线：[`Docs/两站演示-集成入口.md`](Docs/两站演示-集成入口.md)。
- 文档导航：[`Docs/README.md`](Docs/README.md)。
- 本地恢复与远端差异：[`Docs/GitHub与目录整理-2026-11-23.md`](Docs/GitHub与目录整理-2026-11-23.md)。

## 目录职责

| 目录 | 用途 |
| --- | --- |
| `Project/snowrail/Assets` | 游戏代码、场景、源配置及模型。当前地区美术配置集中在 `Art/Regions`；地区代码在 `Scripts/Map/Regions`，探险代码在 `Scripts/Exploration`。 |
| `Docs` | 设计决策、协作契约、测试证据及历史记录。保留历史，通过导航区分当前事实。 |
| `美术` | 制作过程输出、试验截图与旧交付记录；不是Unity主工程。尚未完成归档瘦身，不能当作当前源资源入口。 |
| `Tools` | 仓库辅助工具。 |
| `tmp` | 忽略上传的验证脚本、原件、日志和审查证据。 |

`Assets/Art/Regions` 原名 `RegionAtlasV02`，本轮仅移动目录并保持所有GUID；类型名 `RegionAtlas*` 和本地缓存目录保持兼容，不代表有第二套现行地区系统。`RegionExpeditionV02` 是历史双地区样段，不能作为新工作的默认入口。

现用本地生成内容包括 `Assets/LocalSandboxDemo`、`Resources/SandboxGenerated` 和 `Resources/SandboxLocalContent`。它们不上传，但本机运行/生成可能需要；请勿按“未跟踪”或“旧版本”批量删除。

最新远端快照在草稿 [PR #85](https://github.com/libiwolve/snowrail/pull/85)。当前main已合入#83/#84，仍须与本地两站成果整合；本地目录整理尚未提交，不能认为PR已经包含这些移动。
