using Cephalon.Core.Setup;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using Scalar.AspNetCore;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Xml.Linq;

var builder = WebApplication.CreateBuilder(args);

builder.AddCoreSystem(args);

builder.Services.AddEndpointsApiExplorer();


var app = builder.Build();

app.UseCoreSystem();



app.UseHttpsRedirection();

app.UseAuthorization();

app.MapControllers();

await app.RunAsync();