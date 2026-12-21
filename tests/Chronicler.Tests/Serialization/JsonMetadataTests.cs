using System;
using System.Diagnostics;
using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using Chronicler.Serialization;
using FluentAssertions;
using Xunit;

namespace Chronicler.Tests;

public partial class JsonMetadataTests
{
    [Theory]
    [InlineData("load")]
    [InlineData("factory")]
    public async Task JsonContracts_ShouldWorkWithoutDynamicCodeOrReflection(string operation)
    {
        // The runtime reads both feature switches at process startup.
        var start = new ProcessStartInfo("dotnet")
        {
            ArgumentList = { Path.Combine(AppContext.BaseDirectory, "NativeAot.dll"), operation },
            RedirectStandardError = true,
            UseShellExecute = false
        };
        using var process = Process.Start(start)!;
        string error = await process.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken);
        await process.WaitForExitAsync(TestContext.Current.CancellationToken);
        process.ExitCode.Should().Be(0, "{0} must work without dynamic code or JSON reflection. {1}", operation, error);
    }

    [Fact]
    public void ExplicitContracts_ShouldPreserveNestedFieldsLinksDefaultsAndHostNaming()
    {
        var metadata = new HostJson(new JsonSerializerOptions
        {
            IncludeFields = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = true,
            IndentCharacter = '\t',
            IndentSize = 1,
            NewLine = "\n",
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        });
        var source = new Root();
        source.Child.Stats.Score = 42;
        source.Link = new object();
        var save = new ChronicleContext();
        save.Links.RegisterInstance("a&b", source.Link);

        string json = JsonRecordSerializer.SerializeWithMetadata(source, metadata, save);
        json.Should().StartWith("{\n\t\"Child\": {\n\t\t\"stats\": {")
            .And.Contain("\"score\": 42").And.Contain("\"link\": \"a&b\"");
        JsonRecordSerializer.Serialize(source, save).Should().Be(
            """{"Child":{"stats":{"Score":42}},"link":"a\u0026b"}""");

        string edited = SerializationPayloadEditor.SetJsonValueWithMetadata(
            json, new Stats { Score = 7 }, metadata.Stats, "Child", "stats");
        edited.Should().Be("""{"Child":{"stats":{"score":7}},"link":"a\u0026b"}""");

        var load = new ChronicleContext();
        var unit = new object();
        load.Links.RegisterInstance("a&b", unit);
        var target = new Root();
        var existing = target.Child;
        target.Child.Omitted = 1;
        JsonRecordSerializer.PopulateWithMetadata(target, edited, metadata, load);

        target.Link.Should().BeSameAs(unit);
        target.Child.Should().BeSameAs(existing);
        target.Child.Stats.Score.Should().Be(7);
        target.Child.Omitted.Should().Be(0);
    }

    [Fact]
    public void MissingLeafContract_ShouldFailWithoutUsingReflection()
    {
        var root = new Root();
        root.Child.Stats.Score = 1;
        var metadata = LinkOnlyJson.Default;

        FluentActions.Invoking(() => JsonRecordSerializer.SerializeWithMetadata(root, metadata))
            .Should().Throw<NotSupportedException>().WithMessage("*Stats*");
        FluentActions.Invoking(() => JsonRecordSerializer.PopulateWithMetadata(
            root, """{"Child":{"stats":{"Score":2}}}""", metadata))
            .Should().Throw<NotSupportedException>().WithMessage("*Stats*");
        root.Child.Stats.Score.Should().Be(1);
    }

    [Fact]
    public void MetadataMethods_ShouldRejectNullContracts()
    {
        FluentActions.Invoking(() => JsonRecordSerializer.SerializeWithMetadata(new Root(), null!))
            .Should().Throw<ArgumentNullException>().WithParameterName("metadata");
        FluentActions.Invoking(() => JsonRecordSerializer.PopulateWithMetadata(new Root(), "{}", null!))
            .Should().Throw<ArgumentNullException>().WithParameterName("metadata");
        FluentActions.Invoking(() => SerializationPayloadEditor.SetJsonValueWithMetadata("{}", 1, null!, "v"))
            .Should().Throw<ArgumentNullException>().WithParameterName("metadata");
    }

    [Fact]
    public void DirectConverter_ShouldRespectAnExplicitResolverOnMutableOptions()
    {
        var converter = new StateJsonConverter<Counter, Stats>(state => new Counter(state));
        var options = new JsonSerializerOptions { TypeInfoResolver = HostJson.Default, IncludeFields = true };
        using var buffer = new MemoryStream();
        using var writer = new Utf8JsonWriter(buffer);
        converter.Write(writer, new Counter(new Stats { Score = 9 }), options);
        writer.Flush();

        var reader = new Utf8JsonReader(buffer.ToArray());
        reader.Read().Should().BeTrue();
        converter.Read(ref reader, typeof(Counter), options).State.Score.Should().Be(9);
    }

    private sealed record Counter(Stats State) : IStateBacked<Stats>;

    private sealed class Root : IRecordable
    {
        public Child Child = new();
        public object? Link;

        public void RecordData(IChronicler chronicler)
        {
            chronicler.LookDeep(ref Child, "Child");
            chronicler.LookLink(ref Link, "link");
        }
    }

    private sealed class Child : IRecordable
    {
        public Stats Stats;
        public int Omitted;

        public void RecordData(IChronicler chronicler)
        {
            chronicler.LookValue(ref Stats, "stats");
            chronicler.LookValue(ref Omitted, "omitted");
        }
    }

    public struct Stats
    {
        public int Score;
    }

    [JsonSourceGenerationOptions(GenerationMode = JsonSourceGenerationMode.Metadata)]
    [JsonSerializable(typeof(Stats))]
    [JsonSerializable(typeof(string))]
    private partial class HostJson : JsonSerializerContext { }

    [JsonSerializable(typeof(string))]
    private partial class LinkOnlyJson : JsonSerializerContext { }
}
