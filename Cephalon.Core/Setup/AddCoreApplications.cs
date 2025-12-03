using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using System;
using System.Collections.Generic;
using System.Text;

namespace Cephalon.Core.Setup;

public static class AddCoreApplications
{
    public static void UseCoreSystem(this WebApplication app)
    {
        app.UseOpenApi();
    }
}
