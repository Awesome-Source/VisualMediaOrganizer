using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using VisualMediaOrganizer.Api.Common;

namespace VisualMediaOrganizer.Tests.Api;

[TestClass]
public sealed class JsonContentTypeFilterTests
{
    private static async Task<object?> InvokeAsync(string method, string? contentType)
    {
        var httpContext = new DefaultHttpContext();
        httpContext.Request.Method = method;
        httpContext.Request.ContentType = contentType;
        var invocation = new DefaultEndpointFilterInvocationContext(httpContext);
        return await new JsonContentTypeFilter().InvokeAsync(invocation, _ => ValueTask.FromResult<object?>("next"));
    }

    [TestMethod]
    [DataRow("POST", "text/plain")]
    [DataRow("PUT", null)]
    [DataRow("DELETE", "application/x-www-form-urlencoded")]
    public async Task WritesWithoutJson_Get415(string method, string? contentType)
    {
        var result = await InvokeAsync(method, contentType);

        Assert.IsInstanceOfType(result, typeof(ProblemHttpResult));
        Assert.AreEqual(StatusCodes.Status415UnsupportedMediaType, ((ProblemHttpResult)result!).StatusCode);
    }

    [TestMethod]
    [DataRow("POST", "application/json")]
    [DataRow("PUT", "application/json; charset=utf-8")]
    [DataRow("GET", null)]
    [DataRow("GET", "text/plain")]
    public async Task JsonWritesAndReads_Pass(string method, string? contentType)
    {
        Assert.AreEqual("next", await InvokeAsync(method, contentType));
    }
}
