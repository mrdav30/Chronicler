# Chronicler Migration Guide

## Migrating To v2.1.0

Update `Chronicler.Core` or `Chronicler.Core.Lean` to 2.1.0. Existing
reflection-enabled JSON calls and `RecordData` schemas can stay unchanged.

### NativeAOT JSON in both packages

The default APIs cover `int`, `long`, `uint`, and `string` without reflection.
For other values, generate a `JsonSerializerContext` covering every declared
leaf type in the schema, including nested records’ leaves. Include the clock’s
numeric types and `string` for link IDs if your schema uses them. Keep the
naming and converter settings used by existing saves. Set `IncludeFields = true`
for public fields.

Pass the context to `JsonRecordSerializer.SerializeWithMetadata` and
`PopulateWithMetadata`. For payload edits, pass the replacement type’s
`JsonTypeInfo<T>` to `SerializationPayloadEditor.SetJsonValueWithMetadata`.

### NativeAOT MemoryPack in standard Core

Standard Core now requires MemoryPack 1.22.0 or later. Update any older pins.
Before the first save or load, register generated types and a closed formatter
for each collection type with `MemoryPackFormatterProvider`. Test loading an
existing snapshot in a fresh native process before saving. See the
[NativeAOT examples](site/guides/serialization-model.md#nativeaot).

## Migrating To v2.0.0

### Migrating diagnostic index guards

In v2.0.0, `Chronicler.Diagnostics` removes
`ChronicleGuard.ThrowIfArrayIndexInvalid`. Choose the replacement based on how
the position is used:

- For a copy destination, use `ThrowIfCopyOffsetInvalid(offset, length)`. An
  empty copy may start at the end of the destination, including offset zero for
  an empty destination. Check that the copy length fits in the remaining space.
- To access an existing element, use `ThrowIfElementIndexInvalid(index, count)`.
  Valid indices range from zero through `count - 1`.

Both guards throw `ArgumentOutOfRangeException` with the supplied offset or
index as `ActualValue`. A negative size admits no positions. Pass the optional
`paramName` to report a public caller's argument name when forwarding a value.
This change breaks source and binary compatibility. Update and rebuild every
assembly that calls the removed method before deploying the new diagnostics
package.

## Migrating To v1.0.0

Chronicler v1.0.0 groups transports and hash APIs into focused namespaces and
removes the payload editor's untyped convenience methods. Update imports, fully
qualified names, and payload-editor calls, then rebuild consuming libraries and
applications together. A namespace change changes a CLR type's identity; an
assembly compiled against the previous name must be rebuilt.

### Upgrade Checklist

- Update Chronicler package references across consuming libraries and
  applications to v1.0.0, keeping the appropriate standard or Lean package.
- Add `using Chronicler.Serialization;` where you use serializers, converters,
  or payload editing.
- Add `using Chronicler.Hashing;` where you use hash values, writers, or record
  traversal, including downstream hash writer extensions.
- Update fully qualified names and stored reflection names for moved types.
- Replace the payload editor's common methods with the explicit JSON or
  MemoryPack APIs described below.
- Rebuild consumers together; the old root type names have no compatibility
  wrappers.
- Re-run save/load and replay/conformance tests. Existing hash vectors should
  remain unchanged for unchanged recorded graphs; audit any downstream record
  type renames separately.

### Shared diagnostics extraction

Shared logging and exception guards now come from the independent
`Chronicler.Diagnostics` package (v1.0.0), in both standard and Lean builds.
Replace imports of `SwiftCollections.Diagnostics` for shared types with
`Chronicler.Diagnostics`. Rename `SwiftThrowHelper` to `ChronicleGuard` and
`SwiftThrowInterpolatedStringHandler` to `ThrowInterpolatedStringHandler`.
`SwiftCollections.Diagnostics.SwiftCollectionDiagnostics.Shared` stays in
SwiftCollections; library-specific logger facades and channel names stay intact.

The logging helpers also accept strings for C# 9 callers. Interpolated calls
from older compilers format eagerly; use an explicit `IsEnabled` check when
needed. C# 10 and later callers retain the lazy handler overloads. See the
[diagnostics guide](site/guides/diagnostics.md#older-language-callers).

Rebuild consumers and adapters together: moved types have new CLR identities,
including types exposed in logger signatures. There are no forwarding wrappers.
This extraction does not change recorded fields or record-hash identities.
Publish Chronicler.Diagnostics before dependent packages, then validate against
the coordinated released versions; local-stack builds alone do not prove the
published package graph is compatible.

### Serialization And Hashing Namespaces

Each type below previously lived directly in `Chronicler`:

| Type                                  | New namespace              |
| ------------------------------------- | -------------------------- |
| `JsonRecordSerializer`                | `Chronicler.Serialization` |
| `MemoryPackRecordSerializer`          | `Chronicler.Serialization` |
| `StateJsonConverter<TRecord, TState>` | `Chronicler.Serialization` |
| `StateJsonConverterFactory`           | `Chronicler.Serialization` |
| `SerializationPayloadEditor`          | `Chronicler.Serialization` |
| `ChronicleHash`                       | `Chronicler.Hashing`       |
| `ChronicleHashWriter`                 | `Chronicler.Hashing`       |
| `ChronicleHashSerializer`             | `Chronicler.Hashing`       |

Import the domains your code uses:

```csharp
using Chronicler;               // Recording contracts, helpers, context, links.
using Chronicler.Serialization; // Transports, converters, payload editing.
using Chronicler.Hashing;       // Hash values, writers, and record traversal.
using Chronicler.Timing;        // Time values and the host-advanced clock.
```

For example, a file that previously imported only `Chronicler` and called
`JsonRecordSerializer.Serialize(...)` now also imports
`Chronicler.Serialization`. Hash writer extensions and public APIs accepting or
returning hash types need the new `Chronicler.Hashing` identities as well.
Update any explicitly stored reflection type names for moved types.

The old root names have no compatibility wrappers. The namespace moves preserve
method names and behavior; the payload-editor API change is described separately
below.

### Explicit Payload Editing

`SerializationPayloadEditor` no longer exposes `SerializeRecord`,
`PopulateRecord`, `RemovePayloadEntry`, or `SetPayloadValue`. These methods
accepted or returned `object`; their default transport and signatures differed
between standard and Lean builds. Replace them with typed calls:

| Removed method       | JSON replacement                                | MemoryPack replacement (standard only)             |
| -------------------- | ----------------------------------------------- | -------------------------------------------------- |
| `SerializeRecord`    | `JsonRecordSerializer.Serialize`                | `MemoryPackRecordSerializer.Serialize`             |
| `PopulateRecord`     | `JsonRecordSerializer.Populate`                 | `MemoryPackRecordSerializer.Populate`              |
| `RemovePayloadEntry` | `SerializationPayloadEditor.RemoveJsonProperty` | `SerializationPayloadEditor.RemoveMemoryPackEntry` |
| `SetPayloadValue`    | `SerializationPayloadEditor.SetJsonValue`       | `SerializationPayloadEditor.SetMemoryPackValue`    |

JSON payloads remain `string`; MemoryPack payloads remain `byte[]`. Remove the
`useMemoryPack` argument and select the corresponding method instead. A previous
standard call that omitted that argument used MemoryPack; the Lean equivalent
used JSON. Pass `writeIndented: true` to `JsonRecordSerializer.Serialize` to
preserve the old wrapper's indented JSON output.

For example, this JSON workflow works unchanged in both packages:

```csharp
string json = JsonRecordSerializer.Serialize(record, writeIndented: true);
json = SerializationPayloadEditor.SetJsonValue(json, 42, "state", "Count");
json = SerializationPayloadEditor.RemoveJsonProperty(json, "state", "Enabled");
JsonRecordSerializer.Populate(target, json);
```

The format-specific editor methods retain their existing behavior. Paths and
replacement values must match the recorded schema. A replacement value is
serialized directly by the selected transport; the editor does not invoke
`RecordData` to construct a deep record. Serializer calls can accept a
`ChronicleContext` when the record graph needs link services.

This API removal does not change payload encoding or the record-hash algorithm.
Existing payloads need no conversion, and unchanged recorded graphs retain their
hashes.

### Shared Contracts And Packages

`IRecordable`, `IChronicler`, `IStateBacked<TState>`, all `Record*` helpers,
`SerializationMode`, context, link services, and `DefaultSaver` remain in
`Chronicler`. In particular, `RecordChronicleTime` remains alongside the other
recording helpers. Time values and `ChronicleClock` retain `Chronicler.Timing`.

This organization adds no packages or assemblies. Continue using
`Chronicler.Core` or `Chronicler.Core.Lean`. The assembly name remains
`Chronicler`; target frameworks remain `netstandard2.1` and `net10.0`.
MemoryPack transport APIs remain available only in the standard package.

`Chronicler.MemoryPackShim` remains a separate compatibility package whose
attributes use the `MemoryPack` namespace. It does not provide a serializer.

### Payloads And Deterministic Hashes

The reorganization preserves field names, record order, declared defaults, link
semantics, and the built-in transport encoding. Existing payloads do not need
rewriting because the serializer classes moved namespaces.

The hash implementation also preserves its existing stream for unchanged
recorded graphs. However, recorded type identity is part of that stream:

- the root record contributes its runtime type name;
- fields and deep records contribute their declared type names;
- generic type identities include their argument type names;
- nested recordable carriers contribute their own type identities.

Renaming or moving one of those recorded types can change hashes even when its
fields and values are unchanged. This includes types declared for links. Moving
only a source file, with its namespace and containing type unchanged, does not
change that identity.

`RecordChronicleTime` retains its nested `TimeRecord` identity, and
`ChronicleClock` retains its existing namespace and schema. Their existing hash
golden vectors remain unchanged. Downstream namespace reorganizations should
review their own recorded types separately and version replay/conformance
contracts deliberately when those identities change.

See [Deterministic record hashes](site/guides/record-hashes.md) for the complete
hash contract and
[Values, owned state, and links](site/guides/serialization-model.md) for the
shared state model.
