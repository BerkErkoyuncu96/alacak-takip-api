using AlacakTakip.NotificationWorker;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddSingleton(WorkerSettings.From(builder.Configuration));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<NotificationStore>();
builder.Services.AddHostedService<PaymentNotificationConsumer>();

var host = builder.Build();
await host.RunAsync();