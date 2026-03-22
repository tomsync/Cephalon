using Nezaapp.Shared.Interfaces;
using Nezaapp.Shared.Models;
using Nezaapp.Shared.Services.BassClass;

namespace Nezaapp.Shared.Services;

public sealed class ApiSystemBService : ApiServiceBase, IRestServiceCollection
{
    public ApiSystemBService(HttpClient httpClient, IServiceProvider serviceProvider) : base(httpClient, serviceProvider)
    {
        BearerMode = ApiBearerMode.None;
    }
}
