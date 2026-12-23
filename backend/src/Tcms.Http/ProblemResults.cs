using Tcms.Http.Contract;

namespace Tcms.Http;

/// <summary>
/// The refusals the Java <c>Problem</c> factories wrote, over the generated <see cref="Problem"/>.
/// Each wording says what the caller should do next and never names an internal.
/// </summary>
public static class ProblemResults
{
    /// <summary>RFC 9457's "no further type information" — what every refusal here is but a few families.</summary>
    public const string BlankType = "about:blank";

    /// <summary>The 501 type: the operation is in the contract and this backend has not ported it yet.</summary>
    public const string NotImplementedType = "not-implemented";

    /// <summary>The type of the 403 a switched-off module answers (plan 050).</summary>
    public const string ModuleOffType = "module-off";

    /// <summary>
    /// The company has switched <paramref name="module"/> off. No <c>permission</c> and no <c>scope</c>: a switch is not a
    /// permission, and nobody's role changes the answer.
    /// </summary>
    public static ProblemResult ModuleOff(string module) =>
        Create(403, "Switched off",
            $"{module} is switched off for this company. A company administrator can switch it on under Administration → Modules.",
            type: ModuleOffType);

    /// <summary>
    /// A validation rejection (Java <c>Problem.validation</c>). The detail says where to look and the
    /// <paramref name="errors"/> say what is wrong, so the detail never repeats them.
    /// </summary>
    public static ProblemResult BadRequest(IReadOnlyDictionary<string, IReadOnlyList<string>> errors) =>
        Create(400, "Validation failed", "Check the highlighted fields.", errors: errors);

    /// <summary>
    /// <see cref="BadRequest(IReadOnlyDictionary{string, IReadOnlyList{string}})"/> in the other sentence the Java used, on teams, tokens,
    /// assistants, identity providers and automation mappings (plan 033 W1-06).
    /// </summary>
    public static ProblemResult DetailsNeedCorrecting(IReadOnlyDictionary<string, IReadOnlyList<string>> errors) =>
        Create(400, "Validation failed", "Some of the details need correcting.", errors: errors);

    /// <summary>A 400 whose reason is a sentence about the request as a whole, not a field: the request names no bound, or a bound too short.</summary>
    public static ProblemResult BadRequest(string title, string detail) => Create(400, title, detail);

    /// <summary>A 400 about the request as a whole whose fields are also named (the Java feature import's absent <c>mode</c> and <c>onExisting</c>).</summary>
    public static ProblemResult BadRequest(string title, string detail, IReadOnlyDictionary<string, IReadOnlyList<string>> errors) =>
        Create(400, title, detail, errors: errors);

    /// <summary>
    /// One of the four Gherkin paste refusals (plan 025 D22): <paramref name="type"/> is the stable code a machine client tells apart, the
    /// sentence is on <c>errors.text</c> (the field the paste dialog's textarea is bound to), and <paramref name="line"/> is the 1-based line the
    /// refusal is about, left out when no line is the problem.
    /// </summary>
    public static ProblemResult Gherkin(string type, string title, string sentence, int? line)
    {
        ArgumentNullException.ThrowIfNull(sentence);
        return new ProblemResult(new Problem(
            "The pasted text could not be read as a scenario.",
            new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal) { ["text"] = [sentence] },
            line,
            permission: null,
            scope: null,
            400,
            title,
            type));
    }

    /// <summary>The 413 both Gherkin endpoints answer: no line, since the refusal is about the whole body.</summary>
    public static ProblemResult PasteTooLarge() =>
        Create(413, "Pasted text too large", "This endpoint reads one scenario, up to 256 KiB. Import the file instead.", type: "payload-too-large");

    /// <summary>
    /// Filing needs the caller's own tracker account and they have not connected one. A type of its own, so a client can offer
    /// the connect screen rather than the sign-in one a 401 would.
    /// </summary>
    public static ProblemResult TrackerNotConnected() =>
        Create(409, "Connect your tracker account",
            "Filing an issue uses your own tracker account, and you have not connected one for this tracker yet.",
            type: "tracker-not-connected");

    /// <summary>The tracker refused or did not answer a filing: nothing was created.</summary>
    /// <param name="detail">What it said, already redacted.</param>
    public static ProblemResult TrackerUnavailable(string detail) =>
        Create(502, "The tracker did not accept it", detail, type: "tracker-unavailable");

    /// <summary>An import's site address is refused before it is dialled (plan 030).</summary>
    /// <param name="detail">Which rule refused it; it names the host and never the path.</param>
    public static ProblemResult ImportUrlRefused(string detail) =>
        Create(400, "That site address cannot be used", detail, type: "import-url-refused");

    /// <summary>The system being imported from rejected the credential, refused the account or did not answer.</summary>
    /// <param name="detail">One sentence that quotes neither the address nor the credential.</param>
    public static ProblemResult ImportSourceUnavailable(string detail) =>
        Create(502, "The source system did not answer", detail, type: "import-source-unavailable");

    /// <summary>The person or team already holds another role directly on the project (plan 034).</summary>
    public static ProblemResult AlreadyOnProject(string roleName) =>
        Create(409, "Already on this project", $"Already on this project as {roleName}.", type: "already-on-project");

    /// <summary>A project keeps at least one Manager (plan 034); <paramref name="name"/> is its only one.</summary>
    public static ProblemResult LastManager(string name) =>
        Create(409, "A project needs a Manager", $"{name} is this project's only Manager. Make someone else Manager first.",
            type: "last-manager");

    /// <summary>Another stack of the project holds this name, in any case (plan 036).</summary>
    public static ProblemResult StackNameTaken(string name) =>
        Create(409, "That stack already exists",
            $"This project already has a stack called {name}. Names are matched without regard to case, so two that differ only in "
            + "capitals would be one stack twice.",
            type: "stack-name-taken");

    /// <summary>A stack cannot be archived while its open release holds issues or one of its releases is cut (plan 036).</summary>
    public static ProblemResult StackInUse(string detail) => Create(409, "That stack is in use", detail, type: "stack-in-use");

    /// <summary>A stack that has carried an issue or has a release past empty-and-open cannot be deleted (plan 036).</summary>
    public static ProblemResult StackHasHistory(string detail) =>
        Create(409, "That stack has a history", detail, type: "stack-has-history");

    /// <summary>A reorder that is not every active stack of the project exactly once (plan 036).</summary>
    public static ProblemResult StackOrderIncomplete(string detail) =>
        Create(422, "The order must name every active stack once", detail, type: "stack-order-incomplete");

    /// <summary>A check of a project that has no server agent (plan 039).</summary>
    public static ProblemResult ServerAgentNotConfigured() => Create(
        409, "No server agent is set up", "Set up the project's server agent before checking it.",
        type: "server-agent-not-configured");

    /// <summary>A claim of an AI job that is not waiting to be run (plan 039).</summary>
    public static ProblemResult JobNotClaimable() => Create(
        409, "That job cannot be claimed", "It is already running or has ended. Reload the list to see where it stands.",
        type: "job-not-claimable");

    /// <summary>Plan 047: AI work was asked for on an instance with AI switched off.</summary>
    public static ProblemResult CaseSuggestionAssistDisabled() =>
        Create(409, "AI is switched off", "This instance runs no AI work. Cases can still be linked by hand.",
            type: "assist-disabled");

    /// <summary>Another release of the same stack has this version, in any case (plan 036).</summary>
    public static ProblemResult ReleaseVersionTaken(string version) =>
        Create(409, "That release already exists",
            $"This stack already has a release called {version}. Versions are matched without regard to case, so two that differ "
            + "only in capitals would be one version twice. The same version in another stack is a separate release and is not "
            + "affected.",
            type: "release-version-taken");

    /// <summary>
    /// A stack or release change an issue's rules refuse (plan 036). <paramref name="type"/> is one of <c>epic-has-no-stack</c>,
    /// <c>stack-archived</c>, <c>release-needs-stack</c>, <c>release-not-open</c>, <c>release-wrong-stack</c>.
    /// </summary>
    public static ProblemResult PlacementRefused(string type, string detail) =>
        Create(422, "That stack or release cannot be set", detail, type: type);

    /// <summary>
    /// Two issues that cannot be linked (plan 042). <paramref name="type"/> is one of <c>need-same-issue</c>,
    /// <c>need-without-stack</c>, <c>need-same-stack</c>.
    /// </summary>
    public static ProblemResult NeedRefused(string type, string detail) =>
        Create(422, "That need cannot be added", detail, type: type);

    /// <summary>A proposal was asked, filed or accepted on an issue whose type is not refined (plan 048).</summary>
    public static ProblemResult NotRefinable(string detail) =>
        Create(422, "That issue is not refined", detail, type: "not-refinable");

    /// <summary>Plan 048: a proposal was asked for on an instance with AI off. Nothing was stored.</summary>
    public static ProblemResult AssistDisabled() =>
        Create(409, "AI is switched off",
            "AI is switched off on this instance, so no proposal can be asked for here. An assistant of your own can still file one.",
            type: "assist-disabled");

    /// <summary>A newer round replaced an item of the request (plan 048).</summary>
    public static ProblemResult ProposalSuperseded() =>
        Create(409, "A newer proposal replaced that",
            "Something newer was proposed for this issue, so nothing was changed. Read the proposal again.",
            type: "proposal-superseded");

    /// <summary>An item of the request was decided the other way (plan 048).</summary>
    public static ProblemResult AlreadyDecided() =>
        Create(409, "That is decided already",
            "An item was accepted or rejected the other way, so nothing was changed. Read the proposal again.",
            type: "already-decided");

    /// <summary>Blocking is a mark on work in progress: an issue in a status of kind <c>DONE</c> takes none (plan 037).</summary>
    public static ProblemResult IssueDone(string detail) =>
        Create(422, "That issue is done", detail, type: "issue-done");

    /// <summary>A new issue is never created already finished (plan 037).</summary>
    public static ProblemResult StatusNotAllowed(string detail) =>
        Create(422, "That status cannot be used here", detail, type: "status-not-allowed");

    /// <summary>A status that holds a role is renamed, never removed: automation finds it by that role (plan 037).</summary>
    public static ProblemResult StatusHasRole(string detail) =>
        Create(422, "That status holds a role", detail, type: "status-has-role");

    /// <summary>A cut or closed release's version and date, or an issue's place in one, no longer change (plan 036).</summary>
    public static ProblemResult ReleaseFrozen(string detail) =>
        Create(422, "That release is frozen", detail, type: "release-frozen");

    /// <summary>Plan 041: a release is cut once, from <c>OPEN</c>.</summary>
    public static ProblemResult ReleaseNotOpen() =>
        Create(422, "That release is not open",
            "Only a stack's open release can be cut, and this one is cut or closed already. Open the stack's open release to cut it.",
            type: "release-not-open");

    /// <summary>Plan 041: a cut confirms the issues the caller was shown, so another set refuses it.</summary>
    public static ProblemResult ReleaseChanged() =>
        Create(409, "The release's issues changed",
            "Issues joined or left the release since you read it, so nothing was cut. Read the list again, then cut.",
            type: "release-changed");

    /// <summary>Plan 041: nothing would go to testing.</summary>
    public static ProblemResult ReleaseEmpty() =>
        Create(422, "There is nothing to cut",
            "No issue would go to testing: the release holds none, or every one is held back.",
            type: "release-empty");

    /// <summary>Plan 042: a cut that would send an issue to testing without what it needs, unless each pair is acknowledged.</summary>
    /// <param name="unmet">The pairs still to be acknowledged, each as <c>KEY needs KEY</c>.</param>
    public static ProblemResult ReleaseNeedsUnmet(string unmet) =>
        Create(409, "Needed issues would be left behind",
            $"Nothing was cut. These needs are unmet and not acknowledged: {unmet}. Cut the needed issue's release too, hold the "
            + "other issue back, or acknowledge the need.",
            type: "release-needs-unmet");

    /// <summary>Plan 041: owners and parts belong to a cut release.</summary>
    public static ProblemResult ReleaseNotCut() =>
        Create(422, "That release is not cut",
            "Owners, parts, verdicts and a release's steps come once it is cut, and this one is still open. Cut it first.",
            type: "release-not-cut");

    /// <summary>
    /// Plan 041: a task listed under its story is tested with it and has no part or verdict of its own. Plan 043: nor has an
    /// issue that is not in the release.
    /// </summary>
    public static ProblemResult NotAReleaseIssue() =>
        Create(422, "That issue is not one for testing here",
            "The release does not test it on its own: it is not in the release, or it is a task listed under its story and is "
            + "tested with it. Use the story instead.",
            type: "not-a-release-issue");

    /// <summary>Plan 043: an assistant or CI credential asked for what only a signed-in person does. Nothing is written.</summary>
    public static ProblemResult PersonRequired() =>
        Create(403, "A person has to do this",
            "This is recorded by a signed-in person, never with an API token. Sign in and do it in the web app.",
            type: "person-required");

    /// <summary>Plan 049: a project's digest was written with a session, a person's token or an outside assistant's.</summary>
    public static ProblemResult AiCredentialRequired() =>
        Create(403, "Only the product's AI writes this",
            "A project's digest is written by the digest job or the in-app assistant, never by a person or an outside assistant. "
            + "Use Summarise on Home to have one written.",
            type: "ai-credential-required");

    /// <summary>Plan 047: a case suggestion was accepted where it had been rejected, or the other way round.</summary>
    public static ProblemResult SuggestionAlreadyDecided() =>
        Create(409, "That suggestion was already decided",
            "It was decided the other way, so nothing changed. Reload the issue to see its linked cases.",
            type: "already-decided");

    /// <summary>Plan 047: the issue already has a waiting or a rejected proposal of that title.</summary>
    public static ProblemResult AlreadyProposed() =>
        Create(409, "That case was already proposed",
            "The issue has a proposal of this title waiting or rejected. Do not file it again.",
            type: "already-proposed");

    /// <summary>Plan 047: the issue has as many waiting proposals as it may.</summary>
    public static ProblemResult TooManyProposals() =>
        Create(409, "Too many proposals are waiting",
            "The issue has its limit of proposed cases waiting for a decision. Decide some of them first.",
            type: "too-many-proposals");

    /// <summary>Plan 044: an assistant or a job wrote over an entry a person holds. Nothing is written.</summary>
    public static ProblemResult EntryHeld() =>
        Create(409, "A person holds that entry",
            "Somebody saved it by hand, so an assistant cannot change it until a redraft is asked for. Leave it as it is.",
            type: "entry-held");

    /// <summary>Plan 044: the sheet entry was written since the caller read it.</summary>
    public static ProblemResult EntryChanged() =>
        Create(409, "The entry changed",
            "Somebody else saved it since you read it, so nothing was saved. Read it again, then save.",
            type: "entry-changed");

    /// <summary>Plan 045: the runbook's notes or one of its tests was saved since the caller read it.</summary>
    public static ProblemResult RunbookChanged() =>
        Create(409, "The runbook changed",
            "Somebody else saved it since you read it, so nothing was saved. Read the runbook again, merge, then save.",
            type: "runbook-changed");

    /// <summary>Plan 043: somebody else recorded or cleared since the caller read the current verdict.</summary>
    public static ProblemResult CheckChanged() =>
        Create(409, "The verdict changed",
            "Somebody else recorded or cleared it since you read it, so nothing was saved. Read the issue again, then save.",
            type: "check-changed");

    /// <summary>Plan 043: a release is marked as in production once, until the mark is undone.</summary>
    public static ProblemResult ReleaseAlreadyInProduction() =>
        Create(422, "That release is in production already",
            "Somebody marked it as in production. Undo the mark first if it was a mistake.",
            type: "release-already-in-production");

    /// <summary>Plan 043: the smoke test, undoing the mark and closing come after the production mark.</summary>
    public static ProblemResult ReleaseNotInProduction() =>
        Create(422, "That release is not in production",
            "Mark it as in production first: the smoke test and the close come after.",
            type: "release-not-in-production");

    /// <summary>Plan 043: a release closes on a passed smoke test.</summary>
    public static ProblemResult ReleaseSmokeNotPassed() =>
        Create(422, "The smoke test has not passed",
            "A release closes once its smoke test in production has passed, and none has or the current one failed. "
            + "Record a passed smoke test, then close.",
            type: "release-smoke-not-passed");

    /// <summary>Plan 043: a must-test issue stops the close until it has passed.</summary>
    /// <param name="keys">The keys of the must-test issues that have not passed.</param>
    public static ProblemResult ReleaseMustTestUnpassed(string keys) =>
        Create(422, "Issues that must be tested have not passed",
            $"These must-test issues have not passed: {keys}. Pass them, or clear the mark on the issue, then close.",
            type: "release-must-test-unpassed");

    /// <summary>Plan 043: a step confirms the issues the caller was shown as not passed, so another set refuses it.</summary>
    public static ProblemResult ReleaseStepChanged() =>
        Create(409, "The release's results changed",
            "The issues that have not passed differ from those you were shown, so nothing was done. Read the list again.",
            type: "release-changed");

    /// <summary>Plan 043: a step that would go without what an issue needs, unless each pair is acknowledged.</summary>
    /// <param name="unmet">The pairs still to be acknowledged, each as <c>KEY needs KEY</c>.</param>
    public static ProblemResult ReleaseStepNeedsUnmet(string unmet) =>
        Create(409, "Needed issues would be left behind",
            $"Nothing was done. These needs are unmet and not acknowledged: {unmet}. Take the needed issue's release too, or "
            + "acknowledge the need.",
            type: "release-needs-unmet");

    /// <summary>Plan 043: somebody else recorded a smoke test since the caller read the current one.</summary>
    public static ProblemResult SmokeTestChanged() =>
        Create(409, "The smoke test changed",
            "Somebody else recorded one since you read it, so nothing was saved. Read the release again, then save.",
            type: "check-changed");

    /// <summary>
    /// A lost update: the <c>If-Match</c> sent is not the stored version (Java <c>Problem.stale</c>).
    /// </summary>
    /// <param name="noun">What to reload, in the user's words: "reload the case" on a suite rename
    /// sends the reader to the wrong screen.</param>
    public static ProblemResult Stale(string noun) =>
        Create(409, "Someone else saved first",
            $"Reload the {noun} to see the newer version, then reapply your change.");

    /// <summary>
    /// A 409 that is not a lost update: the request is current and still cannot be done in the
    /// target's present state. Separate from <see cref="Stale"/>, whose advice (reload) does nothing here.
    /// </summary>
    public static ProblemResult Conflict(string title, string detail) => Create(409, title, detail);

    /// <summary>
    /// A <see cref="Conflict(string, string)"/> whose <paramref name="errors"/> name what still stands in the way, one entry
    /// per kind, each saying what to clear first (the Java team delete's <c>grants</c>/<c>children</c>).
    /// </summary>
    public static ProblemResult Conflict(string title, string detail, IReadOnlyDictionary<string, IReadOnlyList<string>> errors) =>
        Create(409, title, detail, errors: errors);

    /// <summary>
    /// A 403 that is not about a catalogue permission (an authorship rule, the target's state), where
    /// <c>permission</c> has nothing true to say.
    /// </summary>
    public static ProblemResult Forbidden(string detail) => Create(403, "Not allowed", detail);

    /// <summary>
    /// A <see cref="Forbidden(string)"/> under its own title whose <paramref name="errors"/> name the input the caller can change (the
    /// Java artifact register's refusal at a scope).
    /// </summary>
    public static ProblemResult Forbidden(string title, string detail, IReadOnlyDictionary<string, IReadOnlyList<string>> errors) =>
        Create(403, title, detail, errors: errors);

    /// <summary>A 413 the endpoint itself answers: an upload over its file limit, which the framework reports as an exception no handler can word for the caller.</summary>
    public static ProblemResult PayloadTooLarge(string title, string detail) => Create(413, title, detail);

    /// <summary>The ordinary 403: the caller lacks <paramref name="permission"/> at <paramref name="scope"/>.</summary>
    /// <param name="permission">The catalogue key as the roles spec spells it (<c>project:contribute</c>),
    /// never a role name.</param>
    public static ProblemResult Forbidden(string detail, string permission, ProblemScope scope) =>
        Create(403, "Not allowed", detail, permission: permission, scope: scope);

    /// <summary>
    /// The per-token rate limit refusing before dispatch. The wait goes in <paramref name="detail"/> as
    /// well as in <c>Retry-After</c>: the CLI prints <c>detail</c> verbatim, and a model handed a
    /// refusal with no number in it retries at once.
    /// </summary>
    public static ProblemResult TooManyRequests(string detail) => Create(429, "Too many requests", detail);

    /// <summary>
    /// A body the server understood and will not act on. No <c>errors</c> map, deliberately: on the
    /// password rejection a field map keyed on the account would say whether one exists.
    /// </summary>
    public static ProblemResult Unprocessable(string title, string detail) => Create(422, title, detail);

    /// <summary>
    /// A 422 that names the field it is about — where the field is the caller's own input on their own account (the
    /// Java <c>MeController</c>'s rejected new password), so the map says nothing about anybody else.
    /// </summary>
    public static ProblemResult Unprocessable(
        string title, string detail, IReadOnlyDictionary<string, IReadOnlyList<string>> errors) =>
        Create(422, title, detail, errors: errors);

    /// <summary>The 507 of every upload that would leave the disk under its floor (plan 035). Nothing was stored.</summary>
    public static ProblemResult DiskNearlyFull() =>
        Create(507, "Disk nearly full",
            "The server's disk is nearly full, so the file was not stored. Ask your administrator to free space.",
            type: "disk-nearly-full");

    /// <summary>
    /// The 409 of claiming by id (plan 035 D18): an id is not a draft of the caller's in the issue's project — somebody else's,
    /// another project's, already attached, swept or unknown, alike. Nothing was attached.
    /// </summary>
    public static ProblemResult NotYourDraft() =>
        Create(409, "Not your draft",
            "A file in the list is not a draft you uploaded into this project. Upload it again and send the new id.",
            type: "not-your-draft");

    /// <summary>Plan 045: a run is started, reported to and finished by a person or their own assistant.</summary>
    public static ProblemResult AssistantNotAllowed() =>
        Create(403, "Not allowed for this assistant",
            "A run is started, reported and finished by a signed-in person or by their own assistant, "
            + "not by the in-app or the server assistant.",
            type: "assistant-not-allowed");

    /// <summary>Plan 045: a verdict names only a run of its release that reports on its issue.</summary>
    public static ProblemResult NotTheIssuesRun() =>
        Create(422, "Not a run of this issue",
            "That is not a finished run of this release that reports on the issue. Record without a run, or from one that does.",
            type: "not-the-issues-run");

    /// <summary>Plan 045: a finished or abandoned run takes no more results.</summary>
    public static ProblemResult RunFinished() =>
        Create(409, "That run is over", "The run is finished or abandoned. Start a new one.", type: "run-finished");

    /// <summary>Plan 045: one person tests a part at a time, and <paramref name="detail"/> names who owns it.</summary>
    public static ProblemResult AreaOwned(string detail) =>
        Create(422, "Somebody else owns that part", detail, type: "area-owned");

    /// <summary>Plan 045: a result is for a live test of the run's runbook that runs for the release's stack.</summary>
    public static ProblemResult NotARunbookTest() =>
        Create(422, "Not a test of this run",
            "That is not a test of this area's runbook for this release's stack, or it has been retired.",
            type: "not-a-runbook-test");

    /// <summary>Plan 046: a finding is found in an issue of its release, a task listed under its story included.</summary>
    public static ProblemResult NotAnIssueOfTheRelease() =>
        Create(422, "That issue is not in this release",
            "A finding is found in an issue of the release whose test found it. Choose one of them, or leave it out.",
            type: "not-a-release-issue");

    /// <summary>Plan 046: findings are written by a person or their own assistant.</summary>
    public static ProblemResult FindingAssistantNotAllowed() =>
        Create(403, "Not allowed for this assistant",
            "Findings are written by a signed-in person or by their own assistant, not by the in-app or the server "
            + "assistant or a CI credential.",
            type: "assistant-not-allowed");

    /// <summary>Plan 046: the finding was changed since the caller read it.</summary>
    public static ProblemResult FindingChanged() =>
        Create(409, "The finding changed",
            "Somebody else changed it since you read it, so nothing was saved. Read it again, then save.",
            type: "finding-changed");

    /// <summary>Plan 046: a logged or closed finding's report is not edited.</summary>
    public static ProblemResult FindingNotOpen() =>
        Create(422, "That finding is not open",
            "It has been logged or closed, so its report no longer changes. Add a note, or reopen it first where that is "
            + "offered.",
            type: "finding-not-open");

    /// <summary>Plan 046: what a logged finding shows stays.</summary>
    public static ProblemResult FindingLogged() =>
        Create(422, "That finding is logged", "A logged finding keeps its files: the issue shows them.", type: "finding-logged");

    /// <summary>Plan 046: nothing written decides a question, so there is nothing to log yet.</summary>
    public static ProblemResult FindingQuestion() =>
        Create(422, "That finding is a question",
            "Rule it a bug, with the expected result and what decides it, or close it as not a bug.",
            type: "finding-question");

    /// <summary>Plan 046: a finding is logged once its report is complete.</summary>
    /// <param name="detail">What the report still lacks.</param>
    public static ProblemResult FindingIncomplete(string detail) =>
        Create(422, "The report is not complete", detail, type: "finding-incomplete");

    /// <summary>Plan 046: "still fails" is offered on a found-in bug counted for testing in the release.</summary>
    public static ProblemResult FindingNotReturnable() =>
        Create(422, "That finding cannot return an issue",
            "Only a finding found in a bug this release holds for testing can fail it. Log it as a new bug or as already "
            + "known.",
            type: "not-returnable");

    /// <summary>Plan 046: a finding is added to an open issue that is no epic.</summary>
    public static ProblemResult FindingIssueNotOpen() =>
        Create(422, "That issue is not open",
            "Choose an open issue, not an epic and not a finished one, or log the finding as a new bug.",
            type: "issue-not-open");

    /// <summary>Plan 046: a duplicate names another finding that is not itself a duplicate.</summary>
    public static ProblemResult NotADuplicateTarget() =>
        Create(422, "That finding cannot be duplicated",
            "Name another finding of this project that is not itself closed as a duplicate.",
            type: "not-a-duplicate-target");

    /// <summary>Plan 046: a finding cites a test by the result the run holds for it.</summary>
    public static ProblemResult NotARunResult() =>
        Create(422, "That test has no result in this run",
            "A finding cites a test this run has a result for. Save the result first, or leave the test out.",
            type: "not-a-run-result");

    /// <summary>The 410 of an upload link past its 15 minutes or already used (plan 035 D19).</summary>
    public static ProblemResult LinkExpired() =>
        Create(410, "Upload link expired",
            "An upload link takes one file, for 15 minutes. Ask for a new one.",
            type: "link-expired");

    /// <summary>
    /// The contract stub's answer (plan 025 §6). The type is the stable code, as the gherkin
    /// refusals' types are; the contract's <c>Problem</c> has no <c>code</c> member (plan 025 D22).
    /// </summary>
    /// <param name="operation">The operation as the contract names it — <c>GET /projects/{projectId}</c>,
    /// the template, never the request's own path.</param>
    public static ProblemResult NotImplemented(string operation) =>
        Create(501, "Not implemented",
            $"{operation} is in the API contract and is not implemented on this server yet.",
            type: NotImplementedType);

    /// <summary>
    /// An unhandled failure. The detail carries the trace id the server logged it under, and never the
    /// exception's message.
    /// </summary>
    public static ProblemResult InternalError(string traceId) =>
        Create(500, "Something went wrong",
            "The request failed on the server and nothing about it is actionable from here. "
            + $"If it repeats, quote trace id {traceId}: the server log has the detail under it.");

    /// <summary>
    /// The 404 of a Home read narrowed to a project the caller cannot read (spec 049), with a body because its contract names
    /// one. The same words for an ungranted, an archived, another company's and an unknown project, so it tells none apart.
    /// </summary>
    public static ProblemResult NoSuchProject() => Create(404, "Not found", "There is no such project.");

    internal static ProblemResult Create(
        int status,
        string title,
        string detail,
        string type = BlankType,
        string? permission = null,
        ProblemScope? scope = null,
        IReadOnlyDictionary<string, IReadOnlyList<string>>? errors = null) =>
        new(new Problem(detail, errors, line: null, permission, scope, status, title, type));
}
