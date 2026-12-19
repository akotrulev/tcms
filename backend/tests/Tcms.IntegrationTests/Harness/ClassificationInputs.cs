using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// Value bodies for one project's two kinds of dimension (plan 026 Q5): its own Feature tree and the company's Test Type.
/// </summary>
public sealed class ClassificationInputs(Guid featureDimension, Guid testTypeDimension)
{
    /// <summary>A Feature value called <paramref name="name"/>, a root unless <paramref name="parentId"/> is given.</summary>
    public ClassificationValueInput Feature(string name, Guid? parentId = null) => new(null, featureDimension, name, parentId);

    /// <summary>A Test Type value called <paramref name="name"/>.</summary>
    public ClassificationValueInput TestType(string name) => new(null, testTypeDimension, name, null);
}
