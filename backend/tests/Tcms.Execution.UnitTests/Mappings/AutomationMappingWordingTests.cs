using Tcms.Execution.Mappings;
using Tcms.Http;

namespace Tcms.Execution.UnitTests.Mappings;

[TestFixture]
public sealed class AutomationMappingWordingTests
{
    [Test]
    public void Should_SayTheDetailsNeedCorrecting_When_AMappingIsInvalid() =>
        Assert.That(
            ((ProblemResult)AutomationMappingEndpoints.Respond(
                new AutomationMappingWrite.Invalid(new Dictionary<string, IReadOnlyList<string>> { ["key"] = ["must not be blank"] }))).Problem.Detail,
            Is.EqualTo("Some of the details need correcting."));
}
