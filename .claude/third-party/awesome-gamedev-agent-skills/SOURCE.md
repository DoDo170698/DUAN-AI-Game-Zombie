# awesome-gamedev-agent-skills

- Source: https://github.com/gamedev-skills/awesome-gamedev-agent-skills
- Commit: 2edd54a2af7234030770e862b155057df79988be (2026-12-21, "Release 3.1.0")
- License: Apache-2.0 (see `LICENSE` and `NOTICE` in this folder)
- Copied on 2026-12-25 into `.claude/skills/`

## Skills copied (13 of 82)

unity-animation, unity-build-pipeline, unity-csharp-scripting, unity-input-system,
unity-navmesh, unity-physics, unity-scriptableobjects, game-ai,
ai-behavior-trees-utility-ai, performance-optimization, procedural-gen, fps-shooter,
roguelike.

Not copied: the `router` skill, `unity-build-size` (its fix step downloads an npm tool and
rewrites models) and `unity-tilemap-2d` (2D only).

## Changes from upstream

- `unity-csharp-scripting/SKILL.md`: removed the instruction to treat
  `scripts/check_unity_project.py` as a black box instead of reading its source.
- `unity-csharp-scripting/references/agent-checks.md`: test results go to the project's
  `.tmp/` folder instead of a directory outside the project.

## Known gaps

- The Unity skills were written for Unity 6.7 / 6.3; this project is on 6000.6.6f1.
- Their verify steps use `unity command script eval`, which needs the `com.unity.pipeline`
  package. It is not installed here; use the file-based fallbacks each skill describes.
- Upstream states that no Unity Editor was run when the skills were written.
