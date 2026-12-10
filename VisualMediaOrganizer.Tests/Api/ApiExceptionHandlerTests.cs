using VisualMediaOrganizer.Api.Common;
using VisualMediaOrganizer.Domain.Common;
using VisualMediaOrganizer.Domain.Tags;

namespace VisualMediaOrganizer.Tests.Api;

[TestClass]
public sealed class ApiExceptionHandlerTests
{
    [TestMethod]
    public void ValidationErrors_Are400WithTheOffendingIds()
    {
        var problem = ApiExceptionHandler.ToProblemDetails(new DomainValidationException("wrong year", [3, 4]));

        Assert.AreEqual(400, problem.Status);
        Assert.AreEqual("wrong year", problem.Detail);
        CollectionAssert.AreEqual(new[] { 3, 4 }, ((IReadOnlyList<int>)problem.Extensions["offendingIds"]!).ToArray());
    }

    [TestMethod]
    public void TakenTagNames_Are409WithTheExistingTag()
    {
        var problem = ApiExceptionHandler.ToProblemDetails(new TagNameTakenException("Beach", 12));

        Assert.AreEqual(409, problem.Status);
        Assert.AreEqual(12, problem.Extensions["existingTagId"]);
    }

    [TestMethod]
    public void GuardsAndMissingEntities_MapToTheirStatusCodes()
    {
        Assert.AreEqual(409, ApiExceptionHandler.ToProblemDetails(new GuardConflictException("An import is being completed.")).Status);
        Assert.AreEqual(404, ApiExceptionHandler.ToProblemDetails(new NotFoundException("gone", [9])).Status);
        Assert.AreEqual(500, ApiExceptionHandler.ToProblemDetails(new InvalidOperationException("boom")).Status);
    }

    [TestMethod]
    public void UnexpectedErrors_DoNotLeakDetails()
    {
        var problem = ApiExceptionHandler.ToProblemDetails(new InvalidOperationException("secret internals"));
        Assert.IsFalse(problem.Detail!.Contains("secret", StringComparison.Ordinal));
    }
}
