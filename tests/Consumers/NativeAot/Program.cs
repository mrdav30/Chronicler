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
        if (JsonSerializer.IsReflectionEnabledByDefault || (RuntimeFeature.IsDynamicCodeSupported && operation != "managed"))
            throw new InvalidOperationException("Run the published NativeAOT executable with JSON reflection disabled.");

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

            case "managed":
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
                CheckRegisteredList(operation == "list-save");
                break;
#endif

            default:
                throw new ArgumentException("Unknown operation.");
        }

        Console.WriteLine($"Reflection-free {operation} passed.");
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
        if (record.Value.State != 42)
            throw new InvalidOperationException("State restore failed.");
        string edited = SerializationPayloadEditor.SetJsonValueWithMetadata(fixture, new Counter(7), metadata.Counter, "v");
        JsonRecordSerializer.PopulateWithMetadata(record, edited, metadata);
        if (record.Value.State != 7)
            throw new InvalidOperationException("Edited state was lost.");
    }

#if !CHRONICLER_DISABLE_MEMORYPACK
    private static void CheckRegisteredList(bool save)
    {
        MemoryPackFormatterProvider.Register(new ListFormatter<int>());
        const string listFixture = "AQEBAQAAAP7///8BAAAAdggAAAABAAAAKgAAAA==";
        var list = new Record<List<int>>();
        if (save)
        {
            list.Value = [42];
            if (Convert.ToBase64String(MemoryPackRecordSerializer.Serialize(list)) != listFixture)
                throw new InvalidOperationException("List bytes changed.");
        }
        else
        {
            MemoryPackRecordSerializer.Populate(list, Convert.FromBase64String(listFixture));
            if (list.Value is not [42])
                throw new InvalidOperationException("Registered list restore failed.");
        }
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

    private sealed record Counter(int State) : IStateBacked<int>;

    [JsonSerializable(typeof(int))]
    [JsonSerializable(typeof(Counter))]
    private partial class HostJson : JsonSerializerContext { }
}
