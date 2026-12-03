# AGENTS.md

Read and follow [dkstack v1](https://raw.githubusercontent.com/daniel-kindl/dkstack/v1/AGENTS.md).

Start with the [triage skill](https://raw.githubusercontent.com/daniel-kindl/dkstack/v1/skills/triage/SKILL.md).
It maps tasks to the relevant rules and skills.

## Exceptions

Record project exceptions here. See [dkstack precedence](https://raw.githubusercontent.com/daniel-kindl/dkstack/v1/AGENTS.md#precedence).
For each exception, record the dkstack rule, the project rule, and the reason.

- dkstack rule: [Repository protection](https://raw.githubusercontent.com/daniel-kindl/dkstack/v1/skills/setup-repo-protection/SKILL.md) requires owner review of CI workflows through CODEOWNERS.
- Project rule: The owner records their review of each CI workflow change in the pull request and merges it.
  Independent review also applies.
- Reason: The owner and agents share one GitHub account. GitHub does not allow an author to approve their own pull request.

- dkstack rule: [Quality gates](https://raw.githubusercontent.com/daniel-kindl/dkstack/v1/skills/setup-quality-gates/SKILL.md) fail CI on warnings.
- Project rule: The writing gate reports existing findings for the approved v0.5 specification.
  The allowance applies only to the approved text with normalized dashes.
- Reason: Bootstrap adds a writing gate while preserving the approved specification.

## Project facts

- Kynex is a local-first Android workout logger. See the [product and system specification](docs/specifications/kynex-v0.5.md).
- See the [README](README.md) for the portable core build and repository checks.
