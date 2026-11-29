# ADR-0006: Development ownership after the Claude handoff

- **Status:** Accepted
- **Date:** 2026-11-29
- **Deciders:** Erik retired Claude and requested the handoff and continued development. ASTRA recorded the working assignments in [#208](https://github.com/enkeldesign/eleven/issues/208).
- **Supersedes:** the implementation owner, Claude-specific contributor file and collaboration assignments in [ADR-0000](0000-baseline-brief-v0.3.md).

## Context

ELEVEN's roadmap assigned both remaining specifications and implementation to OPUS/Fable. Erik discontinued Claude because of its cost. The repository already receives independent CODEX reviews on GitHub.

## Decision

Erik owns product, gameplay feel, final acceptance and invariant changes. SOL in Chat handles research, design, acceptance criteria and product evaluation. ASTRA in ChatGPT Work owns implementation and routine architecture, opens branches and PRs, fixes findings and merges eligible PRs. CODEX reviews each PR in an independent GitHub review context.

For [the one-shot run](https://github.com/enkeldesign/eleven/issues/80), ASTRA also writes the next issue when necessary. Resume from the open PR and work through dependencies. The merge gates and escalation rules live in [AGENTS.md](../../AGENTS.md).

## Alternatives considered

Requiring SOL to hand over each new issue would interrupt the continuous run. Treating ASTRA's own review as independent would remove the second examination of the change.

## Consequences and enforcement

Contributors enter through AGENTS.md. Existing decisions and work retain their authorship. GitHub records the owning issue, the implementation, current-head CI and the independent review. An implementation finding returns to ASTRA until the PR meets its merge gates.
