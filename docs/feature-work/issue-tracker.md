# Feature Work Issue Tracker

Track observed correctness, determinism, API, documentation, build, and tooling
issues outside active plans. Record measured performance and allocation concerns
in the [benchmark backlog](benchmark-signal-hardening-backlog.md).

## Rules

- Order active issues by priority, then issue ID. Record status, affected area,
  impact, revision, environment, evidence, and the next action. Link an
  implementation plan when work needs one.
- Keep the reproducer and observed result here with portable commands and
  repository-relative paths. Ignored artifacts are supplementary.
- Assign the next unused ID and advance it. On closure, record the outcome and
  verification or reopening criteria, with a link to any durable evidence.

**Next issue ID** `CHR-Issue-002`

## Active queue

### CHR-Issue-001: Shim VSTest worker intermittently stops making progress

**Low priority · Needs reproduction.** On 2026-11-04, two serial validation runs
in Release and ReleaseLean stopped making progress for over two minutes in
`Chronicler.MemoryPackShim.Tests`, with no child build active. Terminating the
worker produced `Xunit.Sdk.TestPipelineException` after four reported passes.

**Environment.** Windows, SDK `10.0.302`, runtime `.NET 10.0.10`, xUnit `3.2.2`,
VS adapter `3.1.5`, Test SDK `18.4.0`, revision `70b97a1` with the coordinated
local-identity changes.

**Reproduction and controls.** Set `$env:UseLocalLsfStack='true'` and build
serially with `-p:DisableTransitiveProjectReferences=true -m:1`. Run:

```powershell
dotnet test tests/Chronicler.MemoryPackShim.Tests/Chronicler.MemoryPackShim.Tests.csproj -c ReleaseLean --no-build --no-restore -p:UseLocalLsfStack=true -p:DisableTransitiveProjectReferences=true
```

VSTest retries passed all 17 tests in both configurations. The direct runner and
VSTest with an isolated numeric-identity control each passed all 17. To compare
the same binaries through the direct runner:

```powershell
dotnet tests/Chronicler.MemoryPackShim.Tests/bin/ReleaseLean/net10.0/Chronicler.MemoryPackShim.Tests.dll -parallel none
```

**Next action.** On recurrence, capture testhost and worker stacks and IPC state
before termination, then compare both runners with the same binaries.
Attribution to the runner, environment, or build configuration remains open.

## Resolved

No resolved issues recorded.
