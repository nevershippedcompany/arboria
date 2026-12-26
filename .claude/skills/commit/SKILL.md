---
name: commit
description: Commit the current changes of this project following its conventions (Conventional Commits, on the current branch). Use whenever the user asks to commit, save work in git, or make a commit — prefer it over an ad hoc `git commit`.
---

# Commit

Create a commit that follows the project's conventions.

## Steps

1. **Look at what changed.** Run `git status` and `git diff` (and `git diff --staged`). Understand the
   change before describing it.
2. **Stage only what belongs to the change.** Add files by name; never `git add -A` or `git add .`
   blindly. Never commit secrets, local configuration, or ignored files such as `MEMORY.md`. If the
   working tree mixes unrelated changes, make one commit per change.
3. **Commit on the current branch.** Do not switch or create a branch unless the user asks for it.
4. **Write the message** in [Conventional Commits](https://www.conventionalcommits.org/) format, in
   English:

   ```
   <type>(<optional scope>): <summary>

   <optional body: why the change was made, wrapped at 72 columns>

   <optional footers>
   ```

   - `type` is one of: `feat`, `fix`, `docs`, `style`, `refactor`, `perf`, `test`, `build`, `ci`,
     `chore`, `revert`.
   - `scope` is the area touched (a layer, a bounded context, a project), in lowercase. Omit it when
     the change is global.
   - `summary` is imperative, lowercase, without a final period, at most 72 characters.
   - A breaking change adds `!` after the type/scope and a `BREAKING CHANGE:` footer.
   - End with the attribution footer required by the session, if any.
5. **Pass the message through a heredoc** (`git commit -F - <<'EOF' … EOF`) so the body keeps its
   formatting.
6. **Do not push** unless the user asks.
7. **Report** the resulting `git log --oneline -1`.
