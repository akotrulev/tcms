using DefectLinkRow = Tcms.Execution.Persistence.DefectLink;
using DefectLinkView = Tcms.Http.Contract.DefectLink;

namespace Tcms.Execution.Defects;

/// <summary>The one rendering of a defect link, shared by the execution reads and the link's answer.</summary>
internal static class DefectLinkViews
{
    public static DefectLinkView Of(DefectLinkRow link) =>
        new(link.ExternalKey, link.Id, link.Provider, link.StatusCache, link.Url);
}
