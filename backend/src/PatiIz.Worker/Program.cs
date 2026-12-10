using System.Globalization;
using PatiIz.Application;
using PatiIz.Infrastructure;
using PatiIz.Worker;

// Pati İz arka plan işleri: outbox (bildirim e-postaları, depo silmeleri) ve veri yaşam döngüsü.
// Migration'ları API uygular; Compose bu servisi API sağlıklı olduktan sonra başlatır.
CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddApplication(builder.Configuration);
builder.Services.AddInfrastructure(builder.Configuration);

builder.Services.AddSingleton<Heartbeat>();
builder.Services.AddHostedService<OutboxWorker>();
builder.Services.AddHostedService<RetentionWorker>();

var host = builder.Build();
host.Run();
