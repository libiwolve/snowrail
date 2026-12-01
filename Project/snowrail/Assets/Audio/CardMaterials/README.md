# 物品牌点击音

沿用 CardData.OnClick → CardSfx，不增加播放器或动作判定。原剧情音频和 OnDrop/OnCollect 保留。

本目录只保存短点击剪辑：去除首尾空白，最多 4 倍增益、峰值限制 0.85；布料取原件约 0.55 秒片段并淡化切口。原件不改。六段合计约 277 KiB。

| 剪辑 | 原素材 | 使用卡牌 |
|---|---|---|
| Wrapper | Docs/StoryCards/audio/intro/A1/Chocolate_Pickup_A.wav | 巧克力 |
| Tin | Docs/StoryCards/audio/intro/B2/Metal_Contact.wav | 罐头、废铁、道钉、铭牌 |
| Paper | Resources/EventData/Audio/Paper_Note_A.wav | 合照、地图碎片、拓片 |
| Coal | Resources/EventData/Audio/Coal_Pickup_A.wav | 煤、木炭 |
| Rod | Resources/EventData/Audio/Rod_Pickup_A.wav | 鱼竿 |
| Cloth | Docs/StoryCards/audio/intro/Originals/Blanket_Handle.wav | 布料、厚外套 |

未找到明确对应原素材的卡保留原音效，不按名字随意覆盖。

## 2026-11-30 用户提供的物品短音

沿用 OnClick / OnCollect，放置保留原纸牌声；翻面使用公共纸张滑动声。原录音不修改。短音为单声道 48 kHz，90 Hz 高通、限制增益和峰值、两端淡化。片段按瞬态分析选取，尚未做人工听审。来源由用户提供，许可沿用原素材，不推定授权类型。

| 剪辑 | 原文件 | 起点 / 时长（秒） | 卡牌 |
|---|---|---|---|
| ItemWater | 452364__dylanperitz__shaking-water-bottle.wav | 3.55 / 0.65 | ITM-water, ITM-water-bottle |
| ItemHeater | 火炉近距离录音_耳聆网_[声音ID：17613].wav | 22.63 / 0.55 | ITM-pocket-heater |
| ItemBag | 327466__c_j__zipper.wav | 3.54 / 0.55 | ITM-duty-bag |
| ItemCup | 119839__kbnevel__glass_clink.aiff | 0.11 / 0.45 | ITM-enamel-cup |
| ItemFirewood | 244991__vitaminl__wooden-sticks-or-firewood.wav | 0.15 / 0.50 | ITM-firewood |
| ItemWrench | 365752__mc_minnaar__spanner-turning.wav | 1.36 / 0.50 | ITM-opening-wrench |
| ItemFuel | 245659__stone21__crackle.wav | 1.03 / 0.50 | ITM-fuel |
| ItemRifle | 182270__martian__foley-take-gun-from-body.wav | 3.51 / 0.65 | ITM-hunting-rifle |
| ItemLantern | 佐罗打火机翻盖的声音_耳聆网_[声音ID：37996].m4a | 0.31 / 0.45 | ITM-lantern |
| ItemKit | 203080__thejoshuachang__searching-through-backpack.wav | 2.97 / 0.60 | ITM-toolkit, ITM-medkit |
| ItemMedicine | 66876__hihirex__glass_ding.mp3 | 0.02 / 0.32 | ITM-antibiotics |
| ItemRope | 137711__dansotak__rope_goes_tight.wav | 17.31 / 0.65 | ITM-rope |
