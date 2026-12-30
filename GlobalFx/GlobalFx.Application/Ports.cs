using GlobalFx.Domain;

namespace GlobalFx.Application
{
    public sealed record BookCommand(string RequestId, string CustomerId, decimal Amount, string Currency);
    public sealed record Customer(bool Active, string Segment);
    public sealed record OutboxEvent(Guid Id, Guid TradeId, string Kind, string Payload);
    public sealed record Booking(Trade Trade, string Fingerprint);
    public interface IBookTradeUseCase { Task<Trade> ExecuteAsync(BookCommand command, CancellationToken ct); }
    public interface ICustomerPort { Task<Customer> GetAsyncCustomer(string id, CancellationToken ct); }
    public interface ICompliancePort { Task<bool> IsAllowedAsync(string id, CancellationToken ct); }
    public interface IMarketDataPort { Task<Quote> GetAsyncMarket(string currency, CancellationToken ct); }
    public interface ITradeStore
    {
        Task<Booking?> FindRequestAsync(string requestId, CancellationToken ct);
        Task<Trade?> FindAsync(Guid id, CancellationToken ct);
        Task<Trade> BookAsync(Booking booking, OutboxEvent[] events, CancellationToken ct);
        Task<Trade> TransitionAsync(Guid id, TradeStatus expected, TradeStatus next, OutboxEvent[] events, CancellationToken ct);
    }
    public interface IOutboxStore { Task<IReadOnlyList<OutboxEvent>> PendingAsync(CancellationToken ct); Task MarkSentAsync(Guid id, CancellationToken ct); }
    public interface IEventPublisher { Task PublishAsync(OutboxEvent message, CancellationToken ct); }
    public interface ISettlementPort { Task RequestAsync(OutboxEvent message, CancellationToken ct); }
}