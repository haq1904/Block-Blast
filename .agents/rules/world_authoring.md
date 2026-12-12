# Block Blast - World Content Authoring Standards

Rules for authoring/editing `World_<Theme>` content scenes, Lobby/Play world visuals, and catalog configuration (baseline: `Assets/Scenes/WorldContent/World_Default.unity`; always re-verify coordinates against current scenes/code).

## 1. Scene Architecture & Additive Loading
| Scene | Responsibility |
| --- | --- |
| `BoostrapScene` / `SceneServices` | Shared services, navigation, world & cloud customization. |
| `WorldScene` | Shared perspective camera (`FOV ≈ 25.62°`, 2 poses), lighting, global volume, camera transitions. |
| `LobbyScene` | `LobbyController`, 4 interactive button colliders/input, UI overlays. |
| `PlayScene` | `GridController`, gameplay/spawn/score services, Pause hitbox/input, gameplay panels. |
| `World_<Theme>` | World-only visual presentation (`WorldObjects`, `LobbyObjects`, `PlayObjects`). |

* `GameSceneNavigator` loads `WorldScene` + (`LobbyScene` or `PlayScene`) additively and asks `WorldManager` to load/validate `Assets/Scenes/WorldContent/World_<Theme>.unity` (rolling back to previous world on failure).
* **Strict separation**: Never duplicate shared camera, gameplay systems, `WorldManager`, or services inside a world scene; never bypass `WorldManager` loading/readiness or create direct cross-scene object references.

## 2. Content Scene Contract & Readiness
1. **Single Root**: One `WorldContentSceneRoot` + `WorldVisualManager` on a **root-level** GameObject (loader scans root objects only, first match; `_worldId` lowercase exact match with `WorldDefinition.Id`). Keep root & `WorldVisualManager` active; `Awake` resets presentation to `None`.
2. **Three Sibling Groups**: Assign distinct sibling children `_worldObjects`, `_lobbyObjects`, `_playObjects`:
   * `None`: Off / Off / Off | `WorldAndLobby`: On / On / Off | `WorldAndPlay`: On / Off / On.
   * All world visuals must live inside these groups and stop/reset cleanly on disable/unload.
3. **Readiness & Optional Bindings**:
   * **Lobby (Required)**: `LobbyWorldVisualSignalReceiver` with **exactly 4** bindings (`Play`, `Customization`, `GameCenter`, `Settings`), each with a `FeedbackView` + `LobbyWorldButtonsExitView`, actively registered with `LobbyController`. Active `WorldPlayTransitionVfxController` + `PlayTableFogTransitionView` under a group active in both Lobby & Play (configure transforms/particles so table cover/reveal visibly works).
   * **Play (Required)**: `WorldScoreView` under `_playObjects` with both `_scoreText` and `_bestScoreText`.
   * **Optional**: `PlayWorldVisualReceiver` + `PlayWorldPauseFeedbackView`; `IWorldGameplayReactor` in `_reactorComponents` (presentation only, reset on world change/unload); `WorldRockRiseEntranceView` (requires 3 distinct rock transforms if used).

## 3. Mandatory World-Themed Controls & 8×8 Board Prominence
* **Themed Navigation & Score Panel**: Every non-default world **MUST** visibly restyle all 4 Lobby buttons (`Play`, `Customization`, `GameCenter`, `Settings`) + shared tab/backing AND the Play current/best score panel to match the world theme (never ship unmodified `World_Default` copies). Preserve hitboxes, labels, press/exit feedback, and `WorldScoreView` bindings without mutating shared default prefabs/materials. Capture side-by-side Lobby & Play viewport comparisons vs `World_Default` (`blocked` if unverified).
* **Hitbox Alignment & Zero Collider Interference**: Match `LobbyScene` button hitboxes (`World_Default` reference local positions: Play `(0, 0.52, 6.75)`, Customization `(0, 0.52, 3.4)`, GameCenter `(0, 0.52, 0.6)`, Settings `(0, 0.52, -1.96)`) and `PlayScene` Pause/Grid (`(-0.07211, -0.63377, 4.73352)`, `~8.15 × 8.15` XZ collider). Never add duplicate input systems or decorative colliders that block gameplay/UI raycasts.
* **Mandatory 8×8 Board Deck (`PlayObjects`)**: Because `GridManager` has `0` child renderers, every world **MUST** provide a consolidated world-owned 8×8 Board Deck, Framing Curb, and Perimeter Boundary:
  * **Footprint**: Baseline `GridController` (`StartX = -3.5`, `StartZ = 1.5`) places cell `(0,0)` at `(-3.5, -1.0, 1.5)` and `(7,7)` at `(+3.5, -1.0, 8.5)` → `8.0 × 8.0` footprint `X ∈ [-4.0, +4.0]`, `Z ∈ [+1.0, +9.0]`, center `(0.0, -1.0, 5.0)`.
  * **Contrast & Fences**: Use a brighter, higher-luminance alternating 8×8 checkerboard in the world's own palette over deeper outer terrain, framed by 3D perimeter fences (`X ≈ ±4.35`, `Z ≈ +0.68`, e.g. 6 boundary segments). Keep busy/tall props outside the board, fence corridor, and block tray (`Z < 0.5`).
  * **Geometry**: Single consolidated low-poly mesh sharing palette material; elevate top face slightly (`Y ≈ -0.985` above `Y = -1.03` terrain, flush under placed blocks `Y = -1.00`) to prevent z-fighting; `receiveShadows = true`, shadow casting off, **zero colliders**.
* **Camera & Ratios**: Verify Lobby pose, Play pose, full camera transition, and `9:16`, `19.5:9`/`20:9`, `3:4` portrait views (no obstructed controls/tray or exposed void).

## 4. Assets, Catalog, Build & Cloud Rollout
* **Asset Reuse**: Check `Assets/Prefabs/Worlds/DefaultWorld/`, `Assets/Prefabs/VFX/Transition/VFX_PlayTableFogCurtain.prefab`, `Assets/Art/LeapLand/fbx/`, and `Assets/Art/Kaykit/` first. Back any FPS/draw-call/RAM claims with Profiler/Frame Debugger data.
* **Build & Catalog**:
  1. Enable scene in `ProjectSettings/EditorBuildSettings.asset` without breaking scene indexes used by `Assets/ScriptableObjects/GameFlow/GameSceneRouteCatalog.asset`.
  2. Register `WorldDefinition` in `Assets/ScriptableObjects/WorldCustomization/WorldCatalog.asset`: ID matching `^[a-z0-9][a-z0-9._-]{0,63}$` and `_worldId`, preview sprite, `MinimumClientContentVersion <= ClientContentVersion`, requirements (catalog limits: max `64` worlds, `16` reqs/world, `256` total reqs; unique req IDs, valid `WorldProgressSourceIds`, `target > 0`; `default` world has `0` reqs).
  3. **Server Rollout**: Local `WorldManager` selection persists for session only; cloud snapshot restores across sessions. `WorldCustomizationServerCatalogExporter.cs` overwrites `CubePuzzle3DPlayerData/Project/WorldCustomization/Config/` (version `1`, default-only rollout) — coordinate before exporting/deploying so active rollout settings are preserved.

## 5. Acceptance Checklist (record `pass` / `pending` / `blocked` with evidence)
| Check | Criteria |
| --- | --- |
| Scene contract & Readiness | 1 root-level `WorldContentSceneRoot`, matching ID, 3 groups, `WorldVisualManager`; Lobby registers 4 button feedbacks + fog transition; Play binds both score texts. |
| Themed controls & Board | 4 Lobby buttons + backing & Play score panel match theme (compared vs `World_Default`); collider-free consolidated 8×8 board + fences (`X ∈ [-4,4]`, `Z ∈ [1,9]`) with clear contrast & zero z-fighting across `9:16`, `20:9`, `3:4`. |
| Interaction & Transitions | Buttons/Pause match hitboxes, zero raycast obstruction; Lobby ↔ Play fog/camera/score/restart and World ↔ Default switching release old visuals & handle errors cleanly. |
| Build, Catalog & Cloud | Enabled in Build Settings; valid `WorldCatalog.asset`; sync/unlock/select/offline/restore verified (or marked `blocked`/`pending` if backend unavailable); `0` new Console errors. |
