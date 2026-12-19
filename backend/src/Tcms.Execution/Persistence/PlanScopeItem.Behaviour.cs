using Tcms.Execution.Plans;

namespace Tcms.Execution.Persistence;

public sealed partial class PlanScopeItem
{
    /// <summary>One stored line: a suite, a case or a tag — or none of them, holding an empty section open.</summary>
    /// <exception cref="ArgumentException">More than one target, or neither a target nor a section.</exception>
    internal static PlanScopeItem Of(
        Guid id, Guid companyId, Guid planId, Guid? suiteId, Guid? caseId, string? tag, string? sectionName, int ordinal)
    {
        var targets = (suiteId is null ? 0 : 1) + (caseId is null ? 0 : 1) + (tag is null ? 0 : 1);
        if (targets > 1)
        {
            throw new ArgumentException("A plan scope item names a suite, a case or a tag — never more than one");
        }

        if (targets == 0 && sectionName is null)
        {
            throw new ArgumentException("A plan scope item with no target must name the section it holds open");
        }

        return new PlanScopeItem
        {
            Id = id,
            CompanyId = companyId,
            PlanId = planId,
            SuiteId = suiteId,
            CaseId = caseId,
            Tag = tag,
            SectionName = sectionName,
            Ordinal = ordinal,
        };
    }

    /// <summary>The lines that store <paramref name="scope"/>: <see cref="PlanScope.OfItems"/> reads them back to the same value.</summary>
    internal static IReadOnlyList<PlanScopeItem> RowsOf(Guid companyId, Guid planId, PlanScope scope, Func<Guid> newId)
    {
        var items = new List<PlanScopeItem>();
        items.AddRange(scope.SuiteIds.Select(suite => Of(newId(), companyId, planId, suite, null, null, null, 0)));
        items.AddRange(scope.CaseIds.Select(found => Of(newId(), companyId, planId, null, found, null, null, 0)));
        items.AddRange(scope.Tags.Select(tag => Of(newId(), companyId, planId, null, null, tag, null, 0)));
        foreach (var section in scope.Sections)
        {
            items.AddRange(section.SuiteIds.Select(suite => Of(newId(), companyId, planId, suite, null, null, section.Name, section.Position)));
            items.AddRange(section.CaseIds.Select(found => Of(newId(), companyId, planId, null, found, null, section.Name, section.Position)));
            items.AddRange(section.Tags.Select(tag => Of(newId(), companyId, planId, null, null, tag, section.Name, section.Position)));
            if (section.IsEmpty())
            {
                items.Add(Of(newId(), companyId, planId, null, null, null, section.Name, section.Position));
            }
        }

        return items;
    }
}
