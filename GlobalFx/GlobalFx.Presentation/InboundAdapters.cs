using GlobalFx.Application;
using GlobalFx.Domain;
using System.Text.Json;
using System.Xml.Linq;

namespace GlobalFx.Presentation
// Protocol mapping examples; transport hosting is intentionally separate.
{
    public sealed class MqInboundAdapter(IBookTradeUseCase useCase)
    {
        public Task<Trade> HandleAsync(string json, CancellationToken ct) => useCase.ExecuteAsync(JsonSerializer.Deserialize<BookCommand>(json) ?? throw new RuleException("Invalid message"), ct);
    }
    public sealed class SoapInboundAdapter(IBookTradeUseCase useCase)
    {
        public Task<Trade> HandleAsync(string xml, CancellationToken ct)
        {
            var doc = XDocument.Parse(xml); string Read(string name) => doc.Descendants().Single(e => e.Name.LocalName == name).Value;
            return useCase.ExecuteAsync(new(Read("RequestId"), Read("CustomerId"), decimal.Parse(Read("Amount"), System.Globalization.CultureInfo.InvariantCulture), Read("Currency")), ct);
        }
    }
}