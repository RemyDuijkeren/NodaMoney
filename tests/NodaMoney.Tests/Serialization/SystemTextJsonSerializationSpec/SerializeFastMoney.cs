using System.Text.Json;

namespace NodaMoney.Tests.Serialization.SystemTextJsonSerializationSpec;

public class SerializeFastMoney
{
    public static TheoryData<FastMoney, string> TestData => new()
    {
        { new FastMoney(10.25m, "EUR"), "\"EUR 10.2500\"" },
        { new FastMoney(10m, "EUR"), "\"EUR 10.0000\"" },
        { new FastMoney(0m, "EUR"), "\"EUR 0.0000\"" },
        { new FastMoney(-1.5m, "USD"), "\"USD -1.5000\"" },
        { new FastMoney(765.4321m, "JPY"), "\"JPY 765.4321\"" },
        { default, "\"XXX 0.0000\"" },
    };

    [Theory]
    [MemberData(nameof(TestData))]
    public void WhenSerializingFastMoney_ThenShouldWriteMoneyStringFormatWithFourDecimals(FastMoney money, string expected)
    {
        var json = JsonSerializer.Serialize(money);

        json.Should().Be(expected);
    }

    [Fact]
    public void WhenSerializingNestedFastMoney_ThenShouldWriteTotalAsString()
    {
        var order = new FastMoneyOrder { Id = 123, Total = new FastMoney(10.25m, "EUR"), Name = "Foo" };

        var json = JsonSerializer.Serialize(order);

        json.Should().Be("""{"Id":123,"Total":"EUR 10.2500","Name":"Foo"}""");
    }
}
