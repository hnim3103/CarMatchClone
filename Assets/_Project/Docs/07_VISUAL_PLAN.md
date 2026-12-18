# 07. Car Match visual plan

## 1. Art direction

Build a pocket-sized toy parking lot. Give each car a wide bonnet, rounded corners, a short cabin and chunky wheels. Put two expressive headlight-eyes and a small grille-mouth on the front facing the tray. Leave the windshield plain. Draw the face ourselves, with its own proportions and expressions. Do not copy Pixar/Disney “Cars” or use art, code, sound or logos from the original Car Match game.

Keep the ten gameplay colours in `Art.ColourOf(letter)` (A B C D E F H I J K). Give each car a large uninterrupted patch of body colour. Use muted slate for road and tray, darker walls, and pale text on neutral UI panels. Reserve the blinking red slot for the existing tray warning.

Keep decision 26’s orthographic camera tilted 30° toward the player and the board flat. Use one warm directional light, neutral ambient fill and matte URP Simple Lit materials. Start without outlines. At 540 × 960 reference resolution, judge the design from a screenshot scaled to 367 px wide. Each car is only about 35 px across. Two distinct eyes and a mouth should survive that reduction.

Decision 25’s playable view is the baseline. All rules stay in Core. The view reads state and reacts to events. Each implementation change gets its own branch, passing EditMode tests and a user Play test before push. Include Unity-generated metadata for shipped assets and record AI-assisted implementation work in the root AI log. Paths below are relative to `Assets/_Project/` unless marked as repo root.

## 2. Asset manifest

Budgets are targets for the recommended public-repo option. “Own” means original project work. The implementer can generate the listed art with scripts.

| Asset | Source | Budget | States or variants | Maker | Licence | Current status |
|---|---|---|---|---|---|---|
| Car body | Blender | 1 mesh, 300–800 tris including wheels, 0.8 × 0.8 footprint, bottom-centre pivot | 2 slots, Body and Trim, 10 body tints | Modeller | Own | Cube today |
| Face | Original drawing on front quad | 256 × 128 atlas, five padded 64 × 64 frames, 2 tris | Idle, happy, worried, excited, sad | Artist | Own | Planned |
| Wheels | Blender, joined into body mesh | 4 inset wheels, 8 sides each, within body budget | Static, dark Trim | Modeller | Own | Planned |
| Road tile | Code | 1 shallow 0.96 × 0.96 slab, 12 tris | Open road | Implementer | Own | Cube exists |
| Wall | Code | 1 raised block under 1 cell, ≤48 tris | Wall | Implementer | Own | Flat tile exists |
| Garage and count | Code | ≤100 tris per door, 1 TextMesh | Door faces exit cell, live count including 0 | Implementer | Own | Tile and count exist |
| Tray slot | Code | 1 recessed-looking pad, ≤36 tris | Empty, occupied, last-slot warning | Implementer | Own | Slot and blink exist |
| Optional verge prop | Kenney CC0 pack | 1 bush or bollard, ≤150 tris | Static, outside grid | Artist selects | CC0 | Optional |
| Menu background | Code | 1 vertical gradient, 2 × 64 texels | Static | Implementer | Own | Planned |
| Play button | uGUI and TMP, original skin | 1 sliced 64 × 64 sprite | Normal, pressed | UI implementer | Own skin | Planned |
| HUD buttons and booster icons | Original drawings, IMGUI | 1 sliced skin, four 32 × 32 icons | Undo arrow, Shuffle arrows, + Slot outline, Magnet horseshoe, use counts and disabled state | UI implementer | Own | Text buttons exist |
| Result panel | Code and shared HUD skin | 1 panel at 412 × 200 reference px | Win, loss, reward line, reset confirmation | UI implementer | Own | IMGUI panel exists |
| Optional display font | Google Fonts, Lilita One | 1 TTF, 1 TMP atlas ≤512 × 512 | Title and Play | UI implementer imports | SIL OFL 1.1 | Use default font first |
| Triple pop | Code particles | 1 short burst of 6–10 quads | One burst per cleared triple | Implementer | Own | Shrink/pop exists |
| App icon | Original front-car drawing | 512 × 512 master | Square, readable at 48 px | Artist | Own | Optional |

**Public repo licence decision.** The standard Unity Asset Store EULA permits distributing assets embedded in a built game. Committing the source models, textures, shaders or package archives to this public GitHub repo would redistribute the assets themselves. Check the specific pack terms before use. Credit every free asset used in the root README with its author, pack, link and licence. [Unity Asset Store EULA, Appendix 1 §2.2](https://unity.com/legal/as-terms)

- **A (recommended).** Generate our car in Blender. Use original UI and code-built scenery, with Kenney CC0 props if needed. If using Lilita One, take the TTF and OFL.txt together from Google Fonts. [Kenney licensing](https://kenney.nl/support) · [Lilita One source and licence](https://github.com/google/fonts/tree/main/ofl/lilitaone)
- **B.** Keep Store content local. Ignore its complete folders, metadata and any derived files in the root `.gitignore` before import. Keep optional references out of shared scenes. Explain the local setup and fallback cubes in the README, then open a clean clone in Unity and press Play to verify the fallback.
- **C.** Make the repo private only if the submission owner approves changing the public-access requirement. Limit source access to appropriately licensed collaborators and arrange grader access. Privacy alone does not grant asset-sharing rights.

The user must choose A, B or C. The downloaded packs are outside the project. SimplePoly City has long vehicles that need reshaping for square cells. Pandazole has road props and a toy car. Toon Shaders Pro, the skybox, Violet/Farm UI skins and Airy tweens are optional local alternatives under B or C. The recommended plan needs no Store import or ProBuilder.

## 3. Menu scene

**Build.** Extend `Car Match > Create Game Scene` in SceneSetup to regenerate both scenes after its existing save prompt. Preserve the Game controller setup. Replace the current single-scene build list with enabled Menu (0), Game (1). In Menu use a screen-space uGUI Canvas scaled to 540 × 960, the gradient, a TMP title “Car Match” and one large Play button. Wire one click to load Game. Let GameController restore the saved level. Use an EventSystem with InputSystemUIInputModule and assigned UI actions for mouse and touch. Use the installed uGUI/TMP and New Input System only.

**Files touched.** `Scenes/Menu.unity`, `Scenes/Game.unity`, `Scripts/Editor/SceneSetup.cs`, `Scripts/Editor/CarMatch.EditorTools.asmdef` (UI, TMP and Input System references for the generator), `Scripts/Game/MenuController.cs`, `Art/UI/` for the skin, and root `ProjectSettings/EditorBuildSettings.asset`. Use a TMP font asset with the required glyphs.

**Done when.** Run the editor command twice. Build Profiles lists Menu then Game once each. Enter Play from Menu at 9:16. One simulated touch opens the saved level once, cars accept taps, and the Console stays clear. Direct Play from Game still works.

## 4. Car model and expressions

**Build.** In Blender 5.1 generate a bevelled body, low cabin and inset wheels to the manifest budget. Apply transforms and triangulate on FBX export. Use metres and include only the selected mesh. Regenerate with `blender -b -P Tools/Blender/make_car.py` from the repo root (executable under `C:\Program Files\Blender Foundation\Blender 5.1`). Import at scale 1 with unit conversion, imported normals, no rig, animations or colliders. Assign shared Body and Trim materials in the prefab. Mount the face on a separate small quad with one shared atlas material. Angle it slightly upward if the grille disappears at phone size.

BoardView.Show currently creates one cube per fixed car ID. Load one optional car prefab from Resources, instantiate it under the level root per ID, and keep the primitive path if absent. Use a unit-scale CarView motion root with a visual child. Map the model footprint to local XY, height toward local −Z and nose toward local −Y (the tray). Seat its base on local z = 0.21 and centre its projected silhouette in the cell. Replace the current cube-specific scale and Seat calculations for this prefab. Preserve the existing 0.78 × 0.8 × 0.26 cube dimensions on the fallback path.

Set the Body slot’s `_BaseColor` with a per-renderer, per-slot MaterialPropertyBlock using `Art.ColourOf(state.ColourOf(id))`. Keep Trim and face neutral. Change atlas frames by UV offset on the face renderer. Keep the existing plane-based tap test, drive completion callback and garage parking lock.

| Existing signal or view moment | Display |
|---|---|
| Created, placed or reused | Idle, normal scale |
| BoardView.OnCarTaken | Happy on the accepted car during its drive |
| GameController.OnBlocked → BoardView.Shake | Worried for the existing shake |
| TripleCleared → BoardView.Merge | Excited on those three IDs during landing and convergence |
| GameController.OnLost | Sad on visible cars through the result screen |

Restore idle when transient feedback ends. Loss takes priority over timers and excited takes priority over happy. Clear old expression timers and restore scale on a new level or reuse. Use the IDs supplied by Core for the triple.

**Files touched.** Root `Tools/Blender/make_car.py`, `Art/Models/Car.fbx`, `Art/Materials/`, `Art/Textures/CarFaces.png`, `Resources/Visuals/Car.prefab`, `Scripts/Game/{BoardView,CarView,GameController}.cs`.

**Done when.** At 9:16 the car fits inside every cell, points at the tray and has visible eyes and grille in a 367 px screenshot. In Play, tap an open car, tap a blocked car, make a triple, lose and retry. Observe all five frames and normal scale on retry. Double-tap a departing garage car and tap a cell edge to verify the same car selection and parking lock as V5.5. Test Play once with the prefab absent.

## 5. Board, tray, garage and background

**Build.** Style the existing geometry in BuildBoard and BuildSlots. Use a flat road, a raised wall with a light top edge and a garage with a dark opening facing its front cell. Place the existing count above the lintel, visible to the camera. Keep the seven tray pads and last-slot red blink at 6/7. Leave the waiting row visually empty until cars arrive. Use Layout.Fit’s solid background, one warm key light and ambient fill. Only place optional props outside the board, tray and HUD.

**Files touched.** `Scripts/Game/{BoardView,Art,Layout}.cs`, `Scripts/Editor/SceneSetup.cs` and regenerated `Scenes/Game.unity` for lighting. If using a CC0 prop, also its files in `Art/Props/` and root `README.md`.

**Done when.** In Play on a level with a garage, its count falls as a car exits and stays readable at zero. Walls are distinct from open roads. Reach 6/7 and observe only the final pad blink. Use + Slot and tap a waiting car. Compare small and large grids at 9:16 for clipping and obscured cars.

**As built (16 Dec).** A tiled slate ground surrounds a warmer paved plaza. Low cream curbs trace road boundaries and walls. One rounded tray has seven places and six dividers. Only the last place flashes at 6/7, and waiting cars park directly on the ground.

## 6. HUD restyle

**Build.** Keep IMGUI for the game HUD through V7. Reuse its existing button rectangles, Layout.Scale, Layout.Margin and Hud.Contains. Draw the four icons with their names and live use counts. Use strong text contrast and a visibly dim unavailable state. Reuse a sliced panel skin for win, loss and reset confirmation. Keep Retry, Next, reward text and Start over wired to their existing actions. Cache textures and styles outside the per-frame drawing path.

**Files touched.** `Scripts/Game/Hud.cs`, `Resources/Visuals/UI/` for skin and icons. If the optional display font is selected, add `Art/Fonts/` with its OFL, generate the menu TMP font asset and credit the root README.

**Done when.** In Play press each booster while available, check its count after use and try a dim button. Taps on the HUD never take a car behind it. Win and lose, verify the appropriate actions and reward line, then open Start over and cancel. Labels and digits fit at phone width.

**As built (16 Dec).** The level pill, captioned round controls, four illustrated booster buttons and ribbon panels use original Pillow art. Counts sit in corner badges. IMGUI draws the controls at the same reference rectangles used by the Input System.

## 7. V6 feel pass

**Build.** Keep the existing blocked shake. Add a brief squash to the visual child on arrival and restore its base scale before the next move. Emit one small code-driven burst at the middle tray target when Merge calls Pop. Preserve the existing landing, convergence, pop and tray-close order. Optional icon work uses the same original face.

**Files touched.** `Scripts/Game/{CarView,BoardView}.cs`. For the optional icon only, `Art/UI/AppIcon.png` and root `ProjectSettings/ProjectSettings.asset`.

**Done when.** In Play, rapid taps and consecutive triples produce one burst per triple, cars finish at their original proportions, and Retry clears leftover particles. If the icon ships, inspect it in Player Settings at small size. Tune timing with the two V6 players.

## 8. Validation and build

**Build and test.** Make the deferred V0 trial WebGL build before optional artwork. Repeat these checks on the release candidate in Unity 6000.4.7f1 with URP. Use Gzip, Decompression Fallback and a 540 × 960 default canvas. Target **under 30 MB compressed** for the total initial game download, measured on a cold load in browser Network tools. Trim unused assets or reduce textures if over budget.

**Files touched.** Record device, build size, results and V6 playtest observations in `Docs/05_TEST_PLAN.md`. Build output goes outside Assets. Change Player Settings only if required for the WebGL settings above.

**Done when.**

- Test Runner > EditMode > Run All passes. In Device Simulator at 9:16, play through the menu if shipped, all five levels, boosters and results. Resize the viewport. Counts, faces, tray and HUD remain visible, and boundary taps select the expected cell.
- For M4, use an unsaved Editor preview of ten cars tinted from A B C D E F H I J K under game lighting. View the screenshot at 367 px wide on a real phone in normal light. Have a tester match each car to its colour sample. Keep the five-colour level limit. If colours are confused, trial V6’s distinct roof symbol per letter and repeat the check in greyscale.
- Open the hosted WebGL link on a real phone. Test touch, a busy level and a triple at 30 fps or better, reload and check saved progress. Record compressed size. Cover desktop Chrome, Android Chrome and iPhone Safari per the test plan. Have two new players try level 1 without instructions.

## 9. Execution order and cut line

Estimates are hands-on hours. The sections above group related files. Follow the order below when scheduling. Trial builds and playtests have priority over art.

| When | Work in value order | Hours |
|---|---|---|
| 16 Dec, after current V5 work | Choose licence path. Trial WebGL on phone with the existing cubes (§8). Fix launch or tap failures first. | 0.75–1.5 |
| 16 Dec or early 17 Dec | Minimal menu (§3). Test menu-to-game in Play and WebGL. | 0.75–1.25 |
| 17 Dec, V6 | Run the two-player session and phone readability checks (§8). Fix blocking readability or control issues in the existing view. | 1.5–2 |

**CUT LINE — ship here if time runs short.** Ship the tested menu, coloured cubes, current board, garage counts, tray warning, IMGUI controls and existing shake/merge/pop. If the menu misses its check, use the tested Game-only build. Protect all five levels, the solver, Core rules and the working web link.

| Remaining V6 time only | Work in value order | Hours |
|---|---|---|
| First | Original car prefab, headlight faces and expression checks (§4). Start only with enough time for its phone check. | 2–3 |
| Next | Garage, road and tray contrast (§5), then HUD icons and panel (§6). | 0.75–1 + 0.75–1 |
| Last | Squash and triple particles (§7). Roof symbols if M4 needs them. Decorative props, font and app icon come last. | 0.5–0.75 for effects, up to 1 for extras |

Freeze visuals before V7 on the evening of 17 Dec. Reserve 1–2 hours then for the final §8 checks, credits and submission build. Use the morning of 18 Dec for fixes and submission only. APK if time permits. Internal submission target **12:00 on 18 Dec 2026**, hard deadline **17:00**.

## 10. Decisions (accepted by the user on 16 Dec: decisions 27–30)

| User choice | Proposal pending approval |
|---|---|
| Public-repo licence path | Choose A, own Blender car and original or CC0 props. B keeps Store files local. C requires approval for private submission. |
| Face placement | Approve headlight-eyes and a small grille-mouth on the tray-facing front. Judge one car at 35 px before modelling variants. |
| Toon or simple lit | Use URP Simple Lit, warm key and ambient fill, without an outline. Reconsider toon only after a phone comparison and licence choice. |
| IMGUI or uGUI for gameplay | Keep styled IMGUI through submission. Use uGUI + TMP for Menu. Revisit a full HUD migration after V7. |
