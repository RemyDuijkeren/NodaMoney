using System.Buffers;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using NodaMoney.Context;

namespace NodaMoney.Serialization;

/// <summary>Converts a Money type to or from JSON.</summary>
/// <remarks>Used by System.Text.Json to do the (de)serialization.</remarks>
#pragma warning disable CA1704
public class MoneyJsonConverter : JsonConverter<Money>
#pragma warning restore CA1704
{
    const string InvalidFormatMessage = "Invalid format for Money. Expected format is '<Currency> <Amount>', like 'EUR 234.25'.";

    readonly MoneyContext? _context;

    /// <summary>Initializes a new instance of the <see cref="MoneyJsonConverter"/> class that applies the
    /// <see cref="MoneyContext"/> that is current at deserialization time.</summary>
    /// <remarks>This is the constructor that <see cref="JsonConverterAttribute"/> uses, so it must stay parameterless.</remarks>
    public MoneyJsonConverter() { }

    /// <summary>Initializes a new instance of the <see cref="MoneyJsonConverter"/> class that applies the given
    /// <see cref="MoneyContext"/> to deserialized values.</summary>
    /// <param name="context">The <see cref="MoneyContext"/> to apply to deserialized values.</param>
    /// <remarks>Register an instance in <see cref="JsonSerializerOptions.Converters"/> to keep the exact serialized
    /// amount, by giving it a context with the <see cref="NoRounding"/> strategy. Create the context once and reuse it,
    /// because creating one scans the registered contexts for an equivalent set of options. Values read this way carry
    /// the given context, so mixing them with money built under the current context throws
    /// <see cref="MoneyContextMismatchException"/> until they are realigned.</remarks>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="context"/> is <value>null</value>.</exception>
    public MoneyJsonConverter(MoneyContext context) => _context = context ?? throw new ArgumentNullException(nameof(context));

    /// <inheritdoc />
    public override Money Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.TokenType switch
        {
            // Only asked to convert Money itself; System.Text.Json handles Money? through its own nullable converter.
            JsonTokenType.Null => throw new JsonException(
                "Null value encountered for 'Money' during JSON deserialization. This value is not allowed. Use Money? instead or make sure the JSON value is not null."),
            JsonTokenType.String => ParseMoneyFromString(ref reader),
            JsonTokenType.StartObject => ParseMoneyFromJsonObject(ref reader),
            _ => throw new JsonException(InvalidFormatMessage)
        };

    /// <inheritdoc />
    public override void Write(Utf8JsonWriter writer, Money value, JsonSerializerOptions options) =>
        writer.WriteStringValue($"{value.Currency.Code.ToString(CultureInfo.InvariantCulture)} {value.Amount.ToString(CultureInfo.InvariantCulture)}");

    /// <summary>Parses a JSON string representation of monetary value into a <see cref="Money"/> object.</summary>
    /// <param name="reader">An instance of <see cref="Utf8JsonReader"/> providing the JSON string to parse.</param>
    /// <returns>A <see cref="Money"/> object representing the parsed currency and amount.</returns>
    /// <exception cref="JsonException">Thrown when the JSON string is null, empty, or in an invalid format not adhering to 'Currency Amount'.</exception>
    /// <remarks>This is the new serialization format from v2 and up, like: "EUR 234.25" (or "234.25 EUR")</remarks>
    Money ParseMoneyFromString(ref Utf8JsonReader reader)
    {
        // TODO: serialize non-ISO-4217 currencies with same code as ISO-4217 currencies, like "XXX;NON-ISO 234.25" or something else?
        // TODO: code is now overall unique, so no need for non-ISO-4217 indicator

        // Get the JSON value as UTF-8 bytes and then decode to a ReadOnlySpan<char>, avoiding intermediate string allocations.
        ReadOnlySpan<byte> valueBytes = reader.HasValueSequence ? reader.ValueSequence.ToArray() : reader.ValueSpan;
#if NET5_0_OR_GREATER || NETSTANDARD2_1_OR_GREATER
        ReadOnlySpan<char> valueChars = System.Text.Encoding.UTF8.GetString(valueBytes).AsSpan();
#else
        ReadOnlySpan<char> valueChars = System.Text.Encoding.UTF8.GetString(valueBytes.ToArray()).AsSpan();
#endif
        if (valueChars.IsWhiteSpace())
            throw new JsonException(InvalidFormatMessage);

        if (!MoneyStringParser.TryParse(valueChars, out decimal amount, out string currencyCode))
            throw new JsonException(InvalidFormatMessage);

        try
        {
            // Use the configured context, or the ambient one, so a deserialized value behaves like a constructed one.
            CurrencyInfo currencyInfo = CurrencyInfo.FromCode(currencyCode);
            return new Money(amount, currencyInfo, _context);
        }
        catch (Exception ex) when (ex is FormatException or ArgumentException or InvalidCurrencyException)
        {
            throw new JsonException(InvalidFormatMessage, ex);
        }
    }

    /// <summary>Parses a JSON object and converts it into a <see cref="Money"/> instance.</summary>
    /// <param name="reader">The <see cref="Utf8JsonReader"/> used to parse the JSON object.</param>
    /// <returns>A <see cref="Money"/> instance created from the JSON object.</returns>
    /// <exception cref="JsonException">Thrown if the JSON is invalid, or if required properties such as 'Amount' or 'Currency' are missing.</exception>
    /// <remarks>This is the old serialization format used in v1, like: { "Amount": 234.25, "Currency": "EUR" }.</remarks>
#pragma warning disable CA1704
    Money ParseMoneyFromJsonObject(ref Utf8JsonReader reader)
#pragma warning restore CA1704
    {
        decimal amount = 0;
        Currency currency = Currency.NoCurrency;
        bool hasAmount = false, hasCurrency = false;

        while (reader.Read())
        {
            switch (reader.TokenType)
            {
                case JsonTokenType.EndObject when !hasAmount:
                    throw new JsonException("Missing property 'Amount'!");
                case JsonTokenType.EndObject when !hasCurrency:
                    throw new JsonException("Missing property 'Currency'!");
                case JsonTokenType.EndObject:
                    return new Money(amount, currency, _context);
                case JsonTokenType.PropertyName:
                    string? propertyName = reader.GetString();
                    reader.Read();
                    switch (propertyName)
                    {
                        case "Amount":
                        case "amount":
                            if (reader.TokenType == JsonTokenType.Number)
                            {
                                amount = reader.GetDecimal();
                            }
                            else if (!decimal.TryParse(reader.GetString(), NumberStyles.Any, CultureInfo.InvariantCulture, out amount))
                            {
                                throw new JsonException("Can't parse property 'Amount' to a number!");
                            }

                            hasAmount = true;
                            break;
                        case "Currency":
                        case "currency":
                            var valueAsString = reader.GetString();
                            if (valueAsString == null) break;

                            string[] v = valueAsString.Split([';']);
                            try
                            {
                                // Ignore everything after `;` like ISO-4217 or other namespaces. Use CurrencyInfo for lookup.
                                currency = CurrencyInfo.FromCode(v[0]);
                            }
                            catch (InvalidCurrencyException ex)
                            {
                                throw new JsonException($"Can't parse property 'Currency' to Currency! {ex.Message}");
                            }

                            hasCurrency = true;
                            break;
                        default:
                            throw new JsonException($"Invalid property '{propertyName}' in JSON object!");
                    }

                    break;

                default:
                    throw new JsonException("Invalid JSON format for 'Money'.");
            }
        }

        throw new JsonException("Invalid JSON format for 'Money'. Expected a JSON object (e.g., { \"Amount\": 234.25, \"Currency\": \"EUR\" }).");
    }
}
