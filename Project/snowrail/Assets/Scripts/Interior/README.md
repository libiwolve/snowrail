# T3 carriage cutaway

Scripts, the demo scene and documentation live in `Assets/Scripts/Interior/`. Artwork lives in `Assets/Art/Interior/`. Core, the existing UI scripts and the shared scenes were not edited.

## Status

- `InteriorSystem` implements `IInteriorSystem`, including registration, scene visibility, shared-world rendering and hotspot events.
- `Interior_Codex.unity` is saved and playable, with a main-map fixture, a horizontal cutaway and a storage view.
- The revised carriage uses clearer ink contours and larger passengers. A separate lantern stays warm over the night tint. Window scenery preserves its proportions, and the exterior fixture uses the existing Snowrail train illustration.
- Large hotspot rectangles and developer headings are removed. Object labels respond to hover or keyboard focus; time/weather controls fold away under **World controls**.
- Unity **2022.3.62f3** is allowed following the user's version clarification. The live Play mode acceptance check passed on 2026-09-24. C# also passed a standalone compiler check against the installed Unity assemblies.

## Open and test

1. Open the project with **Unity 2022.3.62f3** and open `Assets/Scripts/Interior/Interior_Codex.unity`.
2. Press Play. Click **Enter carriage**, then **Outside** to return. Arrow keys select controls and Enter activates them.
3. Expand **World controls** in the bottom right.
4. In the main view, click **Midnight**, then enter the carriage. The curtain starts open. Compare with **Noon**.
5. Click **Next terrain** to change the shared hex. Snowfield, mountains and forest have separate drawings. **Next weather** cycles all eight shared weather states.
6. Click the curtain, bed and storage door. Storage has a return button. Each successful action logs and emits one hotspot event.
7. While playing, select **Tools > Snowrail > T3 > Run acceptance check (in Play mode)**. Look for `[T3 CHECK] PASS` in the Console.

The check changes and restores the demo world. It tests scene round trips, midnight set from the main view, the real clock crossing midnight, map queries using `World.CurrentHex`, all weather layers, actual UI raycasts, hotspot IDs, modal input, disabled listeners, repeated enable cycles, moving-train entry and a missing map service. It needs the standalone demo with no real Train/UI/Director implementations registered.

The check waits for a rendered frame after changing visible panels, because newly enabled UI graphics do not yet have a raycast depth. Keyboard activation was also exercised through the running Game view. Automated desktop mouse coordinates did not reach Unity's legacy input position reliably, so physical mouse input is not claimed as a manual verification.

**Tools > Snowrail > T3 > Apply revised artwork** reapplies the layout to this scene. **Create cutaway demo scene** builds it from scratch only if the scene file is absent. **Capture Game view** saves an unmodified runtime screenshot to the system temporary directory and logs its path.

For a batch run with the correct editor, use `-batchmode -projectPath <project> -executeMethod Snowrail.Interior.EditorTools.InteriorSmokeCheck.RunBatch -logFile <log>`. Do not add `-quit`; the check exits with 0 on success or 1 on failure after Play mode initializes.

## Runtime contract

```csharp
Services.Interior.EnterCarriage("passenger-01");
Services.Interior.HotspotClicked += OnHotspot;
Services.Interior.LeaveCarriage();
```

The subscriber must pair its own subscription/unsubscription with `OnEnable`/`OnDisable`.

| Event ID | Visible result | Gameplay ownership |
| --- | --- | --- |
| `curtain` | Opens or closes the curtain | No world mutation |
| `bed` | Shows and logs a rest request | Sleep/time/resource effects belong to the consuming system |
| `storage` | Opens the supply compartment | Inventory belongs to the hand/card system |
| `storage_exit` | Returns to the carriage | No inventory mutation |
| `firebox` | Locomotive: firebox message | Stoking/fuel use belongs to Train/T8 |
| `gauge` | Locomotive: reads boiler fuel, stored fuel, hull, motion | Read-only |
| `coal` | Locomotive: coal bunker message | Fuel stores belong to resources |
| `bunk:<characterId>` / `bunk_empty` | Crew bunks: shows the occupant's health and warmth | Rest/recruitment belong to their owners |
| `stove` | Crew bunks: stove message | Warmth effects belong to T8 |
| `reverse_controls` | Rear locomotive, only once `Train.ReverseLocomotiveUnlocked` | Direction changes belong to Train |

## Interactable rewards

`CarriageInteractableRewards` (on `T3Systems_KeepActive` in `Interior_Codex.unity`) listens to `HotspotClicked` and gives cards for any hotspot that has a `CarriageInteractable` asset. Assets live in `Assets/Data/Interactables/`. Example: `Interactable_Stove` gives **Hot Stew** (`item_hot_stew`) with a 30 s cooldown. To add one, create **Snowrail → Carriage Interactable**, set the hotspot ID and reward cards, and add it to the component's list. Cards go to `Services.Hand`; until T5 registers a hand system, clicks only log a warning.

## Train carriages

Front to back: `locomotive`, `passenger-01`, `bunks`, `reverse-locomotive`. `EnterCarriage(id)` enters any of them from the map; inside the cutaway it walks there instead. The header strip and the footer gangway buttons walk between carriages, and storage blocks walking. All carriages share the night tint, and every window shows the shared terrain/weather.

- Bunks fill with living `IsOnTrain` characters in ID order. `InteriorDemo` seeds two NPCs only when the roster is empty.
- The rear locomotive is the locomotive drawing mirrored. It stays frosted and its hotspot stays silent until the reverse locomotive is unlocked (**World controls > Reverse loco** in the demo).
- **Tools > Snowrail > T3 > Rebuild train carriages** regenerates the three new carriages, using `carriage_locomotive.png`, `carriage_bunks.png` and optionally `bunk_sleeper.png` from `Assets/Art/Interior/` when present and a grey box otherwise. Rebuilding discards Inspector edits on those three; the passenger carriage is only regrouped.
- Hotspot and window positions are fractions of the drawing, set in `Editor/InteriorCarriageBuilder.cs`. The fractions were re-measured from the generated art (2026-10-09). If you regenerate a carriage, re-measure and update them.

`InteriorSystem` reads `GameManager.Instance.State.World` on `WorldChanged`, `TimeAdvanced`, `WeatherChanged` and `TrainEnteredHex`. It keeps no clock/weather copy. `TimeAdvanced` is needed because the current `GameManager` clock does not emit `WorldChanged`. Terrain is queried through `Services.Map.GetTerrain(World.CurrentHex)`. Without a map service, the window explicitly shows that scenery is unavailable.

Scene requests prefer `Services.UI.RequestSceneSwitch`. If only a director is present, they use `Services.Director.PlayTransition` and commit the scene in its callback. With neither available, `SceneSwitchRequested` lets **InteriorDemo only** handle the missing transition. The production controller does not silently install another UI system.

Keep the `InteriorSystem` component outside the `Cutaway` object it hides. It remains enabled to hear scene changes. Registration and every event/button subscription are removed on disable.

## Integration boundaries

- `InteriorDemo` is an explicit test fixture. It supplies a three-stop map only when `Services.Map` is absent and its buttons change the real shared World state. Remove it when connecting to T1/T6/T7.
- The main view in this scene is a fixture, not the unfinished T1 main map. Production scene integration still requires that team's UI/director hookup through the existing interfaces.
- The bottom hand/HUD area is reserved for T5/T6. This task does not replace the teammate's `UI/Interior` scripts.
- Passenger poses are part of the illustration. NPC movement/behaviour is not implemented.
- Snowfield, mountain and forest use drawn landscapes. Other terrain enums have greybox silhouettes ready to replace in the Inspector. Weather is a static presentation layer, not a weather simulation.
- `Tasks.md` is the acceptance source supplied for this task. It references sections 10.3 and 11 but does not contain them, so precise layout sign-off against those sections remains pending.

Colors, the daylight curve, night opacity, carriage IDs, stopped-train restriction and all view/button references are Inspector fields. Generated geometry and button placement are editable scene objects.

## Artwork

The seven PNG assets live in `Assets/Art/Interior/`. Six were generated for this task using the built-in image generation tool on 2026-09-24, including the preserved first carriage and its revised version. `map_train.png` is a copy of the project's existing `Art/Assets/train.png`. The scene uses `carriage_cutaway_v2.png`, with the separate `lantern.png` above its night tint. Every asset and folder has a `.meta` file; preserve these when moving artwork so scene references remain intact.

Direction: rough ink contours, sparse cross-hatching, worn wood/wool, cold muted colors and a small kerosene-lamp accent. The carriage window uses real alpha transparency. Scenery is one atlas with snowfield/mountain/forest in top/middle/bottom thirds, cropped by `RawImage.uvRect` without modifying the source image. Storage has opaque walls so it cannot show baked-in weather inconsistent with the shared world.

These are an initial art pass for review, not final production animation assets.

## Connecting Unity MCP to Codex

The community-maintained [Coplay Unity MCP](https://coplaydev.github.io/unity-mcp/getting-started/install) supports Unity 2021.3 or later, including this project's 2022.3 editor. It is not an official Unity package. No MCP package or Codex configuration was installed by this task.

1. In Unity, open **Window > Package Manager**, choose **+ > Add package from git URL**, and enter:

   ```text
   https://github.com/CoplayDev/unity-mcp.git?path=/MCPForUnity#main
   ```

2. Open **Window > MCP for Unity**, complete its dependency checks, and start its local HTTP server.
3. Select **Codex** in the client configurator and choose **Configure Selected**. See the [client configurator guide](https://coplaydev.github.io/unity-mcp/guides/client-configurators).
4. If automatic configuration fails, register the displayed server URL in Terminal. For the default address:

   ```sh
   codex mcp add unityMCP --url http://localhost:8080/mcp
   ```

5. Restart Codex to load the configured tools. Keep the Unity editor and MCP server running, then ask Codex to list the active scene objects to verify the connection.

## Generation prompts

The built-in image generation tool produced these files. The prompts below are the exact generation and final-edit requests. `map_train.png` was copied from the existing project artwork and was not regenerated.

<details>
<summary>Assets/Art/Interior/carriage_cutaway.png</summary>

```text
Create a production 2D game foreground sprite for SNOWRAIL, a post-apocalyptic survival train crossing a frozen wasteland. Asset type: horizontal side-view cutaway carriage, orthographic side elevation, entire long rectangular railcar visible including roof, thin cut-section end walls, wooden floor, undercarriage and wheels. WIDE 3:1 image, ideally 3072x1024. Transparent alpha background outside carriage AND a large clean transparent observation window opening. Style: Don't Starve inspired scratchy pen-and-ink, hand-drawn uneven thick charcoal contours, angular storybook exaggeration, extensive fine cross-hatching, worn paper/wood/fabric grain, muted cold grey-blue-purple with small amber kerosene lamp accents. Original bundled-up winter survivors, no existing game characters. Layout STRICT: within full image carriage body spans x 2%-98%, y 8%-82%; cutaway roof at y8%, floor y78%; bed with pillow and wool blanket in left section x5%-20% y45%-76%; large rectangular EMPTY TRANSPARENT window x25%-70%, y25%-52%, frame around edge only, absolutely no scenery, sky, curtains, glass haze or occupants inside that opening. Beneath the window: small worn table, thermos, two seated bundled-up tired passengers, x32%-66% y55%-77%. Rightmost storage room partition at x75%, closed tall storage door with handle x80%-92%, y28%-77%, supply crates beside it. Small lamp hung above table, warm pinpoint light only, keep overall diffuse neutral daytime values so Unity can darken it later. Clearly exposed interior; front exterior wall removed. Isolated game sprite, no surroundings, no landscape. NO text, NO lettering, NO symbols, NO UI, NO watermark, NO perspective view, NO glossy 3D, NO smooth gradients. Make the transparent window opening straight-sided and unobstructed for a runtime scenery layer.
```

</details>

<details>
<summary>Assets/Art/Interior/window_scenery.png</summary>

```text
Game texture atlas for SNOWRAIL, a winter survival train game. Three distinct horizontal panoramic landscapes stacked in EXACTLY THREE equal-height rows, each spanning full width edge to edge with no margins or separators. Image aspect ratio 2:1 landscape (e.g. 2048x1024). Top third: open windswept snowfield and distant soft low snowdrifts, NO mountains or trees. Middle third: jagged dark icy mountain range with distinctive high triangular peaks, snow and exposed rock. Bottom third: crooked dense conifer forest silhouettes on snowy ground, no mountains. Each row is independently a wide side-view landscape seen from a train window. The horizon is at 60% of each row's height, upper 60% pale flat desaturated blue-grey sky, lower 40% terrain. Don't Starve-inspired angular pen-and-ink illustration with scratchy uneven black contours and hand-drawn cross-hatched shadows. Cold apocalypse, stark and slightly eerie, matte ink on worn paper grain, reduced palette #e4ebf2 snow, #5b6472 rock, #4a5a50 pines, pale greyblue sky. Diffuse daytime neutral lighting, no sun moon weather particles or aurora (game adds those at runtime). No text, no frame, no grid, no border, no labels, no UI, no train, no watermark. Production background sprite atlas.
```

</details>

<details>
<summary>Assets/Art/Interior/curtain_closed.png</summary>

```text
Production 2D game texture, a single CLOSED CURTAIN of patched wool fabric covering the ENTIRE wide rectangular canvas edge to edge. Aspect ratio 3:1. No border, no rod, no rings, no wall, no scenery, no objects, no text. For a survival carriage in Snowrail's frozen post-apocalypse. Two uneven panels meet in the center with no opening. Don't Starve-inspired rough ink illustration, bold scratchy black contour marks, angular folds, visible cross-hatching with sparse paper texture, desaturated blue grey charcoal fabric with a few sewn patches and frayed edges. Stylized cartoon ink, not photorealistic cloth. Keep middle grey values so it can be darkened in game. Flat orthographic side view. The image will be masked to fit a window.
```

</details>

<details>
<summary>Assets/Art/Interior/storage_room.png, initial generation</summary>

```text
SNOWRAIL game background asset, WIDE 3:1 composition. Interior of a cramped supply storage compartment inside a weathered post-apocalyptic train, viewed straight-on in orthographic 2D side elevation with front wall removed. Full canvas filled by dark wooden back wall and simple metal framing. Crooked timber shelves hold hand-stitched sacks, dented tin food containers, a coiled rope, a few battered wooden crates and water canisters, tools hanging on pegs. No people. No modern plastic or shiny tech. Small kerosene lamp near left edge adds a restrained amber accent. Strong Don't Starve-inspired cartoon pen-and-ink styling: very angular wonky silhouettes, expressive scratchy bold black outlines, coarse cross-hatched shadows, sparse muted cold grey-blue-brown flat colors, gritty worn paper grain, consciously simplified drawings rather than photorealistic rendering. Keep center upper region relatively uncluttered for overlay UI title and lower right uncluttered for a back button. No text, no letters, no signs, no labels, no UI, no watermark. Match a cold survival train in a frozen wasteland.
```

</details>

<details>
<summary>Assets/Art/Interior/storage_room.png, final edit</summary>

```text
Edit this Snowrail storage background only: replace BOTH windows at far left and far right, including visible snowy scenery, with opaque boarded wooden wall panels. There must be NO windows and NO visible outdoor scenery anywhere. Preserve all shelves, supplies, crates, lamp, textures, exact ink style, colors and composition. Full-bleed 3:1 rectangular background. No text or UI.
```

</details>

<details>
<summary>Assets/Art/Interior/carriage_cutaway_v2.png, reference Assets/Art/Interior/carriage_cutaway.png</summary>

```text
Use case: style-transfer. Asset type: transparent PNG foreground for a playable 2D train-carriage cutaway in the frozen survival game Snowrail. Rework the attached carriage as a much clearer, boldly simplified ink-and-flat-color game illustration inspired by Don't Starve. Keep the side-on horizontal cutaway, bed at left, two bundled seated survivors around a table at center, and storage door and crates at right. Change the visual language substantially: angular expressive silhouettes, thick irregular dark ink contours, sparse deliberate crosshatching only in shadow areas, broad quiet flat surfaces, no tiny realistic wood grain or noisy all-over speckle. The people need distinctly readable larger heads and clear postures, exhausted and cold, with light grey wool clothing against darker timber. Cold muted blue-grey and aged paper highlights; desaturated wood. Daylight-neutral base art, lighter and more readable than the attached image; do not bake nighttime shading. Composition: wide approximately 2.5:1 canvas, room fills nearly the entire image, tight on the living area, show a narrow cutaway roof beam, outer vertical posts and floor sill but NO wheels or undercarriage, very little empty margin. All bed/people/door content fully visible. A large simple rectangular window behind the seated passengers occupies roughly x=34%-67% and y=22%-52% of the image; this entire window aperture must be truly transparent, no scenery or glass reflection, and the exterior outside the carriage silhouette also truly transparent. Do not put a curtain over the window. Keep a small hook on the beam above the center table for a separate hanging lamp; do NOT draw the lamp or its glow, these will be separate interactive layers. The left bed has an off-white pillow and slate blanket, the right storage door is tall and crooked with a clear handle. The result should read at thumbnail size as handmade survival-game art with restrained whimsical proportions. No UI, no labels, no lettering, no photorealistic textures, no 3D render, no gradients, no cast shadow outside the silhouette. Deliver one single clean image with genuine alpha transparency.
```

</details>

<details>
<summary>Assets/Art/Interior/carriage_locomotive.png</summary>

```text
Use case: production 2D game sprite. Asset type: transparent PNG side-view cutaway of a steam locomotive for the frozen survival game Snowrail, matching the attached passenger carriage exactly in style, palette, line weight and scale. Inspired by Don't Starve: angular expressive silhouettes, thick irregular dark ink contours, sparse crosshatching only in shadows, broad quiet flat surfaces, cold muted blue-grey iron and desaturated wood, aged paper highlights. Daylight-neutral base art, no baked night shading. WIDE 2.5:1 canvas (2000x800), content fills nearly the whole image, orthographic side elevation, front wall of the cab removed so the inside is visible. Layout STRICT, as fractions of the image: driver's cab on the LEFT spanning x 1%-46%, y 10%-90%, cab roof y 6%-12%. Cylindrical riveted boiler barrel x 45%-97%, y 24%-80%, with iron bands; short smokestack x 86%-92%, y 2%-24% with a little snow on top. Inside the cab: one rectangular cab window x 6%-22%, y 20%-42% whose aperture is TRULY TRANSPARENT (no glass, no scenery); a heaped coal bunker x 4%-24%, y 56%-88%; the boiler backhead plate x 27%-45%, y 12%-88%, with a cluster of two or three round pressure gauges and a regulator lever at x 30%-42%, y 16%-34%, and a heavy iron firebox door at x 29%-43%, y 50%-84%, standing slightly open on an EMPTY DARK mouth with NO fire, glow or flames (the game adds the glow). Floor sill x 0%-100%, y 88%-94%. NO wheels, no undercarriage, no rails, no people. Exterior outside the silhouette truly transparent. No text, letters, numbers on gauges, symbols, UI, watermark, 3D render, gradients or photorealism. Keep it readable at thumbnail size. The image will also be mirrored in-game for a rear locomotive, so avoid anything that only works facing one way.
```

</details>

<details>
<summary>Assets/Art/Interior/carriage_bunks.png</summary>

```text
Use case: production 2D game sprite. Asset type: transparent PNG side-view cutaway of a crew sleeping carriage for the frozen survival game Snowrail, matching the attached passenger carriage exactly in style, palette, line weight and scale. Inspired by Don't Starve: angular expressive silhouettes, thick irregular dark ink contours, sparse crosshatching only in shadows, broad quiet flat surfaces, worn timber walls, patched wool, cold muted blue-grey palette with aged paper highlights. Daylight-neutral base art, no baked night shading. WIDE 2.5:1 canvas (2000x800), room fills nearly the entire image, front wall removed, narrow cutaway roof beam y 4%-10%, floor sill y 90%-96%, outer vertical posts at both ends. NO wheels or undercarriage. Layout STRICT, as fractions of the image: three EMPTY wooden bunks with thin mattresses and folded slate-blue wool blankets, NO people in them (sleepers are added in-game): upper-left bunk x 4%-30%, y 26%-50%; lower-left bunk directly beneath x 4%-30%, y 58%-84%; right bunk x 70%-96%, y 58%-84%. A squat cast-iron pot-bellied stove x 52%-64%, y 42%-86% with a small closed door and only a tiny amber glint, its stovepipe rising straight to the roof at x 56%-60%. One small rectangular window x 34%-48%, y 20%-44% whose aperture is TRULY TRANSPARENT (no glass, no scenery, no curtain). Sparse lived-in details: boots under bunks, a hanging coat, a few hooks; keep the bunk areas and the stove clearly readable and uncluttered. Exterior outside the silhouette truly transparent. No text, letters, symbols, UI, watermark, 3D render, gradients or photorealism.
```

</details>

<details>
<summary>Assets/Art/Interior/bunk_sleeper.png</summary>

```text
Single transparent PNG sprite for Snowrail, matching the attached carriage's Don't Starve-inspired ink style: a bundled-up survivor asleep lying on their side under a heavy patched wool blanket, seen in flat side view, head with a knitted cap on a small pillow at the left, body a lumpy blanket shape. Thick irregular dark ink outline, sparse crosshatching, flat cold grey-blue wool, aged paper highlights, no baked night shading. WIDE 4:1 canvas (1600x400), figure fills the canvas edge to edge, no bed, no mattress, no floor, no shadow. Truly transparent background. No text, UI or watermark.
```

</details>

<details>
<summary>Assets/Art/Interior/lantern.png</summary>

```text
Use case: stylized-concept. Asset type: single transparent sprite for a hand-drawn 2D frozen-train survival game, matching Don't Starve's simple jagged ink-and-paper visual language. One small old kerosene lantern hanging from a short chain, front view, thick uneven charcoal-brown outline, flat muted iron-grey metal, cream glass, a warm amber flame inside. Clear silhouette, sparse crosshatching, no tiny realistic detail. Draw a small irregular translucent pale amber pool of light around the glass, with hand-drawn uneven edge, not a smooth digital bloom. The lantern fills most of a square canvas, transparent exterior, isolated object only, no wall, no room, no ground, no text. Genuine transparent PNG alpha background. Designed to remain warm and visible over a darkened carriage illustration.
```

</details>
