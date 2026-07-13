using Microsoft.Extensions.DependencyInjection;

namespace MultiImpl;

// Stands in for the real Scrutor package (not referenced by this fixture) - DiResolver's detection
// only needs the shape (an IServiceCollection extension named Decorate<TService, TDecorator>), not
// the real assembly, so a fixture-local method with the same signature exercises the same code path.
public static class FakeScrutorDecorate
{
    public static IServiceCollection Decorate<TService, TDecorator>(this IServiceCollection services)
        where TDecorator : notnull, TService
        where TService : notnull
        => services;
}
