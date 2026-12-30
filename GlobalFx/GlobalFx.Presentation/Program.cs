using GlobalFx.Application;
using GlobalFx.Domain;
using GlobalFx.Infrastructure;

var builder=WebApplication.CreateBuilder(args);
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<SpreadFactory>();
builder.Services.AddSingleton<InMemoryStore>();
builder.Services.AddSingleton<ITradeStore>(s=>s.GetRequiredService<InMemoryStore>());
builder.Services.AddSingleton<IOutboxStore>(s=>s.GetRequiredService<InMemoryStore>());
builder.Services.AddSingleton<DemoServices>();
builder.Services.AddSingleton<ICustomerPort>(s=>s.GetRequiredService<DemoServices>());
builder.Services.AddSingleton<ICompliancePort>(s=>s.GetRequiredService<DemoServices>());
builder.Services.AddSingleton<IMarketDataPort>(s=>s.GetRequiredService<DemoServices>());
builder.Services.AddSingleton<IEventPublisher>(s=>s.GetRequiredService<DemoServices>());
builder.Services.AddSingleton<ISettlementPort>(s=>s.GetRequiredService<DemoServices>());
builder.Services.AddScoped<IBookTradeUseCase,BookTradeUseCase>();
builder.Services.AddScoped<TradeLifecycle>();
builder.Services.AddScoped<OutboxDispatcher>();
builder.Services.AddHostedService<OutboxWorker>();
var app=builder.Build();
app.Use(async (context,next)=>{try{await next();}catch(RuleException ex){context.Response.StatusCode=409;await context.Response.WriteAsJsonAsync(new {error=ex.Message});}});
app.MapGet("/health",()=>Results.Ok(new {status="demo"}));
app.MapPost("/trades",async (BookCommand command,IBookTradeUseCase useCase,CancellationToken ct)=>Results.Ok(await useCase.ExecuteAsync(command,ct)));
app.MapGet("/trades/{id:guid}",async (Guid id,TradeLifecycle lifecycle,CancellationToken ct)=>await lifecycle.GetAsync(id,ct) is Trade t?Results.Ok(t):Results.NotFound());
app.MapPost("/trades/{id:guid}/approve",async (Guid id,TradeLifecycle lifecycle,CancellationToken ct)=>Results.Ok(await lifecycle.ChangeAsync(id,TradeStatus.PendingSettlement,ct)));
app.MapPost("/trades/{id:guid}/cancel",async (Guid id,TradeLifecycle lifecycle,CancellationToken ct)=>Results.Ok(await lifecycle.ChangeAsync(id,TradeStatus.Cancelled,ct)));
app.MapPost("/demo/settlement/{id:guid}/{status}",async (Guid id,string status,TradeLifecycle lifecycle,CancellationToken ct)=>Enum.TryParse<TradeStatus>(status,true,out var next)&&next is TradeStatus.Settled or TradeStatus.Failed or TradeStatus.Unknown?Results.Ok(await lifecycle.ChangeAsync(id,next,ct)):Results.BadRequest());
app.Run();
public sealed class OutboxWorker(IServiceScopeFactory scopes,ILogger<OutboxWorker> logger):BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while(!stoppingToken.IsCancellationRequested){try{using var scope=scopes.CreateScope();await scope.ServiceProvider.GetRequiredService<OutboxDispatcher>().DispatchAsync(stoppingToken);}catch(Exception ex) when(!stoppingToken.IsCancellationRequested){logger.LogError(ex,"Outbox dispatch failed");}await Task.Delay(1000,stoppingToken);}
    }
}
