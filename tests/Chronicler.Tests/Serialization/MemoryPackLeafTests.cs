#if !CHRONICLER_DISABLE_MEMORYPACK
using System;
using System.Collections.Generic;
using Chronicler.Serialization;
using FluentAssertions;
using MemoryPack;
using Xunit;

namespace Chronicler.Tests;

[Collection("MemoryPack compatibility")]
public sealed partial class MemoryPackLeafTests
{
    [Fact]
    public void Populate_ShouldKeepSharedReferencesWhenAChildDecodesAnotherPayload()
    {
        var child = new Child { Payload = MemoryPackSerializer.Serialize("nested") };
        var source = new Leaf<Child[]> { Value = [child, child] };
        byte[] bytes = MemoryPackRecordSerializer.Serialize(source);

        var target = new Leaf<Child[]>();
        MemoryPackRecordSerializer.Populate(target, bytes);

        target.Value.Should().HaveCount(2);
        target.Value[0].Decoded.Should().Be("nested");
        target.Value[1].Should().BeSameAs(target.Value[0]);
    }

    [Fact]
    public void Populate_InsideAnExternalFormatter_ShouldPreserveItsReferences()
    {
        var unit = new object();
        var context = new ChronicleContext();
        context.Links.RegisterInstance("unit", unit);
        var child = new Child
        {
            Record = true,
            Payload = MemoryPackRecordSerializer.Serialize(new Link { Unit = unit }, context)
        };
        byte[] bytes = MemoryPackSerializer.Serialize(new[] { child, child });

        Child[] result = MemoryPackSerializer.Deserialize<Child[]>(bytes)!;

        result[0].Decoded.Should().Be("unit");
        result[1].Should().BeSameAs(result[0]);
    }

    [Fact]
    public void Populate_ShouldLeaveTheLeafIntactOnFailureAndRecoverOnRetry()
    {
        var child = new Child();
        var source = new Leaf<Child[]> { Value = [child, child] };
        Child[] original = [new Child()];
        var target = new Leaf<Child[]> { Value = original };
        byte[] invalid = MemoryPackRecordSerializer.Serialize(source);

        FluentActions.Invoking(() => MemoryPackRecordSerializer.Populate(target, invalid))
            .Should().Throw<MemoryPackSerializationException>();
        target.Value.Should().BeSameAs(original);

        child.Payload = MemoryPackSerializer.Serialize("retry");
        MemoryPackRecordSerializer.Populate(target, MemoryPackRecordSerializer.Serialize(source));
        target.Value[0].Decoded.Should().Be("retry");
        target.Value[1].Should().BeSameAs(target.Value[0]);
    }

    [Fact]
    public void Populate_ShouldReplaceACollectionWithoutMutatingTheOldValue()
    {
        var original = new List<int> { 99 };
        var target = new Leaf<List<int>> { Value = original };
        var source = new Leaf<List<int>> { Value = [2, 5, 2] };

        MemoryPackRecordSerializer.Populate(target, MemoryPackRecordSerializer.Serialize(source));
        target.Value.Should().Equal(2, 5, 2);
        original.Should().Equal(99);

        source.Value.Clear();
        MemoryPackRecordSerializer.Populate(target, MemoryPackRecordSerializer.Serialize(source));
        target.Value.Should().BeEmpty();
    }

    [Fact]
    public void Populate_ShouldRejectTruncatedRawDataBeforeAssignment()
    {
        var target = new Leaf<long> { Value = 99 };
        byte[] bytes = MemoryPackRecordSerializer.Serialize(new Leaf<int> { Value = 42 });

        FluentActions.Invoking(() => MemoryPackRecordSerializer.Populate(target, bytes))
            .Should().Throw<MemoryPackSerializationException>();
        target.Value.Should().Be(99);
    }

    [Fact]
    public void Populate_ShouldMatchRawWriterEvenWithAnExplicitFormatter()
    {
        MemoryPackFormatterProvider.Register(new RejectRawFormatter());
        var target = new Leaf<Raw>();
        byte[] bytes = MemoryPackRecordSerializer.Serialize(new Leaf<Raw> { Value = new Raw(long.MinValue) });

        MemoryPackRecordSerializer.Populate(target, bytes);

        target.Value.Bits.Should().Be(long.MinValue);
    }

    private readonly record struct Raw(long Bits);

    private sealed class RejectRawFormatter : MemoryPackFormatter<Raw>
    {
        public override void Serialize<TBufferWriter>(ref MemoryPackWriter<TBufferWriter> writer, scoped ref Raw value)
            => throw new InvalidOperationException("The raw writer must bypass this formatter.");

        public override void Deserialize(ref MemoryPackReader reader, scoped ref Raw value)
            => throw new InvalidOperationException("The raw reader must bypass this formatter.");
    }

    private sealed class Link : IRecordable
    {
        public object? Unit;
        public void RecordData(IChronicler chronicler) => chronicler.LookLink(ref Unit, "unit");
    }

    private sealed class Leaf<T> : IRecordable
    {
        public T Value = default!;

        public void RecordData(IChronicler chronicler)
            => chronicler.LookValue(ref Value, "v");
    }

    [MemoryPackable(GenerateType.CircularReference)]
    private sealed partial class Child
    {
        [MemoryPackOrder(0)]
        public byte[] Payload { get; set; } = [];

        [MemoryPackOrder(1)]
        public bool Record { get; set; }

        [MemoryPackIgnore]
        public string? Decoded { get; private set; }

        [MemoryPackOnDeserialized]
        private void DecodePayload()
        {
            if (!Record)
            {
                Decoded = MemoryPackSerializer.Deserialize<string>(Payload);
                return;
            }

            var context = new ChronicleContext();
            context.Links.RegisterInstance<object>("unit", "unit");
            var link = new Link();
            MemoryPackRecordSerializer.Populate(link, Payload, context);
            Decoded = (string?)link.Unit;
        }
    }
}
#endif
