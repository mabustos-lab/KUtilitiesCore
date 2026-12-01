# Enrutamiento de modelo por flujo (solo Claude Code)

> Se carga al iniciar junto con `CLAUDE.md` (no tiene frontmatter `paths`). Verificado en la documentación oficial de Claude Code (skills, memory, model-config) el 2026-11-30.

- **Modelo por omisión del proyecto:** `.claude/settings.json` fija `"model": "sonnet"`. Editar ese archivo **no** cambia el modelo de la sesión en curso: para cambiarlo ahora, usa `/model`.
- **Flujos de planificación con modelo propio:** `openspec-propose`, `openspec-update-change`, `refine-user-story` y `adversarial-review` declaran en el frontmatter de su `SKILL.md` `model: claude-opus-5-5` y `effort: high`.
  - `model` aplica al turno en que **el usuario** invoca el skill con `/nombre`; si Claude carga el skill por su cuenta, la sesión conserva su modelo.
  - `effort` aplica al resto del turno actual y no prevalece sobre la variable `CLAUDE_CODE_EFFORT_LEVEL`.
- **Esfuerzo:** Opus 5.5 y Sonnet 5.5 usan `medium` por omisión; para planificar o revisar pide `high` de forma explícita (frontmatter del skill o `/effort high`).
- Para un trabajo de planificación largo, invoca el skill con `/openspec-propose` (no con lenguaje natural) para que se aplique su modelo.
- Antes de cambiar un identificador de modelo en un `SKILL.md`, verifica que siga vigente en la documentación oficial.
