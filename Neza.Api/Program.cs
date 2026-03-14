using Cephalon.Core.Contracts;
using Cephalon.Core.Infrastructures;
using Cephalon.Core.Interfaces;
using Cephalon.Core.Setup;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.EntityFrameworkCore;
using System.IO.Compression;

var builder = WebApplication.CreateBuilder(args);

builder.AddCoreSystem(args);

// Register services before Build
builder.Services.AddDbContext<WriteDbContext>(opt =>
    opt.UseNpgsql(builder.Configuration.GetConnectionString("WriteDb")));

builder.Services.AddDbContext<ReadDbContext>(opt =>
    opt.UseNpgsql(builder.Configuration.GetConnectionString("ReadDb")));

builder.Services.AddHostedService<OutboxPublisherService>();

var app = builder.Build();

app.UseCoreSystem();

if (string.Equals(app.Configuration["DISABLE_APP_RUN"], "true", StringComparison.OrdinalIgnoreCase))
{
    return;
}

await app.RunAsync();

public partial class Program { }