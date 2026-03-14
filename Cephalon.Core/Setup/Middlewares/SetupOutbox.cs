using Cephalon.Core.Contracts;
using Cephalon.Core.Infrastructures;
using Cephalon.Core.Interfaces;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Text;

namespace Cephalon.Core.Setup.Middlewares;

internal static class SetupOutbox
{
    public static void AddOutbox(this WebApplicationBuilder builder)
    {
        builder.Services.Configure<OutboxOptions>(builder.Configuration.GetSection("Outbox"));


        // register concrete store (choose correct concrete type & lifetime; scoped is typical)
        builder.Services.AddScoped<EfCoreOutboxStore>();
        builder.Services.AddScoped<IOutboxStore>(sp => sp.GetRequiredService<EfCoreOutboxStore>());

        // or more succinctly
        builder.Services.AddScoped<IOutboxStore, EfCoreOutboxStore>();
    }
}