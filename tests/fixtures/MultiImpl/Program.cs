using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MultiImpl;

var services = new ServiceCollection();

services.AddScoped<INotifier, EmailNotifier>();

if (Environment.GetEnvironmentVariable("SMS_ENABLED") == "true")
{
    services.AddScoped<INotifier, SmsNotifier>();
}

services.AddScoped<NotificationDispatcher>();
services.AddScoped<AuditingService>();

// typeof(...) closed-form registration (ROADMAP-post-mvp.md 0.2 DI extensions).
services.AddSingleton(typeof(IClock), typeof(SystemClock));
services.Decorate<IClock, LoggingClockDecorator>();

// Keyed registration.
services.AddKeyedSingleton<ICache, MemoryCache>("mem");

services.Configure<EmailOptions>(o => o.FromAddress = "noreply@example.com");
services.AddSingleton<EmailOptionsReader>();

using var provider = services.BuildServiceProvider();
var dispatcher = provider.GetRequiredService<NotificationDispatcher>();
dispatcher.Broadcast("hello");

// IAuditLogger has no DI registration at all - AuditingService.Log resolves via CHA/RTA fallback.
var auditing = provider.GetRequiredService<AuditingService>();
await Bootstrap.RunAsync(provider, auditing, provider.GetRequiredService<MediatR.IMediator>());
