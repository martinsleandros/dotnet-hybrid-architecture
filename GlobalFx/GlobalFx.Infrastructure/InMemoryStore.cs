using GlobalFx.Application;
using GlobalFx.Domain;

namespace GlobalFx.Infrastructure
// Single-process teaching adapter. Not durable or suitable for multiple replicas.
{
    public sealed class InMemoryStore : ITradeStore, IOutboxStore
    {
        private readonly object gate = new();
        private readonly Dictionary<string, Booking> requests = new();
        private readonly Dictionary<Guid, Trade> trades = new();
        private readonly Dictionary<string, decimal> limits = new();
        private readonly Dictionary<Guid, OutboxEvent> pending = new();
        public Task<Booking?> FindRequestAsync(string id, CancellationToken ct) 
        { 
            lock (gate) return Task.FromResult(requests.GetValueOrDefault(id)); 
        }
        
        public Task<Trade?> FindAsync(Guid id, CancellationToken ct) 
        { 
            lock (gate) return Task.FromResult(trades.GetValueOrDefault(id)); 
        }

        public Task<Trade> BookAsync(Booking booking, OutboxEvent[] events, CancellationToken ct)
        {
            lock (gate)
            {
                var t = booking.Trade;

                if (requests.TryGetValue(t.RequestId, out var old)) 
                    return Task.FromResult(old.Fingerprint == booking.Fingerprint ? old.Trade : throw new RuleException("Idempotency conflict"));
            
                var available = limits.GetValueOrDefault(t.CustomerId, 1000000m);
            
                if (available < t.Amount) 
                    throw new RuleException("Insufficient limit");
            
                limits[t.CustomerId] = available - t.Amount; 
                requests.Add(t.RequestId, booking); 
                trades.Add(t.Id, t); 
            
                foreach (var e in events) 
                    pending.Add(e.Id, e); 
            
                return Task.FromResult(t);
            }
        }
        public Task<Trade> TransitionAsync(Guid id, TradeStatus expected, TradeStatus next, OutboxEvent[] events, CancellationToken ct)
        {
            lock (gate) { var t = trades[id]; 
                    
                          if (t.Status != expected) 
                              throw new RuleException("Concurrent transition"); 

                          var updated = t.Transition(next); 
                          trades[id] = updated; 
                          requests[t.RequestId] = requests[t.RequestId] with { Trade = updated }; 
            
                          if (next is TradeStatus.Cancelled or TradeStatus.Failed) 
                              limits[t.CustomerId] += t.Amount; 
            
                          foreach (var e in events) 
                              pending.Add(e.Id, e); 
            
                          return Task.FromResult(updated); }
        }
        public Task<IReadOnlyList<OutboxEvent>> PendingAsync(CancellationToken ct) 
        { 
            lock (gate) return Task.FromResult<IReadOnlyList<OutboxEvent>>(pending.Values.ToArray()); 
        }
        public Task MarkSentAsync(Guid id, CancellationToken ct) 
        { 
            lock (gate) pending.Remove(id); 
        
            return Task.CompletedTask; 
        }
    }
    public sealed class DemoServices(TimeProvider clock) : ICustomerPort, ICompliancePort, IMarketDataPort, IEventPublisher, ISettlementPort
    {
        public Task<Customer> GetAsyncCustomer(string id, CancellationToken ct) => Task.FromResult(new Customer(id != "inactive", "Corporate"));
        public Task<bool> IsAllowedAsync(string id, CancellationToken ct) => Task.FromResult(id != "blocked");
        public Task<Quote> GetAsyncMarket(string currency, CancellationToken ct) => Task.FromResult(new Quote(5.25m, clock.GetUtcNow().AddSeconds(30)));
        public Task PublishAsync(OutboxEvent message, CancellationToken ct) 
        { 
            Console.WriteLine($"DEMO Kafka {message.Id} {message.Kind}"); 
        
            return Task.CompletedTask; 
        }
        public Task RequestAsync(OutboxEvent message, CancellationToken ct) 
        { 
            Console.WriteLine($"DEMO MQ settlement {message.TradeId}"); 
        
            return Task.CompletedTask; 
        }
    }
}