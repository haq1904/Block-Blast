---
name: auto-submit-plan
description: Reads a user-provided Markdown implementation plan for the Block Blast Unity project and executes it end-to-end in the current Antigravity workspace without waiting for approval. Use when the user asks to execute a prepared plan directly.
---

# Auto-submit plan for Block Blast

Use when the user invokes `/auto-submit-plan plans/<plan-name>.md` or asks to execute a prepared plan directly. If no path is given, ask for the relative path under `plans/`.

## Execution & Quota Discipline

1. Resolve the plan path relative to workspace root and read the plan before editing.
2. Read `AGENTS.md`, `.agents/rules/standards.md`, and **only** the scoped `.agents/rules/` documents required by the plan (do not cascade-load unrelated rules).
3. Execute continuously in the current workspace without pausing for mid-flight edit/command approvals.
4. **Batch Unity operations** per `.agents/rules/tools.md`:
   - Apply all C# edits for a phase before calling `refresh_unity(compile="request", mode="if_dirty")` once.
   - Write `unityMCP:execute_code` scripts in C# 6 `codedom` syntax (no `using` directives, fully-qualified types, load assets after `OpenScene(..., Single)`).
   - Pass `init_timeout: 45000` to `unityMCP:run_tests` in sequential batches of `<= 50` tests.
   - Clean up temporary screenshots and test `PlayerPrefs` before the final check.
5. Never create a Git branch, checkpoint, commit, stash, reset, revert, or push, and never discard existing user changes.

## Project Guardrails

- Keep Unity `6000.4.3f1` unless the plan explicitly changes it; preserve `.meta` files and GUIDs.
- Never modify `Library/`, `Temp/`, `Logs/`, `obj/`, or `UserSettings/` directly.
- Follow `Core/` vs `Features/` and `Model/Controller/View` (`<= 600` lines per `.cs` file).
- Run EditMode unit tests only for Model, Controller, algorithm, or data-model changes; verify View/UI/VFX/shader/DOTween changes via `read_console` and Editor/PlayMode inspection.

## Completion Report

Report concisely: files changed, Unity/test validations performed (honest `pass`/`pending`/`blocked` status), unresolved warnings/limitations, and ask whether to delete the completed plan file.
