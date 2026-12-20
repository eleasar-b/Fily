namespace EByte.Fily.Host.Roles;

/// <summary>
/// Services that take the place of the infrastructure plug-ins' services, for tests: registered in the
/// host's container, each one set wins over the plug-in bound to its interface.
/// </summary>
internal sealed class InfrastructureOverrides
{
    private readonly Dictionary<Type, object> _services = [];

    /// <summary>Sets the service to use for an interface of an infrastructure role.</summary>
    /// <typeparam name="TService">The interface, such as <c>IMetadataStore</c>.</typeparam>
    /// <param name="service">The service; <see langword="null"/> keeps the plug-in's.</param>
    /// <returns>The overrides, for chaining.</returns>
    public InfrastructureOverrides Set<TService>(TService? service)
        where TService : class
    {
        if (service is not null)
        {
            _services[typeof(TService)] = service;
        }

        return this;
    }

    /// <summary>Returns the service set for an interface.</summary>
    /// <param name="serviceType">The interface.</param>
    /// <returns>The service, or <see langword="null"/> if none is set.</returns>
    public object? Find(Type serviceType)
    {
        return _services.GetValueOrDefault(serviceType);
    }
}
