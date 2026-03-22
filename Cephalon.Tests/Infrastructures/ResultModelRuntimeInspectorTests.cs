using Cephalon.Core.Utilities;
using Cephalon.Extensions.Models;
using FluentAssertions;

namespace Cephalon.Tests.Infrastructures;

public class ResultModelRuntimeInspectorTests
{
    [Fact]
    public void IsAlreadyWrapped_ShouldReturnTrue_ForDerivedResultModel()
    {
        var wrapped = new ResultModelMetadata<string, int>
        {
            data = "payload",
            status_code = 200,
            metadata = 7
        };

        var result = ResultModelRuntimeInspector.IsAlreadyWrapped(wrapped);

        result.Should().BeTrue();
    }

    [Fact]
    public void TryExtractStatusCode_ShouldReadStatusCode_FromWrappedObject()
    {
        var wrapped = ResultModel.Created("payload");

        var found = ResultModelRuntimeInspector.TryExtractStatusCode(wrapped, out var statusCode);

        found.Should().BeTrue();
        statusCode.Should().Be(201);
    }

    [Fact]
    public void WrapResult_ShouldCreateGenericResultModel_WithProvidedStatusCode()
    {
        var wrapped = ResultModelRuntimeInspector.WrapResult("payload", 202);

        wrapped.Should().BeOfType<ResultModel<string>>();
        var result = (ResultModel<string>)wrapped;
        result.data.Should().Be("payload");
        result.status_code.Should().Be(202);
    }
}
