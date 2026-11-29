# 交接：互動描邊（附近提示／瞄準換色）

日期：2026-11-29。用途：給接手同學設定與繼續測試；本次不改互動按鍵或射線選目標的規則。

## 1. 做了什麼

沿用 FYP PlayerInteractAction 的「追加、換掉、移除描邊材質」做法，複製 FYP 原 ShaderGraph 與藍／紅兩個材質。

| 狀態 | 顯示 |
|---|---|
| 本次場景尚未觸發、在玩家附近 | 藍色描邊 |
| 射線指到 | 紅色描邊，優先於藍色 |
| 射線移開、尚未觸發且仍在附近 | 恢復藍色 |
| 已觸發、射線移開 | 不再顯示附近藍色；之後瞄準仍可紅色 |
| 關互動輸入、切地圖、停用偵測元件 | 清除本系統追加的描邊 |

「已觸發」只記本次物件實例，不存檔。重新載入場景或重新建立物件會重置；同一物件關掉再打開不重置。

## 2. 怎麼用

1. 保持既有互動設定：Collider 與互動腳本在同一物件；tag 及射線規則仍由 PlayerInteractor 管理。
2. 腳本繼承 InteractableBase，就會記錄觸發狀態，不用每個物件另掛一支描邊元件。
3. 玩家 PlayerInteractor 已有描邊欄位；玩家 prefab 已指定兩個材質。程式生成的 PlayerInteractor 若沒指定材質，會從 Resources 自動載入。
4. 模型在互動物件自己或其子層時會自動找 Renderer；若模型在兄弟層，手動填該互動物件的 Outline Renderers。

## 3. 要調的變數

### 玩家 PlayerInteractor

| C# 名稱 | Inspector | 預設 | 用途 |
|---|---|---|---|
| showOutlines | Show Outlines | true | 描邊總開關 |
| nearbyOutlineDistance | Nearby Outline Distance | 4 | 附近提示距離（公尺）；以玩家位置做碰撞體範圍查詢 |
| nearbyOutlineMaterial | Nearby Outline Material | Outline（藍） | 未觸發且在附近時的描邊材質 |
| focusedOutlineMaterial | Focused Outline Material | RedOutline（紅） | 射線瞄準時的描邊材質 |

maxDistance 是原本射線的互動距離（預設 3 公尺），不等於 nearbyOutlineDistance；改附近範圍不會讓射線互動距離跟著變長。

### 每個互動物件 InteractableBase

| 名稱 | 用途 |
|---|---|
| outlineRenderers / Outline Renderers | 留空＝自動找自己的模型與子層模型；有填＝只描指定 Renderer，可填多個 |
| HasInteracted | 唯讀執行期記錄，不在 Inspector 設定、不序列化 |
| notShowOutline / IsNotShowOutline() | 沿用既有邏輯，隱藏提示的物件不描邊 |

自動尋找會排除屬於另一個互動物件的模型，避免描邊從一個門擴及整列車。只有 MeshRenderer／SkinnedMeshRenderer 參與，粒子、燈光及 UI 不會追加材質。

### 兩個描邊材質

| Shader 參數 | 目前值 | 用途 |
|---|---|---|
| _Color | Outline 藍／RedOutline 紅 | 描邊顏色，直接改材質，不改模型原材質 |
| _Size | 0.005 | 輪廓外擴厚度；需要在不同模型縮放下看實際效果 |
| _OutlineScale | 10（兩個材質） | 原 Graph 的縮放補償倍率；不要任意設成 0 |

紅色材質從 FYP 複製過來時原本沒有 _OutlineScale，Graph 預設是 0。模型縮放不等於 1 時會走到該分支，導致外擴為零。這次已在紅色材質補成 10；ShaderGraph 本身沒有更動。此修正尚未取得遊戲畫面確認，不代表現場所有不可見問題都已排除。

## 4. 程式分工

- InteractableBase：基底條件通過、OnInteract 正常返回後，把 HasInteracted 設為 true。
- PlayerInteractor：保留原射線／按鍵／提示，在 LateUpdate 更新描邊，OnDisable 清除。
- InteractionOutline：附近未觸發查詢、瞄準優先、材質追加／替換／移除。

附近檢查每 0.15 秒一次；換瞄準目標立即刷新。用 sharedMaterials，不用 renderer.materials 產生原材質實例；狀態沒變就不重寫 Renderer。只移除本系統加的那個材質，不刪原有材質或其他系統後加的材質。

注意：OnInteract 原介面沒有成功回傳值；子類在 OnInteract 裡自行提前 return（例如開窗失敗）仍會被計為「已執行觸發」。基底 IsHasCondition 擋下的互動不會記錄。

## 5. 檔案位置

以下為本機 checkout 的絕對路徑；若同學 clone 到別處，依 Project/snowrail/Assets 下相同目錄找檔。

- W:\Deepseek Harness\My Workbench\作品\snowrail\snowrail\snowrail\Project\snowrail\Assets\Scripts\Interaction\InteractableBase.cs
- W:\Deepseek Harness\My Workbench\作品\snowrail\snowrail\snowrail\Project\snowrail\Assets\Scripts\Interaction\PlayerInteractor.cs
- W:\Deepseek Harness\My Workbench\作品\snowrail\snowrail\snowrail\Project\snowrail\Assets\Scripts\Interaction\InteractionOutline.cs
- W:\Deepseek Harness\My Workbench\作品\snowrail\snowrail\snowrail\Project\snowrail\Assets\Resources\InteractionOutline\Outline.shadergraph
- W:\Deepseek Harness\My Workbench\作品\snowrail\snowrail\snowrail\Project\snowrail\Assets\Resources\InteractionOutline\Outline.mat
- W:\Deepseek Harness\My Workbench\作品\snowrail\snowrail\snowrail\Project\snowrail\Assets\Resources\InteractionOutline\RedOutline.mat
- W:\Deepseek Harness\My Workbench\作品\snowrail\snowrail\snowrail\Project\snowrail\Assets\Prefabs\Player\player.prefab

FYP 來源（只讀、未修改）：
- W:\unity\unity project\FYP\Assets\Script\Player\PlayerInteractAction.cs
- W:\unity\unity project\FYP\Assets\ShaderGraph\Outline.shadergraph
- W:\unity\unity project\FYP\Assets\ShaderGraph\Material\Outline.mat
- W:\unity\unity project\FYP\Assets\ShaderGraph\Material\RedOutline.mat

## 6. 已驗證與待驗

已驗：
- 四個互動程式（含介面）引用目前 Unity DLL 編譯退出碼 0。
- 14 個替身邏輯測試通過，包括附近／瞄準優先／觸發後／停用清除／保留多材質／保留其他系統材質／密集碰撞體擴容。
- ShaderGraph 與 FYP 原檔 hash 一致；材質 shader GUID 正確且無重複；紅色已補 _OutlineScale: 10。

未驗／限制：
- 替身測試不是 Unity 渲染測試。曾有「Inspector 有紅色材質、畫面看不到」回報；補參數後尚無使用者畫面確認，請優先驗。
- FYP 的追加材質方式在多 submesh 模型上可能只描到最後一個 submesh。沒有把它偷偷換成另一套 shader。
- 不同縮放、反向法線或開放式網格可能需要另看畫面；不要只憑材質槽有資料就判定效果通過。

### Play 驗收

- [ ] 靠近未觸發物件：藍色；離開範圍：消失。
- [ ] 瞄準：紅色；移開：恢復藍色。
- [ ] 觸發後移開：不再藍色；瞄準仍紅色。
- [ ] 打開 UI／切地圖：清除；回到車內仍能繼續互動。
- [ ] 重新載入場景：記錄重置。
- [ ] 看原 Renderer 的 Materials 清單，原有材質未丟失。
- [ ] 特別確認目前看不到描邊的模型，記錄 MeshRenderer 材質列、Transform 縮放與遊戲畫面。

## 7. 本次 PR 一併帶上的現有專案調整

依機主要求，包含全部現有專案改動，不只描邊：
- 玩家 prefab：描邊欄位與兩材質引用、既有 Alt 游標設定的序列化。
- 列車 prefab：新增欄位的序列化與本機縮放覆寫。
- 箱子模型匯入縮放設定、探險棋子法線貼圖匯入類型／色彩空間設定。

這些是原工作區已有的編輯器改動，未自行重新調參。工具資料與備份目錄不進 PR。本次只建立 PR 到 main，沒有直接合併 main。
