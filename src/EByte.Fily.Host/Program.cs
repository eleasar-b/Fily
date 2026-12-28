using System.Text.Json.Serialization;
using EByte.Fily.Contracts;
using EByte.Fily.Contracts.Data;
using EByte.Fily.Contracts.Identity;
using EByte.Fily.Contracts.Messaging;
using EByte.Fily.Contracts.Notifications;
using EByte.Fily.Contracts.Search;
using EByte.Fily.Contracts.Settings;
using EByte.Fily.Host.DataProtection;
using EByte.Fily.Host.Hosting;
using EByte.Fily.Host.Identity;
using EByte.Fily.Host.Messaging;
using EByte.Fily.Host.Notifications;
using EByte.Fily.Host.Plugins;
using EByte.Fily.Host.Problems;
using EByte.Fily.Host.Roles;
using EByte.Fily.Host.Search;
using EByte.Fily.Host.Settings;
using EByte.Fily.Host.Storage;
using EByte.Fily.Host.Uploads;
using EByte.Fily.Host.Users;
using EByte.Splicer;
using EByte.Splicer.AspNetCore;
using Microsoft.AspNetCore.DataProtection;

namespace EByte.Fily.Host;

/// <summary>Starts Fily: registers the host's services, loads the plug-ins and serves HTTP.</summary>
internal sealed class Program
{
    private Program()
    {
    }

    /// <summary>Runs Fily until the process is asked to stop.</summary>
    /// <param name="args">The command-line arguments.</param>
    public static void Main(string[] args)
    {
        var webApplicationBuilder = WebApplication.CreateBuilder(args);
        webApplicationBuilder.AddFilySettings();
        AddServices(webApplicationBuilder.Services);
        var webApplication = webApplicationBuilder.Build();
        LoadPlugins(webApplication);
        UsePipeline(webApplication);
        webApplication.Run();
    }

    private static void AddServices(IServiceCollection services)
    {
        services.AddSplicer(splicerOptions => splicerOptions
                .ExposeHostService<IConfiguration>()
                .ExposeHostService<IQuotaPolicy>()
                .ExposeHostService<IClientEvents>()
                .ExposeHostService<INotifier>()
                .ExposeHostService<TimeProvider>()
                .ExposeHostService<IDataProtectionProvider>()
                .ExposeHostService<ISettingsLayer>()
                .AddPluginDataStore()
                .SharedAssemblies.Add("EByte.Fily.Contracts"))
            .AddPluginControllers();
        services.AddControllers().PartManager.FeatureProviders.Add(new HostControllerFeatureProvider());
        services.AddFilyProblems();
        services.AddHealthChecks();
        services.Configure<Microsoft.AspNetCore.Mvc.JsonOptions>(jsonOptions => jsonOptions.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
        services.ConfigureHttpJsonOptions(jsonOptions => jsonOptions.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
        services.AddSingleton(TimeProvider.System);
        // The shell's file names carry no version, so browsers must ask again (ETag) and get a new release at once.
        services.Configure<StaticFileOptions>(staticFileOptions => staticFileOptions.OnPrepareResponse = context => context.Context.Response.Headers.CacheControl = "no-cache");
        services.AddFilyRoles();
        services.AddOptions<UserSettings>().BindConfiguration(UserSettings.Section).ValidateDataAnnotations().ValidateOnStart();
        services.AddSingleton<QuotaPolicy>();
        services.AddSingleton<UserAccountResolver>();
        services.AddSingleton<AdminUsers>();
        services.AddSingleton<IQuotaPolicy>(serviceProvider => serviceProvider.GetRequiredService<QuotaPolicy>());
        services.AddSingleton<ClientEvents>();
        services.AddSingleton<IClientEvents>(serviceProvider => serviceProvider.GetRequiredService<ClientEvents>());
        services.AddHostedService(serviceProvider => serviceProvider.GetRequiredService<ClientEvents>());
        services.AddSingleton<INotifier, Notifier>();
        services.AddSingleton<StorageWarning>();
        services.AddSingleton<LeaseFileLockProvider>();
        services.AddSingleton<ExpiredUploadCleanup>();
        services.AddHostedService(serviceProvider => serviceProvider.GetRequiredService<ExpiredUploadCleanup>());
        services.AddSingleton<SessionCleanup>();
        services.AddHostedService(serviceProvider => serviceProvider.GetRequiredService<SessionCleanup>());
        services.AddMemoryCache();
        services.AddSingleton<StorageCleanup>();
        services.AddHostedService(serviceProvider => serviceProvider.GetRequiredService<StorageCleanup>());
        services.AddSingleton<PluginManager>();
        services.AddHostedService(serviceProvider => serviceProvider.GetRequiredService<PluginManager>());
        services.AddSingleton<ISearchProvider, PluginSearchProvider>();
        services.AddFilyIdentity();
    }

    private static void LoadPlugins(WebApplication webApplication)
    {
        // Fails here, before anything else starts, when the key encryption key is missing or invalid.
        webApplication.Services.GetRequiredService<KeyEncryptionKeyRing>();
        var pluginHost = webApplication.Services.GetRequiredService<PluginHost>();
        // Created before any plug-in loads, so it reads the settings classes of every plug-in.
        webApplication.Services.GetRequiredService<SettingsLayer>();
        var pluginManager = webApplication.Services.GetRequiredService<PluginManager>();
        var (_, roleSelection) = pluginManager.ReadRoles();
        pluginHost.LoadPluginsFrom(
            PluginDirectory.Resolve(webApplication.Configuration, webApplication.Environment),
            webApplication.Logger,
            () => StartInfrastructure(webApplication.Services, pluginHost, roleSelection),
            pluginKey => pluginManager.IsSwitchedOff(pluginKey, roleSelection),
            pluginManager.LoadFeatures);
    }

    // Runs after the infrastructure plug-ins loaded and before the feature plug-ins load.
    private static void StartInfrastructure(IServiceProvider serviceProvider, PluginHost pluginHost, RoleSelection roleSelection)
    {
        serviceProvider.GetRequiredService<InfrastructureRoleLookup>().Bind(roleSelection);
        // Such as loading the saved settings, which the feature plug-ins read while they load.
        pluginHost.RunInfrastructureInitializers();
    }

    private static void UsePipeline(WebApplication webApplication)
    {
        webApplication.UseFilyReverseProxy();
        webApplication.UseFilyProblems();
        // The shell's own files are public: they hold no data, and the browser needs them before sign-in finishes.
        webApplication.UseStaticFiles();
        webApplication.UseAuthentication();
        webApplication.UseMiddleware<UserAccountMiddleware>();
        webApplication.UseAuthorization();
        webApplication.UseMiddleware<ProblemDeclarationMiddleware>();
        webApplication.MapPluginControllers();
        // Plug-in frontends are code without data, like the shell's files; the public share page needs them without sign-in.
        webApplication.MapPluginStaticFiles().AllowAnonymous().ExcludeFromDescription();
        webApplication.MapFilyHealthChecks();
        webApplication.MapUploads();
        webApplication.MapShell();
    }
}
