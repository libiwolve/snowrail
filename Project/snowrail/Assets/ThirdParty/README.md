# Third-party assets

Free assets from outside the team live here, one folder per source and pack, each with the licence file it shipped with.
The full vetted candidate list (what else is worth bringing in, and what must not be committed) is in `Docs/free-asset-shortlist-2026-11-19.md` at the repo root.

## Rules

- **Only licences that allow redistribution go in git**: CC0, CC BY, SIL OFL, MIT. Keep the licence file beside the asset.
- **Unity Asset Store and other no-redistribution content does not go in git.** Import it into `Assets/ThirdParty/AssetStore/`, which is gitignored, and list the package name and version below so teammates can import the same thing.
- **CC BY assets need credit**: add the author, title, source link and licence to the ledger when you add the files.
- **These are base meshes, not final art.** `design.md` asks for hand-painted, matte, ink-outlined models and bans glossy PBR, so every pack here still needs the team's shader and a repaint before it counts as finished.
- **The train cars use muted copies of the pack colours.** `TrainPropPalette` (menu `Snowrail → 列车 → ⑯`) writes a desaturated, slightly cold copy of each pack's atlas and material to `Assets/Art/TrainInterior/MutedProps/`, and the car dressing tool puts those on the props. The pack files here are not changed. This is a first pass towards `design.md`, not the final repaint: there is still no ink outline or stepped shading.
- Bring in only the models you expect to use. Take the FBX and its texture; leave the OBJ / GLB copies and preview images out.

## How imports are set up

`Editor/ThirdPartyModelImport.cs` applies defaults the first time a model under this folder is imported: materials are written as shared `.mat` files in a `Materials` folder beside the models (one per material name, reused by every model in the pack) and start with smoothness and metallic at 0. Restyle a pack by editing those few materials or the single colour atlas. Changes you make by hand afterwards are kept.

## Scale

Models keep the scale they shipped with, and the packs do not agree with each other. Scale the instance when you place it; do not change the import scale, or every existing placement moves.

| Pack | Reference sizes in Unity units | Roughly |
|---|---|---|
| `KayKit/DungeonRemastered` | chair 1.23 high, large barrel 2.0 high | 1.5–2× life size |
| `KayKit/FurnitureBits` | single bed 3.0 long | 1.5× life size |
| `Kenney/TrainKit` | steam locomotive 2.6 long, straight track piece 1 × 4 | toy scale |
| `Kenney/SurvivalKit` | tent 0.56 wide, barrel 0.34 high | about 1:3 |

All pivots sit at the base of the model.

## Ledger

| Pack | Category | Models | Source | Version | Licence | Credit | Status | Added |
|---|---|---|---|---|---|---|---|---|
| `KayKit/DungeonRemastered` | Interior props: barrels, boxes, crates, trunks, kegs, beds, shelves, tables, stools, bottles, plates, candles, torches, keys, rubble, wood floors | 71 of 203 | https://github.com/KayKit-Game-Assets/KayKit-Dungeon-Remastered-1.0 (commit `b0ca9bd9`) | 1.0 | CC0 | Kay Lousberg, www.kaylousberg.com (not required) | Base mesh, tinted; used in `[列车].prefab` Car_1, Car_2, Car_4 | 2026-11-19 |
| `KayKit/FurnitureBits` | Furniture: beds, cabinets, shelves, tables, chairs, stools, couch, armchair, lamps, rugs, pillows, books, picture frames | 49 of 53 | https://github.com/KayKit-Game-Assets/KayKit-Furniture-Bits-1.0 (commit `96d5930a`) | 1.0 | CC0 | Kay Lousberg, www.kaylousberg.com (not required) | Base mesh, tinted; used in `[列车].prefab` Car_2, Car_4 | 2026-11-19 |
| `Kenney/TrainKit` | Rail: three track styles including damaged, spline track, steam locomotives, freight and passenger carriages, coupling | 76 of 103 | https://kenney.nl/assets/train-kit | 1.1 | CC0 | Kenney, www.kenney.nl (not required) | Base mesh, not placed | 2026-11-19 |
| `Kenney/SurvivalKit` | Camp and survival: tents, bedrolls, campfires, barrels, boxes, chest, tools, workbenches, metal panels, shelter structures, fences, logs, rocks, signposts | 67 of 80 | https://kenney.nl/assets/survival-kit | 2.0 | CC0 | Kenney, www.kenney.nl (not required) | Base mesh, tinted; used in `[列车].prefab` Car_3 | 2026-11-19 |

Left out of each pack because they do not fit a frozen survival train: dungeon walls, pillars, stairs, banners, coins and weapons; cacti; container wagons, diesel and electric trains and trams; green trees, grass and sand rocks.
