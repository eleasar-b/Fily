using System.Text.Json.Serialization;
using EByte.Fily.Contracts;
using EByte.Fily.Host.Hosting;
using EByte.Fily.Host.Uploads;
using EByte.Splicer;
using EByte.Splicer.AspNetCore;

var webApplicationBuilder = WebApplication.CreateBuilder(args);
var services = webApplicationBuilder.Services;
services.AddSplicer(splicerOptions => splicerOptions
        .ExposeHostService<IConfiguration>()
        .ExposeHostService<IFilyStores>()
        .SharedAssemblies.Add("EByte.Fily.Contracts"))
    .AddPluginControllers();
services.AddHealthChecks();
services.Configure<Microsoft.AspNetCore.Mvc.JsonOptions>(jsonOptions => jsonOptions.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
services.AddSingleton(TimeProvider.System);
services.AddSingleton<FilyStores>();
services.AddSingleton<IFilyStores>(serviceProvider => serviceProvider.GetRequiredService<FilyStores>());
services.AddSingleton<FilyTusStore>();
services.AddSingleton<LeaseFileLockProvider>();

var webApplication = webApplicationBuilder.Build();
webApplication.Services.GetRequiredService<PluginHost>().LoadPluginsFrom(
    PluginDirectory.Resolve(webApplication.Configuration, webApplication.Environment), webApplication.Logger);

webApplication.UseStaticFiles();
webApplication.MapPluginControllers();
webApplication.MapPluginStaticFiles();
webApplication.MapFilyHealthChecks();
webApplication.MapUploads();
webApplication.MapShell();
webApplication.Run();
