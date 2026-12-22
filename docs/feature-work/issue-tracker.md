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

**Next issue ID** `CHR-Issue-004`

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

### CHR-Issue-002: Reentrant MemoryPack saves can corrupt the enclosing payload

**Resolved locally · 22 December 2026.** On `5b0380b`, a child callback that
saved another record changed the outer payload from 33 to 38 bytes. Both calls
returned successfully. Each active Chronicler write now owns its buffer and
reference state. This includes edits and saves nested inside external
formatters. Direct recursion entirely inside MemoryPack 1.22.0 remains upstream.

[MemoryPackLeafTests](../../tests/Chronicler.Tests/Serialization/MemoryPackLeafTests.cs)
checks nested writes in both directions, shared identity, nested editing and
retry after an exception during a multi-segment write. Reopen if any case
changes the enclosing bytes or loses reference identity.

### CHR-Issue-003: Custom array formatters can decode raw bytes incorrectly

**Resolved locally · 22 December 2026.** On `5b0380b`, a JIT save skipped the
custom formatter for an unmanaged struct array. The reader used the formatter
and restored 33 as 32. Chronicler now uses the registered array formatter for
both save and edit. Built-in bytes are unchanged. See
[legacy save migration](../site/guides/serialization-model.md#saving-memorypack-values-safely)
before opening old saves with a custom formatter.

[MemoryPackArrayTests](../../tests/Chronicler.Tests/Serialization/MemoryPackArrayTests.cs)
checks both frozen encodings. Reopen if a matching reader and writer disagree or
built-in bytes change.

Both issues reproduced on Windows x64, SDK 10.0.405, with MemoryPack 1.22.0. On
the original code, six of these focused cases failed. Run from the repository
root to verify the fix.

```powershell
dotnet test tests/Chronicler.Tests/Chronicler.Tests.csproj -c Release --filter "FullyQualifiedName~MemoryPackLeafTests|FullyQualifiedName~MemoryPackArrayTests"
```
