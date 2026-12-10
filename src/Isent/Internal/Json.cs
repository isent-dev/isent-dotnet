using System;
using System.Collections.Generic;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace Isent.Internal;

/// <summary>
/// The wire format: snake_case names come from <see cref="JsonPropertyNameAttribute"/> on every property, so keys of
/// free-form maps (dictionaries) and of your own objects inside them are never renamed.
/// </summary>
internal static class IsentJson
{
    internal static readonly JsonSerializerOptions Options = CreateOptions();

    private static JsonSerializerOptions CreateOptions()
    {
        var resolver = new DefaultJsonTypeInfoResolver();
        resolver.Modifiers.Add(SkipUnsetOptionals);
        var options = new JsonSerializerOptions
        {
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            // Integers that the API documents as "an integer or a numeric string".
            NumberHandling = JsonNumberHandling.AllowReadingFromString,
            // Request bodies are not HTML: keep <, > and non-ASCII text readable.
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            TypeInfoResolver = resolver,
        };
        options.MakeReadOnly();
        return options;
    }

    /// <summary>An <see cref="Optional{T}"/> property is written only when it is set.</summary>
    private static void SkipUnsetOptionals(JsonTypeInfo typeInfo)
    {
        if (typeInfo.Kind != JsonTypeInfoKind.Object)
        {
            return;
        }

        foreach (var property in typeInfo.Properties)
        {
            var type = property.PropertyType;
            if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(Optional<>))
            {
                property.ShouldSerialize = static (_, value) => value is IOptionalValue { IsSet: true };
            }
        }
    }

    internal static byte[] Serialize<T>(T value) => JsonSerializer.SerializeToUtf8Bytes(value, Options);

    /// <summary>A request body; a null request is the caller's mistake.</summary>
    internal static byte[] Body<T>(T request, string parameterName)
        where T : class =>
        request is null ? throw new ArgumentNullException(parameterName) : Serialize(request);
}

/// <summary>Lets the serializer ask any <see cref="Optional{T}"/> whether it is set.</summary>
internal interface IOptionalValue
{
    bool IsSet { get; }
}

internal sealed class OptionalJsonConverterFactory : JsonConverterFactory
{
    public override bool CanConvert(Type typeToConvert) =>
        typeToConvert.IsGenericType && typeToConvert.GetGenericTypeDefinition() == typeof(Optional<>);

    public override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options) =>
        (JsonConverter)Activator.CreateInstance(typeof(OptionalJsonConverter<>).MakeGenericType(typeToConvert.GetGenericArguments()[0]))!;
}

internal sealed class OptionalJsonConverter<T> : JsonConverter<Optional<T>>
{
    public override bool HandleNull => true;

    public override Optional<T> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        new(JsonSerializer.Deserialize<T>(ref reader, options)!);

    public override void Write(Utf8JsonWriter writer, Optional<T> value, JsonSerializerOptions options) =>
        JsonSerializer.Serialize(writer, value.Value, options);
}

internal sealed class AddressListJsonConverter : JsonConverter<AddressList>
{
    public override AddressList? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.TokenType switch
        {
            JsonTokenType.String => AddressList.FromAddress(reader.GetString()!),
            JsonTokenType.StartArray => AddressList.FromAddresses(JsonSerializer.Deserialize<List<string>>(ref reader, options)!),
            _ => throw new JsonException("Expected an address or an array of addresses."),
        };

    // Always an array, one address included: the API accepts both, and one shape keeps requests predictable.
    public override void Write(Utf8JsonWriter writer, AddressList value, JsonSerializerOptions options)
    {
        writer.WriteStartArray();
        foreach (var address in value)
        {
            writer.WriteStringValue(address);
        }

        writer.WriteEndArray();
    }
}
