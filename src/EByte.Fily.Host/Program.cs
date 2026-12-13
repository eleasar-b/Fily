using System.Text.Json.Serialization;
using EByte.Fily.Host.Api;
using EByte.Fily.Host.Files;
using EByte.Fily.Host.Hosting;
using EByte.Fily.Host.Uploads;
using EByte.Splicer;
using EByte.Splicer.AspNetCore;

var webApplicationBuilder = WebApplication.CreateBuilder(args);
var services = webApplicationBuilder.Services;
services.AddSplicer(splicerOptions => splicerOptions
        .ExposeHostService<IConfiguration>()
        .SharedAssemblies.Add("EByte.Fily.Contracts"))
    .AddPluginControllers();
services.AddHealthChecks();
services.AddProblemDetails();
services.AddExceptionHandler<FilyExceptionHandler>();
services.ConfigureHttpJsonOptions(jsonOptions => jsonOptions.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
services.AddSingleton(TimeProvider.System);
services.AddSingleton<FilyStores>();
services.AddSingleton<FileService>();
services.AddSingleton<FilyTusStore>();
services.AddSingleton<LeaseFileLockProvider>();

var webApplication = webApplicationBuilder.Build();
webApplication.Services.GetRequiredService<PluginHost>().LoadPluginsFrom(
    PluginDirectory.Resolve(webApplication.Configuration, webApplication.Environment), webApplication.Logger);

webApplication.UseExceptionHandler();
webApplication.MapPluginControllers();
webApplication.MapPluginStaticFiles();
webApplication.MapFilyHealthChecks();
webApplication.MapFileApi();
webApplication.MapUploads();
webApplication.Run();
