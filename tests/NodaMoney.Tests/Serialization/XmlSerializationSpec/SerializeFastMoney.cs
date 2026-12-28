namespace NodaMoney.Tests.Serialization.XmlSerializationSpec;

public class SerializeFastMoney : XmlSerializationHelper
{
    public static TheoryData<FastMoney, string> TestData => new()
    {
        { new FastMoney(10.25m, "EUR"), """<FastMoney Currency="EUR">10.2500</FastMoney>""" },
        { new FastMoney(10m, "EUR"), """<FastMoney Currency="EUR">10.0000</FastMoney>""" },
        { new FastMoney(0m, "EUR"), """<FastMoney Currency="EUR">0.0000</FastMoney>""" },
        { new FastMoney(765.4321m, "JPY"), """<FastMoney Currency="JPY">765.4321</FastMoney>""" },
        { default, """<FastMoney Currency="XXX">0.0000</FastMoney>""" },
    };

    [Theory]
    [MemberData(nameof(TestData))]
    public void WhenFastMoney_ThenShouldProduceMoneyXmlShapeWithFourDecimals(FastMoney money, string expectedXml)
    {
        var xml = SerializeToXml(money);

        xml.Should().Be(expectedXml);
    }

    [Fact]
    public void WhenObjectWithNestedFastMoney_ThenShouldProduceMoneyXmlShape()
    {
        var order = new FastMoneyOrder { Id = 123, Total = new FastMoney(10.25m, "EUR"), Name = "Foo" };

        var xml = SerializeToXml(order);

        xml.Should().Be("""<FastMoneyOrder><Id>123</Id><Total Currency="EUR">10.2500</Total><Name>Foo</Name></FastMoneyOrder>""");
    }
}
