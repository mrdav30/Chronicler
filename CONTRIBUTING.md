# Contributing to Chronicler

Bug fixes, tests, documentation, and focused proposals are welcome. Check
[existing issues](https://github.com/mrdav30/Chronicler/issues) first and
discuss large or breaking changes before implementing them. For bug reports,
include expected and actual behavior, the package version and profile, and a
minimal reproduction.

See [Support](.github/SUPPORT.md) for usage questions and
[Security](SECURITY.md) for private vulnerability reports. Follow the
[Code of Conduct](CODE_OF_CONDUCT.md).

## Development setup

Use the .NET 10 SDK selected by [global.json](global.json). From the repository
root:

```bash
dotnet build Chronicler.slnx --configuration Release
dotnet test Chronicler.slnx --configuration Release --no-build
```

For API, serialization, dependency, or package changes, also validate Lean:

```bash
dotnet build Chronicler.slnx --configuration ReleaseLean
dotnet test Chronicler.slnx --configuration ReleaseLean --no-build
```

For coordinated LSF development in source mode, set `UseLocalLsfStack=true` in
the environment so shim test child builds inherit it. Pass
`-p:DisableTransitiveProjectReferences=true` to restore, build, and test, and
serialize builds with `-m:1`. Use the default package mode for ordinary changes.

## Test your change

- Add a regression test for a bug and tests for new behavior. Cover both JSON
  and MemoryPack where parity is part of the contract.
- Preserve field names, order, declared defaults, and link behavior. Call out
  any compatibility change for persisted data, public APIs, or record hashes.
- For public diagnostics changes, compile a C# 9 consumer against the built
  `netstandard2.1` assembly as well as running the .NET 10 tests.

## NativeAOT checks

The core suite starts the [consumer](tests/Consumers/NativeAot) with dynamic
code and JSON reflection disabled. It restores a frozen clock snapshot and
checks that the discovery factory directs callers to a closed converter. For
serialization changes, also run **Check cold NativeAOT consumers** from the
[build workflow](.github/workflows/build-and-test.yml) in both configurations.

Publish the consumer project with an explicit runtime identifier (`-r win-x64`
or `-r linux-x64`) to enable NativeAOT. Each operation runs in its own process
so a save cannot prime a later load. The standard profile also verifies
registered lists and arrays, including a generated element used only for load.
Run `nested-save` and `nested-load` separately to check that a MemoryPack
callback can save or load a second record without losing the outer record's
shared reference. The nested record and `array-edit` use the same frozen bytes
as the managed custom array test. Run both suites because JIT and NativeAOT can
select different formatters for unmanaged arrays.

The workflow rejects trimming and NativeAOT warnings owned by Chronicler. Review
MemoryPack diagnostics separately. Formatter discovery in that dependency can
still emit warnings even when the registered cases pass.

## Coverage gate

CI requires exact 100% of reported lines, branch outcomes, and executable
methods in Release and ReleaseLean. To reproduce the gate locally, use the
[build-and-test workflow](.github/workflows/build-and-test.yml) commands under
**Run Tests with Coverage** and **Enforce Full Coverage**. Use fresh result
directories for each configuration.

| Test project                      | Measured assembly           |
| --------------------------------- | --------------------------- |
| `Chronicler.Tests`                | `Chronicler`                |
| `Chronicler.Diagnostics.Tests`    | `Chronicler.Diagnostics`    |
| `Chronicler.MemoryPackShim.Tests` | `Chronicler.MemoryPackShim` |

Fix uncovered paths with tests or verified simplifications. The
[complexity register](docs/complexity-exceptions.md) uses the same coverage
gate.

## Documentation build

Update public XML comments and the matching guide when behavior changes. Put
version-specific upgrade steps in [Migration](docs/MIGRATION.md).

After a Release build, validate the site locally:

```bash
dotnet tool restore
dotnet tool run docfx docs/site/docfx.json --warningsAsErrors
```

Open `docs/site/obj/_site/index.html`. For XML comment changes, check the
rendered overloads, parameters, and links. DocFX reads the Release `net10.0`
assemblies and their XML. For target-specific APIs, also check the XML from the
target that declares them.

## Formatting and file layout

Follow [AGENTS.md](AGENTS.md#coding-standards) for source layout and license
headers. Check C# formatting with the pinned .NET SDK. Node.js and npm are
needed for the Prettier check on Markdown, YAML, and other supported files.

```bash
dotnet format Chronicler.slnx --severity error --verify-no-changes
npx --yes prettier@3.9.5 --check .
```

For files you changed, remove `--verify-no-changes` to apply C# fixes, or use
`prettier --write <paths>` through the same pinned `npx` command.

## Pull request process

Keep the diff focused and use the
[pull request template](.github/PULL_REQUEST_TEMPLATE.md). Explain the problem
and resulting behavior, link related issues, and report the checks you ran and
their results. Describe any compatibility impact and include migration guidance
where applicable.

For release operations, see [Releasing Chronicler](docs/releasing.md).
