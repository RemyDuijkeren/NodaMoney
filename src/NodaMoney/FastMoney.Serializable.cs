using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using System.Text.Json.Serialization;
using System.Xml;
using System.Xml.Schema;
using System.Xml.Serialization;
using NodaMoney.Serialization;

namespace NodaMoney;

[Serializable]
[TypeConverter(typeof(FastMoneyTypeConverter))] // Used by Newtonsoft.Json to do the serialization.
[JsonConverter(typeof(FastMoneyJsonConverter))] // Used by System.Text.Json to do the serialization.
// IXmlSerializable used for XML serialization (ReadXml, WriteXml, GetSchema),
// ISerializable for binary and DataContract serialization (GetObjectData, ctor(SerializationInfo, StreamingContext))
public readonly partial record struct FastMoney : IXmlSerializable, ISerializable
{
    internal const string OutOfRangeMessage =
        "Amount is outside the allowable range for FastMoney, which is -922,337,203,685,477.5808 to 922,337,203,685,477.5807.";

#pragma warning disable CA1801 // Parameter context of method.ctor is never used.
    /// <summary>Initializes a new instance of the <see cref="FastMoney"/> struct with serialized binary data.</summary>
    /// <param name="info">The <see cref="SerializationInfo"/> that holds the serialized object data about the <see cref="FastMoney"/>.</param>
    /// <param name="context">The <see cref="StreamingContext"/> that contains contextual information about the source or destination.</param>
    private FastMoney(SerializationInfo info, StreamingContext context)
        : this()
    {
        if (info == null)
            throw new ArgumentNullException(nameof(info));

        decimal amount;
        try
        {
            amount = info.GetDecimal("Amount");
        }
        catch (FormatException ex)
        {
            throw new SerializationException("Member 'Amount' was not in a correct number format.", ex);
        }

        string currencyCode = info.GetString("Currency") ??
                              throw new SerializationException("Member 'Currency' was not found or not in a correct string format.");

        this = FromSerialized(amount, ParseCurrency(currencyCode), ex => new SerializationException(OutOfRangeMessage, ex));
    }
#pragma warning restore CA1801 // Parameter context of method.ctor is never used.

    /// <summary>Gets the amount with exactly 4 decimals, the scale FastMoney stores.</summary>
    /// <remarks>Multiplying the ticks by 0.0001 keeps the scale at 4, where <see cref="Amount"/> does not
    /// (it gives 10 for 10.0000 but 0.0000 for zero).</remarks>
    internal decimal AmountWithFourDecimals => OACurrencyAmount * 0.0001m;

    /// <summary>Gets the serialized form shared with <see cref="Money"/>, like "EUR 10.2500".</summary>
    internal string ToSerializedString() =>
        $"{Currency.Code.ToString(CultureInfo.InvariantCulture)} {AmountWithFourDecimals.ToString(CultureInfo.InvariantCulture)}";

    /// <inheritdoc/>
    void ISerializable.GetObjectData(SerializationInfo info, StreamingContext context)
    {
        if (info == null)
            throw new ArgumentNullException(nameof(info));

        // Same member names as Money.
        info.AddValue("Amount", AmountWithFourDecimals);
        info.AddValue("Currency", new CurrencyTypeConverter().ConvertToString(Currency));
    }

    /// <inheritdoc/>
    public XmlSchema GetSchema() => null!;

    /// <inheritdoc/>
    /// <remarks>Reads the XML shape of <see cref="Money"/>, like &lt;Price Currency="EUR"&gt;10.2500&lt;/Price&gt;.
    /// The legacy shape with an Amount attribute is not read.</remarks>
    public void ReadXml(XmlReader reader)
    {
        if (reader == null)
            throw new ArgumentNullException(nameof(reader));

        if (reader.GetAttribute("Amount") is not null || reader.GetAttribute("amount") is not null)
            throw new InvalidOperationException("The legacy XML shape with an 'Amount' attribute is not supported for FastMoney. Expected a shape like <Price Currency=\"EUR\">10.25</Price>.");

        string currencyAttribute = reader.GetAttribute("Currency") ??
                                   reader.GetAttribute("currency") ??
                                   throw new InvalidOperationException("Couldn't find attribute 'Currency' or 'currency'!");
        Currency currency = ParseCurrency(currencyAttribute);

        string content = reader.ReadElementContentAsString();
        if (!decimal.TryParse(content, NumberStyles.Any, CultureInfo.InvariantCulture, out decimal amount))
            throw new InvalidOperationException($"Couldn't parse the FastMoney amount '{content}' to decimal!");

        Unsafe.AsRef(in this) = FromSerialized(amount, currency, ex => new InvalidOperationException(OutOfRangeMessage, ex));
    }

    /// <inheritdoc/>
    public void WriteXml(XmlWriter writer)
    {
        if (writer == null)
            throw new ArgumentNullException(nameof(writer));

        // Same shape as Money: <Price Currency="EUR">10.2500</Price>
        writer.WriteAttributeString("Currency", new CurrencyTypeConverter().ConvertToString(Currency));
        writer.WriteString(AmountWithFourDecimals.ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>Parses a currency code with <see cref="CurrencyTypeConverter"/> directly, not through TypeDescriptor, for Native AOT.</summary>
    static Currency ParseCurrency(string code) =>
        (Currency)(new CurrencyTypeConverter().ConvertFromString(code) ??
                   throw new SerializationException($"Converting '{code}' to Currency failed!"));

    /// <summary>Creates the value like the constructor does, with FastMoney's own default context, so a read value
    /// behaves like a constructed one. An amount outside the range fails with the error the caller's route uses.</summary>
    static FastMoney FromSerialized(decimal amount, Currency currency, Func<ArgumentOutOfRangeException, Exception> outOfRange)
    {
        try
        {
            return new FastMoney(amount, currency);
        }
        catch (ArgumentOutOfRangeException ex)
        {
            throw outOfRange(ex);
        }
    }
}
