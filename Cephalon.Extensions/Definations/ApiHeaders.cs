namespace Cephalon.Extensions.Definations;

public static class ApiHeaders
{
    //
    // Summary:
    //     Using http header attribute name is x-client-id
    public const string x_client_id = "x-client-id";

    //
    // Summary:
    //     Using http header attribute name is x-api-key
    public const string x_api_key = "x-api-key";

    //
    // Summary:
    //     Using http header attribute name is x-access-key
    public const string x_access_key = "x-access-key";

    //
    // Summary:
    //     Using http header attribute name is x-access-secret (not required if does not
    //     request pretected data)
    public const string x_access_secret = "x-access-secret";


    //
    // Summary:
    //     Using http header attribute name is x-application Application id of client
    public const string x_application = "x-application";

    //
    // Summary:
    //     Using http header attribute name is x-orgs Organization can be use multiple with
    //     commar ex. 1,7,15
    public const string x_orgs = "x-orgs";

    //
    // Summary:
    //     Using http header attribute name is x-tenant-id Request data undering the tenant
    public const string x_tenant_id = "x-tenant-id";

    //
    // Summary:
    //     Represents the constant string value for the custom timezone header.
    public const string x_timezone = "x-timezone";

    //
    // Summary:
    //     Return array of Http header attributes
    public static string[] Allows => new string[]
    {
        x_client_id,
        x_api_key,
        x_access_key,
        x_access_secret,
        x_application,
        x_orgs,
        x_tenant_id,
        x_timezone
    };
}