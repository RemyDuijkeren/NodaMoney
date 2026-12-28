using System.Text.Json;
using NodaMoney.Context;
using NodaMoney.Serialization;

namespace NodaMoney.Tests.Serialization.SystemTextJsonSerializationSpec;

public class DeserializeFastMoney
{
    public static TheoryData<FastMoney> RoundTripData => new()
    {
        new FastMoney(10.25m, "EUR"),
        new FastMoney(10.1234m, "EUR"),
        new FastMoney(0m, "EUR"),
        new FastMoney(-1.5m, "USD"),
        new FastMoney(765.4321m, "JPY"),
        new FastMoney(922_337_203_685_477.5807m, "EUR"),
        new FastMoney(-922_337_203_685_477.5808m, "EUR"),
    };

    [Theory]
    [MemberData(nameof(RoundTripData))]
    public void WhenRoundTripping_ThenShouldReadBackTheSameFastMoney(FastMoney money)
    {
        var clone = JsonSerializer.Deserialize<FastMoney>(JsonSerializer.Serialize(money));

        clone.Should().Be(money);
    }

    [Fact]
    public void WhenRoundTrippingDefault_ThenShouldReadBackNoCurrencyAndZero()
    {
        var clone = JsonSerializer.Deserialize<FastMoney>(JsonSerializer.Serialize(default(FastMoney)));

        clone.Amount.Should().Be(0m);
        clone.Currency.Should().Be(default(FastMoney).Currency);
    }

    [Fact]
    public void WhenReadingFastMoneyJsonAsMoney_ThenShouldGiveTheSameAmount()
    {
        var json = JsonSerializer.Serialize(new FastMoney(10.25m, "EUR"));

        var money = JsonSerializer.Deserialize<Money>(json);

        money.Should().Be(new Money(10.25m, "EUR"));
    }

    [Fact]
    public void WhenReadingFourDecimalsAsMoney_ThenMoneyShouldApplyItsNormalRounding()
    {
        var json = JsonSerializer.Serialize(new FastMoney(10.1234m, "EUR"));

        var money = JsonSerializer.Deserialize<Money>(json);
        var noRounding = JsonSerializer.Deserialize<Money>(json, new JsonSerializerOptions { Converters = { new MoneyJsonConverter(MoneyContext.NoRounding) } });

        money.Amount.Should().Be(10.12m);
        noRounding.Amount.Should().Be(10.1234m);
    }

    [Theory]
    [InlineData("\"EUR 10.25\"")]
    [InlineData("\"10.25 EUR\"")]
    [InlineData("\"EUR 10.2500\"")]
    public void WhenReadingStringForm_ThenShouldAcceptEitherOrder(string json)
    {
        var money = JsonSerializer.Deserialize<FastMoney>(json);

        money.Should().Be(new FastMoney(10.25m, "EUR"));
    }

    [Fact]
    public void WhenReadingMoreThanFourDecimals_ThenShouldRoundLikeTheFastMoneyConstructor()
    {
        // The current context rounds away from zero; FastMoney's own default context rounds to even.
        using var scope = MoneyContext.CreateScope(o => o.RoundingStrategy = new StandardRounding(MidpointRounding.AwayFromZero));

        var even = JsonSerializer.Deserialize<FastMoney>("\"EUR 1.23465\"");
        var up = JsonSerializer.Deserialize<FastMoney>("\"EUR 1.23455\"");

        even.Amount.Should().Be(1.2346m);
        up.Amount.Should().Be(1.2346m);
    }

    [Theory]
    [InlineData("\"EUR 922337203685477.5808\"")]
    [InlineData("\"EUR -922337203685477.5809\"")]
    public void WhenReadingAmountOutsideRange_ThenShouldFailNamingTheRange(string json)
    {
        Action action = () => JsonSerializer.Deserialize<FastMoney>(json);

        action.Should().Throw<JsonException>().WithMessage("*-922,337,203,685,477.5808 to 922,337,203,685,477.5807*");
    }

    [Theory]
    [InlineData("""{"Amount":10.25,"Currency":"EUR"}""")]
    [InlineData("10.25")]
    [InlineData("true")]
    public void WhenReadingObjectOrOtherToken_ThenShouldFail(string json)
    {
        Action action = () => JsonSerializer.Deserialize<FastMoney>(json);

        action.Should().Throw<JsonException>().WithMessage("*invalid*");
    }

    [Theory]
    [ClassData(typeof(InvalidJsonV2TestData))]
    public void WhenReadingInvalidString_ThenShouldFail(string json)
    {
        Action action = () => JsonSerializer.Deserialize<FastMoney>(json);

        action.Should().Throw<JsonException>().WithMessage("*invalid*");
    }

    [Fact]
    public void WhenReadingUnknownCurrency_ThenShouldFail()
    {
        Action action = () => JsonSerializer.Deserialize<FastMoney>("\"ABC 10.25\"");

        action.Should().Throw<JsonException>().WithMessage("*invalid*");
    }

    [Theory]
    [InlineData("\"BTC 1.5\"")]
    [InlineData("\"ETH 1.5\"")]
    public void WhenReadingCurrencyWithMoreThanFourDecimals_ThenShouldFailAsInvalidJson(string json)
    {
        Action action = () => JsonSerializer.Deserialize<FastMoney>(json);

        action.Should().Throw<JsonException>().WithInnerException<InvalidCurrencyException>();
    }

    [Fact]
    public void WhenReadingNullIntoFastMoney_ThenShouldFail()
    {
        Action action = () => JsonSerializer.Deserialize<FastMoney>("null");

        action.Should().Throw<JsonException>().WithMessage("*FastMoney?*");
    }

    [Fact]
    public void WhenReadingNullIntoNullableFastMoney_ThenShouldHaveNoValue()
    {
        var order = JsonSerializer.Deserialize<NullableFastMoneyOrder>("""{"Id":1,"Total":null,"Name":"Foo"}""");

        order!.Total.Should().BeNull();
    }

    [Fact]
    public void WhenReadingNestedFastMoney_ThenShouldReadTotal()
    {
        var order = JsonSerializer.Deserialize<FastMoneyOrder>("""{"Id":123,"Total":"EUR 10.25","Name":"Foo"}""");

        order!.Total.Should().Be(new FastMoney(10.25m, "EUR"));
    }
}
