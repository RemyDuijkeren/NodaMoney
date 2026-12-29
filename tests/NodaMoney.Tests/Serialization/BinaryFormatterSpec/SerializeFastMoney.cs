using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Formatters.Binary;

namespace NodaMoney.Tests.Serialization.BinaryFormatterSpec;

public class SerializeFastMoney
{
#if NET8_0_OR_GREATER
    [Theory(Skip = "Not supported in .NET 8.0 or greater. See https://aka.ms/binaryformatter")]
#else
    [Theory]
#endif
    [InlineData(10.1234, "EUR")]
    [InlineData(765, "JPY")]
    public void WhenRoundTripping_ThenShouldReadBackTheSameFastMoney(decimal amount, string code)
    {
        var money = new FastMoney(amount, code);

        FastMoney clone = Clone<FastMoney>(money);

        clone.Should().Be(money);
    }

#if NET8_0_OR_GREATER
    [Fact(Skip = "Not supported in .NET 8.0 or greater. See https://aka.ms/binaryformatter")]
#else
    [Fact]
#endif
    public void WhenRoundTrippingNestedFastMoney_ThenShouldReadBackTheSameValue()
    {
        var order = new FastMoneyOrder { Id = 123, Total = new FastMoney(27.15m, "EUR"), Name = "Foo" };

        order.Total.Should().Be(Clone<FastMoneyOrder>(order).Total);
    }

    [Fact]
    public void WhenGettingObjectData_ThenShouldStoreMoneyMemberNamesWithFourDecimals()
    {
#pragma warning disable SYSLIB0050 // Formatter-based serialization is obsolete; this checks what BinaryFormatter would store.
        var info = new SerializationInfo(typeof(FastMoney), new FormatterConverter());

        ((ISerializable)new FastMoney(10.25m, "EUR")).GetObjectData(info, default);
#pragma warning restore SYSLIB0050

        info.GetDecimal("Amount").ToString(System.Globalization.CultureInfo.InvariantCulture).Should().Be("10.2500");
        info.GetString("Currency").Should().Be("EUR");
    }

    static T Clone<T>(object source)
    {
#pragma warning disable SYSLIB0011, CS0618 // BinaryFormatter is obsolete; this spec covers the older runtimes that still have it.
        IFormatter formatter = new BinaryFormatter();
        using var stream = new MemoryStream();
        formatter.Serialize(stream, source);
        stream.Position = 0L;
        return (T)formatter.Deserialize(stream);
#pragma warning restore SYSLIB0011, CS0618
    }
}
