# Domain Docs

How the engineering skills should consume this repo's domain documentation when exploring the codebase.

## This repo's layout

This repo uses the **multi-context** layout: a root `GLOSSARY-MAP.md` points at one `GLOSSARY.md` per sub-project, with system-wide ADRs in `docs/adr/` and sub-project-scoped ADRs in `<sub-project>/docs/adr/`:

```
/
├── GLOSSARY-MAP.md
├── docs/adr/                          ← system-wide decisions
└── <sub-project>/
    ├── GLOSSARY.md
    └── docs/adr/                      ← context-specific decisions
```

Of these, `GLOSSARY-MAP.md`, the root `GLOSSARY.md` and `docs/adr/0001-launcher-stack.md` already exist. Sub-project-level `GLOSSARY.md` and `docs/adr/` files are still created lazily by `/domain-modeling` when the first real term or decision is written — do not create them upfront.

## Before exploring, read these

- **`GLOSSARY-MAP.md`** at the repo root: it points at one `GLOSSARY.md` per sub-project. Read each one relevant to the topic.
- **`docs/adr/`**: read ADRs that touch the area you're about to work in. Also check `<sub-project>/docs/adr/` for context-scoped decisions.

If any of these files don't exist, **proceed silently**. Don't flag their absence; don't suggest creating them upfront. The `/domain-modeling` skill (reached via `/grill-with-docs` and `/improve-codebase-architecture`) creates them lazily when terms or decisions actually get resolved.

## Use the glossary's vocabulary

When your output names a domain concept (in an issue title, a refactor proposal, a hypothesis, a test name), use the term as defined in the relevant `GLOSSARY.md`. Don't drift to synonyms the glossary explicitly avoids.

If the concept you need isn't in the glossary yet, that's a signal: either you're inventing language the project doesn't use (reconsider) or there's a real gap (note it for `/domain-modeling`).

## Flag ADR conflicts

If your output contradicts an existing ADR, surface it explicitly rather than silently overriding:

> _Contradicts ADR-0007 (event-sourced orders), but worth reopening because…_
