using GlobalFx.Domain;
using System.Text.Json;
using System.Security.Cryptography;

namespace GlobalFx.Application
{
    public sealed class BookTradeUseCase(ITradeStore store, ICustomerPort customers, ICompliancePort compliance, IMarketDataPort market, SpreadFactory spreads, TimeProvider clock) : IBookTradeUseCase
    {
        public async Task<Trade> ExecuteAsync(BookCommand command, CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(command.RequestId) || string.IsNullOrWhiteSpace(command.CustomerId))
                throw new RuleException("Missing identifiers");

            var fingerprint = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(command)));
            var existing = await store.FindRequestAsync(command.RequestId, ct);

            if (existing is not null) return existing.Fingerprint == fingerprint ? existing.Trade : throw new RuleException("Idempotency key conflict");

            var customer = await customers.GetAsyncCustomer(command.CustomerId, ct);

            if (!customer.Active || !await compliance.IsAllowedAsync(command.CustomerId, ct))
                throw new RuleException("Customer not eligible");

            var quote = await market.GetAsyncMarket(command.Currency, ct);
            var trade = Trade.Create(command.RequestId, command.CustomerId, command.Amount, command.Currency, quote, spreads.For(customer.Segment).Calculate(command.Amount), clock.GetUtcNow());

            return await store.BookAsync(new(trade, fingerprint), Events.For(trade), ct);
        }
    }

    public static class Events
    {
        public static OutboxEvent[] For(Trade trade) => trade.Status == TradeStatus.PendingSettlement ? [Make(trade, "TradeChanged"), Make(trade, "SettlementRequested")] : [Make(trade, "TradeChanged")];
        private static OutboxEvent Make(Trade t, string kind) => new(Guid.NewGuid(), t.Id, kind, JsonSerializer.Serialize(t));
    }
    public sealed class TradeLifecycle(ITradeStore store)
    {
        public Task<Trade?> GetAsync(Guid id, CancellationToken ct) => store.FindAsync(id, ct);
        public async Task<Trade> ChangeAsync(Guid id, TradeStatus next, CancellationToken ct)
        {
            var current = await store.FindAsync(id, ct) ?? throw new RuleException("Trade not found");

            if (current.Status == next)
                return current;

            var updated = current.Transition(next);

            return await store.TransitionAsync(id, current.Status, next, Events.For(updated), ct);
        }
    }
    public sealed class OutboxDispatcher(IOutboxStore store, IEventPublisher publisher, ISettlementPort settlement)
    {
        public async Task DispatchAsync(CancellationToken ct)
        {
            foreach (var item in await store.PendingAsync(ct))
            {
                if (item.Kind == "SettlementRequested")
                    await settlement.RequestAsync(item, ct);
                else
                    await publisher.PublishAsync(item, ct);

                await store.MarkSentAsync(item.Id, ct);
            }
        }
    }
}