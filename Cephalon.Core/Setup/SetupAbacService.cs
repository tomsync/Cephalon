using Cephalon.Core.Infrastructures;
using Cephalon.Core.Interfaces;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;

namespace Cephalon.Core.Setup;

public static class SetupAbacService
{
    public static void AddAbac(this WebApplicationBuilder builder)
    {
        builder.Services.AddScoped<IAbacContext, HttpAbacContext>();        
    }
}