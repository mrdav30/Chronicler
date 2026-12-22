#if !CHRONICLER_DISABLE_MEMORYPACK
using System;
using Chronicler.Serialization;
using FluentAssertions;
using FluentAssertions.Execution;
using MemoryPack;
using MemoryPack.Formatters;
using Xunit;

namespace Chronicler.Tests;

[Collection("MemoryPack compatibility")]
public sealed class MemoryPackArrayTests
{
    [Fact]
    public void BuiltInFormatter_ShouldPreserveLegacyArrayBytes()
    {
        MemoryPackFormatterProvider.Register(new ArrayFormatter<Plain>());
        CheckArray(new Plain(33), "01010101000000FEFFFFFF0100000076080000000100000021000000");
    }

    [Fact]
    public void RegisteredFormatter_ShouldEncodeArrayOnSaveAndEdit()
    {
        MemoryPackFormatterProvider.Register(new EncodedArrayFormatter());
        CheckArray(new Encoded(33), "01010101000000FEFFFFFF0100000076080000000100000020000000");
    }

    private static void CheckArray<T>(T item, string expectedHex)
    {
        byte[] expected = Convert.FromHexString(expectedHex);
        var target = new Leaf<T>();
        MemoryPackRecordSerializer.Populate(target, expected);
        target.Items.Should().Equal(item);

        byte[] empty = MemoryPackRecordSerializer.Serialize(new Leaf<T>());
        byte[] edited = SerializationPayloadEditor.SetMemoryPackValue(empty, target.Items, "v");
        using var scope = new AssertionScope();
        edited.Should().Equal(expected);
        MemoryPackRecordSerializer.Serialize(target).Should().Equal(expected);
    }

    private sealed class Leaf<T> : IRecordable
    {
        public T[] Items = [];
        public void RecordData(IChronicler chronicler) => chronicler.LookValue(ref Items, "v");
    }

    private readonly record struct Plain(int Value);
    private readonly record struct Encoded(int Value);

    private sealed class EncodedArrayFormatter : MemoryPackFormatter<Encoded[]>
    {
        public override void Serialize<TBufferWriter>(ref MemoryPackWriter<TBufferWriter> writer, scoped ref Encoded[]? value)
        {
            if (value is null)
            {
                writer.WriteNullCollectionHeader();
                return;
            }

            writer.WriteCollectionHeader(value.Length);
            foreach (Encoded item in value)
                writer.WriteUnmanaged(item.Value ^ 1);
        }

        public override void Deserialize(ref MemoryPackReader reader, scoped ref Encoded[]? value)
        {
            if (!reader.TryReadCollectionHeader(out int count))
            {
                value = null;
                return;
            }

            value = new Encoded[count];
            for (int i = 0; i < count; i++)
                value[i] = new Encoded(reader.ReadUnmanaged<int>() ^ 1);
        }
    }
}
#endif
