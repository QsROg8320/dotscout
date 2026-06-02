using DotScout.Application.Pipeline;
using FluentValidation;
using LiteBus.Commands.Abstractions;
using LiteBus.Commands;
using LiteBus.Events;
using LiteBus.Extensions.Microsoft.DependencyInjection;
using LiteBus.Queries;
using LiteBus.Queries.Abstractions;
using Microsoft.Extensions.DependencyInjection;

namespace DotScout.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        var assembly = typeof(ApplicationAssemblyMarker).Assembly;

        services.AddLiteBus(liteBus =>
        {
            liteBus.AddCommandModule(m =>
            {
                m.Register(typeof(ValidationCommandPreHandler<>));
                m.RegisterFromAssembly(assembly);
            });
            liteBus.AddQueryModule(m =>
            {
                m.Register(typeof(ValidationQueryPreHandler<>));
                m.RegisterFromAssembly(assembly);
            });
            liteBus.AddEventModule(m => m.RegisterFromAssembly(assembly));
        });

        services.AddValidatorsFromAssembly(assembly);

        // LiteBus 5.x uses a process-level singleton registry. When multiple ServiceCollections
        // are created (e.g. per-test in integration tests), LiteBus's incremental registration
        // only adds handlers to DI for the first container. Explicitly registering all handler
        // and pre-handler types ensures every container can resolve them regardless of order.
        var allTypes = assembly.GetTypes();

        // Concrete handler types (e.g. AddUsingCommandHandler)
        foreach (var type in allTypes
            .Where(t => t.IsClass && !t.IsAbstract && !t.IsGenericTypeDefinition && t.Name.EndsWith("Handler")))
        {
            if (!services.Any(sd => sd.ServiceType == type))
                services.AddTransient(type, type);
        }

        // Closed-generic ValidationCommandPreHandler<T> for every ICommand<> message type
        var commandInterface = typeof(ICommand<>);
        foreach (var msgType in allTypes.Where(t => t.IsClass && !t.IsAbstract))
        {
            if (!msgType.GetInterfaces().Any(i =>
                    i.IsGenericType && i.GetGenericTypeDefinition() == commandInterface))
                continue;

            var preHandlerType = typeof(ValidationCommandPreHandler<>).MakeGenericType(msgType);
            if (!services.Any(sd => sd.ServiceType == preHandlerType))
                services.AddTransient(preHandlerType, preHandlerType);
        }

        // Closed-generic ValidationQueryPreHandler<T> for every IQuery<> message type
        var queryInterface = typeof(IQuery<>);
        foreach (var msgType in allTypes.Where(t => t.IsClass && !t.IsAbstract))
        {
            if (!msgType.GetInterfaces().Any(i =>
                    i.IsGenericType && i.GetGenericTypeDefinition() == queryInterface))
                continue;

            var preHandlerType = typeof(ValidationQueryPreHandler<>).MakeGenericType(msgType);
            if (!services.Any(sd => sd.ServiceType == preHandlerType))
                services.AddTransient(preHandlerType, preHandlerType);
        }

        return services;
    }
}
