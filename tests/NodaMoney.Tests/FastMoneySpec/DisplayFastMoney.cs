using NodaMoney.Tests.Helpers;

namespace NodaMoney.Tests.FastMoneySpec;

[Collection(nameof(NoParallelization))]
public class DisplayFastMoney
{
    [Fact, UseCulture("nl-NL")]
    public void WhenCultureUsesCommaDecimalSeparator_ThenDisplayTextShouldStayInvariant()
    {
        var money = new FastMoney(10.25m, "EUR");

        money.ToString().Should().Be("EUR 10.2500");
    }

    [Fact]
    public void WhenDisplayingFastMoney_ThenShouldNotShowRecordMembersOrContext()
    {
        var money = new FastMoney(-1.5m, "USD");

        money.ToString().Should().Be("USD -1.5000");
    }
}
