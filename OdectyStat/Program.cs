using System.Reflection;
using System.Text.Json;
using GitHttpBackend.Configuration;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using OdectyStat1.Application;
using OdectyStat1.Contracts;
using OdectyStat1.DataLayer;
using OdectyStat1.DataLayer.Consumers;
using OdectyStat1.Dto;
using OdectyStat1.Identity;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using OdectyStat1.HealthChecks;
using OdectyStat1.Reliability;

const string ServiceName = "OdectyStat";
var serviceVersion = typeof(Program).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;

if (args.Length > 0 && args[0] == "reliability")
{
    Environment.ExitCode = await new ReliabilityCli().Run(args[1..]);
    return;
}

if (args.Length > 0 && args[0] == "hash-password")
{
    Environment.ExitCode = new HashPasswordCli().Run();
    return;
}

var builder = WebApplication.CreateBuilder(args);
builder.AddConfigRepository(args);

builder.Host.UseWindowsService();

var otlpEndpoint = new Uri(builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"] ?? "http://localhost:4317");

builder.Logging.ClearProviders();
builder.Logging.AddOpenTelemetry(opt =>
{
    opt.IncludeFormattedMessage = true;
    opt.IncludeScopes = true;
    opt.ParseStateValues = true;
    opt.SetResourceBuilder(ResourceBuilder.CreateDefault().AddService(ServiceName, serviceVersion: serviceVersion));
    opt.AddOtlpExporter(o => o.Endpoint = otlpEndpoint);
});

builder.Services.AddOpenTelemetry()
    .ConfigureResource(r => r.AddService(ServiceName, serviceVersion: serviceVersion))
    .WithTracing(t => t
        .AddAspNetCoreInstrumentation()
        .AddHttpClientInstrumentation()
        .AddEntityFrameworkCoreInstrumentation()
        .AddOtlpExporter(o => o.Endpoint = otlpEndpoint))
    .WithMetrics(m => m
        .AddAspNetCoreInstrumentation()
        .AddHttpClientInstrumentation()
        .AddRuntimeInstrumentation()
        .AddMeter("Npgsql")
        .AddOtlpExporter(o => o.Endpoint = otlpEndpoint));

builder.Services.Configure<OdectySettings>(builder.Configuration.GetSection("OdectySettings"));
builder.Services.Configure<GaugeImageLocation>(builder.Configuration.GetSection("GaugeImageLocation"));
builder.Services.Configure<FirmwareLocation>(builder.Configuration.GetSection("FirmwareLocation"));
builder.Services.Configure<GarageSettings>(builder.Configuration.GetSection("Garage"));
builder.Services.AddSingleton<RabbitMQProvider>();
builder.Services.AddScoped<IGaugeContext, GaugeContext>();
builder.Services.AddScoped<IGaugeRepository, GaugeRepository>();
builder.Services.AddScoped<IMeasurementDayRepository, MeasurementDayRepository>();
builder.Services.AddScoped<IGaugeService, GaugeService>();
builder.Services.AddScoped<IDiagnosticsRecorder, DiagnosticsRecorder>();
builder.Services.AddScoped<IMessageQueue, MessageQueue>();
builder.Services.AddScoped<IMeasurementRepository, MeasurementRepository>();
builder.Services.AddScoped<IMeasurementStatisticsRepository, MeasurementStatisticsRepository>();
builder.Services.AddScoped<IHomeAssistantStatisticsRepository, HomeAssistantStatisticsRepository>();
builder.Services.AddScoped<IGaugeQueryService, GaugeQueryService>();
builder.Services.AddScoped<FirmwareFolderResolver>();
builder.Services.AddScoped<IFirmwareManifestReader, FirmwareManifestReader>();
builder.Services.AddScoped<IFirmwareService, FirmwareService>();
builder.Services.AddScoped<IOtaNotificationService, OtaNotificationService>();
builder.Services.AddSingleton<GarageHandshakeStore>();
builder.Services.AddSingleton<IGarageCommandSigner, GarageCommandSigner>();
builder.Services.AddScoped<IGarageCommandService, GarageCommandService>();
builder.Services.Configure<MqttSettings>(builder.Configuration.GetSection("Mqtt"));
builder.Services.AddSingleton<MqttPublisher>();

var reliabilityOptions = builder.Configuration.GetSection("Reliability").Get<ReliabilityOptions>() ?? new ReliabilityOptions();
if (reliabilityOptions.Enabled)
{
    builder.Services.AddSingleton(new ReliabilitySettings(reliabilityOptions));
    builder.Services.AddSingleton<GrafanaClient>();
    builder.Services.AddSingleton<ReliabilityCommentWriter>();
    builder.Services.AddSingleton<ReliabilityPublisher>();
    builder.Services.AddScoped<ReliabilityRepository>();
    builder.Services.AddScoped<ReliabilityReportRunner>();
    builder.Services.AddHostedService<ReliabilityReportService>();
}

builder.Services.AddDbContext<GaugeDbContext>(opt =>
    opt.UseNpgsql(builder.Configuration.GetConnectionString("Odecty")));
builder.Services.AddDbContext<HomeAssistantDbContext>(opt =>
    opt.UseNpgsql(builder.Configuration.GetConnectionString("HomeAssistant")));
builder.Services.AddDbContext<DiagDbContext>(opt =>
    opt.UseNpgsql(builder.Configuration.GetConnectionString("Diagnostics")));
builder.Services.AddIdentity(builder.Configuration.GetConnectionString("Odecty"));

builder.Services.AddHostedService<ConsumerBackgroundService>();
builder.Services.AddSingleton<IRabbitMQConsumer, MQClient>();
builder.Services.AddSingleton<IRabbitMQConsumer, RecognizedSuccess>();
builder.Services.AddSingleton<IRabbitMQConsumer, RecognizedFailed>();
builder.Services.AddSingleton<IRabbitMQConsumer, TransferDiag>();
builder.Services.AddSingleton<IRabbitMQConsumer, DeviceDiag>();
builder.Services.AddSingleton<IRabbitMQConsumer, ConfigDiag>();
builder.Services.AddHostedService<GarageTimeoutService>();
builder.Services.AddHostedService<BinaryConsumerBackgroundService>();
builder.Services.AddSingleton<IBinaryMessageHandler, HeaterDiagHandler>();
builder.Services.AddSingleton<IBinaryMessageHandler, LSSensorDiagHandler>();
builder.Services.AddSingleton<IBinaryMessageHandler, GarageDiagHandler>();
builder.Services.AddSingleton<IBinaryMessageHandler, FveDiagHandler>();
builder.Services.AddSingleton<IBinaryMessageHandler, GarageChallengeHandler>();
builder.Services.AddSingleton<IBinaryMessageHandler, GarageResultHandler>();

builder.Services.AddHealthChecks()
    .AddNpgSql(
        connectionString: builder.Configuration.GetConnectionString("Odecty")!,
        name: "postgres-odecty",
        tags: new[] { "ready" })
    .AddNpgSql(
        connectionString: builder.Configuration.GetConnectionString("HomeAssistant")!,
        name: "postgres-homeassistant",
        tags: new[] { "ready" })
    .AddNpgSql(
        connectionString: builder.Configuration.GetConnectionString("Diagnostics")!,
        name: "postgres-diagnostics",
        tags: new[] { "ready" })
    .AddCheck<RabbitMQHealthCheck>("rabbitmq", tags: new[] { "ready" });

builder.Services.AddProblemDetails();
builder.Services.AddControllers();

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();

app.MapControllers();

app.MapHealthChecks("/health/live", new HealthCheckOptions
{
    Predicate = _ => false,
    ResponseWriter = WriteHealthResponse
});

app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = r => r.Tags.Contains("ready"),
    ResponseWriter = WriteHealthResponse
});

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<DiagDbContext>();
    await db.Database.MigrateAsync();
    var gaugeDb = scope.ServiceProvider.GetRequiredService<GaugeDbContext>();
    await gaugeDb.Database.MigrateAsync();
    var identityDb = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
    await identityDb.Database.MigrateAsync();
}

await app.RunAsync();

static Task WriteHealthResponse(HttpContext context, HealthReport report)
{
    context.Response.ContentType = "application/json";
    var payload = new
    {
        status = report.Status.ToString(),
        totalDuration = report.TotalDuration.ToString(),
        entries = report.Entries.ToDictionary(
            e => e.Key,
            e => new
            {
                data = e.Value.Data,
                description = e.Value.Description,
                duration = e.Value.Duration.ToString(),
                status = e.Value.Status.ToString(),
                tags = e.Value.Tags
            })
    };
    return context.Response.WriteAsync(JsonSerializer.Serialize(payload));
}
