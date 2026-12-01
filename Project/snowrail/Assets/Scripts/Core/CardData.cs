// =============================================================================
//  CardData.cs —— 卡牌的「图纸」（策划在 Project 面板里配的静态数据）
//  归属：Core（公共数据契约，手牌系统 / 事件系统 / 探险 / 战斗都要用同一套卡）
//
//  ★★ 新手必读：图纸 ≠ 实物 ★★
//     CardData（本文件，ScriptableObject）= 图纸：一种卡的"模板"。
//                                           策划在 Project 里配好，运行时**绝对不要改它**！
//                                           你一改，场上所有同款牌全跟着变（因为共用一张图纸）。
//     CardInstance（见 GameState.cs）      = 实物：一张具体的牌。
//                                           谁持有、在哪、什么状态，都存在实物上。
//
//  用法：在 Project 面板右键 → Create → Snowrail → 卡牌 图纸，
//        把生成的 .asset 放进 Assets/Data/Cards/。
// =============================================================================
using UnityEngine;

namespace Snowrail.Core
{
    [CreateAssetMenu(fileName = "Card_", menuName = "Snowrail/卡牌 图纸", order = 0)]
    public class CardData : ScriptableObject
    {
        [Header("身份")]
        [Tooltip("唯一 id，代码里用。全小写+下划线，例如 action_dig_snow / item_fishing_rod")]
        public string Id;

        [Tooltip("显示名（中文，给玩家看）")]
        public string DisplayName;

        [TextArea(2, 5)]
        [Tooltip("卡面描述文字")]
        public string Description;

        [Tooltip("卡牌大类（策划书 7.1）")]
        public CardKind Kind = CardKind.Item;

        // ★ Icon（Sprite）已随 3D 化删除（2026-11-06）：字和图都烤在 face 贴图里，
        //   2D 版手牌/弹窗不再存在。详见 UI/Plan/2026-11-06-手牌3D化设计.md。

        [Header("容器与携带")]
        public CardContainerProfile Container;
        [Tooltip("右键阅读的地图、报纸等内容。留空时普通手牌仍可翻面。")]
        public CardReadingProfile Reading;
        [Tooltip("作为事件奖励领取时，可替换手中这张旧牌并沿用其手牌位置。旧牌不在手中则正常领取；不替换容器或堆叠。")]
        public CardData RewardReplaces;
        [Tooltip("例如长枪：可携带/装备，但不能放入随身包。")]
        public bool ExcludeFromPortableContainers;

        [Header("3D 外观")]
        [Tooltip("这张卡的 3D 预制体（每卡一个 Prefab，由通用 CardModel.fbx + 各自正面贴图生成，" +
                 "见 UI/Plan/2026-11-06-手牌3D化设计.md §三·五）。空着 = 用占位卡 Card_Placeholder，不会变成隐形牌。")]
        public GameObject ModelPrefab;

        [Header("事件牌专用（Kind = Event 时才有意义）")]
        [Tooltip("允许出现的区域。留空 = 不限区域")]
        public RegionType[] AllowedRegions;

        [Tooltip("允许出现的地形。留空 = 不限地形")]
        public TerrainType[] AllowedTerrains;

        [Tooltip("该事件是否允许玩家选择下车（策划书 7.1：事件牌根据属性决定能否下车）")]
        public bool AllowDisembark = true;

        [Header("数值（按卡类各取所需，先占位）")]
        [Tooltip("打出/使用的代价（行动点、体力等，先占位）")]
        public int Cost = 0;

        [Tooltip("效果数值（先占位，等数值同学定）")]
        public int Value = 0;

        [Header("普通出牌区使用")]
        [Min(0), Tooltip("饮用后恢复的水分；大于 0 时打出会消耗一份，0 保持原有行为。")]
        public float HydrationOnUse;
        [Min(0), Tooltip("普通出牌区食用后恢复饱食，消耗一份；剧情赠送仍由事件处理。")]
        public float SatietyOnUse;
        [Header("随身效果")]
        [Tooltip("放在角色手牌、背包或随身容器中生效；仓库不生效。同来源不叠层，次数须为-1。")]
        public SurvivalModifier CarriedSurvivalModifier;

        [Header("卡牌音效（只需要三个）")]
        [Tooltip("点击这张牌时播放，不论它在哪里。留空 = 使用 CardSfx 默认点击声。")]
        public AudioClip OnClick;

        [Tooltip("成功放到小牌桌或 drop 区时播放。留空 = 使用 CardSfx 默认放牌声。")]
        public AudioClip OnDrop;

        [Tooltip("插入手牌时播放。留空 = 使用 CardSfx 默认收牌声。")]
        public AudioClip OnCollect;

        [Header("剧情独白")]
        [Tooltip("作为牌桌当前节点显示时播放的录音。留空不播；不替代点击/放下/收集音效。序幕录音仍挂在 RepairOpening 的 Beat 上。")]
        public AudioClip Voice;
        [TextArea, Tooltip("主动阅读容器中的这张卡时显示的独白；留空只展示卡面正文。")]
        public string ReadingDialogue;

        /// <summary>校验：id 是否填了。策划配错时能早点发现。</summary>
        public bool IsValid => !string.IsNullOrWhiteSpace(Id);
    }
}
