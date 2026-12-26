# Self Improvement

When you identify a repeatable project workflow or principle, capture it as a project-level skill, agent, or helper.

A skill lives once, in `.claude/skills/<name>/SKILL.md`, and is linked from `.agents/skills/<name>` so that both
Claude Code and Codex find it. Adding one means adding its symbolic link:

```sh
ln -s ../../.claude/skills/<name> .agents/skills/<name>
```

Use the ignored `MEMORY.md` file for project-specific traps, decisions, and reminders. Create it when needed.

# Exploring

Read [`docs/STRUCTURE.md`](docs/STRUCTURE.md) only when you need to explore the project.

# Contributing

Read [`CONTRIBUTING.md`](CONTRIBUTING.md) only when you plan to modify code. Skip it for code exploration, documentation changes, or any other task that does not touch code.
