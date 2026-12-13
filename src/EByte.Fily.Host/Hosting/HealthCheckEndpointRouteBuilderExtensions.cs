using Microsoft.AspNetCore.Diagnostics.HealthChecks;

namespace EByte.Fily.Host.Hosting;

/// <summary>Maps the Kubernetes probe endpoints.</summary>
internal static class HealthCheckEndpointRouteBuilderExtensions
{
    /// <summary>The tag a health check carries to count for readiness.</summary>
    public const string ReadyTag = "ready";

    /// <summary>
    /// Maps <c>/healthz/live</c>, which runs no checks and answers while the process works, and
    /// <c>/healthz/ready</c>, which runs the checks tagged <see cref="ReadyTag"/>, such as the
    /// backends of infrastructure plug-ins.
    /// </summary>
    /// <param name="endpoints">The application's endpoint route builder.</param>
    public static void MapFilyHealthChecks(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapHealthChecks("/healthz/live", new HealthCheckOptions { Predicate = _ => false }).AllowAnonymous();
        endpoints.MapHealthChecks("/healthz/ready", new HealthCheckOptions { Predicate = healthCheckRegistration => healthCheckRegistration.Tags.Contains(ReadyTag) }).AllowAnonymous();
    }
}
