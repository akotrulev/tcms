using System.Text.Json;
using Tcms.Repository.Cases;

namespace Tcms.Repository.Persistence;

/// <summary>The Java <c>TestStep</c>: a step keeps its id across an edit, because <c>step_result</c> rows reference it.</summary>
public sealed partial class TestStep
{
    internal static TestStep Of(Guid id, Guid companyId, Guid caseId, int position, CaseEdit.StepEdit edit)
    {
        var step = new TestStep { Id = id, CompanyId = companyId, CaseId = caseId };
        step.ApplyEdit(position, edit);
        return step;
    }

    internal void ApplyEdit(int position, CaseEdit.StepEdit edit)
    {
        ArgumentNullException.ThrowIfNull(edit);
        Position = position;
        Keyword = edit.Keyword?.ToString();
        Action = edit.Action;
        TestData = edit.TestData;
        ExpectedResult = edit.ExpectedResult;
        Docstring = edit.DocString;
        Datatable = edit.DataTable is null ? null : JsonSerializer.Serialize(edit.DataTable);
    }
}
