using EByte.Fily.Host.Hosting;
using EByte.Splicer;
using EByte.Splicer.AspNetCore;

var webApplicationBuilder = WebApplication.CreateBuilder(args);
webApplicationBuilder.Services.AddSplicer().AddPluginControllers();
webApplicationBuilder.Services.AddHealthChecks();

var webApplication = webApplicationBuilder.Build();
webApplication.Services.GetRequiredService<PluginHost>().LoadPluginsFrom(
    PluginDirectory.Resolve(webApplication.Configuration, webApplication.Environment),
    webApplication.Logger);

webApplication.MapPluginControllers();
webApplication.MapPluginStaticFiles();
webApplication.MapFilyHealthChecks();

webApplication.Run();
