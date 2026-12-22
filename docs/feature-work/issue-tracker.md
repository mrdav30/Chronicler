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

### CHR-Issue-002: Reentrant MemoryPack saves can corrupt the enclosing payload

**High priority · Reproduced.** A second save inside a MemoryPack write callback
can overwrite the first save's bytes or lose shared references. Both calls can
return successfully. This affects the standard transport, including
`MemoryPackRecordSerializer.Serialize`. Ordinary `LookDeep` traversal does not
require a save inside a formatter.

**Reproduction.** On Windows x64, SDK 10.0.405, Chronicler `5df3677` and
MemoryPack 1.22.0, create a disposable net10.0 console project named `Probe`
outside the repository. Reference `src/Chronicler/Chronicler.csproj` and add the
following property to the console project's property group so AOT applies only
to the host.

```xml
<PublishAot Condition="'$(RuntimeIdentifier)' != ''">true</PublishAot>
```

Use these commands from the console project for both issues.

```powershell
dotnet add package MemoryPack --version 1.22.0
dotnet run -c Release
dotnet publish -c Release -r win-x64 -o pub
./pub/Probe.exe
```

1. Use a partial `Child` class with
   `[MemoryPackable(GenerateType.CircularReference)]` and one
   `[MemoryPackOrder(0)]` integer property set to 42. Register it with
   `MemoryPackFormatterProvider.Register<Child>()`.
2. Save `new[] { child, child }` with `LookValue` under `"v"`. Repeat with a
   `[MemoryPackOnSerialized]` callback on the child that saves a separate record
   containing only integer 73 under `"v"`. Compare both outputs with their
   respective standalone saves.
3. The nested record matched. The outer record changed from 33 to 38 bytes in
   JIT and NativeAOT. With MemoryPack alone, saving `"inner"` from the same
   callback changed the array payload from `020000000104002A000000FA00` to
   `FAFFFFFF05000000696E6E6572002A000000`.

**Next action.** Precompute nested payloads outside callbacks. Add regressions
in `tests/Chronicler.Tests/Serialization/MemoryPackLeafTests.cs` for both
callback directions, including exceptions and subsequent writes. Isolate the
writer's buffer and reference state together. A separate buffer alone still
wrote the child twice. Verify shared identity, existing bytes and the array
contract below before changing record and editor writes.

### CHR-Issue-003: Custom array formatters can decode raw bytes incorrectly

**High priority · Reproduced.** In the same environment, a custom formatter for
a one-dimensional array of unmanaged structs can run only on read. The standard
transport can silently change a value on a same-process round trip. The built-in
`ArrayFormatter<T>` passed this case.

**Reproduction.** Use the commands above with a fresh process for each
registration. Define `readonly record struct Unit(int Value)`. Register a
`MemoryPackFormatter<Unit[]>` before first use. Write the collection header and
each integer as `Value ^ 1` with `WriteUnmanaged`. Read the header and apply the
inverse operation to each `ReadUnmanaged<int>()`. Count calls in both
directions.

Save `new[] { new Unit(33) }` as a `LookValue` leaf, then populate a fresh
record. JIT skipped the formatter on write and called it on read, restoring 32.
NativeAOT called it in both directions and restored 33. Direct MemoryPack round
trips reproduced both outcomes with payloads `0100000021000000` and
`0100000020000000` respectively.

**Next action.** Keep the built-in array format for existing saves. Add fixtures
for both encodings and check old readers and writers before deciding how to
handle custom array encodings. A direct writer invoked the custom formatter
consistently but changed the existing JIT bytes. Do not infer an encoding from
the payload alone.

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
