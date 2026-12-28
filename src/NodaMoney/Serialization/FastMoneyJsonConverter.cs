using System.Text.Json;
using System.Text.Json.Serialization;

namespace NodaMoney.Serialization;

/// <summary>Converts a FastMoney type to or from JSON.</summary>
/// <remarks>Used by System.Text.Json to do the (de)serialization. Uses the same format as <see cref="MoneyJsonConverter"/>,
/// like "EUR 234.2500", always with 4 decimals. Read values are rounded to 4 decimals like the <see cref="FastMoney"/>
/// constructor does, whatever <see cref="Context.MoneyContext"/> is current.</remarks>
#pragma warning disable CA1704
public class FastMoneyJsonConverter : JsonConverter<FastMoney>
#pragma warning restore CA1704
{
    const string InvalidFormatMessage = "Invalid format for FastMoney. Expected format is '<Currency> <Amount>', like 'EUR 234.25'.";

    /// <inheritdoc />
    public override FastMoney Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        // Only asked to convert FastMoney itself; System.Text.Json handles FastMoney? through its own nullable converter.
        if (reader.TokenType == JsonTokenType.Null)
        {
            throw new JsonException(
                "Null value encountered for 'FastMoney' during JSON deserialization. This value is not allowed. Use FastMoney? instead or make sure the JSON value is not null.");
        }

        // Only the string form; the legacy object form of Money is not read as FastMoney.
        if (reader.TokenType != JsonTokenType.String)
            throw new JsonException(InvalidFormatMessage);

        if (!MoneyStringParser.TryParse(reader.GetString().AsSpan(), out decimal amount, out string currencyCode))
            throw new JsonException(InvalidFormatMessage);

        CurrencyInfo currency;
        try
        {
            currency = CurrencyInfo.FromCode(currencyCode);
        }
        catch (Exception ex) when (ex is FormatException or ArgumentException or InvalidCurrencyException)
        {
            throw new JsonException(InvalidFormatMessage, ex);
        }

        try
        {
            return new FastMoney(amount, currency);
        }
        catch (ArgumentOutOfRangeException ex)
        {
            throw new JsonException(FastMoney.OutOfRangeMessage, ex);
        }
    }

    /// <inheritdoc />
    public override void Write(Utf8JsonWriter writer, FastMoney value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value.ToSerializedString());
}
