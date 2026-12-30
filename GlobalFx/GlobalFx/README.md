# Global FX — laboratório .NET 10

Projeto didático em português. Abra GlobalFx.slnx no Visual Studio com SDK .NET 10 ou execute:

```sh
dotnet restore GlobalFx.slnx
dotnet build GlobalFx.slnx
dotnet test GlobalFx.slnx
dotnet run --project GlobalFx.Presentation --urls http://localhost:5080
```

POST http://localhost:5080/trades com JSON `{"requestId":"fx-1","customerId":"corp-1","amount":1000,"currency":"USD"}`. Repita para observar idempotência. Use o ID retornado em GET /trades/{id}. Valores acima de 500000 exigem POST /trades/{id}/approve. Cancelamento somente antes de solicitar liquidação. Simule retorno com POST /demo/settlement/{id}/Settled ou Unknown ou Failed. Clientes `blocked` e `inactive` são rejeitados. Limite inicial fictício USD 1 milhão por cliente. Cotação fixa USD/BRL e tarifa BRL 10. Não são regras bancárias reais.

## Leitura do código
1. Domain/Trading.cs: invariantes, estado, Strategy e Factory.
2. Application/Ports.cs: contratos pertencem ao consumidor interno.
3. Application/UseCases.cs: orquestração, idempotência e eventos.
4. Infrastructure/InMemoryStore.cs: atomicidade por lock em um processo, adaptadores simulados.
5. Presentation/Program.cs: Composition Root e REST; InboundAdapters.cs mostra mapeamento SOAP/MQ para a mesma porta.
6. Tests: testes xUnit.

## Limitações explícitas
Laboratório funcional pretendido, não aplicação bancária pronta. SDK ausente no ambiente de geração: compilação e testes não executados. Persistência em memória perde dados no restart; Outbox demonstra o fluxo, não durabilidade. SQL contém esquema e procedure de contratação de referência, não adaptador SQL completo. SOAP e MQ têm mapeadores, não listeners reais; Kafka e liquidação são logs simulados. Oracle, SSO, auditoria durável, reconciliação automática, políticas de retry/circuit breaker, DR, testes de carga e integração real não implementados. Não exponha a API à rede: não possui autenticação. Use somente localhost e dados fictícios. Não há garantia de SLA ou exactly-once.

## Evolução proposta
Implementar ITradeStore e IOutboxStore com SQL Server, transações e leases para múltiplos workers; usar procedure de transição com compare-and-set e liberação de limite. Persistir auditoria na mesma transação. Criar adaptadores Oracle de consulta histórica, REST de cadastro/cotação, SOAP Compliance e transportes IBM MQ/Kafka com contratos reais. Acknowledge MQ após commit; reconciliar liquidação incerta sem reenvio cego. Aplicar SSO e autorização segregada para aprovação. Medir p95 e TPS, validar HA/DR. Adicionar testes de contrato e concorrência real. Não dividir em microsserviços sem evidência.
