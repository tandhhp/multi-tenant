using Microsoft.Extensions.DependencyInjection;
using MultiTenant.BuildingBlocks.Application;

namespace MultiTenant.BuildingBlocks.Infrastructure.Events;

public sealed class InProcessIntegrationEventPublisher(IServiceProvider serviceProvider)
    : IIntegrationEventPublisher
{
    public async Task PublishAsync<TEvent>(TEvent @event, CancellationToken cancellationToken = default)
        where TEvent : IIntegrationEvent
    {
        var handlers = serviceProvider.GetServices<IIntegrationEventHandler<TEvent>>();
        foreach (var handler in handlers)
        {
            await handler.HandleAsync(@event, cancellationToken);
        }
    }
}
