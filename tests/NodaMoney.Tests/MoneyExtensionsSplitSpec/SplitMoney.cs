using System.Linq;
using NodaMoney.Context;

namespace NodaMoney.Tests.MoneyExtensionsSplitSpec;

public class SplitMoney
{
    private Money _eurocent5 = new Money(0.05m, "EUR");
    private Money _euro1 = new Money(1.0m, "EUR");

    [Fact]
    public void WhenDividing5CentsByTwo_ThenDivisionShouldNotLoseCents()
    {
            // Foemmel's Conundrum test (see PEAA, page 495)
            // http://thierryroussel.free.fr/java/books/martinfowler/www.martinfowler.com/isa/money.html

            var enumerable = _eurocent5.Split(2).ToList();

            enumerable.Should().NotBeNullOrEmpty()
                .And.HaveCount(2)
                .And.ContainItemsAssignableTo<Money>()
                .And.ContainInOrder(new[]
                {
                        new Money(0.03m, "EUR"),
                        new Money(0.02m, "EUR")
                });

            enumerable.Sum(m => m.Amount).Should().Be(_eurocent5.Amount);
        }

    [Fact]
    public void WhenDividing5CentsByThree_ThenDivisionShouldNotLoseCents()
    {
            var enumerable = _eurocent5.Split(3).ToList();

            enumerable.Should().NotBeNullOrEmpty()
                .And.HaveCount(3)
                .And.ContainItemsAssignableTo<Money>()
                .And.ContainInOrder(new[]
                {
                        new Money(0.02m, "EUR"),
                        new Money(0.02m, "EUR"),
                        new Money(0.01m, "EUR")
                });

            enumerable.Sum(m => m.Amount).Should().Be(_eurocent5.Amount);
        }

    [Fact]
    public void WhenDividing1EuroByGivenRatios_ThenDivisionShouldNotLoseCents()
    {
            var enumerable = _euro1.Split([2, 3, 3]).ToList();

            enumerable.Should().NotBeNullOrEmpty()
                .And.HaveCount(3)
                .And.ContainItemsAssignableTo<Money>()
                .And.ContainInOrder(new[]
                {
                        new Money(0.25m, "EUR"),
                        new Money(0.38m, "EUR"),
                        new Money(0.37m, "EUR")
                });

            enumerable.Sum(m => m.Amount).Should().Be(_euro1.Amount);
        }

    [Fact]
    public void WhenDividing1EuroByGivenRatiosWhereOneIsVerySmall_ThenDivisionShouldNotLoseCents()
    {
            var enumerable = _euro1.Split([200, 300, 1]).ToList();

            enumerable.Should().NotBeNullOrEmpty()
                .And.HaveCount(3)
                .And.ContainItemsAssignableTo<Money>()
                .And.ContainInOrder(new[]
                {
                        new Money(0.40m, "EUR"),
                        new Money(0.60m, "EUR"),
                        new Money(0.0m, "EUR")
                });

            enumerable.Sum(m => m.Amount).Should().Be(_euro1.Amount);
        }

    [Fact]
    public void WhenMoneyHasNonDefaultContext_ThenSharesShouldKeepThatContext()
    {
            MoneyContext context = MoneyContext.Create(options => options.MaxScale = 4);
            var money = new Money(1.0m, "EUR", context);

            money.Split(3).Should().OnlyContain(m => m.Context == context);
            money.Split([2, 3, 3]).Should().OnlyContain(m => m.Context == context);
        }

    [Fact]
    public void WhenContextMaxScaleIsCoarserThanCurrency_ThenSharesShouldStillAddUpToTotal()
    {
            MoneyContext context = MoneyContext.Create(options => options.MaxScale = 0);
            var money = new Money(10m, "EUR", context);

            money.Split(3).Sum(m => m.Amount).Should().Be(10m);
            money.Split([1, 1, 1]).Sum(m => m.Amount).Should().Be(10m);
        }

    [Fact]
    public void WhenContextMaxScaleIsFinerThanCurrency_ThenSharesShouldUseContextMaxScale()
    {
            MoneyContext context = MoneyContext.Create(options => options.MaxScale = 4);
            var money = new Money(1m, "EUR", context);

            money.Split(3).Select(m => m.Amount).Should().Equal(0.3334m, 0.3333m, 0.3333m);
            money.Split([1, 1, 1]).Select(m => m.Amount).Should().Equal(0.3334m, 0.3333m, 0.3333m);
        }

    [Fact]
    public void WhenDividingByMinus1_ThrowArgumentOutOfRangeException()
    {
            Action action = () => _euro1.Split(-1).ToList();

            action.Should().Throw<ArgumentOutOfRangeException>();
        }

    [Fact]
    public void WhenDividingByGivenRatiosWithMinus1_ThrowArgumentOutOfRangeException()
    {
            Action action = () => _euro1.Split([2, -1, 3]).ToList();

            action.Should().Throw<ArgumentOutOfRangeException>()
                .WithMessage("*1*");
        }

    [Theory]
    [InlineData("100", "JPY", 60)]
    [InlineData("0.05", "EUR", 8)]
    [InlineData("100", "EUR", 365)]
    [InlineData("1200", "USD", 365)]
    public void WhenSplittingIntoManyShares_ThenSharesDifferByAtMostOneMinorUnit(string amountText, string currency, int shares)
    {
            decimal amount = decimal.Parse(amountText, System.Globalization.CultureInfo.InvariantCulture);
            var money = new Money(amount, currency);

            var enumerable = money.Split(shares).ToList();

            enumerable.Should().HaveCount(shares);
            enumerable.Sum(m => m.Amount).Should().Be(amount);
            enumerable.Should().OnlyContain(m => m.Amount >= 0m);
            (enumerable.Max(m => m.Amount) - enumerable.Min(m => m.Amount))
                .Should().BeLessThanOrEqualTo(money.Currency.IsMinorUnit2 ? 0.01m : 1m);
        }

    [Fact]
    public void WhenSplitting5CentsByEightRatios_ThenNoShareIsNegative()
    {
            var enumerable = _eurocent5.Split([1, 1, 1, 1, 1, 1, 1, 1]).ToList();

            enumerable.Sum(m => m.Amount).Should().Be(_eurocent5.Amount);
            enumerable.Should().OnlyContain(m => m.Amount >= 0m);
            enumerable.Select(m => m.Amount).Should().Equal(0.01m, 0.01m, 0.01m, 0.01m, 0.01m, 0m, 0m, 0m);
        }

    [Fact]
    public void WhenSplittingNegativeAmount_ThenSharesDifferByAtMostOneMinorUnit()
    {
            var enumerable = new Money(-0.05m, "EUR").Split(8).ToList();

            enumerable.Sum(m => m.Amount).Should().Be(-0.05m);
            enumerable.Should().OnlyContain(m => m.Amount <= 0m);
            (enumerable.Max(m => m.Amount) - enumerable.Min(m => m.Amount)).Should().BeLessThanOrEqualTo(0.01m);
        }

    [Fact]
    public void WhenDividingByOne_ThenSingleShareIsTheWholeAmount()
    {
            _euro1.Split(1).Should().Equal(_euro1);
            _euro1.Split([1]).Should().Equal(_euro1);
        }

    [Fact]
    public void WhenDividingByZero_ThrowArgumentOutOfRangeException()
    {
            Action action = () => _euro1.Split(0).ToList();

            action.Should().Throw<ArgumentOutOfRangeException>()
                .WithMessage("*greater than or equal to 1*");
        }
}
