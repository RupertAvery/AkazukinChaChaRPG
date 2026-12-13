using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AkazukinChaChaExplorer.Core;

public static class Hex
{
    /// <summary>Parses "0x1F", "$1F", "&amp;H1F", a bare hex string when <paramref name="bareIsHex"/>, or decimal.</summary>
    public static int Parse(string text, bool bareIsHex = false)
    {
        var s = text.Trim();
        if (s.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            return int.Parse(s[2..], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        if (s.StartsWith('$'))
            return int.Parse(s[1..], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        if (s.StartsWith("&H", StringComparison.OrdinalIgnoreCase))
            return int.Parse(s[2..], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        return bareIsHex
            ? int.Parse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture)
            : int.Parse(s, CultureInfo.InvariantCulture);
    }

    public static bool TryParse(string text, out int value, bool bareIsHex = false)
    {
        try { value = Parse(text, bareIsHex); return true; }
        catch (FormatException) { value = 0; return false; }
        catch (OverflowException) { value = 0; return false; }
    }

    public static string X6(int v) => v.ToString("X6", CultureInfo.InvariantCulture);
    public static string X4(int v) => v.ToString("X4", CultureInfo.InvariantCulture);
    public static string X2(int v) => v.ToString("X2", CultureInfo.InvariantCulture);
}

/// <summary>Reads JSON numbers or hex strings ("0x...", "$...") as int.</summary>
public sealed class HexIntConverter : JsonConverter<int>
{
    public override int Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        return reader.TokenType switch
        {
            JsonTokenType.Number => reader.GetInt32(),
            JsonTokenType.String => Hex.Parse(reader.GetString() ?? "0"),
            _ => throw new JsonException($"expected a number or hex string, got {reader.TokenType}"),
        };
    }

    public override void Write(Utf8JsonWriter writer, int value, JsonSerializerOptions options)
        => writer.WriteNumberValue(value);
}

public static class Json
{
    public static readonly JsonSerializerOptions ConfigOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        Converters = { new HexIntConverter() },
    };

    public static readonly JsonSerializerOptions FileOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };
}
