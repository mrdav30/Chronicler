//=======================================================================
// RecordJsonContext.cs
//=======================================================================
// MIT License, Copyright (c) 2024-present David Oravsky (mrdav30)
// See LICENSE file in the project root for full license information.
//=======================================================================

using System.Text.Json.Serialization;

namespace Chronicler.Serialization;

// Built-in leaf contracts for the clock and stable link IDs, even with reflection disabled.
[JsonSourceGenerationOptions(GenerationMode = JsonSourceGenerationMode.Metadata)]
[JsonSerializable(typeof(int))]
[JsonSerializable(typeof(long))]
[JsonSerializable(typeof(uint))]
[JsonSerializable(typeof(string))]
internal sealed partial class RecordJsonContext : JsonSerializerContext
{
}
