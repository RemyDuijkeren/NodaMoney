using System.ComponentModel;
using System.Globalization;
using System.Text.Json.Serialization;
using NodaMoney.Serialization;

namespace NodaMoney;

[TypeConverter(typeof(FastMoneyTypeConverter))] // Used by Newtonsoft.Json to do the serialization.
[JsonConverter(typeof(FastMoneyJsonConverter))] // Used by System.Text.Json to do the serialization.
public readonly partial record struct FastMoney
{
    internal const string OutOfRangeMessage =
        "Amount is outside the allowable range for FastMoney, which is -922,337,203,685,477.5808 to 922,337,203,685,477.5807.";

    /// <summary>Gets the amount with exactly 4 decimals, the scale FastMoney stores.</summary>
    /// <remarks>Multiplying the ticks by 0.0001 keeps the scale at 4, where <see cref="Amount"/> does not
    /// (it gives 10 for 10.0000 but 0.0000 for zero).</remarks>
    internal decimal AmountWithFourDecimals => OACurrencyAmount * 0.0001m;

    /// <summary>Gets the serialized form shared with <see cref="Money"/>, like "EUR 10.2500".</summary>
    internal string ToSerializedString() =>
        $"{Currency.Code.ToString(CultureInfo.InvariantCulture)} {AmountWithFourDecimals.ToString(CultureInfo.InvariantCulture)}";
}
