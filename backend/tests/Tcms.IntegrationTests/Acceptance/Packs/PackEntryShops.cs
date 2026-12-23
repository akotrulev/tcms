using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Acceptance.Packs;

/// <summary>
/// The cut release of TD2's worked example W-5: the epic <c>Refunds and receipts</c>, its story with a task, a comment, two links and a file,
/// its task that needs <c>Button</c> of stack <c>Frontend</c>, and the product page the story links.
/// </summary>
public sealed record PackEntryMaterialShop(string Epic, string Story, string Task, string Receipt, string Button, DocPage Page);

/// <summary>
/// A cut release with one entry on each issue, named after what a test then does to the issue (TD2's table W-4).
/// <paramref name="Comment"/> is the comment <paramref name="CommentEdited"/> held when its entry was written, and
/// <paramref name="Page"/> the product page <paramref name="Linked"/> links.
/// </summary>
public sealed record PackEntryChangeShop(
    string Retitled,
    string Redescribed,
    string CriterionEdited,
    string CriterionAdded,
    string TaskRetitledStory,
    string TaskRetitled,
    string TaskRedescribedStory,
    string TaskRedescribed,
    string Linked,
    string Failed,
    string Commented,
    string CommentEdited,
    Guid Comment,
    string Untouched,
    string Passed,
    string Restored,
    DocPage Page);
