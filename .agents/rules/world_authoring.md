# Block Blast - World Content Authoring Standards

Rules for building and registering new worlds that work with the project's existing scenes, services, and assets. The baseline is `Assets/Scenes/WorldContent/World_Default.unity`; verify sample values against the current scenes and code before using them.

## 1. Scope and Related Rules

* Apply these rules when creating, duplicating, replacing, or editing world content scenes, environment layouts, Lobby/Play visuals, and world selection configuration.
* Follow [standards.md](standards.md), [plans_and_tools.md](plans_and_tools.md), and [asset_optimization.md](asset_optimization.md). Depending on the scope, also read [architecture.md](architecture.md), [events.md](events.md), [dotween.md](dotween.md), [visual_effects.md](visual_effects.md), [shaders.md](shaders.md), [modeling.md](modeling.md), and [portrait_ui.md](portrait_ui.md).
* Distinguish the **current runtime contract**, **project authoring conventions**, and **manual checks** below. Do not assume the current validator checks every convention or visual quality.
* Follow file ownership, Editor access, and shared-resource coordination requirements in `AGENTS.md`. Do not independently edit scenes, prefabs, materials, Build Settings, catalogs, or server configuration owned by another chat.

## 2. Scene Responsibilities and Loading Flow

| Component | Current responsibility |
| --- | --- |
| `BoostrapScene` / `SceneServices` | Initializes shared services, including navigation, world, and cloud customization. |
| `WorldScene` | Shared camera, two camera poses, lighting, global volume, and camera transition service. |
| `LobbyScene` | Lobby controller, colliders/input for the four buttons, and overlays. |
| `PlayScene` | Grid, gameplay, spawning, score service, Pause input, and panels. |
| `World_<Theme>` | Replaceable world-specific visual content: shared environment, Lobby visuals, and Play visuals. |

`GameSceneNavigator` loads `WorldScene` and either `LobbyScene` or `PlayScene` additively, sets `WorldScene` as the active scene, and asks `WorldManager` to prepare the selected world before completing the route. `WorldManager` loads the content scene additively using its catalog path. When changing worlds, the manager checks the new root/ID and presentation, then unloads the old scene; if the new presentation fails, the manager attempts to restore the old presentation.

* Worlds **MUST** be built as content scenes; do not duplicate the shared camera, gameplay systems, `WorldManager`, or shared services into each world.
* A content scene owns and controls only the world's presentation. Gameplay, game rules, and input remain in their respective scenes/features; do not create direct dependencies on objects in another scene.
* Use the existing route, readiness, and world-change systems. Do not load worlds through a separate path that bypasses `WorldManager` checks or lifecycle management.

Implementation references: `Assets/Scripts/Features/GameFlow/Navigation/GameSceneNavigator.cs`, `Assets/Scripts/Features/WorldCustomization/WorldManager.ContentLoading.cs`, and `UnityWorldContentSceneLoader.cs` in the same directory.

## 3. Content Scene Contract

### A. Root and Groups

1. By convention, place the scene at `Assets/Scenes/WorldContent/World_<Theme>.unity` and use its exact project-relative path in the catalog.
2. Create **one** `WorldContentSceneRoot` on a root GameObject in the scene. The current loader checks only root objects, takes the first component it finds, and only then checks its ID; it does not search children. `_worldId` must match the catalog's `WorldDefinition` ID; use the same spelling and lowercase letters everywhere.
3. Assign three distinct GameObjects to `_worldObjects`, `_lobbyObjects`, and `_playObjects`, and assign `WorldVisualManager`. Place the groups as sibling children of the root to avoid nested activation states. The object names below are conventions, not runtime name lookup requirements.
4. Place all presentation objects requiring lifecycle management within the three groups; avoid independent visual roots that remain active when the presentation is `None`. `WorldContentSceneRoot` and `WorldVisualManager` must remain active while the groups are disabled.

```text
WorldContentRoot                  [WorldContentSceneRoot, WorldVisualManager]
├── WorldObjects                  [shared environment, transition VFX]
├── LobbyObjects                  [four button visuals and feedback, Lobby title/props]
└── PlayObjects                   [score view, Pause visual, Play decorations]
```

| `WorldContentPresentation` | WorldObjects | LobbyObjects | PlayObjects |
| --- | --- | --- | --- |
| `None` | Off | Off | Off |
| `WorldAndLobby` | On | On | Off |
| `WorldAndPlay` | On | Off | On |

The root's `Awake` sets the presentation to `None`; do not rely on active states saved in the Editor as runtime states. When the world is disabled or unloaded, visuals must stop and reset according to their lifecycle. See `Assets/Scripts/Features/WorldCustomization/WorldContentSceneRoot.cs`.

### B. Wiring and Readiness

| Presentation | Conditions currently checked by the system |
| --- | --- |
| Both | Three non-null group references; a `WorldVisualManager`; root ID matches the selected world. |
| Lobby | `LobbyWorldVisualSignalReceiver` is configured correctly and registered with Lobby; `WorldPlayTransitionVfxController` is active, has a view, and its transition service is registered and ready. |
| Play | `WorldScoreView` is assigned and has both `_scoreText` and `_bestScoreText`. |

* The Lobby receiver must have **exactly four** bindings: one each for `Play`, `Customization`, `GameCenter`, and `Settings`, with a `FeedbackView` for each. Assign `LobbyWorldButtonsExitView` and the corresponding feedback views. Verify registration with `LobbyController`, not just non-null Inspector fields.
* Wire `WorldPlayTransitionVfxController` and its `PlayTableFogTransitionView` through `WorldVisualManager`; place the transition under a group active in both Lobby and Play. Configure the view's transforms and particles so the table cover and reveal effects actually work: readiness currently checks only that the controller is active and the view is non-null, not effect quality.
* Place `WorldScoreView` in the Play group and assign the correct current-score and best-score text. Score service and data synchronization remain the responsibility of the existing system.
* To provide Pause feedback like the default world, assign `PlayWorldVisualReceiver` and `PlayWorldPauseFeedbackView`; this is **not** a current Play readiness condition. An `IWorldGameplayReactor` is optional: if used, assign it to `_reactorComponents`, handle presentation signals, and reset it when changing/unloading a world; do not change game rules.
* Use `WorldRockRiseEntranceView` only when appropriate for the theme; the component currently requires exactly three distinct rock transforms. Rocks or an equivalent effect are not mandatory for every world.

Verification references: `WorldVisualManager.cs`, `LobbyWorldVisualSignalReceiver.cs`, `WorldPlayTransitionVfxController.cs`, `WorldScoreView.cs`, and `WorldRockRiseEntranceView.cs` under `Assets/Scripts/Features/`.

### C. Mandatory World-Themed Navigation and Score Panel

Every non-default world, whether newly created or being revised, **MUST** adapt its world-owned Lobby navigation and Play score panel to the world's visual theme. Changing only the surrounding environment, leaving copied `World_Default` visuals unchanged, or renaming default objects does not satisfy this requirement.

* **Lobby navigation:** Restyle all four `Play`, `Customization`, `GameCenter`, and `Settings` button visuals, together with their shared navigation tab/backing and supporting decorative elements, so they form a coherent set that visibly belongs to the world. Keep the action labels recognizable and legible in normal and pressed states and during the exit transition.
* **Play score panel:** Restyle the panel frame/backing and supporting visual elements for both current score and best score to match the same world theme. Keep both values readable, correctly wired, and visually consistent with the themed Lobby controls.
* Existing `World_Default` objects and prefabs may be used as a structural starting point, and existing assets may be reused or recomposed. The finished navigation set and score panel must be intentionally adapted through suitable shapes, materials, colors, and/or themed details; do not ship them with their default appearance unchanged. Object or prefab names alone do not determine whether a visual has been adapted.
* Preserve the existing Lobby action bindings, hitboxes, press/exit feedback, `WorldScoreView` text references, score updates, and layout. Do not modify shared default prefabs, materials, or other worlds as a side effect; follow [asset_optimization.md](asset_optimization.md) and [shaders.md](shaders.md) for reused assets and materials.
* Verify the themed controls and score panel in the actual Lobby and Play views. Capture comparable images of `World_Default` and the new world at the same viewport and states, inspect all four buttons and both score values, and test the button feedback and transition. A passing runtime readiness check alone does not establish visual compliance. Record the result as `blocked` if the required visual inspection cannot be performed.

## 4. Layout, Input, and Camera

* The four Lobby button visuals must match the **hitboxes and actions owned by `LobbyScene`**. The Pause visual must match the hitbox owned by `PlayScene`. Do not independently add duplicate collider/input systems to a content scene; decorative colliders must not block interaction raycasts.
* In the `World_Default` baseline, the parent has an identity transform and the button visuals have these local positions: Play `(0, 0.52, 6.75)`, Customization `(0, 0.52, 3.4)`, GameCenter `(0, 0.52, 0.6)`, Settings `(0, 0.52, -1.96)`. These are **reference points**, not runtime requirements or guarantees for every size/parent. Check the visual, collider, layer, viewing angle, and actual hit area for each world.
* The `PlayScene` baseline places the Grid instance at approximately `(-0.07211, -0.63377, 4.73352)`; the Grid prefab collider measures approximately `8.15 × 8.15` on the XZ plane. Build the environment around the board, keeping the board, block tray, score, and Pause area unobstructed. Recheck transforms, dimensions, and clearances against the actual scene; do not treat these values as an immutable contract.
* **Mandatory 8×8 board prominence and contrast:** The complete central 8×8 board **MUST** be the strongest visual focal point in Play and stand out clearly against the surrounding terrain while staying true to the world's own palette and atmosphere. Because the shared `GridManager` in `PlayScene` currently owns gameplay logic and input colliders without providing a visible 3D board surface (`0` child renderers), every world **MUST** provide a dedicated, consolidated world-owned **8×8 Board Deck, Framing Curb, and Outer Perimeter Boundary** under `PlayObjects` (unless a future shared board renderer is explicitly introduced).
  * **Alignment baseline:** In the current `GridController` baseline (`StartX = -3.5`, `StartZ = 1.5`), cell `(0, 0)` centers at `(-3.5, -1.0, 1.5)` and cell `(7, 7)` centers at `(+3.5, -1.0, 8.5)`, giving an exact `8.0 × 8.0` playable footprint spanning `X ∈ [-4.0, +4.0]` and `Z ∈ [+1.0, +9.0]` (center `(0.0, -1.0, 5.0)`). Always re-verify these coordinates against `GridController.cs` and `PlayScene.unity` before authoring.
  * **Same-vibe tonal contrast and perimeter fences:** Highlight the 8×8 board using a **brighter, higher-luminance alternating 8×8 checkerboard in the world's own color family** over the slightly deeper outer world checkerboard floor (for example, sunlit pastel cream/strawberry-pink cells over muted rose-pink terrain, or brighter cream-sand over golden sand) rather than an unrelated dark slab, AND anchor the outer cells with **world-themed 3D perimeter fences or barriers** immediately outside the board perimeter (`X ≈ ±4.35`, `Z ≈ +0.68`, mirroring `World_Default`'s six `fence_4` boundaries). Keep busy props, tall trees, and animated decorations strictly outside the `8.0 × 8.0` board, perimeter fence corridor, and lower block-spawn tray (`Z < 0.5`).
  * **Consolidated geometry and zero raycast interference:** Place the board deck's top face slightly above the surrounding ground (for example, `Y ≈ -0.985` when surrounding checkerboard terrain sits at `Y = -1.03`) to prevent z-fighting and shadow-map acne while remaining flush beneath placed blocks (`Y = -1.00`). Author the 8×8 checkerboard surface and border as a single consolidated low-poly mesh sharing a palette material, disable shadow casting on flat floor/board deck receivers (`receiveShadows = true`), include **zero colliders** on decorative/ground/board/fence props so gameplay drag/drop raycasts are never obstructed, and accomplish all contrast purely through world-owned presentation without altering shared `GridController`, gameplay rules, camera poses, or shared materials used by other worlds.
* Build and inspect under the shared camera and lighting in `WorldScene`. The baseline uses a perspective camera with an FOV of approximately `25.62°`; the camera moves between Lobby and Play. Check both poses and the entire transition: decorations, backgrounds, text, and VFX must not obscure the board/buttons or reveal unwanted empty areas.
* Check the `9:16` portrait baseline, long screens at `19.5:9`/`20:9`, and tablets according to [portrait_ui.md](portrait_ui.md); interaction areas and text must remain visible and must not be obscured by UI or safe-area constraints.

## 5. Asset Reuse and Optimization

* Before building, review prefabs in `Assets/Prefabs/Worlds/DefaultWorld/`, the transition `Assets/Prefabs/VFX/Transition/VFX_PlayTableFogCurtain.prefab`, and models in `Assets/Art/LeapLand/fbx/` and `Assets/Art/Kaykit/`. Choose assets appropriate for the theme and camera; component prefabs do not replace the content scene's root contract and wiring.
* Prefer existing materials, meshes, textures, and VFX; preserve references/GUIDs and do not edit shared resources without coordination. Follow the asset-type workflow in [asset_optimization.md](asset_optimization.md) and the relevant shader/model rules when making changes.
* Limit moving objects, particles, shadows, and transparent overdraw according to the actual scene; set budgets based on purpose and device instead of treating `World_Default` counts as safe limits.
* Use the Unity Profiler/Frame Debugger and target devices when making claims about draw calls, FPS, RAM, or rendering cost. Distinguish static configuration from PlayMode observations and device measurements.

## 6. Catalog, Build, and Release

1. Add the scene to `ProjectSettings/EditorBuildSettings.asset` through the appropriate Unity workflow; the current loader uses `SceneManager.LoadSceneAsync(path, Additive)`. Preserve the order/indexes of scenes used by `Assets/ScriptableObjects/GameFlow/GameSceneRouteCatalog.asset`, or coordinate updates if they must change. Verify the scene exists and is enabled in Build Settings; the catalog validator only checks that the path is non-empty.
2. Add a `WorldDefinition` to `Assets/ScriptableObjects/WorldCustomization/WorldCatalog.asset`: ID, display name, preview sprite, minimum client content version, requirements, and content scene path. The ID must match `^[a-z0-9][a-z0-9._-]{0,63}$`, be unique in the catalog, and match `_worldId`; do not arbitrarily change published IDs.
3. `ClientContentVersion` and the minimum version must be appropriate for the client build that actually contains the scene. The catalog currently supports up to 64 worlds, 16 requirements per world, and 256 requirements across the catalog. Requirement IDs must be unique across the catalog; progress sources must belong to `WorldProgressSourceIds`, and targets must be greater than 0. The default world must exist, have no requirements, and be compatible with the client version.
4. To make a world selectable in the actual UI, coordinate synchronization of the client catalog with server content/rollout configuration: ID, requirement ID, progress source, target, version, and content hash. Enable the world only when the corresponding client is ready. Check unlock, selection, cache/offline state, and local application. Do not treat adding local assets as a server release.
5. The exporter `Assets/Scripts/Features/WorldCustomization/Editor/WorldCustomizationServerCatalogExporter.cs` creates two configuration files in `CubePuzzle3DPlayerData/Project/WorldCustomization/Config/`. The current menu command overwrites the destination files, uses server catalog version `1`, and generates a default rollout with only the default world active. Before exporting or deploying, coordinate with the owner, preserve existing rollout decisions, review version/hash, and confirm the new world is active according to the release plan.

The local `WorldManager` selection store persists only for the session; the cloud snapshot/selection applier participates in restoring selection across sessions. Do not claim selection is durably saved without checking that flow.

## 7. Acceptance Checklist

Run checks appropriate to the change according to [standards.md](standards.md); only the chat assigned the Editor turn may control Unity. Record `pass`, `pending`, or `blocked` with evidence; do not mark checks successful if they were not run.

| Check | Criteria |
| --- | --- |
| Scene contract | Exactly one content root at scene root level; correct ID, three groups, and visual manager; no missing references. |
| Readiness | Lobby registers all four feedback views and the transition service; Play has both score texts; required visuals work when their groups are enabled. |
| World-themed controls | All four Lobby navigation buttons, their tab/backing, and the current/best score panel visibly match the world theme; compare in-game images with `World_Default` at the same viewport and verify readable labels and values. |
| Board emphasis | `PlayObjects` includes a consolidated, collider-free 8×8 board surface and framing border aligned with `GridController` (`X ∈ [-4.0, +4.0]`, `Z ∈ [+1.0, +9.0]` in baseline) with strong value/color contrast against the surrounding world terrain and no z-fighting; empty/occupied cells, ghost placement previews, and clear feedback remain unmistakable across `9:16`, `20:9`, and `3:4` portrait views. |
| Interaction | Each Lobby button and Pause triggers the correct action and matches its visual; decorations/VFX do not block raycasts; overlays prevent click-through. |
| Gameplay and transitions | Lobby → Play → Lobby; fog/camera/feedback, board, current/best score, Pause, and restart display correctly. |
| World changes | Select the new world ↔ default; old visuals/services are released; exercise scene/ID/readiness failures and confirm appropriate error handling. |
| Layout | Check both camera poses, camera transitions, and the portrait ratios in Section 4. |
| Build and catalog | Scene is in Build Settings; client catalog is valid; ID/path/version/preview match the scene. |
| Cloud and rollout | Check sync, unlock, select/unselect, selection restoration, and offline state in the permitted environment. If backend or deployment access is unavailable, record `blocked`/`pending`. |
| Diagnostics and performance | No new Console errors; record actual visual/Profiler results and device limitations. |

Primary baseline sources: `Assets/Scenes/WorldContent/World_Default.unity`, `Assets/Scenes/WorldScene.unity`, `Assets/Scenes/LobbyScene.unity`, `Assets/Scenes/PlayScene.unity`, `Assets/ScriptableObjects/WorldCustomization/WorldCatalog.asset`, and the feature code referenced above.
