using System.ComponentModel;
using System.Runtime.Serialization;
using Newtonsoft.Json;
using NodaMoney.Context;

namespace NodaMoney.Tests.Serialization.NewtonsoftJsonSerializerSpec;

public class DeserializeFastMoney
{
    [Theory]
    [InlineData("\"EUR 10.25\"")]
    [InlineData("\"10.25 EUR\"")]
    [InlineData("\"EUR 10.2500\"")]
    public void WhenReadingStringForm_ThenShouldAcceptEitherOrder(string json)
    {
        var money = JsonConvert.DeserializeObject<FastMoney>(json);

        money.Should().Be(new FastMoney(10.25m, "EUR"));
    }

    [Fact]
    public void WhenRoundTripping_ThenShouldReadBackTheSameFastMoney()
    {
        var money = new FastMoney(10.1234m, "EUR");

        var clone = JsonConvert.DeserializeObject<FastMoney>(JsonConvert.SerializeObject(money));

        clone.Should().Be(money);
    }

    [Fact]
    public void WhenReadingMoreThanFourDecimals_ThenShouldRoundLikeTheFastMoneyConstructor()
    {
        using var scope = MoneyContext.CreateScope(o => o.RoundingStrategy = new StandardRounding(MidpointRounding.AwayFromZero));

        var money = JsonConvert.DeserializeObject<FastMoney>("\"EUR 1.23465\"");

        money.Amount.Should().Be(1.2346m);
    }

    [Fact]
    public void WhenReadingAmountOutsideRange_ThenShouldFail()
    {
        // Newtonsoft.Json replaces the converter's error with its own, so the range is only named through the type converter.
        Action action = () => JsonConvert.DeserializeObject<FastMoney>("\"EUR 922337203685477.5808\"");

        action.Should().Throw<JsonException>();
    }

    [Theory]
    [ClassData(typeof(InvalidJsonV2TestData))]
    public void WhenReadingInvalidString_ThenShouldFail(string json)
    {
        Action action = () => JsonConvert.DeserializeObject<FastMoney>(json);

        action.Should().Throw<JsonException>();
    }

    [Fact]
    public void WhenReadingNullIntoNullableFastMoney_ThenShouldHaveNoValue()
    {
        var order = JsonConvert.DeserializeObject<NullableFastMoneyOrder>("""{"Id":1,"Total":null,"Name":"Foo"}""");

        order!.Total.Should().BeNull();
    }

    [Fact]
    public void WhenConvertingThroughTypeDescriptor_ThenShouldUseTheStringForm()
    {
        TypeConverter converter = TypeDescriptor.GetConverter(typeof(FastMoney));

        var money = (FastMoney)converter.ConvertFromInvariantString("10.25 EUR")!;
        string text = converter.ConvertToInvariantString(money);

        money.Should().Be(new FastMoney(10.25m, "EUR"));
        text.Should().Be("EUR 10.2500");
    }

    [Fact]
    public void WhenReadingLegacyObjectForm_ThenShouldFail()
    {
        Action action = () => JsonConvert.DeserializeObject<FastMoney>("{\"Amount\":10.25,\"Currency\":\"EUR\"}");

        action.Should().Throw<JsonException>();
    }

    [Fact]
    public void WhenConvertingCurrencyWithMoreThanFourDecimalsThroughTypeDescriptor_ThenShouldFail()
    {
        TypeConverter converter = TypeDescriptor.GetConverter(typeof(FastMoney));

        Action action = () => converter.ConvertFromInvariantString("BTC 1.5");

        action.Should().Throw<SerializationException>().WithInnerException<InvalidCurrencyException>();
    }

    [Fact]
    public void WhenConvertingOutOfRangeThroughTypeDescriptor_ThenShouldFailNamingTheRange()
    {
        TypeConverter converter = TypeDescriptor.GetConverter(typeof(FastMoney));

        Action action = () => converter.ConvertFromInvariantString("EUR 922337203685477.5808");

        action.Should().Throw<SerializationException>().WithMessage("*-922,337,203,685,477.5808 to 922,337,203,685,477.5807*");
    }
}
