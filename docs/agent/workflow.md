# Agent Task Workflow

This document defines the required lifecycle for every code or documentation task in PixelPort.

## Branch lifecycle

```text
origin/develop
    |
    +-- task branch
           |
           +-- implementation
           +-- agent-facing Markdown updates
           +-- verification
           +-- conventional commit
           +-- push
           +-- Pull Request -> develop
                    |
                    +-- review and merge
                            |
                            +-- delete task branch
```

## Before editing

- Fetch the latest refs.
- Confirm the current `develop` head.
- Create a new task branch from `origin/develop`.
- Check the working tree and avoid overwriting unrelated user changes.
- Read `AGENTS.md` and the relevant area-specific documentation.

## While implementing

- Keep one task per branch and one focused PR.
- Update the relevant `docs/agent/*.md` file(s) in the same branch as the implementation.
- If the task changes architecture, dependencies, data model mapping, configuration, or operational behavior, document the new behavior and affected paths.
- Do not modify `master` or `develop` directly.
- Do not include unrelated formatting or cleanup changes.

## Before opening the PR

- Review the full diff against `develop`.
- Run relevant build/tests when available and requested by the task.
- Record unexecuted checks as not run; do not infer success.
- Use a conventional commit message, for example:
  - `feat(catalog): add product search filters`
  - `fix(cart): prevent duplicate variant lines`
  - `refactor(infrastructure): split entity configurations`
  - `docs(agent): document persistence conventions`
- Push the task branch and create a PR with base branch `develop`.
- The PR description must include implementation changes, documentation changes, verification performed, and known limitations.

## Merge and cleanup

- PR creation does not mean the task branch can be deleted.
- Do not merge unless the user explicitly authorizes it.
- After GitHub confirms the PR is merged, delete the remote task branch and prune stale local remote-tracking refs when operating in a local clone.
- Keep `develop` and `master`; never delete either protected integration branch.
- If the PR is closed without merge, retain the branch unless the user explicitly asks to discard it.

## Reporting

At handoff, state:
- task branch and base branch
- commit SHA
- PR URL and state
- files and documentation changed
- build/test commands actually run and their outcomes
- whether the branch has been merged and deleted
