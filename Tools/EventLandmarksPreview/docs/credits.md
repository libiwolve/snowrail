# 资产来源与复用记录

| 资源 | 来源 | 用途 | 许可／权利基础 | 处理 |
|---|---|---|---|---|
| RiverbendTown.fbx · `11_WAREHOUSE_rail_goods_depot` | 用户提供的 Snowrail 项目：`Assets/Art/RiverbendTown/Models/` | Depot 主体 | 用户项目内已有资产；未引入第三方下载 | 抽取原网格与 UV，规范化尺寸，按项目 `RiverbendPalette.mat` 恢复 AlbedoPalette；新增雪顶、补给罐、管线和箱体 |
| AlbedoPalette.png | 用户提供的 Snowrail 项目：`Assets/Art/RiverbendTown/Materials/` | Depot 调色板 | 同上 | 原图像打包进 Depot GLB；FBX 配套单独保留 |
| SnowPine.fbx | 用户提供的 Snowrail 项目：`Assets/Models/ExplorationTree/` | 总览环境雪树 | 同上 | 原低模网格缩放，仅作预览外围装饰，不并入六个地标 GLB |
| pine_snow.fbx | 用户提供的 Snowrail 项目：`Assets/Models/Props/` | 备用环境雪树 | 同上 | 已确认内嵌 512×512 贴图；当前地标包不依赖它 |

- Camp、Tower、Ruins、Chapel、Beacon 及 Depot 新增附件：本任务通过 `blender/build.py` 原创生成。
- 天空、色调映射和预览辅助模块来自已安装的 3D Editor 插件，随项目 `src/environment/`、`src/kit/` 保留。
- 没有从互联网下载模型、图片或贴图；没有使用 Sketchfab、TurboSquid、CGTrader 或游戏拆包资源。
- 原始 FBX 和原始 Unity 仓库均未修改。源 FBX 中 Riverbend 没有贴图节点，本包是依据同项目 Unity 材质引用进行恢复，不宣称原 FBX 自带完整材质。
