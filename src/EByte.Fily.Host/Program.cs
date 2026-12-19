using System.Text.Json.Serialization;
using EByte.Fily.Contracts;
using EByte.Fily.Contracts.Data;
using EByte.Fily.Contracts.Identity;
using EByte.Fily.Contracts.Search;
using EByte.Fily.Contracts.Settings;
using EByte.Fily.Host.DataProtection;
using EByte.Fily.Host.Hosting;
using EByte.Fily.Host.Identity;
using EByte.Fily.Host.Plugins;
using EByte.Fily.Host.Roles;
using EByte.Fily.Host.Search;
using EByte.Fily.Host.Settings;
using EByte.Fily.Host.Storage;
using EByte.Fily.Host.Uploads;
using EByte.Fily.Host.Users;
using EByte.Splicer;
using EByte.Splicer.AspNetCore;
using Microsoft.AspNetCore.DataProtection;

var webApplicationBuilder = WebApplication.CreateBuilder(args);
webApplicationBuilder.AddFilySettings();
var services = webApplicationBuilder.Services;
services.AddSplicer(splicerOptions => splicerOptions
        .ExposeHostService<IConfiguration>()
        .ExposeHostService<IQuotaPolicy>()
        .ExposeHostService<TimeProvider>()
        .ExposeHostService<IDataProtectionProvider>()
        .ExposeHostService<ISettingsLayer>()
        // Each plug-in gets a data store of its own, bound to its key.
        .AddPluginService<IPluginDataStore>((hostServiceProvider, pluginInfo) =>
        {
            return hostServiceProvider.GetRequiredService<FilyStores>().GetPluginData(pluginInfo.Key);
        })
        .SharedAssemblies.Add("EByte.Fily.Contracts"))
    .AddPluginControllers();
// For the API documentation plug-in: describes the host's own endpoints too, not only controllers.
services.AddEndpointsApiExplorer();
services.AddHealthChecks();
services.Configure<Microsoft.AspNetCore.Mvc.JsonOptions>(jsonOptions => jsonOptions.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
services.ConfigureHttpJsonOptions(jsonOptions => jsonOptions.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
services.AddSingleton(TimeProvider.System);
// The shell's file names carry no version, so browsers must ask again (ETag) and get a new release at once.
services.Configure<StaticFileOptions>(staticFileOptions => staticFileOptions.OnPrepareResponse = context => context.Context.Response.Headers.CacheControl = "no-cache");
services.AddSingleton<FilyStores>();
// The infrastructure roles' services, which plug-ins take in their constructors (Fily's contracts are
// shared, so plug-ins see them). Proxies, since infrastructure plug-ins load before the roles are bound.
services.AddSingleton(serviceProvider => LazyRoleProxy.Create(() => serviceProvider.GetRequiredService<FilyStores>().Metadata));
services.AddSingleton(serviceProvider => LazyRoleProxy.Create(() => serviceProvider.GetRequiredService<FilyStores>().Users));
services.AddSingleton(serviceProvider => LazyRoleProxy.Create(() => serviceProvider.GetRequiredService<FilyStores>().Leases));
services.AddSingleton(serviceProvider => LazyRoleProxy.Create(() => serviceProvider.GetRequiredService<FilyStores>().Blobs));
services.AddSingleton(serviceProvider => serviceProvider.GetRequiredService<FilyStores>().Events);
services.AddOptions<UserSettings>().BindConfiguration(UserSettings.Section).ValidateDataAnnotations().ValidateOnStart();
services.AddSingleton<QuotaPolicy>();
services.AddSingleton<AdminUsers>();
services.AddSingleton<IQuotaPolicy>(serviceProvider => serviceProvider.GetRequiredService<QuotaPolicy>());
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

var webApplication = webApplicationBuilder.Build();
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
    () =>
    {
        webApplication.Services.GetRequiredService<FilyStores>().BindInfrastructure(roleSelection);
        // Such as loading the saved settings, which the feature plug-ins read while they load.
        pluginHost.RunInfrastructureInitializers();
    },
    pluginKey => pluginManager.IsSwitchedOff(pluginKey, roleSelection),
    pluginManager.LoadFeatures);

webApplication.UseFilyReverseProxy();
// The shell's own files are public: they hold no data, and the browser needs them before sign-in finishes.
webApplication.UseStaticFiles();
webApplication.UseAuthentication();
webApplication.UseMiddleware<UserAccountMiddleware>();
webApplication.UseAuthorization();
webApplication.MapPluginControllers();
// Plug-in frontends are code without data, like the shell's files; the public share page needs them without sign-in.
webApplication.MapPluginStaticFiles().AllowAnonymous().ExcludeFromDescription();
webApplication.MapFilyHealthChecks();
webApplication.MapUploads();
webApplication.MapIdentity();
webApplication.MapUsers();
webApplication.MapAdminUsers();
webApplication.MapPlugins();
webApplication.MapSearch();
webApplication.MapShell();
webApplication.Run();
