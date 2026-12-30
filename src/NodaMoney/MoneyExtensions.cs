using System.Diagnostics.CodeAnalysis;

namespace NodaMoney;

/// <summary>Extensions for <see cref="Money"/>.</summary>
public static class MoneyExtensions
{
    extension(Money money)
    {
        /// <summary>Divide the Money in equal shares, without losing Money.</summary>
        /// <param name="shares">The number of shares to divide in.</param>
        /// <returns>An <see cref="IEnumerable{Money}"/> of Money.</returns>
        /// <exception cref="System.ArgumentOutOfRangeException">Number of shares must be greater than or equal to 1.</exception>
        /// <remarks>Shares differ by at most one minor unit: each share starts at the exact share
        /// rounded down to a whole minor unit, and the leftover minor units are handed out one by
        /// one (largest remainder first, ties by share order), so the shares always add up to the
        /// original amount and no share can turn negative for a positive amount.</remarks>
        public IEnumerable<Money> Split(int shares) => money.Split(shares, MidpointRounding.ToEven);

        /// <summary>Divide the Money in equal shares, without losing Money.</summary>
        /// <param name="shares">The number of shares to divide in.</param>
        /// <param name="rounding">The rounding mode. Kept for compatibility; the exact
        /// largest-remainder allocation does not need to round the share amount, so this
        /// no longer changes the result.</param>
        /// <returns>An <see cref="IEnumerable{Money}"/> of Money.</returns>
        /// <exception cref="System.ArgumentOutOfRangeException">The number of shares must be greater than or equal to 1.</exception>
        public IEnumerable<Money> Split(int shares, MidpointRounding rounding)
        {
            if (shares < 1)
                throw new ArgumentOutOfRangeException(nameof(shares), "Number of shares must be greater than or equal to 1");

            _ = rounding; // exact allocation; see parameter documentation
            return money.Allocate(Enumerable.Repeat(1, shares).ToArray());
        }

        /// <summary>Divide the Money in shares with a specific ratio, without losing Money.</summary>
        /// <param name="ratios">The number of shares as an array of ratios.</param>
        /// <returns>An <see cref="IEnumerable{Money}"/> of Money.</returns>
        /// <exception cref="System.ArgumentOutOfRangeException">All ratios must be greater than or equal to 1.</exception>
        /// <remarks>As the rounding mode, MidpointRounding.ToEven is used (<seealso cref="System.MidpointRounding"/>).
        /// The behavior of this method follows IEEE Standard 754, section 4. This kind of rounding is sometimes called
        /// rounding to nearest, or banker's rounding. It minimizes rounding errors that result from consistently rounding a
        /// midpoint value in a single direction.</remarks>
        public IEnumerable<Money> Split(int[] ratios) => money.Split(ratios, MidpointRounding.ToEven);

        /// <summary>Divide the Money in shares with a specific ratio, without losing Money.</summary>
        /// <param name="ratios">The number of shares as an array of ratios.</param>
        /// <param name="rounding">The rounding mode.</param>
        /// <returns>An <see cref="IEnumerable{Money}"/> of Money.</returns>
        /// <exception cref="ArgumentOutOfRangeException">All ratios must be greater than or equal to 1.</exception>
        /// <exception cref="ArgumentNullException"><paramref name="ratios"/> is <c>null</c>.</exception>
        public IEnumerable<Money> Split(int[] ratios, MidpointRounding rounding)
        {
            if (ratios == null)
                throw new ArgumentNullException(nameof(ratios));
            if (ratios.Length == 0 || ratios.Any(ratio => ratio < 1))
                throw new ArgumentOutOfRangeException(nameof(ratios), "All ratios must be greater or equal than 1");

            _ = rounding; // exact allocation; see Split(int, MidpointRounding)
            return money.Allocate(ratios);
        }

        /// <summary>Largest-remainder allocation in minor units (see features/proposals/split-design.md):
        /// floor every exact proportional share to a whole minor unit, then hand the leftover
        /// units out one by one to the shares with the largest fractional remainders
        /// (ties broken by share order). The shares sum to the original amount exactly and
        /// each is within one minor unit of its exact proportional share.</summary>
        private IEnumerable<Money> Allocate(int[] ratios)
        {
            int decimals = money.Context.MaxScale ?? (money.Currency.IsMinorUnit2 ? 2 : CurrencyInfo.GetInstance(money.Currency).DecimalDigits);
            decimal unit = 1m;
            for (int i = 0; i < decimals; i++)
                unit /= 10m;

            long totalRatios = ratios.Sum(ratio => (long)ratio);
            decimal totalUnits = money.Amount / unit;

            var shareUnits = new decimal[ratios.Length];
            var fractionalRemainders = new decimal[ratios.Length];
            decimal allocatedUnits = 0m;
            for (int i = 0; i < ratios.Length; i++)
            {
                decimal exactUnits = totalUnits * ratios[i] / totalRatios;
                shareUnits[i] = Math.Floor(exactUnits);
                fractionalRemainders[i] = exactUnits - shareUnits[i];
                allocatedUnits += shareUnits[i];
            }

            // Leftover is in [0, ratios.Length); it is a whole number of units unless the
            // amount itself is finer than one minor unit (e.g. a NoRounding context).
            decimal leftoverUnits = totalUnits - allocatedUnits;
            int[] order = Enumerable.Range(0, ratios.Length)
                .OrderByDescending(i => fractionalRemainders[i])
                .ThenBy(i => i)
                .ToArray();
            int wholeLeftover = (int)Math.Floor(leftoverUnits);
            for (int i = 0; i < wholeLeftover; i++)
                shareUnits[order[i]]++;
            decimal fractionalLeftover = leftoverUnits - wholeLeftover;
            if (fractionalLeftover > 0m && wholeLeftover < order.Length)
                shareUnits[order[wholeLeftover]] += fractionalLeftover;

            return shareUnits.Select(units => new Money(units * unit, money.Currency, money.Context)).ToArray();
        }

        internal Money Apply(Func<decimal, decimal> adjustment)
            => money with { Amount = adjustment(money.Amount) };
    }
}
