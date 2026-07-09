using Microsoft.Extensions.DependencyInjection;
using MultiImpl;

var services = new ServiceCollection();

services.AddScoped<INotifier, EmailNotifier>();

if (Environment.GetEnvironmentVariable("SMS_ENABLED") == "true")
{
    services.AddScoped<INotifier, SmsNotifier>();
}

services.AddScoped<NotificationDispatcher>();

using var provider = services.BuildServiceProvider();
var dispatcher = provider.GetRequiredService<NotificationDispatcher>();
dispatcher.Broadcast("hello");
