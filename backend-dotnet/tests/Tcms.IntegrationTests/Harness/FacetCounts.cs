using Tcms.IntegrationTests.Harness.Dtos;

namespace Tcms.IntegrationTests.Harness;

/// <summary>Reads a case page's facets: the count of one value, where absence means zero (a value with no case is dropped, not served as 0).</summary>
public static class FacetCounts
{
    /// <summary>The count of <paramref name="valueId"/> in the facet keyed <paramref name="facetKey"/>; 0 when the value is not served.</summary>
    public static int Of(CasePageDto page, string facetKey, string valueId)
    {
        ArgumentNullException.ThrowIfNull(page);
        return page.Facets.Single(facet => facet.Key == facetKey).Values.FirstOrDefault(value => value.Id == valueId)?.Count ?? 0;
    }
}
