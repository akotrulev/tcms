using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in AiProposal.Behaviour.cs.
namespace Tcms.Repository.Persistence;

/// <summary>
/// A generated test case awaiting a human decision (plan §6w.6). NOT test_case_draft: that is a per-case keystroke buffer that is cleared on save, this is a decision record that outlives its decision. Nothing here reaches test_case except through CaseCreateService — the accept path reuses the create path so an accepted proposal is indistinguishable from a case authored any other way (same validation, same TC-n allocation, same v1 version, same audit row), and the accepting person is its author. No lock_version: a proposal is authored once and decided once, so there is no form two screens can contend over.
/// </summary>
public sealed partial class AiProposal : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private AiProposal()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid ProjectId { get; private set; }

    /// <summary>
    /// Where the proposer says the case should be filed — a copy of payload-&gt;&gt;&apos;suiteId&apos;, so the queue can group without parsing a document per row. NOT A FOREIGN KEY, and that is the whole design of this endpoint meeting the schema: a proposal is stored UNVALIDATED, because whether it is a legal case is a question about the project&apos;s suites at ACCEPT time, which may be a week later. A FK would answer that question here as well, in the database, as a 500 rather than a field error — so an agent inventing a suite id would lose its whole batch instead of landing a proposal a reviewer can look at and reject. Accept resolves it through CaseEdit like every other create, and a dangling id becomes a field error on the suite picker.
    /// </summary>
    public Guid? SuiteId { get; private set; }

    /// <summary>
    /// The proposed case in the CaseUpdateRequest field shape (§6m) — the same body POST /cases takes. Write-once. Held as the request shape rather than as a rendered case so accept can hand it to the create service unchanged; a second shape here would be a second answer to &quot;what is a case&quot; and the one that diverges is whichever was edited second.
    /// </summary>
    public string Payload { get; private set; }

    public string Title { get; private set; }

    /// <summary>
    /// What the proposer claims about grounding: GROUNDED | PARTIAL | HALLUCINATED | UNVERIFIED. UNVERIFIED is a first-class verdict and the honest default, not an error state (§6w.6) — it is what every proposal carries on rungs 0 and 1, and the review UI renders it as &quot;not independently checked&quot;.
    /// </summary>
    public string Verdict { get; private set; }

    /// <summary>
    /// WHO checked, and therefore what the verdict is worth (§6w.1a). NONE = nobody but the reviewer will have. EXTERNAL = a connecting agent asserted it — recorded, shown, attributed to the token that said so, and NEVER counted as verified, because TCMS cannot see that agent&apos;s critic, isolation or prompt. DERIVED BY THE SERVER from whether a verdict was asserted; there is no request field for it. TCMS_VERIFIED is deliberately absent from the CHECK until the isolated critic exists to write it (V39&apos;s rule, #50): a value with no writer is a claim any caller could mint.
    /// </summary>
    public string VerdictSource { get; private set; }

    /// <summary>
    /// Per-step findings, including rejections and unverified claims (§6w.6) — and where a claim about WHICH requirement this verifies travels, because there is no criterion table: ERD resolved question #18 makes a requirement a doc_block, and a FK from repository into documentation is refused by ArchUnit besides.
    /// </summary>
    public string? Grounding { get; private set; }

    public string Status { get; private set; }

    public DateTime CreatedAt { get; private set; }

    /// <summary>
    /// The person answerable for the proposal — the token&apos;s OWNER on an agent-authenticated call, never the token. §6j&apos;s attribution guarantee: &quot;An agent did it&quot; is never an acceptable line; &quot;Ana&apos;s agent, holding Ana&apos;s grants, did it&quot; is. created_token_id is the other half.
    /// </summary>
    public Guid CreatedBy { get; private set; }

    /// <summary>
    /// Which credential filed it, when one did — audit_event.actor_token_id&apos;s shape (§132), and NULL for a proposal filed in a browser session. ON DELETE SET NULL: revoking a token must not delete the proposals it filed, or revocation would silently empty the review queue.
    /// </summary>
    public Guid? CreatedTokenId { get; private set; }

    /// <summary>
    /// As test_case.created_idempotency_key (V11) — the seventh column in that family, and the first whose caller has no screen at all. A generation agent that times out mid-batch retries the batch; without this each retry files a second copy of every proposal it had already filed, and the reviewer pays for it one duplicate at a time.
    /// </summary>
    public string? CreatedIdempotencyKey { get; private set; }

    public DateTime? DecidedAt { get; private set; }

    public Guid? DecidedBy { get; private set; }

    public string? DecisionNote { get; private set; }

    /// <summary>
    /// The case this became, set by the accept path inside the same transaction that creates it. ON DELETE SET NULL is a deliberate hole: deleting the case leaves an ACCEPTED proposal pointing at nothing, which is refused by ai_proposal_accepted_names_its_case on any subsequent write to the row and is why the accept path never rewrites a decided row.
    /// </summary>
    public Guid? AcceptedCaseId { get; private set; }

    /// <summary>
    /// The doc_block statements this proposed case claims to verify, as filed: an array of {pageId, blockId, relationship}. Its own column and NOT a key inside payload, for the reason payload&apos;s own comment gives about itself — payload is the body POST /cases takes, &quot;because accepting hands exactly this to the create path&quot;, and the create path accepts no such key, so a key smuggled in there would be dropped by the first validator that reads it strictly. NOT inside grounding either: grounding is displayed and never interpreted, and reading a link target out of a free-form object is a second interpretation nobody can validate. grounding sits beside payload as its own JSON column for that same reason and this is the third. STORED UNVALIDATED and NOT A FOREIGN KEY, exactly as suite_id is and for its argument: whether a block still exists is a question about the project at ACCEPT time, which may be a week later, and a FK would answer it here as a 500 rather than there as a field error. Accept resolves every target against doc_block joined to doc_page and answers 400 on verifies[n].blockId for a miss; the surviving targets then become ordinary doc_link rows, written by the documentation module on the repository.proposal_accepted outbox event, so a link an agent proposed is indistinguishable from one a person made — which is what the accepted test_case already is. A FK is refused twice over besides: ArchUnit forbids a reference from repository into documentation.
    /// </summary>
    public string? Verifies { get; private set; }

    /// <summary>
    /// The issue the case is proposed for (plan 047), or NULL. Accepting links the case to it.
    /// </summary>
    public Guid? IssueId { get; private set; }

    /// <summary>
    /// Why the case is proposed, or NULL.
    /// </summary>
    public string? Reason { get; private set; }
}
