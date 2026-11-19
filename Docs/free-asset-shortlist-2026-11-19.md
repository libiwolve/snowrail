# Snowrail: free asset shortlist

Researched 2026-11-19 by a research subagent. Read-only: nothing was downloaded, imported or signed into.
About 60 candidates survived vetting. The CC0 kits from Kenney, KayKit and Quaternius are the safest core because they can live in git and repaint cleanly.

## Read this first

- **Style fit is the main filter.** `design.md` asks for chunky matte hand-painted 3D with an ink outline and hatching shader, and bans realistic PBR. Flat-colour or gradient-atlas low-poly packs fit best. Realistic PBR scans (Poly Haven, most Sketchfab) are base meshes to retexture.
- **`Docs/美术资源清单.md` is a used/unused art audit, not a wishlist.** Needs were matched against `design.md` §12 and the subjects in `Assets/Art/Concepts/README.md` (workshop, infirmary and pantry cars, signal station, frozen harbour, musk ox, wolf, trail scout, mechanic, salvage sled, rail jack).
- **The repo is private** (`libiwolve/snowrail`). The "Git" column is written for the case where it ever becomes public or is shared beyond the team.
- **Existing audio is a licence problem.** `Project/snowrail/Assets/Audio/` is tracked in git and holds commercial music (two HOYO-MiX tracks, Øneheart "Snowfall"), Bilibili-ripped ambience (filenames carry Av IDs), and 耳聆网 / 爱给网 clips with per-clip licences. The audio table below gives clean replacements for nearly all of them.
- **Unity 2022.3 has no built-in glTF importer.** Take the FBX from each pack, or add `com.unity.cloud.gltfast`.
- **Packages uploaded only for Unity 6 may not import in 2022.3.** Not tested; those rows are flagged.

**How each item was checked**

- **[F]**: the live page or official API was fetched during the research.
- **[S]**: the live page's content was seen through a search crawl only.
- **[U]**: the stated detail is not confirmed on the page.

## (a) Grab these first

| # | Asset | Licence / attribution | Format | Fills | Git |
|---|---|---|---|---|---|
| 1 | [Kenney Train Kit](https://kenney.nl/assets/train-kit) [F] | CC0, none | 100 files; FBX/OBJ/GLB [U] | Locomotive, wagons, spline-ready track; v1.1 added tracks | OK |
| 2 | [KayKit Dungeon Remastered](https://kaylousberg.com/game-assets/dungeon-remastered) [F] | CC0, none | FBX/glTF/OBJ, 200+ models | Barrels, crates, chests, tables, chairs for storage and bunk cars | OK |
| 3 | [KayKit RPG Tools](https://kaylousberg.com/game-assets/rpg-tools) [F] | CC0, none | FBX/glTF/OBJ, 45+ models | Workshop car: pickaxe, hammer, axe, wrenches, anvil, lantern, blueprints | OK |
| 4 | [Quaternius Survival Pack](https://quaternius.com/packs/survival.html) [F] | CC0, none | FBX/OBJ/Blend, 53 models, untextured | Survival clutter for the interior and expedition nodes | OK |
| 5 | [Quaternius Ultimate Animated Animal Pack](https://quaternius.com/packs/ultimateanimatedanimals.html) [F] | CC0, none | FBX/glTF/Blend, 12 animals, 12+ animations each | Wolf and deer; the bull is the nearest musk-ox stand-in. Species list is from a third-party page [U] | OK |
| 6 | [Quaternius Universal Base Characters](https://quaternius.com/packs/universalbasecharacters.html) + [Universal Animation Library](https://quaternius.com/packs/universalanimationlibrary.html) [F] | CC0, none | FBX/glTF; 6 base bodies; 120+ animations | Survivor bodies and locomotion; winter clothing must be modelled | OK |
| 7 | [Polytope Low Poly Environment – Nature Free](https://assetstore.unity.com/packages/3d/environments/low-poly-environment-nature-free-lowpoly-medieval-fantasy-series-187052) [F] | Asset Store EULA, none | unitypackage, 51.6 MB, original Unity 2022.3.62 | Trees and rocks whose shaders have snow parameters; lists URP 14 [S] | Do not commit |
| 8 | [Nox Sound Essentials Series](https://nox-sound-design.itch.io/essentials-series-sfx-nox-sound) [S] | CC0, none | WAV 48 kHz/24-bit, 1,644 sounds, 988 MB | Footsteps on snow, hard snow, wood, metal; campfire and wind loops | OK, but commit only the clips used |
| 9 | [game-icons.net](https://game-icons.net/about.html) [F] | CC BY 3.0, credit required | SVG, about 4,180 icons | Status, weather and seal icons in a one-colour ink look | OK with a credits file |
| 10 | [LXGW WenKai 霞鹜文楷](https://github.com/lxgw/LxgwWenKai) [F] | SIL OFL 1.1, keep the licence file | TTF | Chinese body text that suits parchment cards | OK |

## (b) Per-category tables

### 1. Train interior props and furniture

| Asset | Licence | Format | URP notes | Style / polys | Fills | Risk |
|---|---|---|---|---|---|---|
| [KayKit Furniture Bits](https://kaylousberg.com/game-assets/furniture-bits) [F] | CC0 | FBX/glTF/OBJ, 50+ | One gradient atlas; imports as URP Lit | Chunky low-poly | Beds, shelves, tables | Modern-ish shapes; some screenshots are labelled "extra" |
| [Kenney Furniture Kit](https://kenney.nl/assets/furniture-kit) [F] | CC0 | 140 files; formats [U] | Flat colours | Low-poly | Bed, chair, table fillers | 2018 kit, contemporary look |
| [Kenney Survival Kit](https://kenney.nl/assets/survival-kit) [F] | CC0 | 80 files (v2.0 remade) | Flat colours | Low-poly | Camp and survival props | Contents not itemised on the page |
| [Quaternius Fantasy Props MegaKit](https://quaternius.com/packs/fantasypropsmegakit.html) [F] | CC0 | FBX/OBJ/glTF, 211 models | Free tier is plain meshes; URP-ready build is paid | Stylised, textured | Tools, chests, furniture, books, breakables | Free tier is only 60–70% of the pack |
| [Quaternius Medieval Village MegaKit](https://quaternius.com/packs/medievalvillagemegakit.html) [F] | CC0 | FBX/OBJ/glTF, 304 models | Same as above | Stylised modular | Walls with interior sides, doors, windows for car shells | Medieval, needs reskin; free tier 60–70% |
| Poly Haven models [F via API]: [vintage_oil_lamp](https://polyhaven.com/a/vintage_oil_lamp) 7.2k, [Lantern_01](https://polyhaven.com/a/Lantern_01) 33.9k, [barrel_stove](https://polyhaven.com/a/barrel_stove) 11.4k, [wooden_crate_01](https://polyhaven.com/a/wooden_crate_01) 6.6k, [Barrel_01](https://polyhaven.com/a/Barrel_01) 2.7k, [old_military_crate](https://polyhaven.com/a/old_military_crate) 10.5k, [medical_box](https://polyhaven.com/a/medical_box) 3.7k, [metal_jerrycan](https://polyhaven.com/a/metal_jerrycan) 20k, [vintage_suitcase](https://polyhaven.com/a/vintage_suitcase) 16.5k, [old_bed_frame](https://polyhaven.com/a/old_bed_frame) 50k, [modular_industrial_pipes_01](https://polyhaven.com/a/modular_industrial_pipes_01) 12.3k, [handsaw_wood](https://polyhaven.com/a/handsaw_wood) 2.5k, [pipe_wrench](https://polyhaven.com/a/pipe_wrench) 10.7k | CC0 | FBX/glTF/Blend, PBR textures | Wire maps into URP Lit by hand | Realistic scans | Period-correct lamp, stove, crate, medical, pipe shapes | Clashes with the art direction; retexture and decimate |
| [Iron Woodstove](https://sketchfab.com/3d-models/iron-woodstove-060914f6c2f84a2094ddd20fb12efc96) by snomss [F via API] | CC BY 4.0, credit | Sketchfab download | PBR | 3.0k faces | Alternative to the in-repo stove | Sketchfab account needed to download |
| [LP_Oil_Lantern](https://sketchfab.com/3d-models/lp-oil-lantern-fcf1353213994bf8ba3ae9c2d966b5b3) by Vitor.Gomes1; [Kerosene Lantern](https://sketchfab.com/3d-models/kerosene-lantern-db09a6bddee14139a51f53da91951450) by siarozka [F via API] | CC BY 4.0, credit | Sketchfab | PBR | 4.0k / 12k faces | The desk kerosene lamp | Realistic textures |
| [Wooden Bunkbed.](https://sketchfab.com/3d-models/wooden-bunkbed-ef623a03feb44f539288c44b06b5cdd3) by natboy_br [F via API] | CC BY 4.0, credit | Sketchfab | PBR | 1.7k faces | Bunks | Beginner model |
| [Low poly tools free pack](https://sketchfab.com/3d-models/low-poly-tools-free-pack-dc508714d7ad4fc3990628843da4dcad) by panarth; [Workbench Low-poly](https://sketchfab.com/3d-models/workbench-low-poly-01c0b5991ad448ed917845df202867c2) by MaX3Dd [F via API] | CC BY 4.0, credit | Sketchfab | Flat / PBR | 2.1k / 1.7k | Workshop car | Tools pack includes modern items (chainsaw, grinder) to cut |
| [Simple train cabin](https://sketchfab.com/3d-models/simple-train-cabin-7290c22a76a5478998021eaa05e0ab31) by imperioame [F via API] | CC BY 4.0, credit | Sketchfab | Unknown | 36k faces | Wooden compartment reference, front-facing only | Not optimised |
| [Low Poly Survival Game Props](https://assetstore.unity.com/packages/3d/props/low-poly-survival-game-props-107984) (Timothy Porter) [S] | Asset Store EULA | unitypackage, 2018 | Built-in; convert materials | Low-poly, 18 props | Axe, saw, shovel, canteen, wood pile | Do not commit |
| [Low Poly Survival Kit](https://assetstore.unity.com/packages/3d/props/tools/low-poly-survival-kit-mobile-and-vr-ready-111978) [S] | Asset Store EULA | unitypackage, 2018 | Built-in; one material | 82–224 tris each | Medic box, hatchet, matchbox, torch | Do not commit |

### 2. Train and rail exterior

| Asset | Licence | Format | Style / polys | Fills | Risk |
|---|---|---|---|---|---|
| [Kenney Train Kit](https://kenney.nl/assets/train-kit) [F] | CC0 | See top 10 | Low-poly | Rolling stock and track | Includes modern diesel and electric stock to discard; a coupling "connector" piece is reported by a third party only [U] |
| [Quaternius Modular Train Pack](https://quaternius.com/packs/modulartrain.html) [F] | CC0 | FBX/OBJ/Blend, 15 models, untextured | Low-poly | Steam loco front, tender, wagons, straight and curved track (list from a mirror [S]) | 2019, simple |
| [KayKit Holiday Bits](https://kaylousberg.com/game-assets/holiday-bits) [F] | CC0 | FBX/glTF/OBJ, 55+ | Toy-like | Small train and track for the sandbox map, snowman | Christmas theme |
| [Steam locomotive DRB Baureihe 50](https://sketchfab.com/3d-models/steam-locomotive-drb-baureihe-50-39bf54a4d41b472688dde420c82960fe) by david.gray [F via API] | CC BY 4.0, credit | Sketchfab | 3.1k faces | Map-scale locomotive | Real German prototype |
| [Talyllyn Railway no.1](https://sketchfab.com/3d-models/talyllyn-railway-no1-tal-y-llyn-low-poly-32290e17a90b4de49857f8d3b0666e7a) by planeharmony389 [F via API] | CC BY 4.0, credit | Sketchfab | 7.2k faces | Small narrow-gauge engine | None noted |
| [Vintage Train Bogie.](https://sketchfab.com/3d-models/vintage-train-bogie-9d446fa31b4b4b7886b9f7383c928c7f) by Sassiska [F via API] | CC BY 4.0, credit | Sketchfab | 20.4k faces | Bogie and wheels for close-ups | Heavy; decimate |
| [Railway track … rail](https://sketchfab.com/3d-models/railway-track-train-route-railway-parts-rail-ff61d3a223af4ee3b1e67bbc9c52dbe9) by ahmagh2e [F via API] | CC BY 4.0, credit | Sketchfab | 5.4k faces | Track section | Realistic |
| [Old Railway semaphore](https://sketchfab.com/3d-models/old-railway-semaphore-39f5936ef592439d833f2a51937d0ce9) by padrez_ua [F via API] | CC BY 4.0, credit | Sketchfab | 7.4k faces | Signal station | PBR |
| [Railway Station Water Tower, PS1 style](https://sketchfab.com/3d-models/railway-station-water-tower-ps1-style-asset-fd697abf242341ff94b74cb349da7282) by adamsite [F via API] | CC BY 4.0, credit | Sketchfab | 1.1k faces | Station standee | Low-res retro texture |
| ambientCG [Rails001](https://ambientcg.com/view?id=Rails001) [F via API] | CC0 | PBR texture set | n/a | Rail and ballast texture | Realistic |

### 3. Snow environment, VFX and shaders

| Asset | Licence | Format | URP notes | Fills | Risk |
|---|---|---|---|---|---|
| [Kenney Holiday Kit](https://kenney.nl/assets/holiday-kit) [F] | CC0 | 100 files (v2.0 remade) | Flat colours | Trees and cabin; snow content not itemised on the page [U] | Christmas items to cut |
| [Kenney Hexagon Kit](https://kenney.nl/assets/hexagon-kit) [F] | CC0 | 70 files (v2.0) | Flat colours | Hex terrain and building tiles for the sandbox map | Snow tiles not confirmed [U] |
| [KayKit Medieval Hexagon](https://kaylousberg.com/game-assets/medieval-hexagon) [F] | CC0 | FBX/glTF/OBJ, 200+ | Gradient atlas | Hex tiles, hills, mountains, buildings | No winter set mentioned; recolour the atlas |
| [KayKit Forest Nature Pack](https://kaylousberg.com/game-assets/forest-nature-pack) [F] | CC0 | FBX/glTF/OBJ; free tier 100+ | Gradient atlas | Trees, rocks, bushes | No snow variants |
| [Quaternius Stylized Nature MegaKit](https://quaternius.com/packs/stylizednaturemegakit.html) [F] | CC0 | FBX/OBJ/glTF, 116 models | Free tier is plain meshes | 40 trees, 27 rocks | No snow; free tier 60–70% |
| [RPG Cabin Models](https://michaelsgamelab.itch.io/rpg-cabin-models) by MichaelsGameLab [F] | CC0 | FBX + PNG, also a unitypackage | Material pipeline untested | 8 cabins, most with snow versions | Name-your-price (free); no generative AI declared |
| [Snowy Wooden Hut](https://sketchfab.com/3d-models/snowy-wooden-hut-857c02ab61834df8a8d125ccce6fec2a) by gecko0307 [F via API] | CC BY 4.0 | Sketchfab, 13.5k faces | PBR | Settlement standee | Credit required |
| [Snowy Pine Trees Pack, PS1](https://sketchfab.com/3d-models/snowy-pine-trees-pack-ps1-low-poly-6c588ea426904f0b91a9f1f3081014bf) by FlowOff [F via API] | CC BY 4.0 | Sketchfab, 300 faces | Alpha cards | Cheap forest scatter | Photo-textured |
| [Low Poly Trees and Vegetation – Pack](https://assetstore.unity.com/packages/3d/environments/low-poly-trees-and-vegetation-pack-265300) (HQP Studios) [F] | Asset Store EULA | unitypackage, original Unity 2021.3.6 | Built-in/URP/HDRP listed | 225+ snow tree prefabs, rocks [S] | Do not commit |
| [Low Poly Trees Pack Lite](https://assetstore.unity.com/packages/3d/vegetation/trees/low-poly-trees-pack-lite-free-stylized-nature-environment-assets-295464) [S] | Asset Store EULA | unitypackage, 2021.3 upload exists | All pipelines listed | 56 meshes with winter variants | Do not commit |
| [Lowpoly Forest Pack Winter](https://assetstore.unity.com/packages/3d/environments/landscapes/lowpoly-forest-pack-winter-129565) (Onerat) [S] | Asset Store EULA | unitypackage, 2018 | Built-in; convert | Trees, cliffs, cabin, well | Old; do not commit |
| [Low Poly Winter Log Cabin Pack](https://assetstore.unity.com/packages/3d/environments/low-poly-winter-log-cabin-pack-347838), [LowPoly WinterPack Lite](https://assetstore.unity.com/packages/3d/environments/fantasy/lowpoly-winterpack-lite-352926), [EmbersStorm Free Nature Pack](https://assetstore.unity.com/packages/3d/environments/embersstorm-free-nature-pack-369910) [S] | Asset Store EULA | unitypackage, Unity 6 uploads only | URP listed | Modular cabin, icicles, snow mounds, snow pines | May not import in 2022.3; do not commit |
| Poly Haven snow textures [snow_02](https://polyhaven.com/a/snow_02), [snow_field_aerial](https://polyhaven.com/a/snow_field_aerial); HDRIs [snow_field](https://polyhaven.com/a/snow_field), [frozen_lake](https://polyhaven.com/a/frozen_lake), [snowy_forest](https://polyhaven.com/a/snowy_forest), [winter_evening](https://polyhaven.com/a/winter_evening) [F via API] | CC0 | PBR sets, HDR/EXR | Standard | Ground reference, sky and ambient light | Realistic; HDRIs are large |
| ambientCG [Snow010A](https://ambientcg.com/view?id=Snow010A), [Ice002](https://ambientcg.com/view?id=Ice002) (Snow001–015 and Ice001–004 exist) [F via API] | CC0 | PBR sets | Standard | Snow and ice base for the frozen lake | Realistic |
| [Unity Particle Pack](https://assetstore.unity.com/packages/vfx/particles/particle-pack-127325) [S] | Asset Store EULA (description says Unity Companion License) | unitypackage, 157 MB, v3.1 | URP on 2022.3 | Fire, smoke, ice effects | Page says import into an empty project first; do not commit |
| [Cartoon FX Remaster Free](https://assetstore.unity.com/packages/vfx/particles/cartoon-fx-remaster-free-109565) (Jean Moreno) [F] | Asset Store EULA | unitypackage, v R 1.5.1 | Built-in + URP | Stylised smoke and fire | Snow not confirmed [U]; do not commit |
| [Free Fire VFX – URP](https://assetstore.unity.com/packages/vfx/particles/fire-explosions/free-fire-vfx-urp-266226) (Vefects) [S] | Asset Store EULA | unitypackage | URP on 2022.3 | Stove fire with looping fire sound | Realistic flipbooks; do not commit |
| [Polygonal's Low-Poly Particle Pack](https://assetstore.unity.com/packages/vfx/particles/polygonal-s-low-poly-particle-pack-118355) [S] | Asset Store EULA | unitypackage, 2019 | Built-in; reassign particle shaders | Snow, blizzard dust, smoke as mesh particles | Old; do not commit |
| [Simple FX – Cartoon Particles](https://assetstore.unity.com/packages/vfx/particles/simple-fx-cartoon-particles-67834) (Synty) [S] | Asset Store EULA | unitypackage, 2021.3 | URP supported | Steam and smoke | Do not commit |
| [Cinematic Weather VFX Bundle](https://assetstore.unity.com/packages/vfx/particles/free-cinematic-weather-vfx-bundle-rain-snow-fog-urp-particle-sys-382428) [S] | Asset Store EULA | unitypackage, Unity 6 upload | URP only | Three-layer snowfall and ground fog | May not import in 2022.3; do not commit |
| [daniel-ilett/shaders-snow-layers](https://github.com/daniel-ilett/shaders-snow-layers) [F via API] | MIT | Shader Graph | Built on URP 10; upgrade untested | Snow build-up on any mesh | Keep the MIT notice |
| [Robinseibold/Unity-URP-Outlines](https://github.com/Robinseibold/Unity-URP-Outlines) [F via API] | MIT | Renderer feature | No MSAA; URP 14 untested | The ink outline `design.md` calls for | Keep the MIT notice |
| [ChiliMilk/URP_Toon](https://github.com/ChiliMilk/URP_Toon) and [Delt06/urp-toon-shader](https://github.com/Delt06/urp-toon-shader) [F via API] | MIT | Shaders | URP | Stepped toon shading | Skip ChiliMilk's sample UnityChan assets (separate licence) |
| [Unity Toon Shader](https://github.com/Unity-Technologies/com.unity.toonshader) [F via API] | Unity Companion License | Package Manager | URP | Official toon and outline | Only a manifest line is committed |

### 4. Characters and creatures

| Asset | Licence | Format / rig | Fills | Risk |
|---|---|---|---|---|
| Quaternius Universal Base Characters + Animation Library | CC0 | See top 10; rig described as retarget-ready | Survivor bodies and animation | Unity Humanoid mapping untested; free tier 60–70% |
| [Quaternius Zombie Apocalypse Kit](https://quaternius.com/packs/zombieapocalypsekit.html) [F] | CC0 | FBX/glTF; 4 characters with 20 animations each, 2 dogs | Stand-in survivors; dogs as wolf stand-ins | Modern clothing; drop the zombies |
| [KayKit Character Animations](https://kaylousberg.com/game-assets/character-animations) [F] | CC0 | FBX/glTF; 133 animations | Extra animation, includes tool use | Made for KayKit rigs |
| [Stylized Wolf](https://sketchfab.com/3d-models/stylized-wolf-2b369cacbd3a4d19b39353f6cf60b8a9) by ESOOOO; [Low Poly wolf](https://sketchfab.com/3d-models/low-poly-wolf-c6baa6970e724c6a97d5e1ecb8823179) by manoeldarochadeoliveira [F via API] | CC BY 4.0, credit | 7.9k faces, 2 animations / 3.9k faces, 5 animations | Wolf | Animation names not checked |
| [Low poly deer](https://sketchfab.com/3d-models/low-poly-deer-b1282c04dffd4a44a8d755171337e143) by Tin3D [F via API] | CC BY 4.0, credit | 1.3k faces; walk, eat, die | Deer | None noted |
| [American Bison](https://sketchfab.com/3d-models/american-bison-88fbc7cb875444669bd45ac3597bc579) by jondameron5 [F via API] | CC BY 4.0, credit | 858 faces, 1 animation | Closest musk-ox base | 2016, baked lighting |
| [Animals FREE](https://assetstore.unity.com/packages/3d/characters/animals/animals-free-animated-low-poly-3d-models-260727) (ithappy) [S] | Asset Store EULA | unitypackage; 7 animals, 3–4 animations each; all pipelines | Deer, dog, horse | No wolf; do not commit |
| [Wolf Animated](https://assetstore.unity.com/packages/3d/characters/animals/wolf-animated-45505) (DzenGames) [S] | Asset Store EULA | unitypackage, 2016, 3.3k polys, 9 animations | Wolf with attack, eat, death | Built-in materials; do not commit |
| [Mixamo](https://www.mixamo.com/) [S, Adobe FAQ] | Adobe terms; royalty-free for games | FBX, humanoid auto-rig | Auto-rig and animate custom survivors | Needs an Adobe ID. The FAQ says it is unavailable to accounts with a China country code. Redistribution of raw files is not addressed in the FAQ [U]; keep raw FBX out of any public repo |

### 5. Audio

| Asset | Licence | Format | Fills | Risk |
|---|---|---|---|---|
| Nox Sound Essentials Series | CC0 | See top 10 | Footsteps, campfire, wind | The same Footsteps pack on the [Asset Store](https://assetstore.unity.com/packages/audio/sound-fx/foley/footsteps-essentials-189879) [F] is under the EULA; take the itch copy |
| [Steam Train Interior](https://freesound.org/people/allh/sounds/133099/) by allh [F] | CC0 | MP3, 2:16 | Wooden carriage interior loop; replaces the Bilibili train loop | MP3 only |
| [Steam Train In Motion 3 (from inside)](https://freesound.org/people/lolamadeus/sounds/179347/) by lolamadeus [F] | CC0 | WAV, 1:19 | Carriage clunks | Some background talking |
| [Interior Carriage Slow Moving Steam Train](https://freesound.org/people/kangaroovindaloo/sounds/442209/) by kangaroovindaloo [F] | CC BY 4.0, credit | WAV, 1:52 | Creaky empty carriage | Credit required |
| Whistles: [d_s478_onboardwhistle](https://freesound.org/people/relwin/sounds/686058/) by relwin, [Train Steam Whistle, Distant](https://freesound.org/people/CHallSmith/sounds/870877/) by CHallSmith, [Steam-Train Molli](https://freesound.org/people/7z7/sounds/277496/) by 7z7, [Steam Whistle](https://freesound.org/people/James2nd/sounds/344526/) by James2nd [S] | CC0 (licence text seen in crawl) | WAV/FLAC, 13–56 s | Whistle and steam vent; replaces the 耳聆网 whistle | Confirm the licence badge at download |
| [Polar Wind](https://freesound.org/people/Fission9/sounds/521820/) by Fission9 [F] | CC0 | WAV, 1:02 | Blizzard bed (synthesised); replaces the Bilibili blizzard tracks | Not a seamless loop |
| [Fireplace Sound loop](https://opengameart.org/content/fireplace-sound-loop) by PagDev; [Fire Crackling](https://opengameart.org/content/fire-crackling) by AntumDeluge [S] | CC0 | WAV / OGG | Stove loop | None noted |
| [wind whoosh loop](https://opengameart.org/content/wind-whoosh-loop) by SketchMan3 [S] | CC0 | OGG | Short wind loop | None noted |
| [Kenney Impact Sounds](https://kenney.nl/assets/impact-sounds) [F] | CC0 | 130 files | Foley hits | Footstep surfaces not listed on the page [U] |
| [Kenney Interface Sounds](https://kenney.nl/assets/interface-sounds) and [RPG Audio](https://kenney.nl/assets/rpg-audio) [F] | CC0 | 100 / 50 files | UI clicks; foley and footsteps | None noted |
| [Sonniss GameAudioGDC bundles](https://sonniss.com/gameaudiogdc) [F] | Sonniss licence: royalty-free, no credit, no redistribution of the sounds, no AI training | WAV, about 207 GB across 2015–2024 | Professional trains, wind, doors, metal, fire | Do not commit raw files to a public repo; licence at https://sonniss.com/gdc-bundle-license/ |

### 6. UI, textures, icons and fonts

| Asset | Licence | Format | Fills | Risk |
|---|---|---|---|---|
| [Old Paper Pack](https://opengameart.org/content/old-paper-pack) by Nia Mi [S] | CC0 | 10 textures, 17.9 MB | Card faces and parchment panels | None noted |
| [Old Parchment Paper](https://opengameart.org/content/old-parchment-paper) by cron; [large parchment texture](https://opengameart.org/content/large-parchment-texture) by Luke.RUSTLTD [S] | CC0 | PNG (1920×1080 for the large one) | Map and background parchment | Dark spots sit badly under text |
| ambientCG [Paper001](https://ambientcg.com/view?id=Paper001)–Paper006 [F via API] | CC0 | PBR sets | Tiling paper grain overlay | Clean paper, not aged |
| [Card Template](https://opengameart.org/content/card-template-0) by Cethiel [S] | CC0 | PNG layers | Card frame starting point | Fantasy filigree; high-res version is on Patreon |
| [Quaternius 3D Card Kit – Fantasy](https://quaternius.com/packs/3dcardkitfantasy.html) [F] | CC0 | FBX/OBJ/glTF, about 50 | 3D diorama cards | Fantasy subjects; free tier 60–70% |
| [Kenney Fantasy UI Borders](https://kenney.nl/assets/fantasy-ui-borders) [F] | CC0 | 140 files | 9-slice panel and card borders | None noted |
| [Kenney UI Pack (RPG Expansion)](https://kenney.nl/assets/ui-pack-rpg-expansion) [F] | CC0 | 85 files | Buttons, panels, sliders | 2014, low resolution |
| [Kenney Board Game Icons](https://kenney.nl/assets/board-game-icons) [F] | CC0 | 250 files | Card and token glyphs | Generic |
| [Fantasy Wooden GUI: Free](https://assetstore.unity.com/packages/2d/gui/fantasy-wooden-gui-free-103811) (Black Hammer) [S] | Asset Store EULA | PNG + PSD | Wood frames with parchment boards | Do not commit |
| Noto Serif SC / Noto Sans SC ([Google Fonts](https://fonts.google.com/noto/specimen/Noto+Serif+SC)); [Source Han Serif 思源宋体](https://github.com/adobe-fonts/source-han-serif) | SIL OFL 1.1 (OFL.txt confirmed in the google/fonts repo [F]) | TTF/OTF | Fallback CJK coverage | 10–25 MB per weight; use a dynamic TMP atlas or a subset |
| [Ma Shan Zheng 马善政毛笔楷书](https://fonts.google.com/specimen/Ma+Shan+Zheng), [ZCOOL XiaoWei](https://fonts.google.com/specimen/ZCOOL+XiaoWei), Long Cang, Zhi Mang Xing, Liu Jian Mao Cao | SIL OFL 1.1 (OFL.txt confirmed [F]) | TTF | Brush titles and location nameplates | Simplified Chinese only; limited glyph sets |

## AI-generated, CC0 (optional)

These fill real gaps, but `design.md` §13 and §15 allow AI models as grey-box only and require provenance logging. All seen through search crawl only [S].

- [Steam Era Railway and Rolling Stock](https://3dassets.dev/packs/steam-era-railway-and-rolling-stock) (3DAssets.dev): 64 GLB models, about 250k triangles. The only free source found with corridor carriages with end gangways, a brake van with a stove chimney, a signal box, water tower, turntable and semaphores.
- [Low-Poly Railway Halt & Steam Train Kit](https://leftitrunning.itch.io/railway-halt-steam-train-kit): 30 models, about 10k triangles, FBX/GLB/OBJ, with station, signal, rail lantern and coal pile.
- [Low-Poly Winter Village & Christmas Market Kit](https://leftitrunning.itch.io/winter-village-christmas-market-kit): snowy pines, sled, lantern, firewood, reindeer.

## Free but with restrictive custom licences

Usable in the game, but the raw files may not be redistributed, so treat them like Asset Store content. None is "personal use only". All [S].

- [Low Poly Winter Nature Pack, 100 assets](https://cenjiyt.itch.io/low-poly-winter-nature-pack-100-free-assets) (Cenji): the best single snow kit found, with frozen lake, ice arch, cliffs and snowy evergreens in FBX and GLB.
- [Low Poly Winter & Polar Expedition Pack, 30 free models](https://dglopez.itch.io/low-poly-winter-polar-expedition-asset-pack-30-free-models) (dglopez): tent, sleeping roll, supply crate, lantern, snowy pines.

## (c) Licence, attribution and git obligations

- **CC0** (Kenney, KayKit, Quaternius, Poly Haven, ambientCG, Nox, the CC0 Freesound and OpenGameArt items): no credit needed and safe to commit. Record the source in the asset ledger `design.md` §15 already requires.
- **CC BY 4.0 / CC BY 3.0** (the Sketchfab picks, game-icons.net, kangaroovindaloo): credit the author, title, source link and licence, and note any changes. A `CREDITS.md` plus an in-game credits screen covers it. game-icons.net suggests "Icons made by {author}. Available on https://game-icons.net". These are fine to commit.
- **SIL OFL 1.1 fonts**: keep `OFL.txt` beside the font, and don't sell the font alone. Committing is fine.
- **MIT shaders**: keep the copyright and licence notice with the code.
- **Unity Asset Store EULA**: the EULA text was not re-read during this research. The standing rule is that Asset Store files must not be exposed in a public repository. Free items should still be added to each teammate's own account. The simplest setup is a gitignored `Assets/ThirdParty/AssetStore/` plus a list of package names and versions for teammates to import. If the repo is ever made public, EULA files already in history would need purging.
- **Sonniss, Cenji, dglopez**: no redistribution of the raw files. Same handling as Asset Store content.
- **Sketchfab**: every download needs a free account. Many CC BY uploads there are ripped or fan IP; the ones spotted were excluded.
- **Excluded**: gfx-station.com and unityassetpack.com (pirated Asset Store mirrors), and a Freesound "blizzard looped" clip whose uploader says it came from an old sound-effects LP.

## (d) Gaps: nothing good found

- **Musk ox.** No free model anywhere. Workaround: the Quaternius bull or the CC BY bison, reshaped.
- **Low-poly survivors in winter clothing.** No CC0 or CC BY rigged set; Sketchfab results were paid or unlicensed.
- **Gangway and vestibule connectors.** Only the AI-generated 3DAssets.dev carriages have them.
- **Period infirmary props** (stretcher, enamel basins, medicine cabinet). Only Poly Haven's modern `medical_box`.
- **Salvage sled, rail jack, frozen-harbour set.** Nothing matched the concept sheets.
- **Cross-hatching shader for URP under a usable licence.** The one implementation found (AnaMaryy/Unity-URP-HLSL-Shaders) has no licence. The team will need to write the hatch overlay.
- **Breath vapour and aurora VFX.** No free URP-ready pack.
- **The 8-step weather icon set and wax-seal trinkets in the game's ink style.** game-icons.net covers the shapes but needs redrawing.
- **Music.** Not vetted. The two HOYO-MiX tracks and Øneheart "Snowfall" have no replacement in this list.
- **Not individually checked.** Poly Pizza beyond mirroring the Quaternius packs, and Pixabay audio.
