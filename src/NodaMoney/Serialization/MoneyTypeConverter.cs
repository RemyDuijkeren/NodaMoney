using System.ComponentModel;
using System.Globalization;
using System.Runtime.Serialization;

namespace NodaMoney.Serialization;

/// <summary>Provides a way of converting the type <see cref="string"/> to and from the type <see cref="Money"/>.</summary>
/// <remarks>Used by Newtonsoft.Json for JSON Strings to do the serialization. Converted values use the
/// <see cref="Context.MoneyContext"/> that is current at conversion time, so an amount with more decimals than that
/// context allows is rounded. To keep the exact amount, convert inside a scope that doesn't round.</remarks>
public class MoneyTypeConverter : TypeConverter
{
    const string InvalidFormatMessage = "Invalid format for Money. Expected format is '<Currency> <Amount>', like 'EUR 234.25'.";

    /// <inheritdoc/>
    public override bool CanConvertFrom(ITypeDescriptorContext? context, Type sourceType) =>
        sourceType == typeof(string) || base.CanConvertFrom(context, sourceType);

    /// <inheritdoc/>
    public override bool CanConvertTo(ITypeDescriptorContext? context, Type? destinationType) =>
        destinationType == typeof(Money) || destinationType == typeof(Money?) || base.CanConvertTo(context, destinationType);

    /// <inheritdoc/>
    public override object? ConvertFrom(ITypeDescriptorContext? context, CultureInfo? culture, object? value)
    {
        // Newtonsoft.Json will only call this method when it is a JSON String, like "EUR 234.25", but if it is
        // a JSON Object (= "{...}") it will not call this method but tries to convert it internally in Newtonsoft.Json (which fails).
        if (value is not string jsonString)
            return base.ConvertFrom(context, culture, value!);

        if (jsonString.IndexOf(' ') == -1)
        {
            throw new FormatException(InvalidFormatMessage);
        }

        if (!MoneyStringParser.TryParse(jsonString.AsSpan(), out decimal amount, out string currencyCode))
            throw new SerializationException(InvalidFormatMessage);

        try
        {
            CurrencyInfo currencyInfo = CurrencyInfo.FromCode(currencyCode);
            return new Money(amount, currencyInfo);
        }
        catch (Exception ex) when (ex is FormatException or ArgumentException or InvalidCurrencyException)
        {
            throw new SerializationException(InvalidFormatMessage, ex);
        }
    }

    /// <inheritdoc/>
    public override object? ConvertTo(ITypeDescriptorContext? context, CultureInfo? culture, object? value, Type destinationType)
    {
        if (destinationType == typeof(string) && value is Money money)
        {
            return $"{money.Currency.Code.ToString(CultureInfo.InvariantCulture)} {money.Amount.ToString(CultureInfo.InvariantCulture)}";
        }

        return base.ConvertTo(context, culture, value, destinationType);
    }
}
