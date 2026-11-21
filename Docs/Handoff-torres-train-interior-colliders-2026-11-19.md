# snowrail · Handoff from torres (model / art side)

- **To**: evan (train, player, interaction), the sandbox owners, anyone picking up the `torres` branch
- **Date**: 2026-11-19
- **Answers**: evan's `交接-列車-玩家-相機-互動-2026-11-19.md` (v2) and the "known limitations" of PR #70
- **Project**: `Project/snowrail` (Unity 2022.3.62f3 / URP 14.0.12)
- **中文版**: `Docs/交接-torres-列車內裝碰撞體與契約檢查-2026-11-19.md`

---

## 1. What the handoff asked of the model side, and where it stands

| Rule in the handoff (§5) | Status |
|---|---|
| Cars named `Car_0…Car_N`, each with `Body`, `Bogie_F`, `Bogie_R` | Already true. Checked by menu ⑬ |
| Local +Z is the front of every car | Already true. Checked by menu ⑬ (long axis on Z) |
| Floors and walls have colliders | Already true. Checked by menu ⑬ (floor, both side walls ≥ 90 % of car length) |
| `spawn player point` exists, on the floor | Already true (in `Car_0`). ⑬ also checks it is not inside a collider |
| **Furniture the player should bump into has colliders** ("可以穿過爐子、衣櫃（等模型補）") | **Done in this handoff**: 28 colliders, see §2 |
| `Gangway.prefab`: 1 m along +Z, keeps its colliders | Already true. Checked by menu ⑬ |
| Player prefab: `PlayerFirstPerson`, `CharacterController`, `CameraTarget` | Already true. `PlayerPlatformRider` is not on the prefab, but `PlayerSpawner` and `SandboxTrainBridge` both add it at spawn |

Nothing in the second layer (scene flow, `GameStartFlow`, camera API) needed a change: no scene uses `GameStartFlow` yet, and entering `SandboxMap` is already handled by `SandboxRuntimeBootstrap` / `SandboxTrainBridge`.

## 2. What changed

### 2.1 `Assets/Prefabs/train/[列车].prefab`: 28 new `BoxCollider`s

The change is purely additive (616 lines added, none removed). Each box is fitted to the meshes of the object it sits on. Sizes are in metres, in car space.

| Object | Cars | Size (x × y × z) | Note |
|---|---|---|---|
| `Stove` | 1–4 | 0.46 × 0.50 × 0.53 | `Car_0` already had evan's collider and `Interactable` tag; untouched |
| `StovePipe` | 0–4 | 0.09 × 0.73 × 0.09 | |
| `StorageCabinet` | 0–4 | 0.16 × 0.45 × 0.41 | The "wardrobe" from the handoff |
| `Stool` | 0–4 | 0.23 × 0.19 × 0.17 | Lower than the player's 0.3 step offset, so the player is expected to step onto it, not stop |
| `ChairBack` | 0–4 | 0.19 × 0.21 × 0.02 | |
| `maindoor` (door leaf) | 1–4 | 0.08 × 0.83 × 0.35 | On the animated leaf, not the `Door` root, so it swings with the animation and a door script can sit on the object the ray hits. `Car_0` already had one |

Left without colliders on purpose: floor cans, carpet, kettle, and the wall-hung coat, gun, painting and lantern. Add a name to `SolidFurniture` in the tool if you want one of them solid.

### 2.2 Two new editor menus (`Assets/Scripts/Train/Editor/TrainInteriorColliders.cs`)

| Menu | What it does |
|---|---|
| `Snowrail → 列车 → ⑫ 内装补碰撞体` | Adds the colliders above to whatever prefab `Resources/Trains/TrainConsist.asset` points at. Safe to re-run: objects that already have a solid collider are skipped |
| `Snowrail → 列车 → ⑬ 检查列车·过道·玩家 prefab 契约` | Checks the train, gangway and player prefabs against §5 of evan's handoff and prints a report to the Console. Includes a walk-through test: it slides the player's capsule over each car floor and confirms there is a way from the rear end to the front end |

Run ⑬ after you swap `trainPrefab`, change the interior, or change the player's `CharacterController`. Headless:

```bash
Unity -batchmode -nographics -quit -projectPath Project/snowrail -executeMethod Snowrail.TrainVisuals.EditorTools.TrainInteriorColliders.BatchRun
```

### 2.3 `torres` is now on top of `main`

`torres` was 324 commits behind. It now contains `main` at `5c809e19` (PR #71).

| Commit on `torres` | Content |
|---|---|
| `1737466f` | Snapshot of torres's local art, train and interior work |
| `e690c348` | Merge of `origin/main` |
| `2b642694` | torres's old `InteriorDemo` / `InteriorSmokeCheck` ported to main's clock and map API (the merged project did not compile without it) |
| `9e02652f` | The colliders and the two menus |

Merge decisions worth knowing:

- `SandboxMap.unity` and `ExplorationSystem.cs`: main's version taken. torres's old "return to the map on exit" line in `ExitExpedition` is gone.
- `EditorBuildSettings`: main's list plus torres's `Interior3D` scene.
- **`Assets/Prefabs/Train` and `Assets/Prefabs/train` differed only by case** and collide on macOS and Windows. torres's blockout prefabs now live under main's lowercase `train`; `TrainArtUpgrade` and `TrainBlockoutBuilder` point there.

## 3. Verified, and not verified

Verified in headless Unity 2022.3.62f3 on the merged `torres` tree:

- The project compiles with no errors.
- ⑬ before the change: 28 furniture objects without colliders. After: all checks pass.
- Walk-through test, player capsule radius 0.10 m, height 0.40 m: every car is passable rear to front (standable floor 60 % in `Car_0`, 55 % in the others); the spawn point is clear.
- ⑫ run a second time adds nothing (30 kept).

**Not verified**: no Play-mode run in the editor. Walking into the furniture, the door animation with its collider, and behaviour while the train is moving still need a hands-on check in `SandboxMap`.

## 4. Things teammates should know

- `main` now needs **Git LFS** (seven tree atlases, about 560 MB). A merge or checkout without `git lfs` installed leaves pointer files.
- `Assets/Settings/Train/` has no tracked folder `.meta` on `main`, so Unity generates one per machine. It is left untracked here.
- The colliders and the tool are also offered to `main` as a small standalone PR (branch `torres-train-interior-colliders`), so nobody has to take the whole `torres` branch to get them.
- A vetted list of free assets that fit the art direction is in `Docs/free-asset-shortlist-2026-11-19.md`. It also flags that `Assets/Audio/` holds commercial and ripped tracks that need replacing.

## 5. Open items

| Item | Owner | Note |
|---|---|---|
| Play-mode check of the new colliders | torres | See §3 |
| `PlayerInteractor` finds targets through walls | evan | Already listed in `Docs/PR70-车内互动与沙盘配合-2026-11-19.md`; the new furniture boxes do not change it |
| Real door interaction | whoever takes it | Put an `InteractableBase` subclass and the `Interactable` tag on `maindoor`; the collider is there now |
| torres's own train art (`Train_LocomotiveV2`, coach, tender) as the sandbox train | torres | Needs wrapping as `Car_N / Body / Bogie_F / Bogie_R`, then set `TrainConsist.trainPrefab` and run ⑫ and ⑬ |
| Gangway and player are still placeholder models | model side | Contract in evan's §5.2 / §5.3; ⑬ checks both |
| Open car ends beside the gangway | evan / model side | Not checked by ⑬ |
