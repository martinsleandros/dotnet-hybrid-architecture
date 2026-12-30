namespace GlobalFx.Domain
{
    public enum TradeStatus { PendingApproval, PendingSettlement, Settled, Failed, Unknown, Cancelled }

    public sealed record Quote(decimal Rate, DateTimeOffset ExpiresAt)
    {
        public void Validate(DateTimeOffset now)
        {
            if (Rate <= 0 || now >= ExpiresAt)
                throw new RuleException("Invalid or expired quote");
        }
    }

    public sealed class RuleException(string message) : Exception(message);

    public interface ISpreadStrategy
    {
        decimal Calculate(decimal amount);
    }

    public sealed class CorporateSpread : ISpreadStrategy
    {
        public decimal Calculate(decimal amount) => amount >= 100000 ? 0.005m : 0.01m;
    }

    public sealed class InstitutionalSpread : ISpreadStrategy
    {
        public decimal Calculate(decimal amount) => 0.003m;
    }

    public sealed class SpreadFactory
    {
        public ISpreadStrategy For(string segment) => segment == "Institutional" ? new InstitutionalSpread() : new CorporateSpread();
    }

    public sealed record Trade(Guid Id, string RequestId, string CustomerId, decimal Amount, string Currency, decimal Rate, decimal Spread, decimal Fee, decimal Converted, TradeStatus Status, DateTimeOffset CreatedAt)
    {
        public static Trade Create(string requestId, string customerId, decimal amount, string currency, Quote quote, decimal spread, DateTimeOffset now)
        {
            if (amount <= 0 || amount > 100000000 || currency != "USD" || decimal.Round(amount, 2) != amount)
                throw new RuleException("Only positive USD amounts with two decimals are supported");

            quote.Validate(now);
            var fee = 10m;

            return new(Guid.NewGuid(), requestId, customerId, amount, currency, quote.Rate, spread, fee, decimal.Round(amount * quote.Rate * (1 + spread) + fee, 2, MidpointRounding.ToEven), amount > 500000 ? TradeStatus.PendingApproval : TradeStatus.PendingSettlement, now);
        }

        public Trade Transition(TradeStatus next) => (Status, next) switch
        {
            (TradeStatus.PendingApproval, TradeStatus.PendingSettlement or TradeStatus.Cancelled) => this with { Status = next },
            (TradeStatus.PendingSettlement, TradeStatus.Settled or TradeStatus.Failed or TradeStatus.Unknown) => this with { Status = next },
            (TradeStatus.Unknown, TradeStatus.Settled or TradeStatus.Failed) => this with { Status = next },
            _ => throw new RuleException("Invalid state transition")
        };
    }
}