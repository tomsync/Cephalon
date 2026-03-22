using Microsoft.AspNetCore.Routing;

namespace Cephalon.Core.Http;

public interface IVersionedEndpoint
{
    void Map(RouteGroupBuilder versionGroup, int apiVersion);
}
