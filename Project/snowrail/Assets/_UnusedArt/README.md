# `_UnusedArt` —— 未使用美术资源（归档，不要直接删）

这个目录里的贴图 / 网格**没有任何场景、预制体、材质或代码引用**（判定方法见
[`Docs/美术资源清单.md`](../../../Docs/美术资源清单.md)）。

- **怎么来的**：`python3 Tools/ArtAudit/scan_art.py --doc Docs/美术资源清单.md --csv Docs/美术资源清单.csv`
  扫全工程的 GUID 引用 + 代码里的字面文件名，没引用的搬到这里；
- **为什么保留**：都是迭代过程里的旧套图 / 试生成资产，随时可能回头看或回退，所以只归档不删除；
- **目录结构**：镜像原来的路径（例如 `Assets/_UnusedArt/Textures/Exploration/Terrain/`
  原本在 `Assets/Textures/Exploration/Terrain/`），文件和 `.meta` 一起搬，**GUID 不变**；
- **怎么恢复**：把文件 + `.meta` 搬回原路径即可，场景引用不会断；
  切回某套地形图还要把 `ExpeditionPCGGenerator` 的 `_snowTexture/_forestTexture` 等重新绑定
  （编辑器菜单 `Tools/Snowrail/探险/重新绑定地形美术资产` 会跳过本目录，避免误绑旧画风）；
- **注意**：`ExpeditionPCGGenerator.EditorAutoBindArt()` 与 `ExpeditionTerrainTextureImporter`
  都不会处理本目录。
