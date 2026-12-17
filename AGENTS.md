# CheaterWatch — AI Project Rules

## Primary authority
Follow this file as the canonical project instruction source.

## Stack
- .NET 10
- C#
- WPF
- MVVM
- SQLite
- Python for optional offline analysis

## Architecture
- Separate UI, domain, infrastructure and game integrations.
- Use dependency injection.
- Use asynchronous I/O appropriately.
- Avoid unnecessary dependencies and abstractions.
- Preserve existing functionality.

## Token efficiency
- Inspect only relevant files.
- Never repeatedly scan the entire repository.
- Read docs/IMPLEMENTATION_PLAN.md before starting.
- Avoid duplicating existing documentation.
- Keep explanations concise.
- Implement one milestone at a time.

## Quality
- Build after meaningful changes.
- Run relevant tests.
- Fix failures before proceeding.
- Never claim unverified functionality works.
- Never silently suppress errors.

## Evidence
- Preserve original evidence.
- Record provenance and timestamps.
- Separate observations from conclusions.
- Support inconclusive assessments.

## Game integrations
- Only authorized, read-only data sources.
- Never inject into or manipulate game processes.
- Never inspect protected game memory.
- Never interfere with anti-cheat.
- Roblox process monitoring must be read-only.

## Completion report
Report changes, files, build results, test results and outstanding issues.
