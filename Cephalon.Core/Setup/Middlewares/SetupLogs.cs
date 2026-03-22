using Cephalon.Core.Enricher;
using Cephalon.Core.Middleware;
using Cephalon.Extensions;
using Cephalon.Extensions.Factory;
using Cephalon.Extensions.Models;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Serilog;

namespace Cephalon.Core.Setup.Middlewares;

internal static class SetupLogs
{

    public static void AddLoggerServices(this WebApplicationBuilder builder)
    {        
        builder.ConfigLogger();
        builder.ConfigureOpenTelemetry();
    }


    // 1. Logger
    //--------------------------------------|^^^^^^^^^^^^^^^^|--------------------------------->>>
    //--------------------------------------| Logging System |--------------------------------->>>
    //--------------------------------------|________________|--------------------------------->>>

    private static void ConfigLogger(this WebApplicationBuilder builder)
    {
        builder.Logging.ClearProviders();
        builder.Services.AddSerilog(lc => lc.ReadFrom.Configuration(builder.Configuration));
        builder.Host.UseSerilog((context, services, configuration) =>
        configuration.ReadFrom.Configuration(context.Configuration).ReadFrom.Services(services));    
        Serilog.Debugging.SelfLog.Enable(Console.Error);
    }

    // 2. Metrics
    //--------------------------------------|^^^^^^^^^^^^^^^|--------------------------------->>>
    //--------------------------------------| OpenTelemetry |--------------------------------->>>
    //--------------------------------------|_______________|--------------------------------->>>

    private static IConfigurationSection? _tracingSection;
    private static IConfigurationSection? _metricsSection;
    private static void ConfigureOpenTelemetry(this WebApplicationBuilder builder)
    {
        var otelSection = builder.Configuration.GetSection("OpenTelemetry");
        _tracingSection = otelSection.GetSection("Tracing");
        _metricsSection = otelSection.GetSection("Metrics");

        var serviceName = builder.Environment.ApplicationName;
        var serviceVersion = AppEnvironment.AssemblyName?.Version?.ToString() ?? "1.0.0";

        // Read exporter selections early to detect if we need console->file redirection hosted service
        var tracingExporter = _tracingSection.GetValue<string>("Exporter") ?? "Otlp";
        var tracingFilePath = _tracingSection.GetSection("File").GetValue<string>("Path");

        var metricsExporter = _metricsSection.GetValue<string>("Exporter") ?? "Otlp";
        builder.Services.AddOpenTelemetry()
            .ConfigureResource(rb =>
            {
                rb.AddService(
                    serviceName: serviceName,
                    serviceVersion: serviceVersion,
                    serviceInstanceId: Environment.MachineName);
            })
            .WithTracing(tracer =>
            {
                if (!_tracingSection.GetValue<bool>("Enabled"))
                    return;

                tracer
                    .AddAspNetCoreInstrumentation()
                    .AddHttpClientInstrumentation()
                    .AddAWSInstrumentation()
                    .AddGrpcClientInstrumentation()
                    .AddEntityFrameworkCoreInstrumentation();

                var dbProvider = builder.Configuration.GetSection("Databases:Write").GetValue<string>("Provider")
                    ?? builder.Configuration.GetSection("Database").GetValue<string>("Provider")
                    ?? "SqlServer";
                ConfigDatabaseTracing(tracer,dbProvider);

                // Use original exporter string (case preserved) so ConfigTracingExporter handles it
                ConfigTracingExporter(tracer, tracingExporter);

            })
            .WithMetrics(meter =>
            {
                if (!_metricsSection.GetValue<bool>("Enabled"))
                    return;

                meter
                    .AddAspNetCoreInstrumentation()
                    .AddHttpClientInstrumentation()
                    .AddRuntimeInstrumentation()
                    .AddProcessInstrumentation();

                ConfigMeterExporter(meter, metricsExporter);
            });
    }


    //------------------------------------------------ Configuration ---------------------------------------------

    private static void ConfigDatabaseTracing(TracerProviderBuilder tracer ,string dbProvider)
    {
        if (string.IsNullOrEmpty(dbProvider))
            return;

        switch (dbProvider.ToLowerInvariant())
        {
            case "sqlserver":
                AddSqlServerTracing(tracer);
                break;

            case "postgres":
            case "postgresql":
            case "npgsql":
                AddPostgreSqlTracing(tracer);
                break;

            case "mysql":
            case "mysqlconnector":
                AddMySqlTracing(tracer);
                break;

            case "oracle":
                AddOracleTracing(tracer);
                break;

            case "sqlite":
            default:
                // Using EF Core instrumentation
                break;
        }
    }

    private static void AddSqlServerTracing(TracerProviderBuilder tracer)
        => tracer.AddSqlClientInstrumentation();

    private static void AddPostgreSqlTracing(TracerProviderBuilder tracer)
        => tracer.AddNpgsql();

    private static void AddMySqlTracing(TracerProviderBuilder tracer)
        => tracer.AddConnectorNet();

    private static void AddOracleTracing(TracerProviderBuilder tracer)
    {
        var oracleTelemetryType = Type.GetType(
            "Oracle.ManagedDataAccess.OpenTelemetry.OpenTelemetryExtensions, Oracle.ManagedDataAccess.OpenTelemetry",
            throwOnError: false);

        var addOracleMethod = oracleTelemetryType?.GetMethod(
            "AddOracleDataProviderInstrumentation",
            System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static,
            binder: null,
            types: [typeof(TracerProviderBuilder)],
            modifiers: null);

        if (addOracleMethod is not null)
        {
            addOracleMethod.Invoke(null, [tracer]);
        }
    }

    private static void ConfigTracingExporter(TracerProviderBuilder tracer, string exporter)
    {
        if (string.IsNullOrEmpty(exporter))
            throw new ArgumentNullException(nameof(exporter));
        if(_tracingSection is null)
            throw new ArgumentNullException(nameof(_tracingSection));

        switch (exporter.ToLowerInvariant())
        {
            case "otlp":
                var otlpEndpoint = _tracingSection.GetSection("Otlp").GetValue<string>("Endpoint");
                tracer.AddOtlpExporter(o =>
                {
                    if (!string.IsNullOrWhiteSpace(otlpEndpoint))
                        o.Endpoint = new Uri(otlpEndpoint);
                });
                break;

            case "jaeger":
                var jaegerEndpoint = _tracingSection.GetSection("Jaeger").GetValue<string>("Endpoint");
                tracer.AddJaegerExporter(o =>
                {
                    if (!string.IsNullOrWhiteSpace(jaegerEndpoint))
                        o.Endpoint = new Uri(jaegerEndpoint);
                });
                break;

            case "zipkin":
                var zipkinEndpoint = _tracingSection.GetSection("Zipkin").GetValue<string>("Endpoint");
                tracer.AddZipkinExporter(o =>
                {
                    if (!string.IsNullOrWhiteSpace(zipkinEndpoint))
                        o.Endpoint = new Uri(zipkinEndpoint);
                });
                break;

            case "console":
                tracer.AddConsoleExporter();
                break;

            case "none":
            default:
                break;
        }
    }

    private static void ConfigMeterExporter(MeterProviderBuilder meter, string exporter)
    {
        if (string.IsNullOrEmpty(exporter))
            throw new ArgumentNullException(nameof(exporter));
        if (_metricsSection is null)
            throw new ArgumentNullException(nameof(_metricsSection));

        switch (exporter.ToLowerInvariant())
        {
            case "otlp":
                var otlpEndpoint = _metricsSection.GetSection("Otlp").GetValue<string>("Endpoint");
                meter.AddOtlpExporter(o =>
                {
                    if (!string.IsNullOrWhiteSpace(otlpEndpoint))
                        o.Endpoint = new Uri(otlpEndpoint);
                });
                break;

            case "console":
                meter.AddConsoleExporter();
                break;

            case "none":
            default:
                // Not export metrics
                break;
        }
    }

    //------------------------------------------------ Using Section ---------------------------------------------

    public static void UseLoggerServices(this WebApplication app)
    {
        var httpLoggingSection = app.Configuration.GetSection(RequestDiagnosticContextEnricher.ConfigurationSectionName);
        if (httpLoggingSection.GetValue<bool>("Enabled"))
        {
            var excludedPaths = httpLoggingSection.GetSection("ExcludedPaths").Get<IEnumerable<string>>() ?? new List<string>();
            if (excludedPaths.Any())
            {
                app.UseWhen(
                    context => !(context.Request.Path.Value ?? string.Empty).IsIncludedPaths(excludedPaths),
                    appBuilder =>
                    {
                        appBuilder.UseSerilogRequestLogging(opts =>
                        {
                            opts.EnrichDiagnosticContext = (diag, ctx) => RequestDiagnosticContextEnricher.Enrich(diag, ctx, httpLoggingSection);
                            opts.MessageTemplate = RequestDiagnosticContextEnricher.MessageTemplate;
                        });
                        appBuilder.UseCaptureHttpBodies(maxCaptureBytes: 8 * 1024);
                    }
                );
            }
            else
            {
                app.UseSerilogRequestLogging(opts =>
                {
                    opts.EnrichDiagnosticContext = (diag, ctx) => RequestDiagnosticContextEnricher.Enrich(diag, ctx, httpLoggingSection);
                    opts.MessageTemplate = RequestDiagnosticContextEnricher.MessageTemplate;
                });
                app.UseCaptureHttpBodies(maxCaptureBytes: 8 * 1024);
            }
        }
    }
}
