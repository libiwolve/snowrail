# T3 visual research before the next art pass

2026-09-24. This records the inspection before the second art pass. The revised carriage, separate lantern, existing exterior train art, cropped scenery and quieter controls have since been implemented and saved. The Play mode acceptance check now passes; see [README.md](README.md) for the current status. Findings below describe the earlier version.

The next pass should establish a readable illustration of people living inside a frozen train, then build the interactions around that composition. The current presentation gives too much attention to test controls, while the artwork itself is too uniformly dark and detailed.

## What I verified

I inspected the running `Interior_Codex` scene in Unity 2022.3.62f3 through Computer Use, including the maximized carriage view, and compared the PNGs with the scene builder and Snowrail's art guide.

| Finding | Evidence | Consequence |
| --- | --- | --- |
| The opening view uses a grey rectangle for the train. The existing exterior illustration is not used there. | [Builder, main-map fixture](/Users/torres/Developer/school/game-development/snowrail/Project/snowrail/Assets/Scripts/Interior/Editor/InteriorSceneBuilder.cs:65), [existing train asset](/Users/torres/Developer/school/game-development/snowrail/Art/Assets/train.png) | The first view does not represent the supplied artwork or the intended game. |
| The generated carriage art is assigned and visible after entry. | [Carriage image binding](/Users/torres/Developer/school/game-development/snowrail/Project/snowrail/Assets/Scripts/Interior/Editor/InteriorSceneBuilder.cs:109), live Game view | Asset assignment alone has not produced a coherent presentation. |
| Developer headings, test controls, implementation details and a hand-area placeholder surround the drawing. | [Stage labels](/Users/torres/Developer/school/game-development/snowrail/Project/snowrail/Assets/Scripts/Interior/Editor/InteriorSceneBuilder.cs:62), [footer](/Users/torres/Developer/school/game-development/snowrail/Project/snowrail/Assets/Scripts/Interior/Editor/InteriorSceneBuilder.cs:135) | The screen reads as a test dashboard. Large amber controls compete with the lamp. |
| The carriage PNG and its display rectangle are both 3:1. The curtain PNG is 3:1 but its rectangle is about 5.46:1. | [Carriage and curtain layout](/Users/torres/Developer/school/game-development/snowrail/Project/snowrail/Assets/Scripts/Interior/Editor/InteriorSceneBuilder.cs:93), PNG dimensions | The carriage's shallow composition is in the source drawing. The curtain is stretched during display. |
| The scenery atlas rows are about 6:1. They fill a 5.46:1 window and a 3.96:1 map rectangle. | [Scenery implementation](/Users/torres/Developer/school/game-development/snowrail/Project/snowrail/Assets/Scripts/Interior/Editor/InteriorSceneBuilder.cs:188) | Mountains and trees change proportions between views. |
| Hotspot feedback colors a rectangular UI image. | [Button helper](/Users/torres/Developer/school/game-development/snowrail/Project/snowrail/Assets/Scripts/Interior/Editor/InteriorSceneBuilder.cs:316) | Feedback does not follow the bed, curtain or door drawing. |
| The lamp and passengers are baked into the carriage image. One night tint covers the carriage silhouette. | [Artwork](/Users/torres/Developer/school/game-development/snowrail/Project/snowrail/Assets/Art/Interior/carriage_cutaway.png), [world rendering](/Users/torres/Developer/school/game-development/snowrail/Project/snowrail/Assets/Scripts/Interior/InteriorSystem.cs:182) | Interior darkness cannot preserve the lamp independently. |

**VISUAL JUDGMENT:** The source carriage is closer to a detailed, shaded illustration than the simpler ink drawing requested. Passengers, timber, upholstery and storage occupy similar dark values. Surface texture competes with the human silhouettes. The scenery has a baked overcast sky, limiting how convincingly it can represent different weather.

The [local art guide](/Users/torres/Developer/school/game-development/snowrail/design.md:49) already asks for thick contours, hatched shadows, simpler distant silhouettes and brighter subjects. It also says to avoid baking darkness into the base art and to concentrate wear near edges. The implementation did not carry those rules through consistently.

## Methods supported by primary sources

| Source finding | Application proposed for Snowrail |
| --- | --- |
| **SOURCE:** Klei describes learning and simplifying the character model, refining storytelling poses, and building animation from separate symbols and reusable pose assets. [Jeff Agala and Aaron Bouthillier, GDC 2014, pages 6–15](https://media.gdcvault.com/GDC2014/Presentations/Agala_Jeff_2D_Animation_at.pdf) | **PROPOSAL:** Make the seated survivors readable before adding fine texture. Separate only parts that need movement. Do not bake every character and interactive prop into one unchangeable background. |
| **SOURCE:** Darkest Dungeon's creative director links consistent looseness to the game's imperfect mood. He explains that a side view focused attention on characters, whereas wide views weakened claustrophobia and tension. [Chris Bourassa, GDC 2016, pages 9–10](https://media.gdcvault.com/gdc2016/Presentations/Bourassa_Chris_a%20torch%20in.pdf) | **PROPOSAL:** Frame the inhabited room more closely. Reduce the prominence of wheels, roof and empty margins. Use patched cloth, bent supports and distinct postures to describe survival, with fewer equally detailed surfaces. |
| **SOURCE:** Team Cherry's before/after comparisons call out depth, foreground/background scenery and activity farther into the environment. [Hollow Knight: Then and Now](https://www.teamcherry.com.au/blog/hollow-knight-then-and-now) | **PROPOSAL:** Separate outside scenery, back wall, occupants/furniture and foreground frame. Give each plane a different value range. Borrow the depth method, while keeping Snowrail's restrained palette and hatched shading. |

These are production methods to adapt, not evidence that copying another game's palette or adding effects will fix this scene.

## Direction for the next pass

1. **Establish the still image first.** Make small monochrome composition studies at the intended 16:9 presentation size. Keep the horizontal cutaway. The bed, occupants, curtain and storage door must read at 25% scale. Choose a composition before producing a full set of assets.
2. **Simplify the drawing.** Use broad flat values, deliberate uneven contours and sparse hatching in shadow regions. Keep walls quieter than faces and usable objects. Follow the guide's contour-to-detail line-width hierarchy. Retain cold blue-grey snow, ink outlines, worn cloth and a small warm lamp accent.
3. **Use the existing exterior art in its appropriate role.** It is a map-view locomotive with perspective, so it suits the map preview. It should not be stretched into a side-view carriage. Keep the actual T1 main scene integration within that team's ownership.
4. **Remove the test dashboard from the player view.** Hide time/weather test buttons and developer text behind a debug toggle. Preserve the shared hand/HUD area without displaying a large placeholder banner. Keep required time/weather/temperature information available through the team's UI integration.
5. **Make interactions belong to the objects.** Keep generous invisible hit areas. On hover or keyboard focus, show a thin drawn contour and a short action label near the relevant object. Preserve keyboard navigation. Avoid amber rectangles covering the illustration.
6. **Separate lighting and weather layers.** Keep daylight detail in the base drawing. Apply cool interior shade below a separate lamp layer. Mask scenery and precipitation to the window. Separate the sky from terrain silhouettes so clear weather, fog and night do not all inherit the same painted clouds. Continue using shared World state.
7. **Animate only after the still composition works.** Start with a small curtain movement and restrained lamp motion. Add passing scenery only when the train is moving. Character animation requires separately exported art; moving the entire illustration will not create believable NPC behavior.

## Smallest suitable Unity approach

Keep uGUI for this pass. A renderer migration will not repair the composition.

Place the illustration, window layers and hotspots under one proportion-preserving art root. Unity's `AspectRatioFitter` can fit a rectangle inside its parent while retaining its ratio. Parenting all related elements together keeps the picture and click regions aligned. Preserve scenery proportions and crop it through the window mask rather than forcing it into each rectangle. Export the curtain to match the final aperture. [Unity Aspect Ratio Fitter](https://docs.unity3d.com/Packages/com.unity.ugui@1.0/manual/script-AspectRatioFitter.html)

Retain standard Buttons. Use a separate contour image as the Button's target graphic so the built-in hover and selected states reveal the drawn feedback. The transparent hit area can remain rectangular. [Unity selectable transitions](https://docs.unity3d.com/Packages/com.unity.ugui@1.0/manual/script-SelectableTransition.html)

The current Canvas uses Screen Space Overlay, which Unity renders independently of a camera. Adding a scene light will not illuminate this existing UI artwork. Use authored tint and lamp layers now. Consider SpriteRenderers with URP's 2D Renderer only if later requirements need moving lights, independently lit characters or dynamic shadows. [Unity Canvas](https://docs.unity3d.com/Packages/com.unity.ugui@1.0/manual/class-Canvas.html), [URP 14 2D lighting](https://docs.unity3d.com/Packages/com.unity.render-pipelines.universal@14.0/manual/Lights-2D-intro.html)

## Review criteria before calling another pass ready

- Capture the actual Unity Game view at 1600×900 and 1280×720, plus a narrow docked preview. Compare the same frame with the composition study.
- At 25% scale, identify occupants, bed, curtain and storage without permanent labels. Their silhouettes should survive a grayscale check.
- Inspect noon and midnight. Night must be visibly darker while the lamp and usable objects remain readable.
- Compare snowfield, mountain and forest windows with shared state. Scenery must retain its proportions and remain inside the aperture.
- Inspect hover, keyboard focus, curtain open/closed, storage entry/exit and return to map in the rendered game.
- Preserve the original T3 functional checks. The last live acceptance run failed a ReturnToMap raycast assertion; this research does not resolve or override that failure.

The next deliverable should be a single composed visual trial before another full scene pass. No shader system, new render pipeline or extra gameplay systems are needed to evaluate that trial.
