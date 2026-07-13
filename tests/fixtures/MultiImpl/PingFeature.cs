using MediatR;

namespace MultiImpl;

public sealed record PingRequest : IRequest<string>;

public sealed class PingHandler : IRequestHandler<PingRequest, string>
{
    public Task<string> Handle(PingRequest request, CancellationToken cancellationToken) => Task.FromResult("pong");
}

public sealed record PingedNotification : INotification;

public sealed class AuditPingedHandler : INotificationHandler<PingedNotification>
{
    public Task Handle(PingedNotification notification, CancellationToken cancellationToken) => Task.CompletedTask;
}

public sealed class MetricsPingedHandler : INotificationHandler<PingedNotification>
{
    public Task Handle(PingedNotification notification, CancellationToken cancellationToken) => Task.CompletedTask;
}
