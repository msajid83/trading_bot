using TradingBot.Service;

var builder = Host.CreateApplicationBuilder(args);

// TimeProvider is the deterministic clock abstraction mandated by the coding standards.
// Production code must never call DateTime.Now / DateTimeOffset.Now / DateTime.UtcNow directly;
// it must resolve TimeProvider from DI so tests can substitute a fake clock.
builder.Services.AddSingleton(TimeProvider.System);

builder.Services.AddHostedService<Worker>();

var host = builder.Build();
host.Run();
