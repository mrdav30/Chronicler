# Chronicler

![Chronicler Icon](https://raw.githubusercontent.com/mrdav30/Chronicler/main/icon.png)

**Deterministic state transfer, simulation timing, and diagnostics**

[![build-and-test](https://github.com/mrdav30/Chronicler/actions/workflows/build-and-test.yml/badge.svg)](https://github.com/mrdav30/Chronicler/actions/workflows/build-and-test.yml)
[![Coverage](https://mrdav30.github.io/Chronicler/coverage/badge_branchcoverage.svg)](https://mrdav30.github.io/Chronicler/coverage/)
[![License](https://img.shields.io/github/license/mrdav30/Chronicler.svg)](https://github.com/mrdav30/Chronicler/blob/main/LICENSE)
[![API](https://img.shields.io/badge/docs-guides%20%26%20API-f4511e)](https://mrdav30.github.io/Chronicler/)
[![Discord](https://img.shields.io/badge/discord-join%20community-5865F2?logo=discord&logoColor=white)](https://discord.gg/mhwK2QFNBA)

Chronicler helps .NET games and simulations save, restore, and verify state. You
define what goes into a snapshot in C# and load it back into the objects your
application already owns.

- **Keep one schema in code.** Use it for JSON, MemoryPack, and deterministic
  hashes that help spot replay divergence.
- **Restore an existing world.** Populate owned objects in place and reconnect
  references through stable IDs.
- **Keep simulation time exact.** Advance a recordable clock and resume it from
  a snapshot.

## Get started

```bash
dotnet add package Chronicler.Core
```

```csharp
using System;
using Chronicler;
using Chronicler.Serialization;

PlayerSnapshot player = new() { Health = 72 };
string snapshot = JsonRecordSerializer.Serialize(player);
player.Health = 10;
JsonRecordSerializer.Populate(player, snapshot);
Console.WriteLine(player.Health); // 72

sealed class PlayerSnapshot : IRecordable
{
    public int Health = 100;

    public void RecordData(IChronicler chronicler)
        => RecordValues.Look(chronicler, ref Health, "health", 100);
}
```

[Restore a snapshot with nested state](https://mrdav30.github.io/Chronicler/guides/getting-started.html)
· [Browse the guides](https://mrdav30.github.io/Chronicler/#guides) ·
[API reference](https://mrdav30.github.io/Chronicler/api/Chronicler.html)

## Packages

The packages target `netstandard2.1` and `net10.0`. Choose from the
[package family](https://mrdav30.github.io/Chronicler/#package-family) for JSON
and MemoryPack, a JSON-only Lean build, standalone diagnostics, or MemoryPack
compatibility attributes for Lean assemblies. For NativeAOT hosts, see
[JSON metadata and MemoryPack registration](https://mrdav30.github.io/Chronicler/guides/serialization-model.html#nativeaot).

---

[Migration guide](https://github.com/mrdav30/Chronicler/blob/main/docs/MIGRATION.md)
· [Get help](https://github.com/mrdav30/Chronicler/blob/main/.github/SUPPORT.md)
·
[Contributing](https://github.com/mrdav30/Chronicler/blob/main/CONTRIBUTING.md)
· [MIT License](https://github.com/mrdav30/Chronicler/blob/main/LICENSE)
