# 地点与天气信息牌

用户要求与手牌视觉一致。本目录九张地点牌、八张天气牌复用现有 CardModel 网格、背面/边缘材质、纸张法线与手绘纸框；运行时也使用同一个 CardStageRenderer。仅正面材质与贴图不同。

它们由 Resources/Expedition/ContextCards.asset 显式连接，只读展示当前地点和世界天气，不创建 CardInstance，不加入手牌/故事库，不支持出牌。

在仓库根运行 `python Tools/build_context_cards.py` 可从现有插画和配置重建。依赖 Pillow 与楷体字体。模板取既有 ITM-photo_face.png 的外框、纸张和分隔线，保留原资产不修改。更新文字或插画后需要重建，运行时不会动态写入纹理。

地点与天气两张牌位于左侧状态图标下方；位置和宽度可在 ContextCards.asset 调整。原独立米黄色信息面板已被同款卡牌替代。
