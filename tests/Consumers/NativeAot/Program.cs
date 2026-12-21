using System;
#if !CHRONICLER_DISABLE_MEMORYPACK
using System.Collections.Generic;
#endif
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using Chronicler.Hashing;
using Chronicler.Serialization;
using Chronicler.Timing;
#if !CHRONICLER_DISABLE_MEMORYPACK
using MemoryPack;
using MemoryPack.Formatters;
#endif

namespace Chronicler.Tests.NativeAot;

internal static partial class Program
{
    public static void Main(string[] args)
    {
        // Frozen before the metadata change. Run save and load in separate native processes.
        const string Snapshot = """{"clock":{"SchemaVersion":1,"FrameCount":3,"ElapsedTime":{"SchemaVersion":1,"WholeSeconds":1,"FractionalSecond":2147483648},"StepDuration":{"SchemaVersion":1,"FractionalSecond":2147483648}},"link":"unit"}""";

        string operation = args[0];
        if (JsonSerializer.IsReflectionEnabledByDefault || RuntimeFeature.IsDynamicCodeSupported)
            throw new InvalidOperationException("Run with dynamic code and JSON reflection disabled.");

        var world = new World();
        var context = new ChronicleContext();
        var unit = new object();
        context.Links.RegisterInstance("unit", unit);

        switch (operation)
        {
            case "save":
                world.Link = unit;
                world.Clock.Advance();
                world.Clock.Advance();
                world.Clock.Advance();
                if (JsonRecordSerializer.Serialize(world, context) != Snapshot)
                    throw new InvalidOperationException("Clock or link bytes changed.");
                break;

            case "load":
                var original = world.Clock;
                world.Clock.SetStepDuration(new ChronicleDuration(1, 0));
                world.Omitted = 8;
                JsonRecordSerializer.Populate(world, Snapshot, context);
                if (world.Clock != original || world.Link != unit || world.Omitted != 0 ||
                    ChronicleHashSerializer.Compute(world.Clock).ToString() != "5a4710dfe953a8d69e5aa07a95ac92cc")
                    throw new InvalidOperationException("Restored identity, default or hash changed.");
                world.Clock.Advance();
                if (world.Clock.FrameCount != 4 || world.Clock.ElapsedTime != new ChronicleTimestamp(2, 0))
                    throw new InvalidOperationException("Clock diverged after restore.");
                break;

            case "factory":
                var factory = new StateJsonConverterFactory();
                if (factory.CanConvert(typeof(int)))
                    throw new InvalidOperationException("A value type cannot be a state-backed class.");
                ExpectClosedConverterGuidance(() => factory.CanConvert(typeof(Counter)));
                ExpectClosedConverterGuidance(() => factory.CreateConverter(typeof(Counter), new JsonSerializerOptions()));
                break;

            case "edit":
                if (SerializationPayloadEditor.SetJsonValue("{}", 42, "v") != """{"v":42}""")
                    throw new InvalidOperationException("Unexpected integer payload.");
                break;

            case "host-save":
            case "host-load":
                CheckHostMetadata(operation == "host-save");
                break;

#if !CHRONICLER_DISABLE_MEMORYPACK
            case "list-save":
            case "list-load":
                CheckRegisteredCollections(operation == "list-save");
                break;

            case "item-load":
                // Never construct or serialize Item here. A writer can hide missing reader metadata.
                MemoryPackFormatterProvider.Register<Item>();
                var items = Restore<Item[]>("AQEBAQAAAP7///8BAAAAdhAAAAABAAAAAfz///8DAAAAQWRh");
                if (items is not [{ Name: "Ada" }])
                    throw new InvalidOperationException("Generated array restore failed.");
                break;
#endif

            default:
                throw new ArgumentException("Unknown operation.");
        }

        Console.WriteLine($"Reflection-free {operation} passed.");
    }

    private static void ExpectClosedConverterGuidance(Action operation)
    {
        try
        {
            operation();
            throw new InvalidOperationException("The reflection factory accepted a NativeAOT request.");
        }
        catch (NotSupportedException error) when (error.Message.Contains("StateJsonConverter<TRecord, TState>")) { }
    }

    private static void CheckHostMetadata(bool save)
    {
        var options = new JsonSerializerOptions();
        options.Converters.Add(new StateJsonConverter<Counter, int>(state => new Counter(state)));
        var metadata = new HostJson(options);
        const string fixture = """{"v":{"State":42}}""";
        var record = new Record<Counter>();
        if (save)
        {
            record.Value = new Counter(42);
            if (JsonRecordSerializer.SerializeWithMetadata(record, metadata) != fixture)
                throw new InvalidOperationException("Unexpected state payload.");
            return;
        }

        JsonRecordSerializer.PopulateWithMetadata(record, fixture, metadata);
        if (record.Value.Count != 42)
            throw new InvalidOperationException("State restore failed.");
        string edited = SerializationPayloadEditor.SetJsonValueWithMetadata(fixture, new Counter(7), metadata.Counter, "v");
        JsonRecordSerializer.PopulateWithMetadata(record, edited, metadata);
        if (record.Value.Count != 7)
            throw new InvalidOperationException("Edited state was lost.");
    }

#if !CHRONICLER_DISABLE_MEMORYPACK
    private static void CheckRegisteredCollections(bool save)
    {
        MemoryPackFormatterProvider.Register(new ListFormatter<int>());
        MemoryPackFormatterProvider.Register(new ListFormatter<Unit>());
        MemoryPackFormatterProvider.Register(new ArrayFormatter<Unit>());

        const string raw = "AQEBAQAAAP7///8BAAAAdggAAAAqAAAAAAAAAA==";
        const string ints = "AQEBAQAAAP7///8BAAAAdggAAAABAAAAKgAAAA==";
        const string units = "AQEBAQAAAP7///8BAAAAdgwAAAABAAAAKgAAAAAAAAA=";
        const string empty = "AQEBAQAAAP7///8BAAAAdgQAAAAAAAAA";
        if (save)
        {
            CheckBytes(new Unit(42), raw);
            CheckBytes<List<int>>([42], ints);
            CheckBytes<List<Unit>>([new Unit(42)], units);
            CheckBytes<Unit[]>([new Unit(42)], units);
            CheckBytes<List<int>>([], empty);
            CheckBytes<Unit[]>([], empty);
            return;
        }

        if (Restore<Unit>(raw).Bits != 42 ||
            Restore<List<int>>(ints) is not [42] ||
            Restore<List<Unit>>(units) is not [{ Bits: 42 }] ||
            Restore<Unit[]>(units) is not [{ Bits: 42 }] ||
            Restore<List<int>>(empty) is not [] ||
            Restore<Unit[]>(empty) is not [])
            throw new InvalidOperationException("MemoryPack value restore failed.");
    }

    private static void CheckBytes<T>(T value, string expected)
    {
        byte[] bytes = MemoryPackRecordSerializer.Serialize(new Record<T> { Value = value });
        if (Convert.ToBase64String(bytes) != expected)
            throw new InvalidOperationException($"Wire format changed for {typeof(T)}.");
    }

    private static T Restore<T>(string fixture)
    {
        var record = new Record<T>();
        MemoryPackRecordSerializer.Populate(record, Convert.FromBase64String(fixture));
        return record.Value;
    }

    private readonly record struct Unit(long Bits);

    [MemoryPackable]
    private sealed partial class Item
    {
        public string Name { get; set; } = string.Empty;
    }
#endif

    private sealed class World : IRecordable
    {
        public ChronicleClock Clock = new(new ChronicleDuration(0, 0x80000000));
        public object? Link;
        public int Omitted;

        public void RecordData(IChronicler chronicler)
        {
            chronicler.LookDeep(ref Clock, "clock");
            chronicler.LookLink(ref Link, "link");
            chronicler.LookValue(ref Omitted, "omitted");
        }
    }

    private sealed class Record<T> : IRecordable
    {
        public T Value = default!;

        public void RecordData(IChronicler chronicler) => chronicler.LookValue(ref Value, "v");
    }

    // Default object metadata would write Count instead of the canonical State envelope.
    private sealed record Counter(int Count) : IStateBacked<int>
    {
        int IStateBacked<int>.State => Count;
    }

    [JsonSerializable(typeof(int))]
    [JsonSerializable(typeof(Counter))]
    private partial class HostJson : JsonSerializerContext { }
}
