using System.IO;
using System.Runtime.Serialization;
using System.Text;
using System.Xml;

namespace NodaMoney.Tests.Serialization.DataContractSerializerSpec;

public class SerializeFastMoney
{
    [Theory]
    [InlineData(10.1234, "EUR")]
    [InlineData(765, "JPY")]
    [InlineData(0, "EUR")]
    public void WhenRoundTripping_ThenShouldReadBackTheSameFastMoney(decimal amount, string code)
    {
        var money = new FastMoney(amount, code);

        var clone = Deserialize<FastMoney>(Serialize(money));

        clone.Should().Be(money);
    }

    [Fact]
    public void WhenRoundTrippingNestedFastMoney_ThenShouldReadBackTheSameValue()
    {
        var order = new FastMoneyOrder { Id = 123, Total = new FastMoney(27.15m, "EUR"), Name = "Foo" };

        var clone = Deserialize<FastMoneyOrder>(Serialize(order));

        clone.Total.Should().Be(order.Total);
    }

    [Fact]
    public void WhenSerializing_ThenShouldWriteMoneyXmlShapeWithFourDecimals()
    {
        // DataContractSerializer prefers IXmlSerializable over ISerializable, as it does for Money.
        var xml = Serialize(new FastMoney(10m, "EUR"));

        xml.Should().Contain("Currency=\"EUR\"").And.Contain(">10.0000<");
    }

    [Fact]
    public void WhenReadingAmountOutsideRange_ThenShouldFailNamingTheRange()
    {
        var xml = Serialize(new FastMoney(10m, "EUR")).Replace(">10.0000<", ">922337203685477.5808<");

        Action action = () => Deserialize<FastMoney>(xml);

        action.Should().Throw<InvalidOperationException>()
            .Where(e => e.ToString().Contains("-922,337,203,685,477.5808 to 922,337,203,685,477.5807"));
    }

    static string Serialize(object source)
    {
        using var stream = new MemoryStream();
        new DataContractSerializer(source.GetType()).WriteObject(stream, source);
        return Encoding.UTF8.GetString(stream.ToArray());
    }

    static T Deserialize<T>(string xml)
    {
        using var reader = XmlDictionaryReader.CreateTextReader(Encoding.UTF8.GetBytes(xml), new XmlDictionaryReaderQuotas());
        return (T)new DataContractSerializer(typeof(T)).ReadObject(reader, true)!;
    }
}
