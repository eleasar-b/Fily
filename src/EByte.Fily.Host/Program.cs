using System.Text.Json.Serialization;
using EByte.Fily.Contracts;
using EByte.Fily.Contracts.Identity;
using EByte.Fily.Host.DataProtection;
using EByte.Fily.Host.Hosting;
using EByte.Fily.Host.Identity;
using EByte.Fily.Host.Storage;
using EByte.Fily.Host.Uploads;
using EByte.Fily.Host.Users;
using EByte.Splicer;
using EByte.Splicer.AspNetCore;
using Microsoft.AspNetCore.DataProtection;

var webApplicationBuilder = WebApplication.CreateBuilder(args);
var services = webApplicationBuilder.Services;
services.AddSplicer(splicerOptions => splicerOptions
        .ExposeHostService<IConfiguration>()
        .ExposeHostService<IFilyStores>()
        .ExposeHostService<IQuotaPolicy>()
        .ExposeHostService<TimeProvider>()
        .ExposeHostService<IDataProtectionProvider>()
        .SharedAssemblies.Add("EByte.Fily.Contracts"))
    .AddPluginControllers();
services.AddHealthChecks();
services.Configure<Microsoft.AspNetCore.Mvc.JsonOptions>(jsonOptions => jsonOptions.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
services.AddSingleton(TimeProvider.System);
services.AddSingleton<FilyStores>();
services.AddSingleton<IFilyStores>(serviceProvider => serviceProvider.GetRequiredService<FilyStores>());
services.AddSingleton<QuotaPolicy>();
services.AddSingleton<IQuotaPolicy>(serviceProvider => serviceProvider.GetRequiredService<QuotaPolicy>());
services.AddSingleton<LeaseFileLockProvider>();
services.AddSingleton<ExpiredUploadCleanup>();
services.AddHostedService(serviceProvider => serviceProvider.GetRequiredService<ExpiredUploadCleanup>());
services.AddSingleton<StorageCleanup>();
services.AddHostedService(serviceProvider => serviceProvider.GetRequiredService<StorageCleanup>());
services.AddFilyIdentity();

var webApplication = webApplicationBuilder.Build();
// Fails here, before anything else starts, when the key encryption key is missing or invalid.
webApplication.Services.GetRequiredService<KeyEncryptionKeyRing>();
webApplication.Services.GetRequiredService<PluginHost>().LoadPluginsFrom(
    PluginDirectory.Resolve(webApplication.Configuration, webApplication.Environment),
    webApplication.Logger,
    webApplication.Services.GetRequiredService<FilyStores>().BindInfrastructure);

webApplication.UseFilyReverseProxy();
// The shell's own files are public: they hold no data, and the browser needs them before sign-in finishes.
webApplication.UseStaticFiles();
webApplication.UseAuthentication();
webApplication.UseMiddleware<UserAccountMiddleware>();
webApplication.UseAuthorization();
webApplication.MapPluginControllers();
// Plug-in frontends are code without data, like the shell's files; the public share page needs them without sign-in.
webApplication.MapPluginStaticFiles().AllowAnonymous();
webApplication.MapFilyHealthChecks();
webApplication.MapUploads();
webApplication.MapIdentity();
webApplication.MapUsers();
webApplication.MapShell();
webApplication.Run();
