using Newtonsoft.Json;

namespace NodaMoney.Tests.Serialization.NewtonsoftJsonSerializerSpec;

public class SerializeFastMoney
{
    [Fact]
    public void WhenSerializingFastMoney_ThenShouldWriteMoneyStringFormatWithFourDecimals()
    {
        string json = JsonConvert.SerializeObject(new FastMoney(10m, "EUR"));

        json.Should().Be("\"EUR 10.0000\"");
    }

    [Fact]
    public void WhenSerializingNestedFastMoney_ThenShouldWriteTotalAsString()
    {
        var order = new FastMoneyOrder { Id = 123, Total = new FastMoney(10.25m, "EUR"), Name = "Foo" };

        string json = JsonConvert.SerializeObject(order);

        json.Should().Be("""{"Id":123,"Total":"EUR 10.2500","Name":"Foo"}""");
    }
}
