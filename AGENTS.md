# Block Blast — Agent Instructions

## Rule sources

Read `.agents/rules/standards.md` at the start of each task, then read **only** the specialized rule documents matching your current task scope below (paths relative to project root).

**Quota discipline (no cascading loads):** Do not load unrelated rules, and ignore cross-references inside a loaded rule unless your task directly modifies that secondary domain. Re-read an applicable rule if it changed or fell out of context.

| Task scope | Required documents |
| --- | --- |
| Plan creation/updates, handoffs, cross-plan review, retention | `.agents/rules/plan_authoring.md` |
| Project directory structure, file organization, relative paths | `.agents/rules/plans_and_tools.md` |
| External tools (`Tools/`) or Unity MCP (`unityMCP`) operations | `.agents/rules/tools.md` |
| Any asset creation, duplication, generation, or import (including scenes/tools) | `.agents/rules/asset_optimization.md` |
| Code changes, architecture, MVC, services, models, controllers, views | `.agents/rules/architecture.md` |
| Events, callbacks, system communication, game flow signals | `.agents/rules/events.md` |
| Animation, UI transitions, DOTween, tween lifecycle | `.agents/rules/dotween.md` |
| Placement, pre-clear, clear effects, visual feedback strategies | `.agents/rules/visual_effects.md` |
| Shaders, materials, renderer properties, rendering optimization | `.agents/rules/shaders.md` |
| 3D modeling, mesh optimization, texturing, FBX import/export | `.agents/rules/modeling.md` |
| Blender Python scripts, add-ons, automation tools | `.agents/rules/blender_tools.md` |
| Portrait mobile UI, uGUI layout, safe area, responsive scaling, UI verification | `.agents/rules/portrait_ui.md` |
| UI Markdown specs, spritesheet design specs, asset briefs, UI handoffs | `.agents/rules/ui_markdown.md` |
| World content scenes (`World_<Theme>`), Lobby/Play world visuals, catalog/rollout | `.agents/rules/world_authoring.md` |

Keep rule sources intact unless the user explicitly requests changes. If a required document is missing, report it rather than inventing its contents. Direct user instructions take precedence over project documents.

## Shared project coordination

Multiple chats work in the same project directory and branch:

- Do not create worktrees or switch branches unless requested by the user.
- Edit only files/scenes assigned to your chat. Coordinate before touching shared resources; never overwrite or revert another chat's changes.
- Only the chat holding the current Editor turn may control Unity via MCP. Verify Unity is open on this project directory first; compilation and PlayMode state are shared across all chats.
- Follow commit and approval gates in `standards.md`. Stage only intended changes; exclude unrelated modifications from other chats.
