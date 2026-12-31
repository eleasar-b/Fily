using EByte.Fily.Contracts.Previews;
using EByte.Fily.TestPlugins.FakeThumbnails;
using EByte.Splicer;
using Microsoft.Extensions.DependencyInjection;

[assembly: SplicerPlugin("2f6d8b41-9c05-4e3a-b7d2-6a1e4c9f0b37", "EByte.Fily.Tests.FakeThumbnails", DisplayName = "Fake thumbnail generators, for tests")]

namespace EByte.Fily.TestPlugins.FakeThumbnails;

/// <summary>
/// Generators for tests: for <c>.fake</c> files a specialist (priority 100) that always throws and a general
/// one (priority 0) that answers its name as a "PNG"; for <c>.evil</c> files one that answers HTML; for
/// <c>.flaky</c> files one that throws only the first time; and for <c>.slow</c> files one that takes a minute.
/// </summary>
public sealed class FakeThumbnailsPlugin : IPlugin
{
    /// <inheritdoc />
    public void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton<IThumbnailGenerator>(new FakeThumbnailGenerator("Test.Failing", ".fake", 100, null));
        services.AddSingleton<IThumbnailGenerator>(new FakeThumbnailGenerator("Test.General", ".fake", 0, "image/png"));
        services.AddSingleton<IThumbnailGenerator>(new FakeThumbnailGenerator("Test.Evil", ".evil", 0, "text/html"));
        services.AddSingleton<IThumbnailGenerator, FlakyThumbnailGenerator>();
        services.AddSingleton<IThumbnailGenerator, SlowThumbnailGenerator>();
    }
}
