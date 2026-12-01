# PixelPort Agent Instructions

This file is the agent-facing source of truth for repository workflow and engineering conventions. Read it before changing code. Read the relevant documents under `docs/agent/` before working in the corresponding area.

## Mandatory Git workflow

Every task must follow this workflow:

1. Fetch the latest repository refs.
2. Start from the latest `origin/develop`. Never start a feature task from `master` unless the user explicitly requests a master-only maintenance task.
3. Create one dedicated branch per task. Use a descriptive prefix:
   - `feature/` for features
   - `fix/` for bug fixes
   - `refactor/` for structural or internal changes
   - `docs/` for documentation-only changes
   - `chore/` for maintenance
4. Make the requested code changes on that branch only. Do not commit directly to `develop` or `master`.
5. Update the relevant agent-facing Markdown documentation in the same branch and task. Documentation is part of the deliverable, not optional follow-up work.
6. Run only the checks that are available and in scope. Report precisely which commands were run and their actual results. Never claim that a build, test, migration, or deployment passed if it was not executed.
7. Create a conventional commit, push the task branch, and open a Pull Request targeting `develop`.
8. Do not merge a PR unless the user explicitly authorizes the merge.
9. Delete the task branch only after its PR has been merged. Never delete an unmerged branch or a branch containing unmerged work.

If `develop` does not exist, stop and ask before creating it from `master`; do not silently change the repository's branching strategy.

## Document as Code

- Keep agent-only engineering guidance in Markdown files, primarily `AGENTS.md` and `docs/agent/*.md`.
- Update documentation in the same feature/fix/refactor branch as the implementation.
- Document the actual implementation: file locations, responsibilities, dependencies, persistence mappings, conventions, constraints, and relevant workflows.
- Prefer concise, actionable instructions over broad or promotional prose.
- Do not duplicate the public-facing README or deployment guides in agent-only documentation.
- When a change makes a document stale, update or remove the stale statements in the same PR.
- Link area-specific documents from this file so agents can discover them.

## General engineering rules

- Follow the existing project structure and naming conventions. Prefer the simplest design that fits the current project.
- Keep changes scoped to the requested task. Do not refactor unrelated layers.
- Treat the current Domain model as the source of truth for persistence mapping. Do not invent parallel entities or rename Domain members just to make Infrastructure easier.
- Keep EF Core and PostgreSQL-specific implementation details in Infrastructure.
- Avoid introducing repositories, Unit of Work abstractions, mediators, or extra architectural layers unless explicitly requested or required by an existing contract.
- Preserve existing behavior and data. Do not remove seed data, migrations, or deployment assets without a clear requirement and an explicit explanation.
- Keep package versions aligned with the existing .NET and EF Core versions unless the task requires an upgrade.

## Area-specific guidance

- Solution and layer boundaries: `docs/agent/architecture.md`
- Application contexts, contracts, and use-case boundaries: `docs/agent/application.md
- Git, PR, branch, and documentation workflow: this file
