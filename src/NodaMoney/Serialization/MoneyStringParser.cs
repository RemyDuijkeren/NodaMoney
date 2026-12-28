using System.Globalization;

namespace NodaMoney.Serialization;

/// <summary>Parses the string form that the Money and FastMoney converters share, like "EUR 234.25" or "234.25 EUR".</summary>
internal static class MoneyStringParser
{
    /// <summary>Splits the value on its first space and finds the amount and the currency code, in either order.</summary>
    /// <param name="value">The value to parse.</param>
    /// <param name="amount">The parsed amount, when found.</param>
    /// <param name="currencyCode">The text that is not the amount, to resolve as a currency code. Not validated here.</param>
    /// <returns><see langword="true"/> when the value has a space and one of its two parts is a number.</returns>
    internal static bool TryParse(ReadOnlySpan<char> value, out decimal amount, out string currencyCode)
    {
        currencyCode = string.Empty;
        amount = 0;

        int spaceIndex = value.IndexOf(' ');
        if (spaceIndex == -1)
            return false;

        ReadOnlySpan<char> first = value.Slice(0, spaceIndex);
        ReadOnlySpan<char> second = value.Slice(spaceIndex + 1);

        // Expecting '<Currency> <Amount>', like 'EUR 234.25'
        if (TryParseAmount(second, out amount))
        {
            currencyCode = first.ToString();
            return true;
        }

        // Retry using reverse format, like '234.25 EUR'
        if (TryParseAmount(first, out amount))
        {
            currencyCode = second.ToString();
            return true;
        }

        return false;
    }

    static bool TryParseAmount(ReadOnlySpan<char> value, out decimal amount) =>
#if NET5_0_OR_GREATER || NETSTANDARD2_1_OR_GREATER
        decimal.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out amount);
#else
        decimal.TryParse(value.ToString(), NumberStyles.Any, CultureInfo.InvariantCulture, out amount);
#endif
}
