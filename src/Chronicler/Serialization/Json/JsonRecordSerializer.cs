//=======================================================================
// JsonRecordSerializer.cs
//=======================================================================
// MIT License, Copyright (c) 2024-present David Oravsky (mrdav30)
// See LICENSE file in the project root for full license information.
//=======================================================================

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace Chronicler.Serialization;

/// <summary>
/// Saves recorded state to JSON and restores it into host-created objects.
/// </summary>
/// <remarks>Each call made without a session context creates one with an empty link registry.</remarks>
public static class JsonRecordSerializer
{
    internal static readonly JsonSerializerOptions DefaultOptions = CreateOptions(false);
    private static readonly JsonSerializerOptions _indentedOptions = CreateOptions(true);

    /// <inheritdoc cref="Serialize(IRecordable, ChronicleContext, bool)"/>
    public static string Serialize(IRecordable target, bool writeIndented = false)
        => Serialize(target, context: null, writeIndented);

    /// <summary>
    /// Saves the state declared by a recordable instance.
    /// </summary>
    /// <param name="target">The source whose schema runs in <see cref="SerializationMode.Saving"/> mode.</param>
    /// <param name="context">The session that supplies stable link IDs. Null creates a fresh context.</param>
    /// <param name="writeIndented">Whether to indent the output. The default produces compact JSON.</param>
    /// <returns>A JSON object keyed by the recorded field names.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="target"/> is null.</exception>
    /// <exception cref="InvalidOperationException">A non-null recorded link has no stable ID.</exception>
    public static string Serialize(IRecordable target, ChronicleContext? context, bool writeIndented = false)
        => SerializeCore(target, context, writeIndented ? _indentedOptions : DefaultOptions);

    /// <summary>Saves a record using the supplied JSON contracts and indentation settings.</summary>
    /// <param name="target">The record whose schema to run.</param>
    /// <param name="metadata">Generated contracts for each recorded leaf type and for string link IDs.</param>
    /// <param name="context">The link session. Null creates a fresh context.</param>
    /// <returns>The recorded JSON object.</returns>
    /// <exception cref="ArgumentNullException">The target or metadata is null.</exception>
    /// <exception cref="NotSupportedException">A required JSON contract is missing.</exception>
    public static string SerializeWithMetadata(IRecordable target, JsonSerializerContext metadata, ChronicleContext? context = null)
        => SerializeCore(target, context, GetOptions(metadata));

    private static string SerializeCore(IRecordable target, ChronicleContext? context, JsonSerializerOptions options)
    {
        if (target == null)
            throw new ArgumentNullException(nameof(target));

        context ??= new ChronicleContext();

        var chronicler = new JsonRecordWriter(options, context);
        target.RecordData(chronicler);
        return chronicler.ToJson();
    }

    /// <inheritdoc cref="Populate(IRecordable, string, ChronicleContext)"/>
    public static void Populate(IRecordable target, string json)
        => Populate(target, json, context: null);

    /// <summary>
    /// Applies a JSON record to an existing instance.
    /// </summary>
    /// <param name="target">The object to mutate. Initialize owned class instances needed by present deep records.</param>
    /// <param name="json">The nonblank JSON object containing the recorded fields.</param>
    /// <param name="context">The destination session for link resolution. Null creates a fresh context.</param>
    /// <remarks>
    /// Runs the target schema, then calls <see cref="ChronicleContext.ResolveDeferredLinks"/>.
    /// A failure can leave earlier assignments applied. A supplied context retains pending callbacks.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="target"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="json"/> is null, empty, or whitespace.</exception>
    /// <exception cref="JsonException">The payload is malformed or a recorded value cannot be read as its declared type.</exception>
    /// <exception cref="InvalidOperationException">
    /// A record that is read as an object has another JSON shape, a present deep class lacks an initialized
    /// target, or link resolution fails.
    /// </exception>
    public static void Populate(IRecordable target, string json, ChronicleContext? context)
        => PopulateCore(target, json, context, DefaultOptions);

    /// <summary>Restores an existing record using the supplied JSON contracts, then resolves deferred links.</summary>
    /// <param name="target">The existing object to populate.</param>
    /// <param name="json">The recorded JSON object.</param>
    /// <param name="metadata">Generated contracts for each recorded leaf type and for string link IDs.</param>
    /// <param name="context">The link session. Null creates a fresh context.</param>
    /// <exception cref="ArgumentNullException">The target or metadata is null.</exception>
    /// <exception cref="NotSupportedException">A required JSON contract is missing.</exception>
    public static void PopulateWithMetadata(IRecordable target, string json, JsonSerializerContext metadata, ChronicleContext? context = null)
        => PopulateCore(target, json, context, GetOptions(metadata));

    private static void PopulateCore(IRecordable target, string json, ChronicleContext? context, JsonSerializerOptions options)
    {
        if (target == null)
            throw new ArgumentNullException(nameof(target));
        if (string.IsNullOrWhiteSpace(json))
            throw new ArgumentException("Serialized JSON must not be null or empty.", nameof(json));

        context ??= new ChronicleContext();

        using var chronicler = new JsonRecordReader(json, options, context);
        target.RecordData(chronicler);
        context.ResolveDeferredLinks();
    }

    private static JsonSerializerOptions GetOptions(JsonSerializerContext metadata)
        => metadata?.Options ?? throw new ArgumentNullException(nameof(metadata));

    private static JsonSerializerOptions CreateOptions(bool writeIndented)
    {
        var options = new JsonSerializerOptions { IncludeFields = true, WriteIndented = writeIndented };
        PrepareOptions(options);
        return options;
    }

    internal static void PrepareOptions(JsonSerializerOptions options)
    {
        options.TypeInfoResolver ??= JsonSerializer.IsReflectionEnabledByDefault
            ? new DefaultJsonTypeInfoResolver()
            : RecordJsonContext.Default;
        options.MakeReadOnly();
    }

    internal static JsonTypeInfo<T> GetMetadata<T>(JsonSerializerOptions options)
        => (JsonTypeInfo<T>)options.GetTypeInfo(typeof(T));

    private sealed class JsonRecordWriter : IChronicler
    {
        private readonly OrderedStringMap<string> _entries = new(8, StringComparer.Ordinal);
        private readonly JsonSerializerOptions _options;

        public JsonRecordWriter(JsonSerializerOptions options, ChronicleContext context)
        {
            _options = options;
            Context = context;
        }

        public ChronicleContext Context { get; }

        public SerializationMode Mode => SerializationMode.Saving;

        public void LookValue<T>(ref T value, string name, T? defaultValue = default)
        {
            if (value is null || EqualityComparer<T>.Default.Equals(value, defaultValue!))
                return;

            _entries[name] = JsonSerializer.Serialize(value, GetMetadata<T>(_options));
        }

        public void LookDeep<T>(ref T value, string name) where T : class, IRecordable
        {
            if (value == null)
            {
                _entries[name] = "null";
                return;
            }

            var nested = new JsonRecordWriter(_options, Context);
            value.RecordData(nested);
            _entries[name] = nested.ToJson();
        }

        public void LookDeepStruct<T>(ref T value, string name) where T : struct, IRecordable
        {
            var nested = new JsonRecordWriter(_options, Context);
            value.RecordData(nested);
            _entries[name] = nested.ToJson();
        }

        public void LookNullableDeep<T>(ref T? value, string name) where T : struct, IRecordable
        {
            if (!value.HasValue)
                return;

            T nestedValue = value.Value;
            var nested = new JsonRecordWriter(_options, Context);
            nestedValue.RecordData(nested);
            _entries[name] = nested.ToJson();
        }

        public void LookLink<T>(
            ref T value,
            string name,
            string? slot = null,
            RecordLinkResolveMode resolveMode = RecordLinkResolveMode.Immediate,
            Action<T>? assignLoadedValue = null)
        {
            string? id = null;
            if (value is not null
                && !Context.Links.TryGetReferenceId(value, out id, slot))
            {
                throw new InvalidOperationException(
                    $"Unable to save link '{name}' of type {typeof(T).Name} because no stable id could be produced{FormatSlot(slot)}.");
            }

            _entries[name] = JsonSerializer.Serialize(id, GetMetadata<string?>(_options));
        }

        public string ToJson()
        {
            using var stream = new MemoryStream();
            var settings = new JsonWriterOptions
            {
                Indented = _options.WriteIndented,
                IndentCharacter = _options.IndentCharacter,
                IndentSize = _options.IndentSize,
                NewLine = _options.NewLine,
                Encoder = _options.Encoder
            };
            using (var writer = new Utf8JsonWriter(stream, settings))
            {
                writer.WriteStartObject();

                foreach (var entry in _entries)
                {
                    writer.WritePropertyName(entry.Key);
                    using var document = JsonDocument.Parse(entry.Value);
                    document.RootElement.WriteTo(writer);
                }

                writer.WriteEndObject();
            }

            return Encoding.UTF8.GetString(stream.ToArray());
        }
    }

    private sealed class JsonRecordReader : IChronicler, IDisposable
    {
        private readonly JsonDocument _document;
        private readonly JsonElement _root;
        private readonly JsonSerializerOptions _options;

        public JsonRecordReader(string json, JsonSerializerOptions options, ChronicleContext context)
        {
            _document = JsonDocument.Parse(json);
            _root = _document.RootElement;
            _options = options;
            Context = context;
        }

        public ChronicleContext Context { get; }

        public SerializationMode Mode => SerializationMode.Loading;

        public void LookValue<T>(ref T value, string name, T? defaultValue = default)
        {
            if (!_root.TryGetProperty(name, out JsonElement entry))
            {
                value = defaultValue!;
                return;
            }

            if (entry.ValueKind == JsonValueKind.Null)
            {
                value = defaultValue!;
                return;
            }

            T? loadedValue = entry.Deserialize(GetMetadata<T>(_options));
            if (loadedValue is null)
            {
                value = defaultValue!;
                return;
            }

            value = loadedValue;
        }

        public void LookDeep<T>(ref T value, string name) where T : class, IRecordable
        {
            if (!_root.TryGetProperty(name, out JsonElement entry) || entry.ValueKind == JsonValueKind.Null)
                return;

            if (value == null)
                throw new InvalidOperationException(
                    $"Unable to load '{name}' because {typeof(T).Name} must already be instantiated for a deep chronicler load.");

            using var nested = new JsonRecordReader(entry.GetRawText(), _options, Context);
            value.RecordData(nested);
        }

        public void LookDeepStruct<T>(ref T value, string name) where T : struct, IRecordable
        {
            if (!_root.TryGetProperty(name, out JsonElement entry) || entry.ValueKind == JsonValueKind.Null)
            {
                value = CreateDefaultDeepStruct<T>();
                return;
            }

            value = new();
            using var nested = new JsonRecordReader(entry.GetRawText(), _options, Context);
            value.RecordData(nested);
        }

        public void LookNullableDeep<T>(ref T? value, string name) where T : struct, IRecordable
        {
            if (!_root.TryGetProperty(name, out JsonElement entry) || entry.ValueKind == JsonValueKind.Null)
            {
                value = null;
                return;
            }

            T nestedValue = new();
            using var nested = new JsonRecordReader(entry.GetRawText(), _options, Context);
            nestedValue.RecordData(nested);
            value = nestedValue;
        }

        public void LookLink<T>(
            ref T value,
            string name,
            string? slot = null,
            RecordLinkResolveMode resolveMode = RecordLinkResolveMode.Immediate,
            Action<T>? assignLoadedValue = null)
        {
            if (!TryReadLinkId(name, out string? id))
            {
                value = default!;
                assignLoadedValue?.Invoke(value);
                return;
            }

            if (resolveMode == RecordLinkResolveMode.Deferred)
            {
                LoadDeferredLink(ref value, name, id, slot, assignLoadedValue);
                return;
            }

            LoadImmediateLink(ref value, name, id, slot, assignLoadedValue);
        }

        private bool TryReadLinkId(string name, [NotNullWhen(true)] out string? id)
        {
            if (!_root.TryGetProperty(name, out JsonElement entry)
                || entry.ValueKind == JsonValueKind.Null)
            {
                id = null;
                return false;
            }

            id = entry.Deserialize(GetMetadata<string>(_options));
            return id != null;
        }

        private void LoadDeferredLink<T>(
            ref T value,
            string name,
            string id,
            string? slot,
            Action<T>? assignLoadedValue)
        {
            if (assignLoadedValue == null)
                throw new InvalidOperationException(
                    $"Deferred link '{name}' of type {typeof(T).Name} requires an assignment callback.");

            if (Context.Links.TryResolve(id, out T? deferredValue, slot))
            {
                value = deferredValue!;
                assignLoadedValue(deferredValue!);
                return;
            }

            Context.QueueDeferredLink(name, id, slot, assignLoadedValue);
            value = default!;
        }

        private void LoadImmediateLink<T>(
            ref T value,
            string name,
            string id,
            string? slot,
            Action<T>? assignLoadedValue)
        {
            if (!Context.Links.TryResolve(id, out T? resolvedValue, slot))
                throw new InvalidOperationException(
                    $"Unable to load link '{name}' of type {typeof(T).Name} with id '{id}'{FormatSlot(slot)}.");

            value = resolvedValue!;
            assignLoadedValue?.Invoke(resolvedValue!);
        }

        public void Dispose()
        {
            _document.Dispose();
        }

        private T CreateDefaultDeepStruct<T>() where T : struct, IRecordable
        {
            T defaultValue = new();
            using var nested = new JsonRecordReader("{}", _options, Context);
            defaultValue.RecordData(nested);
            return defaultValue;
        }
    }

    private static string FormatSlot(string? slot)
    {
        return string.IsNullOrEmpty(slot)
            ? string.Empty
            : $" in slot '{slot}'";
    }
}
