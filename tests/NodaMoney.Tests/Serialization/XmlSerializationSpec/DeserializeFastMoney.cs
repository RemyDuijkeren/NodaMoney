using NodaMoney.Context;

namespace NodaMoney.Tests.Serialization.XmlSerializationSpec;

public class DeserializeFastMoney : XmlSerializationHelper
{
    [Theory]
    [InlineData("""<FastMoney Currency="EUR">10.25</FastMoney>""")]
    [InlineData("""<FastMoney Currency="EUR">10.2500</FastMoney>""")]
    [InlineData("""<FastMoney currency="EUR">10.25</FastMoney>""")]
    public void WhenReadingMoneyXmlShape_ThenShouldSucceed(string xml)
    {
        var money = DeserializeFromXml<FastMoney>(xml);

        money.Should().Be(new FastMoney(10.25m, "EUR"));
    }

    [Fact]
    public void WhenRoundTrippingNestedFastMoney_ThenShouldReadBackTheSameValue()
    {
        var order = new FastMoneyOrder { Id = 123, Total = new FastMoney(10.1234m, "EUR"), Name = "Foo" };

        var clone = Clone<FastMoneyOrder>(order);

        clone.Should().BeEquivalentTo(order);
    }

    [Fact]
    public void WhenReadingFastMoneyXmlAsMoney_ThenShouldGiveTheSameAmount()
    {
        var order = new FastMoneyOrder { Id = 123, Total = new FastMoney(10.25m, "EUR"), Name = "Foo" };
        var xml = SerializeToXml(order).Replace("FastMoneyOrder", "Order");

        var moneyOrder = DeserializeFromXml<Order>(xml);

        moneyOrder.Total.Should().Be(new Money(10.25m, "EUR"));
    }

    [Fact]
    public void WhenReadingMoreThanFourDecimals_ThenShouldRoundLikeTheFastMoneyConstructor()
    {
        using var scope = MoneyContext.CreateScope(o => o.RoundingStrategy = new StandardRounding(MidpointRounding.AwayFromZero));

        var money = DeserializeFromXml<FastMoney>("""<FastMoney Currency="EUR">1.23465</FastMoney>""");

        money.Amount.Should().Be(1.2346m);
    }

    [Fact]
    public void WhenReadingAmountOutsideRange_ThenShouldFailNamingTheRange()
    {
        Action action = () => DeserializeFromXml<FastMoney>("""<FastMoney Currency="EUR">922337203685477.5808</FastMoney>""");

        action.Should().Throw<InvalidOperationException>()
            .Where(e => e.ToString().Contains("-922,337,203,685,477.5808 to 922,337,203,685,477.5807"));
    }

    [Theory]
    [InlineData("""<FastMoney Amount="10.25" Currency="EUR" />""")]
    [InlineData("""<FastMoney Amount="1" Currency="EUR">10.25</FastMoney>""")]
    public void WhenReadingLegacyAttributeShape_ThenShouldFailNamingTheLegacyShape(string xml)
    {
        Action action = () => DeserializeFromXml<FastMoney>(xml);

        action.Should().Throw<InvalidOperationException>()
            .WithInnerException<InvalidOperationException>().WithMessage("*legacy*");
    }

    [Theory]
    [InlineData("""<FastMoney>10.25</FastMoney>""")]
    [InlineData("""<FastMoney Currency="EUR">ten</FastMoney>""")]
    public void WhenReadingInvalidXml_ThenShouldFail(string xml)
    {
        Action action = () => DeserializeFromXml<FastMoney>(xml);

        action.Should().Throw<InvalidOperationException>();
    }
}
