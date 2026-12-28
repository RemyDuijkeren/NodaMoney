using System.ComponentModel;
using System.Globalization;
using System.Runtime.Serialization;

namespace NodaMoney.Serialization;

/// <summary>Provides a way of converting the type <see cref="string"/> to and from the type <see cref="FastMoney"/>.</summary>
/// <remarks>Used by Newtonsoft.Json for JSON Strings to do the serialization. Uses the same format as
/// <see cref="MoneyTypeConverter"/>, like "EUR 234.2500", always with 4 decimals. Converted values are rounded to 4
/// decimals like the <see cref="FastMoney"/> constructor does, whatever <see cref="Context.MoneyContext"/> is current.</remarks>
public class FastMoneyTypeConverter : TypeConverter
{
    const string InvalidFormatMessage = "Invalid format for FastMoney. Expected format is '<Currency> <Amount>', like 'EUR 234.25'.";

    /// <inheritdoc/>
    public override bool CanConvertFrom(ITypeDescriptorContext? context, Type sourceType) =>
        sourceType == typeof(string) || base.CanConvertFrom(context, sourceType);

    /// <inheritdoc/>
    public override bool CanConvertTo(ITypeDescriptorContext? context, Type? destinationType) =>
        destinationType == typeof(FastMoney) || destinationType == typeof(FastMoney?) || base.CanConvertTo(context, destinationType);

    /// <inheritdoc/>
    public override object? ConvertFrom(ITypeDescriptorContext? context, CultureInfo? culture, object? value)
    {
        if (value is not string text)
            return base.ConvertFrom(context, culture, value!);

        if (text.IndexOf(' ') == -1)
            throw new FormatException(InvalidFormatMessage);

        if (!MoneyStringParser.TryParse(text.AsSpan(), out decimal amount, out string currencyCode))
            throw new SerializationException(InvalidFormatMessage);

        CurrencyInfo currency;
        try
        {
            currency = CurrencyInfo.FromCode(currencyCode);
        }
        catch (Exception ex) when (ex is FormatException or ArgumentException or InvalidCurrencyException)
        {
            throw new SerializationException(InvalidFormatMessage, ex);
        }

        try
        {
            return new FastMoney(amount, currency);
        }
        catch (ArgumentOutOfRangeException ex)
        {
            throw new SerializationException(FastMoney.OutOfRangeMessage, ex);
        }
    }

    /// <inheritdoc/>
    public override object? ConvertTo(ITypeDescriptorContext? context, CultureInfo? culture, object? value, Type destinationType)
    {
        if (destinationType == typeof(string) && value is FastMoney money)
            return money.ToSerializedString();

        return base.ConvertTo(context, culture, value, destinationType);
    }
}
