namespace EByte.Fily.Host.Tests;

/// <summary>
/// Copies built plug-ins out of <c>artifacts/plugins</c>, where every plug-in deploys itself, or out of
/// <c>artifacts/test-plugins</c> for plug-ins that exist only for tests.
/// </summary>
internal static class TestPlugins
{
    /// <summary>The API documentation.</summary>
    public const string ApiDocs = "EByte.Fily.Plugins.ApiDocs";

    /// <summary>The files plug-in.</summary>
    public const string Files = "EByte.Fily.Plugins.Files";

    /// <summary>The file system blob store.</summary>
    public const string FileSystemBlobs = "EByte.Fily.Plugins.FileSystemBlobs";

    /// <summary>The notifications.</summary>
    public const string Notifications = "EByte.Fily.Plugins.Notifications";

    /// <summary>The OpenID Connect sign-in.</summary>
    public const string Oidc = "EByte.Fily.Plugins.Oidc";

    /// <summary>The PostgreSQL metadata store, leases and Data Protection keys.</summary>
    public const string PostgreSql = "EByte.Fily.Plugins.PostgreSql";

    /// <summary>The test plug-in that answers events; see <c>EByte.Fily.TestPlugins.EventEcho</c>.</summary>
    public const string EventEcho = "EByte.Fily.TestPlugins.EventEcho";

    /// <summary>The settings page.</summary>
    public const string Settings = "EByte.Fily.Plugins.Settings";

    /// <summary>The test plug-in that declares settings; see <c>EByte.Fily.TestPlugins.SettingsProbe</c>.</summary>
    public const string SettingsProbe = "EByte.Fily.TestPlugins.SettingsProbe";

    /// <summary>The test plug-in that defines and provides the role <c>Test.Relay</c>; see <c>EByte.Fily.TestPlugins.Relay</c>.</summary>
    public const string Relay = "EByte.Fily.TestPlugins.Relay";

    /// <summary>The test plug-in that needs the role <c>Test.Relay</c>; see <c>EByte.Fily.TestPlugins.RelayUser</c>.</summary>
    public const string RelayUser = "EByte.Fily.TestPlugins.RelayUser";

    /// <summary>A second sign-in plug-in; see <c>EByte.Fily.TestPlugins.SignInProbe</c>.</summary>
    public const string SignInProbe = "EByte.Fily.TestPlugins.SignInProbe";

    /// <summary>The S3 blob store.</summary>
    public const string S3Blobs = "EByte.Fily.Plugins.S3Blobs";

    /// <summary>The mail sender.</summary>
    public const string Smtp = "EByte.Fily.Plugins.Smtp";

    /// <summary>The test plug-in with fake thumbnail generators; see <c>EByte.Fily.TestPlugins.FakeThumbnails</c>.</summary>
    public const string FakeThumbnails = "EByte.Fily.TestPlugins.FakeThumbnails";

    /// <summary>The plug-in that makes thumbnails of images.</summary>
    public const string Thumbnails = "EByte.Fily.Plugins.Thumbnails";

    /// <summary>Copies plug-ins into a plug-in folder.</summary>
    /// <param name="pluginDirectory">The folder to copy them into; it is created if needed.</param>
    /// <param name="pluginNames">The plug-ins' folder names.</param>
    /// <returns><paramref name="pluginDirectory"/>.</returns>
    public static string CopyTo(string pluginDirectory, params string[] pluginNames)
    {
        var repositoryRoot = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(repositoryRoot.FullName, "Fily.slnx")))
        {
            repositoryRoot = repositoryRoot.Parent!;
        }

        foreach (var pluginName in pluginNames)
        {
            var source = Path.Combine(repositoryRoot.FullName, "artifacts", "plugins", pluginName);
            if (!Directory.Exists(source))
            {
                source = Path.Combine(repositoryRoot.FullName, "artifacts", "test-plugins", pluginName);
            }

            var target = Path.Combine(pluginDirectory, pluginName);
            foreach (var file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
            {
                var targetFile = Path.Combine(target, Path.GetRelativePath(source, file));
                Directory.CreateDirectory(Path.GetDirectoryName(targetFile)!);
                File.Copy(file, targetFile, overwrite: true);
            }
        }

        return pluginDirectory;
    }
}
