using Serilog;
using WebUptimeWorker;

Log.Logger = new LoggerConfiguration()
    .WriteTo.Console()
    .WriteTo.File("logs/uptime-.txt", rollingInterval: RollingInterval.Day)
    .CreateLogger();

try
{
    var builder = Host.CreateApplicationBuilder(args);

    // Prepojenie Serilogu
    builder.Services.AddSerilog();

    // Väzba sekcie WebUptime z appsettings.json na triedu WebUptimeOptions
    builder.Services.Configure<WebUptimeOptions>(
        builder.Configuration.GetSection(WebUptimeOptions.SectionName));

    // Registrácia HttpClienta
    builder.Services.AddHttpClient();

    // Registrácia samotného Workera
    builder.Services.AddHostedService<Worker>();

    var host = builder.Build();
    host.Run();
}
catch (Exception ex)
{
    Log.Fatal(ex, "Aplikácia neočakávane zlyhala.");
}
finally
{
    Log.CloseAndFlush();
}
