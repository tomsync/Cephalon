using Cephalon.Core.Utilities;
using Cephalon.Extensions.Models;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using System.Reflection;

namespace Cephalon.Core.Http;

public static class RouteHandlerBuilderProducesExtensions
{
    public static RouteHandlerBuilder Produces(this RouteHandlerBuilder builder, int successStatusCode, params int[] additionalStatusCodes)
    {
        builder.AddEndpointFilter(new ResultModelEndpointFilter(successStatusCode));
        builder.Add(endpointBuilder => AddProducesMetadata(endpointBuilder, ResolveSuccessResponseType(endpointBuilder), successStatusCode, additionalStatusCodes));
        return builder;
    }

    public static RouteHandlerBuilder Produces<TResponse>(this RouteHandlerBuilder builder, int successStatusCode, params int[] additionalStatusCodes)
    {
        builder.AddEndpointFilter(new ResultModelEndpointFilter(successStatusCode));
        builder.Add(endpointBuilder => AddProducesMetadata(endpointBuilder, typeof(TResponse), successStatusCode, additionalStatusCodes));
        return builder;
    }

    private static void AddProducesMetadata(EndpointBuilder endpointBuilder, Type? successResponseType, int successStatusCode, IEnumerable<int> additionalStatusCodes)
    {
        if (successResponseType is not null)
        {
            endpointBuilder.Metadata.Add(new ProducesResponseTypeAttribute(
                NormalizeProducesResponseType(successResponseType),
                successStatusCode,
                "application/json"));
        }

        foreach (var statusCode in additionalStatusCodes
                     .Where(statusCode => statusCode != successStatusCode)
                     .Distinct())
        {
            endpointBuilder.Metadata.Add(new ProducesResponseTypeAttribute(
                typeof(ResultModel<object>),
                statusCode,
                "application/json"));
        }
    }

    private static Type? ResolveSuccessResponseType(EndpointBuilder endpointBuilder)
    {
        var methodInfo = endpointBuilder.Metadata.OfType<MethodInfo>().LastOrDefault();
        return methodInfo is null
            ? null
            : UnwrapResponseType(methodInfo.ReturnType);
    }

    private static Type? UnwrapResponseType(Type responseType)
    {
        while (true)
        {
            if (responseType == typeof(void) ||
                responseType == typeof(Task) ||
                responseType == typeof(ValueTask))
            {
                return null;
            }

            if (responseType.IsGenericType &&
                responseType.GetGenericTypeDefinition() == typeof(Task<>))
            {
                responseType = responseType.GetGenericArguments()[0];
                continue;
            }

            if (responseType.IsGenericType &&
                responseType.GetGenericTypeDefinition() == typeof(ValueTask<>))
            {
                responseType = responseType.GetGenericArguments()[0];
                continue;
            }

            break;
        }

        if (!typeof(IResult).IsAssignableFrom(responseType))
            return responseType;

        if (!responseType.IsGenericType)
            return null;

        var genericDefinitionName = responseType.GetGenericTypeDefinition().Name;
        if (genericDefinitionName.StartsWith("Results`", StringComparison.Ordinal))
        {
            foreach (var argument in responseType.GetGenericArguments())
            {
                var candidate = UnwrapResponseType(argument);
                if (candidate is not null)
                    return candidate;
            }

            return null;
        }

        var genericArguments = responseType.GetGenericArguments();
        return genericArguments.Length == 1
            ? UnwrapResponseType(genericArguments[0])
            : null;
    }

    private static Type WrapInResultModel(Type responseType)
        => typeof(ResultModel<>).MakeGenericType(responseType);

    private static Type NormalizeProducesResponseType(Type responseType)
        => IsResultModelType(responseType)
            ? responseType
            : WrapInResultModel(responseType);

    private static bool IsResultModelType(Type responseType)
    {
        if (!responseType.IsGenericType)
            return false;

        var genericDefinition = responseType.GetGenericTypeDefinition();
        return genericDefinition == typeof(ResultModel<>) ||
               string.Equals(genericDefinition.Name, "ResultModel`1", StringComparison.Ordinal) ||
               genericDefinition.FullName?.Contains("ResultModel") == true;
    }
}

internal sealed class ResultModelEndpointFilter(int successStatusCode) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        try
        {
            var result = await next(context);
            if (result is null || result is IResult)
                return result;

            if (ResultModelRuntimeInspector.TryExtractStatusCode(result, out var explicitStatusCode))
                return Results.Json(result, statusCode: explicitStatusCode);

            var payload = ResultModelRuntimeInspector.WrapResult(result, successStatusCode);
            return Results.Json(payload, statusCode: successStatusCode);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            var payload = ExceptionResultModelFactory.Create(exception);
            var statusCode = ExceptionResultModelFactory.ResolveStatusCode(exception);
            return Results.Json(payload, statusCode: statusCode);
        }
    }
}
