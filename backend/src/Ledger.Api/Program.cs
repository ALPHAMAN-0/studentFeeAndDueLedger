using Ledger.Api;
using Ledger.Api.Infrastructure;

var builder = WebApplication.CreateBuilder(args);
builder.AddLedgerApi();

var app = builder.Build();
await app.Services.MigrateLedgerDatabaseAsync();
app.UseLedgerApi();
app.Run();

/// <summary>Visible to the integration tests' WebApplicationFactory.</summary>
public partial class Program;
