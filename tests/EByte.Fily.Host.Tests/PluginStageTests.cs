using EByte.Fily.Contracts;
using EByte.Fily.Host.Hosting;
using EByte.Splicer;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EByte.Fily.Host.Tests;

/// <summary>Infrastructure plug-ins load first, and the host refuses to start without its stores.</summary>
public sealed class PluginStageTests : IDisposable
{
    private readonly string _workDirectory = Directory.CreateTempSubdirectory("fily-tests-").FullName;

    /// <summary>
    /// The blob store plug-in loads before the files plug-in, whatever order the folders have; the
    /// second blob store, which the setting did not pick, stays switched off.
    /// </summary>
    [Fact]
    public void LoadsInfrastructurePluginsFirst()
    {
        var pluginDirectory = TestPlugins.CopyTo(_workDirectory, TestPlugins.Files, TestPlugins.FileSystemBlobs, TestPlugins.S3Blobs);
        using var filyTestServer = new FilyTestServer(pluginDirectory, S3Settings(), fakeMetadataAndLeases: true, fakeBlobs: false);

        var pluginDescriptors = filyTestServer.Services.GetRequiredService<PluginHost>().Plugins;

        Assert.Equal(
            [true, false],
            pluginDescriptors.Select(PluginHostExtensions.IsInfrastructure).ToArray());
        Assert.Equal(["EByte.Fily.BlobStore.FileSystem", "EByte.Fily.Files"], pluginDescriptors.Select(p => p.Key));
    }

    /// <summary>Without a metadata store, user store, leases, key store and event bus the host stops at start and names them all.</summary>
    [Fact]
    public void RefusesToStartWithoutTheStores()
    {
        var pluginDirectory = TestPlugins.CopyTo(_workDirectory, TestPlugins.Files, TestPlugins.FileSystemBlobs);
        using var filyTestServer = new FilyTestServer(pluginDirectory, new Dictionary<string, string>(), fakeMetadataAndLeases: false, fakeBlobs: false);

        var invalidOperationException = Assert.Throws<InvalidOperationException>(() => filyTestServer.CreateClient());

        Assert.StartsWith("Fily cannot start:", invalidOperationException.Message);
        foreach (var roleKey in new[] { "Fily.MetadataStore", "Fily.EventBus", "Fily.PluginData" })
        {
            Assert.Contains(roleKey, invalidOperationException.Message);
        }

        Assert.DoesNotContain("Fily.BlobStore", invalidOperationException.Message);
    }

    /// <summary>Two blob store plug-ins and no setting that picks one: the host names both, also when the S3 one is not configured.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RefusesTwoBlobStoresWithoutAChoice(bool configureS3)
    {
        var pluginDirectory = TestPlugins.CopyTo(_workDirectory, TestPlugins.FileSystemBlobs, TestPlugins.S3Blobs);
        var settings = configureS3 ? S3Settings() : new Dictionary<string, string> { ["Fily:FileSystemBlobs:RootPath"] = Path.Combine(_workDirectory, "blobs") };
        settings["Fily:Roles:Fily:BlobStore"] = "";
        using var filyTestServer = new FilyTestServer(pluginDirectory, settings, fakeMetadataAndLeases: true, fakeBlobs: false);

        var invalidOperationException = Assert.Throws<InvalidOperationException>(() => filyTestServer.CreateClient());

        Assert.Contains("EByte.Fily.BlobStore.FileSystem", invalidOperationException.Message);
        Assert.Contains("EByte.Fily.BlobStore.S3", invalidOperationException.Message);
        Assert.Contains("Fily__Roles__Fily__BlobStore", invalidOperationException.Message);
    }

    /// <summary>A plug-in is a feature plug-in unless it says otherwise.</summary>
    [Fact]
    public void DefaultsToFeature()
    {
        Assert.Equal(PluginStage.Feature, new FilyPluginAttribute().Stage);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        Directory.Delete(_workDirectory, recursive: true);
    }

    private Dictionary<string, string> S3Settings()
    {
        // Creating the S3 client does not connect, so no server is needed.
        return new Dictionary<string, string>
        {
            ["Fily:FileSystemBlobs:RootPath"] = Path.Combine(_workDirectory, "blobs"),
            ["Fily:S3Blobs:Bucket"] = "fily",
            ["Fily:S3Blobs:ServiceUrl"] = "http://localhost:1",
        };
    }
}
