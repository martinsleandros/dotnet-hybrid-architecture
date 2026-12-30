using Xunit;
using GlobalFx.Application;
using GlobalFx.Domain;
using GlobalFx.Infrastructure;
public sealed class TradingTests
{
    private static BookTradeUseCase Create(InMemoryStore store){var demo=new DemoServices(TimeProvider.System);return new(store,demo,demo,demo,new SpreadFactory(),TimeProvider.System);}
    [Fact] public async Task DuplicateReturnsSameTrade(){var store=new InMemoryStore();var useCase=Create(store);var command=new BookCommand("a","customer",100,"USD");var a=await useCase.ExecuteAsync(command,default);var b=await useCase.ExecuteAsync(command,default);Assert.Equal(a.Id,b.Id);Assert.Equal(2,(await store.PendingAsync(default)).Count);}
    [Fact] public async Task ConflictingKeyRejected(){var useCase=Create(new());await useCase.ExecuteAsync(new("a","c",100,"USD"),default);await Assert.ThrowsAsync<RuleException>(()=>useCase.ExecuteAsync(new("a","c",200,"USD"),default));}
    [Fact] public async Task LargeTradeRequiresApproval(){var t=await Create(new()).ExecuteAsync(new("a","c",600000,"USD"),default);Assert.Equal(TradeStatus.PendingApproval,t.Status);}
    [Fact] public async Task LimitCannotBeExceeded(){var u=Create(new());await u.ExecuteAsync(new("a","c",600000,"USD"),default);await Assert.ThrowsAsync<RuleException>(()=>u.ExecuteAsync(new("b","c",600000,"USD"),default));}
    [Fact] public void ExpiredQuoteRejected(){var now=DateTimeOffset.UtcNow;Assert.Throws<RuleException>(()=>new Quote(5,now).Validate(now));}
    [Fact] public async Task BlockedCustomerRejected()=>await Assert.ThrowsAsync<RuleException>(()=>Create(new()).ExecuteAsync(new("a","blocked",100,"USD"),default));
}
