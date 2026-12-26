import { Skeleton } from '../components/ui';
import { Fragment, Suspense, lazy, type ReactNode } from 'react';
import { Navigate, Outlet, Route, Routes, useMatch, useParams } from 'react-router-dom';
import { AccessRedirect } from '../features/settings/AccessRedirect';
import { AppShell } from './AppShell';
import { useProject } from '../api/queries/projects';
import { describeError } from '../lib/describeError';
import { RequireAuth } from '../auth/RequireAuth';
import { useModules } from '../auth/useModules';
import type { CompanyModule } from '../api/types';
import { ModuleOffPage } from '../features/modules/ModuleOffPage';
import { SessionGate } from '../auth/SessionGate';
import { SsoCallbackPage } from '../features/auth/SsoCallbackPage';
import { ThresholdLayout } from '../features/auth/ThresholdLayout';
import { NotFoundPage } from '../features/NotFoundPage';

/**
 * Route topology.
 *
 * `/login`, `/accept-invitation` and `/sso/callback` are the public routes — the second because
 * someone holding an invitation has no account to authenticate with, the third because somebody
 * arriving from their own issuer holds a token and nothing this app has yet confirmed. Everything else sits behind `<RequireAuth>` inside the
 * persistent `<AppShell>` — a layout, so the rail and its state survive navigation.
 *
 * Feature routes are **project-scoped** (`/projects/:projectId/…`) because a project is a real
 * navigation boundary — a whole client product or engagement, not a feature area — so the
 * breadcrumbs, the rail and permission scoping all read the project from the URL.
 *
 * Note the justification changed. It used to be "keys are ambiguous without a project: TC-42
 * exists in every project." That is no longer true — display keys are now sequential per
 * *company* and unique across all its projects (plan §6t), so `TC-42` identifies exactly one
 * case. The topology stayed because the boundary is meaningful on its own, not because a key
 * needs disambiguating. Flattening to `/cases/:caseId` is now *possible*; it was deferred so
 * the whole URL shape — including the `/c/{companySlug}` segment that arrives with backend
 * M6 — gets designed once rather than twice.
 *
 * Heavy screens are code-split. ~~The grid, the editor, the dashboard and the board each pull
 * in a sizable chunk of MUI X, and a user who only reviews plans should not pay for the DataGrid
 * on first load.~~ → T16 removed MUI X; the split stayed because the weight moved rather than
 * left. The editor carries the Gherkin document surface and its corpus, the board carries
 * `@dnd-kit`, the dashboard and the statistics page carry their own chart drawing, and the grid
 * carries TanStack Table — none of which belongs in the first load of someone who only reviews
 * plans. The boundaries are the same; only the reason for each is different.
 *
 * Sign-in, accepting an invitation and the project list are split for their forms: they were what
 * put `react-hook-form` and its resolver into the first load of every signed-in visit, on whatever
 * screen.
 */

const LoginPage = lazy(() => import('../features/auth/LoginPage').then((m) => ({ default: m.LoginPage })));
const AcceptInvitationPage = lazy(() =>
  import('../features/auth/AcceptInvitationPage').then((m) => ({ default: m.AcceptInvitationPage })),
);
const ProjectsPage = lazy(() =>
  import('../features/projects/ProjectsPage').then((m) => ({ default: m.ProjectsPage })),
);

const CaseListPage = lazy(() =>
  import('../features/cases/CaseListPage').then((m) => ({ default: m.CaseListPage })),
);
const CaseSearchPage = lazy(() =>
  import('../features/cases/CaseSearchPage').then((m) => ({ default: m.CaseSearchPage })),
);
const CaseDetailPage = lazy(() =>
  import('../features/cases/CaseDetailPage').then((m) => ({ default: m.CaseDetailPage })),
);
const CaseEditorPage = lazy(() =>
  import('../features/cases/CaseEditorPage').then((m) => ({ default: m.CaseEditorPage })),
);
const FeatureImportPage = lazy(() =>
  import('../features/cases/FeatureImportPage').then((m) => ({ default: m.FeatureImportPage })),
);
const CaseHistoryPage = lazy(() =>
  import('../features/history/CaseHistoryPage').then((m) => ({ default: m.CaseHistoryPage })),
);
const SuiteHistoryPage = lazy(() =>
  import('../features/history/SuiteHistoryPage').then((m) => ({ default: m.SuiteHistoryPage })),
);
const ActivityPage = lazy(() =>
  import('../features/dashboard/ActivityPage').then((m) => ({ default: m.ActivityPage })),
);
const TodayPage = lazy(() =>
  import('../features/today/TodayPage').then((m) => ({ default: m.TodayPage })),
);
const SprintBoardPage = lazy(() =>
  import('../features/board/SprintBoardPage').then((m) => ({ default: m.SprintBoardPage })),
);
const ShipRoomPage = lazy(() =>
  import('../features/shiproom/ShipRoomPage').then((m) => ({ default: m.ShipRoomPage })),
);
const ProofMapPage = lazy(() =>
  import('../features/shiproom/ProofMapPage').then((m) => ({ default: m.ProofMapPage })),
);
const PlanListPage = lazy(() =>
  import('../features/plans/PlanListPage').then((m) => ({ default: m.PlanListPage })),
);
const PlanStatisticsPage = lazy(() =>
  import('../features/plans/PlanStatisticsPage').then((m) => ({ default: m.PlanStatisticsPage })),
);
const RunListPage = lazy(() =>
  import('../features/runs/RunListPage').then((m) => ({ default: m.RunListPage })),
);
const RunDetailPage = lazy(() =>
  import('../features/runs/RunDetailPage').then((m) => ({ default: m.RunDetailPage })),
);
const RunSchedulePage = lazy(() =>
  import('../features/runs/RunSchedulePage').then((m) => ({ default: m.RunSchedulePage })),
);
const ExecutionPage = lazy(() =>
  import('../features/runs/ExecutionPage').then((m) => ({ default: m.ExecutionPage })),
);
const DocsPage = lazy(() => import('../features/docs/DocsPage').then((m) => ({ default: m.DocsPage })));
const DocPageEditorPage = lazy(() =>
  import('../features/docs/DocPageEditorPage').then((m) => ({ default: m.DocPageEditorPage })),
);
const ReportsPage = lazy(() =>
  import('../features/reports/ReportsPage').then((m) => ({ default: m.ReportsPage })),
);
const AnalyticsPage = lazy(() =>
  import('../features/analytics/AnalyticsPage').then((m) => ({ default: m.AnalyticsPage })),
);
const IngestionsPage = lazy(() =>
  import('../features/ingestion/IngestionsPage').then((m) => ({ default: m.IngestionsPage })),
);
const ProposalsPage = lazy(() =>
  import('../features/proposals/ProposalsPage').then((m) => ({ default: m.ProposalsPage })),
);
const ProposalPage = lazy(() =>
  import('../features/proposals/ProposalPage').then((m) => ({ default: m.ProposalPage })),
);
const IngestionJobPage = lazy(() =>
  import('../features/ingestion/IngestionJobPage').then((m) => ({ default: m.IngestionJobPage })),
);
const ReportViewPage = lazy(() =>
  import('../features/reports/ReportViewPage').then((m) => ({ default: m.ReportViewPage })),
);
const ArtifactsPage = lazy(() =>
  import('../features/artifacts/ArtifactsPage').then((m) => ({ default: m.ArtifactsPage })),
);
const WorkTablePage = lazy(() =>
  import('../features/tracker/WorkTablePage').then((m) => ({ default: m.WorkTablePage })),
);
const IssueNewPage = lazy(() =>
  import('../features/tracker/IssueNewPage').then((m) => ({ default: m.IssueNewPage })),
);
const IssueDetailPage = lazy(() =>
  import('../features/tracker/IssueDetailPage').then((m) => ({ default: m.IssueDetailPage })),
);
const MyWorkPage = lazy(() => import('../features/board/MyWorkPage').then((m) => ({ default: m.MyWorkPage })));
const TimesheetPage = lazy(() =>
  import('../features/time/TimesheetPage').then((m) => ({ default: m.TimesheetPage })),
);
const ApprovalsPage = lazy(() =>
  import('../features/time/ApprovalsPage').then((m) => ({ default: m.ApprovalsPage })),
);
const ClientsPage = lazy(() =>
  import('../features/clients/ClientsPage').then((m) => ({ default: m.ClientsPage })),
);
const ClientPage = lazy(() =>
  import('../features/clients/ClientPage').then((m) => ({ default: m.ClientPage })),
);
const BillingPage = lazy(() =>
  import('../features/billing/BillingPage').then((m) => ({ default: m.BillingPage })),
);
const InvoicePage = lazy(() =>
  import('../features/billing/InvoicePage').then((m) => ({ default: m.InvoicePage })),
);
const StaffingPage = lazy(() =>
  import('../features/staffing/StaffingPage').then((m) => ({ default: m.StaffingPage })),
);
const DirectoryPage = lazy(() =>
  import('../features/staffing/DirectoryPage').then((m) => ({ default: m.DirectoryPage })),
);
const PersonPage = lazy(() =>
  import('../features/staffing/PersonPage').then((m) => ({ default: m.PersonPage })),
);
const ProjectStaffingPage = lazy(() =>
  import('../features/staffing/ProjectStaffingPage').then((m) => ({
    default: m.ProjectStaffingPage,
  })),
);
const TeamBoardPage = lazy(() =>
  import('../features/board/TeamBoardPage').then((m) => ({ default: m.TeamBoardPage })),
);
const StoragePage = lazy(() =>
  import('../features/admin/StoragePage').then((m) => ({ default: m.StoragePage })),
);
const ModulesPage = lazy(() =>
  import('../features/admin/ModulesPage').then((m) => ({ default: m.ModulesPage })),
);
const TeamsPage = lazy(() => import('../features/admin/TeamsPage').then((m) => ({ default: m.TeamsPage })));
const OrgChartPage = lazy(() =>
  import('../features/org-chart/OrgChartPage').then((m) => ({ default: m.OrgChartPage })),
);
const ApiTokensPage = lazy(() =>
  import('../features/admin/ApiTokensPage').then((m) => ({ default: m.ApiTokensPage })),
);
const SsoProvidersPage = lazy(() =>
  import('../features/admin/SsoProvidersPage').then((m) => ({ default: m.SsoProvidersPage })),
);
const PeopleSettingsPage = lazy(() =>
  import('../features/settings/PeopleSettingsPage').then((m) => ({ default: m.PeopleSettingsPage })),
);
const CiCredentialsSettingsPage = lazy(() =>
  import('../features/settings/CiCredentialsSettingsPage').then((m) => ({
    default: m.CiCredentialsSettingsPage,
  })),
);
const AccountSecurityPage = lazy(() =>
  import('../features/account/AccountSecurityPage').then((m) => ({
    default: m.AccountSecurityPage,
  })),
);
const TrackerConnectionsPage = lazy(() =>
  import('../features/account/TrackerConnectionsPage').then((m) => ({
    default: m.TrackerConnectionsPage,
  })),
);
const AssistantsPage = lazy(() =>
  import('../features/account/AssistantsPage').then((m) => ({
    default: m.AssistantsPage,
  })),
);
const AiKeyPage = lazy(() =>
  import('../features/account/AiKeyPage').then((m) => ({ default: m.AiKeyPage })),
);
const ConsentPage = lazy(() =>
  import('../features/account/ConsentPage').then((m) => ({ default: m.ConsentPage })),
);
const AiWorkPage = lazy(() =>
  import('../features/assistant/AiWorkPage').then((m) => ({ default: m.AiWorkPage })),
);
const ServerAgentPage = lazy(() =>
  import('../features/settings/ServerAgentPage').then((m) => ({ default: m.ServerAgentPage })),
);
const AccessPage = lazy(() =>
  import('../features/account/AccessPage').then((m) => ({ default: m.AccessPage })),
);
const ConnectAssistantPage = lazy(() =>
  import('../features/account/ConnectAssistantPage').then((m) => ({
    default: m.ConnectAssistantPage,
  })),
);
const SettingsLandingPage = lazy(() =>
  import('../features/settings/SettingsLandingPage').then((m) => ({
    default: m.SettingsLandingPage,
  })),
);
const SuiteListPage = lazy(() =>
  import('../features/cases/SuiteListPage').then((m) => ({ default: m.SuiteListPage })),
);
const ClassificationSettingsPage = lazy(() =>
  import('../features/settings/ClassificationSettingsPage').then((m) => ({
    default: m.ClassificationSettingsPage,
  })),
);
const GeneralSettingsPage = lazy(() =>
  import('../features/settings/GeneralSettingsPage').then((m) => ({
    default: m.GeneralSettingsPage,
  })),
);
const WorkflowSettingsPage = lazy(() =>
  import('../features/settings/WorkflowSettingsPage').then((m) => ({
    default: m.WorkflowSettingsPage,
  })),
);
const BoardSettingsPage = lazy(() =>
  import('../features/settings/BoardSettingsPage').then((m) => ({
    default: m.BoardSettingsPage,
  })),
);
const RepositoriesSettingsPage = lazy(() =>
  import('../features/settings/RepositoriesSettingsPage').then((m) => ({
    default: m.RepositoriesSettingsPage,
  })),
);
const StacksSettingsPage = lazy(() =>
  import('../features/settings/StacksSettingsPage').then((m) => ({
    default: m.StacksSettingsPage,
  })),
);
const ReleaseListPage = lazy(() =>
  import('../features/releases/ReleaseListPage').then((m) => ({ default: m.ReleaseListPage })),
);
const ReleaseNewRedirect = lazy(() =>
  import('../features/releases/ReleaseRedirects').then((m) => ({ default: m.ReleaseNewRedirect })),
);
const ReleaseRedirect = lazy(() =>
  import('../features/releases/ReleaseRedirects').then((m) => ({ default: m.ReleaseRedirect })),
);
const ReleaseDetailPage = lazy(() =>
  import('../features/releases/ReleaseDetailPage').then((m) => ({ default: m.ReleaseDetailPage })),
);
const CutReleasePage = lazy(() =>
  import('../features/releases/CutReleasePage').then((m) => ({ default: m.CutReleasePage })),
);
const PackViewPage = lazy(() =>
  import('../features/releases/PackViewPage').then((m) => ({ default: m.PackViewPage })),
);
const RunPage = lazy(() =>
  import('../features/releases/RunPage').then((m) => ({ default: m.RunPage })),
);
const FindingsPage = lazy(() =>
  import('../features/releases/FindingsPage').then((m) => ({ default: m.FindingsPage })),
);
const FindingPage = lazy(() =>
  import('../features/releases/FindingPage').then((m) => ({ default: m.FindingPage })),
);
const RunbooksPage = lazy(() =>
  import('../features/runbooks/RunbooksPage').then((m) => ({ default: m.RunbooksPage })),
);
const RunbookPage = lazy(() =>
  import('../features/runbooks/RunbookPage').then((m) => ({ default: m.RunbookPage })),
);
const ImportWizardPage = lazy(() =>
  import('../features/imports/ImportWizardPage').then((m) => ({ default: m.ImportWizardPage })),
);
const ImportsListPage = lazy(() =>
  import('../features/imports/ImportsListPage').then((m) => ({ default: m.ImportsListPage })),
);
const ImportReportPage = lazy(() =>
  import('../features/imports/ImportReportPage').then((m) => ({ default: m.ImportReportPage })),
);
const ReviewSettingsPage = lazy(() =>
  import('../features/settings/ReviewSettingsPage').then((m) => ({
    default: m.ReviewSettingsPage,
  })),
);
const TrackerSettingsPage = lazy(() =>
  import('../features/settings/TrackerSettingsPage').then((m) => ({
    default: m.TrackerSettingsPage,
  })),
);
const NotificationSettingsPage = lazy(() =>
  import('../features/settings/NotificationSettingsPage').then((m) => ({
    default: m.NotificationSettingsPage,
  })),
);
/**
 * The audit trail (§242) — **one lazy component behind two routes**, project-scoped and
 * company-scoped, which it tells apart by whether `useParams` yields a `projectId`.
 *
 * One chunk rather than two because the two screens are the same twelve columns behind different
 * gates; splitting them would ship the rendering twice and give the two copies somewhere to drift.
 */
/**
 * The user guide (§252) — a session-level screen like `/my-work` and `/account/security`: its
 * subject is the product, not a project, so any project segment in its URL would be an arbitrary
 * one and the rail's switcher would appear to change a page it cannot change.
 *
 * Lazy, and it earns it more than most: eleven sections of prose plus the role matrix are dead
 * weight on every session that never opens Help, which is most of them.
 */
const HelpPage = lazy(() => import('../features/help/HelpPage').then((m) => ({ default: m.HelpPage })));

const AuditLogPage = lazy(() =>
  import('../features/audit/AuditLogPage').then((m) => ({ default: m.AuditLogPage })),
);

/**
 * Remounts the case editor when the address names a different case.
 *
 * React Router reuses a route's component across a change of params, so moving from one case's
 * editor straight to another's kept the first case's document text, its `seeded` latch and its
 * dirty state while `caseTextKey` had already switched to the second case — and the autosave
 * effect then wrote case A's Gherkin into case B's local draft buffer. A `key` is the framework's
 * own answer to "this is a different subject, not new props for the same one".
 */
function KeyedByCase({ children }: { children: ReactNode }) {
  const { caseId } = useParams();
  return <Fragment key={caseId}>{children}</Fragment>;
}

/** Route-level fallback, shaped like a page so the shell doesn't jump while a chunk loads. */
function RouteFallback() {
  return (
    <div className="flex flex-col gap-4" data-testid="Route.Loading" aria-busy="true">
      <Skeleton className="h-10 w-60 rounded-sm" />
      <Skeleton className="h-[120px] rounded-sm" />
      <Skeleton className="h-[320px] rounded-sm" />
    </div>
  );
}

/**
 * The public routes' fallback, in the frame both of those pages draw. They have no shell, so a chunk
 * that fails to load reaches `RootErrorBoundary` (`main.tsx`).
 */
function PublicFallback() {
  return (
    <ThresholdLayout footnote={window.location.host}>
      <div className="flex flex-col gap-4" data-testid="Route.Loading" aria-busy="true">
        <Skeleton className="h-6 w-24 rounded-sm" />
        <Skeleton className="h-[52px] rounded-sm" />
        <Skeleton className="h-[52px] rounded-sm" />
        <Skeleton className="h-9 rounded-sm" />
      </div>
    </ThresholdLayout>
  );
}

/**
 * Resolves `:projectId` before any project-scoped route renders, and sends a wrong address to the
 * not-found screen instead of into the app.
 *
 * `/projects/1/cases` used to render the complete furnished project shell — rail, project
 * switcher, breadcrumb, every nav group — around a project that does not exist, and then fail the
 * data underneath it. The reader was told they were somewhere they were not, and the exits the
 * shell offered all silently switched them to a different project rather than acknowledging the
 * problem. The shell asserting a project is a claim, so it is checked once here, above the pages,
 * rather than separately discovered by each of them.
 *
 * It is a **pathless** layout route because the project routes carry absolute paths rather than
 * nesting under a shared parent — so it owns no params of its own and reads the id from the
 * location instead.
 *
 * Only `isAddressWrong` diverts. A project that fails for any other reason — a 500, a timeout — is
 * a data failure the pages below already own, with region states, stale markers and retry;
 * replacing that with "page not found" would say something untrue about a project that exists.
 */
function ProjectGuard() {
  const nested = useMatch('/projects/:projectId/*');
  const root = useMatch('/projects/:projectId');
  const project = useProject(nested?.params.projectId ?? root?.params.projectId);

  if (!nested && !root) return <Outlet />;
  if (project.isPending) return <RouteFallback />;
  if (project.isError && describeError(project.error).isAddressWrong) return <NotFoundPage />;

  return <Outlet />;
}

/**
 * The routes of one operations module (050). Nothing of the page is mounted, and none of its reads
 * made, until the company's switches are known.
 */
function ModuleRoute({ module }: { module: CompanyModule }) {
  const modules = useModules();

  if (!modules.known) return <RouteFallback />;
  if (!modules.isOn(module)) return <ModuleOffPage module={module} />;

  return <Outlet />;
}

export function AppRouter() {
  return (
    <SessionGate>
      <AppRoutes />
    </SessionGate>
  );
}

/**
 * Split from `AppRouter` so no route is matched — and no route's queries fire — until the
 * stored token has been confirmed against `/me`. See `SessionGate`.
 */
function AppRoutes() {
  return (
    <Routes>
      <Route
        path="/login"
        element={
          <Suspense fallback={<PublicFallback />}>
            <LoginPage />
          </Suspense>
        }
      />
      {/*
        Public, and it has to be: the holder of an invitation has no account yet, by definition.
        The path matches the backend's `tcms.invitation.accept-path`, and the token arrives in
        the query string exactly as `InvitationProperties` builds the emailed link.
      */}
      <Route
        path="/accept-invitation"
        element={
          <Suspense fallback={<PublicFallback />}>
            <AcceptInvitationPage />
          </Suspense>
        }
      />

      {/*
        Where an external sign-in lands (§6r, §222) — the third public route, and un-prefixed for
        the reason `/login` is: the person arriving here holds a token in a fragment and no company,
        so the segment M6d adds cannot be known until `/me` has answered.

        The path is `tcms.oidc.spa-callback-path` on the server side and the two must agree. The
        server builds the URL, so a rename here silently sends every federated sign-in to the
        not-found page — which is exactly the state §217 shipped in.

        Not lazy: it is sixty lines, and a code-split chunk between the issuer and the session is one
        more thing that can fail while somebody is signing in.
      */}
      <Route path="/sso/callback" element={<SsoCallbackPage />} />

      <Route element={<RequireAuth />}>
        <Route element={<AppShell />}>
          {/* Plan 051: Today is where a sign-in lands; the project picker is one click away. */}
          <Route
            path="/"
            element={
              <Suspense fallback={<RouteFallback />}>
                <TodayPage />
              </Suspense>
            }
          />
          <Route
            path="/projects"
            element={
              <Suspense fallback={<RouteFallback />}>
                <ProjectsPage />
              </Suspense>
            }
          />
          {/* Plan 051: what happened, across projects, one click from Today. */}
          <Route
            path="/activity"
            element={
              <Suspense fallback={<RouteFallback />}>
                <ActivityPage />
              </Suspense>
            }
          />

          {/*
            §6l's cross-project board (§83), and the one feature route with **no project segment**.

            The comment above says the project segment is a real navigation boundary rather than a
            disambiguator, and that is exactly why this route sits outside it: this screen spans
            every project the caller can see, so any project in its URL would be an arbitrary one —
            naming a project in the breadcrumb that most of the cards are not from, and making the
            rail's project switcher appear to change a board it cannot change. `/admin/teams` is
            the precedent: a screen whose subject is not a project does not live under one.

            `/my-work` rather than `/board`, because ~~`/projects/:projectId/board` already
            exists and~~ two routes with one name for two scopes is the IA defect the rail's own
            Company/Project split was made to avoid. The project-scoped composite board retired in
            021 (R9), so the collision is historical — the name still is not taken, because
            `/teams/:teamId/board` makes the same claim at a different scope.
          */}
          {/*
            The caller's own sign-in identities (V58) — a session-level screen like `/my-work`:
            its subject is the account, so any project or company segment in its URL would be an
            arbitrary one. The accept page's first-run leg lands here with `?welcome=1`.
          */}
          <Route
            path="/account/security"
            element={
              <Suspense fallback={<RouteFallback />}>
                <AccountSecurityPage />
              </Suspense>
            }
          />

          {/*
            The caller's own tracker credentials (004 D2) — beside `/account/security` and under the
            same reasoning: a credential belongs to a person, not to a project, so a project segment
            in this URL would be an arbitrary one and would suggest connecting again per project.
            Plural, because one account connects to as many hosts as its projects are bound to.
          */}
          <Route
            path="/account/trackers"
            element={
              <Suspense fallback={<RouteFallback />}>
                <TrackerConnectionsPage />
              </Suspense>
            }
          />

          {/*
            The caller's own AI assistants (015 D26) — beside `/account/security` and
            `/account/trackers`, under their reasoning exactly: a credential belongs to a person,
            not to a project, and an assistant is a credential. Scoping one to a project is a field
            on the form, never a segment in this URL.

            Connecting is a **route**, not a dialog. It hands back a secret that exists for one
            render and cannot be recovered, and a modal invites the dismissal that loses it.
          */}
          <Route
            path="/account/assistants"
            element={
              <Suspense fallback={<RouteFallback />}>
                <AssistantsPage />
              </Suspense>
            }
          />
          <Route
            path="/account/assistants/new"
            element={
              <Suspense fallback={<RouteFallback />}>
                <ConnectAssistantPage />
              </Suspense>
            }
          />

          {/* The caller's own model key (plan 039 S2): kept in the browser, so no project in the URL. */}
          <Route
            path="/account/ai"
            element={
              <Suspense fallback={<RouteFallback />}>
                <AiKeyPage />
              </Suspense>
            }
          />

          {/*
            Plan 039 S6: where an outside assistant sends the person. Signed out, `RequireAuth` sends
            them to sign in and back to this same address, `?request=` included.
          */}
          <Route
            path="/assistant/consent"
            element={
              <Suspense fallback={<RouteFallback />}>
                <ConsentPage />
              </Suspense>
            }
          />

          {/*
            `Your access` (021 §4, T7) — why this shell looks different from a colleague's.

            **Ungated, and it has to be.** Its whole subject is what the caller does not hold, so a
            permission on the route would hide the explanation from exactly the reader it is
            written for. It discloses nothing: the entries stay hidden, and what it adds is their
            names and who holds the key, both of which `AccessPage` argues at length.
          */}
          <Route
            path="/account/access"
            element={
              <Suspense fallback={<RouteFallback />}>
                <AccessPage />
              </Suspense>
            }
          />

          {/*
            Two paths, one component. `/help` has no landing page of its own — it redirects to the
            first section — so it is declared here rather than as a `<Navigate>`: the redirect
            target is `helpSections[0]`, which lives with the content, and a literal path here
            would be a second copy of it that goes stale the day the ordering changes.
          */}
          <Route
            path="/help"
            element={
              <Suspense fallback={<RouteFallback />}>
                <HelpPage />
              </Suspense>
            }
          />
          <Route
            path="/help/:sectionId"
            element={
              <Suspense fallback={<RouteFallback />}>
                <HelpPage />
              </Suspense>
            }
          />

          <Route
            path="/my-work"
            element={
              <Suspense fallback={<RouteFallback />}>
                <MyWorkPage />
              </Suspense>
            }
          />

          {/*
            016 M6's two screens, and both sit **outside the project segment** — beside `/my-work`
            and for a sharper version of its reason. A timesheet period is per person and per
            fortnight and **spans projects** (016 D-i): the mockup's own example carries two clients'
            projects and a project-less meeting in one submission. Putting either under
            `/projects/:projectId` would make the header's project switcher look like it changed
            which hours you are looking at, which is the exact opposite of what a period is.

            `/timesheets/approvals` is a child path rather than a sibling because it is the same
            subject read from the other side — your fortnight, and everybody's. The queue costs
            `time:approve` and refuses a caller without it with a sentence of its own; it is routed
            for everybody, as every readable screen in this app is.
          */}
          <Route element={<ModuleRoute module="time" />}>
            <Route
              path="/timesheets"
              element={
                <Suspense fallback={<RouteFallback />}>
                  <TimesheetPage />
                </Suspense>
              }
            />
            <Route
              path="/timesheets/approvals"
              element={
                <Suspense fallback={<RouteFallback />}>
                  <ApprovalsPage />
                </Suspense>
              }
            />
          </Route>

          {/*
            §249's cross-project case search — the third route outside the project segment, for
            `/my-work`'s reason stated once more because it is the same reason: with no `projectId`
            its rows span every project the reader can open, so a project in the URL would be an
            arbitrary one, and the rail's project switcher would appear to change a result set it
            cannot change. Here the argument is stronger than on either board: not knowing which
            project holds the case is the entire premise of the screen.

            `/search` and not `/cases/search`: there is no top-level `/cases` in this SPA — a case
            is reached through its project — so a `/cases` prefix would imply a projectless case
            frame that does not exist. The API path is `/cases/search` because it is scoped by the
            resource it returns; a route is scoped by the frame it renders in.
          */}
          <Route
            path="/search"
            element={
              <Suspense fallback={<RouteFallback />}>
                <CaseSearchPage />
              </Suspense>
            }
          />

          {/*
            §6l's team board (§84) — the second route outside the project segment, and for the
            same reason: with no `projectId` its cards span every project the reader can open.

            **Beside `/admin/teams`, not beneath it.** Every affordance on that screen is gated on
            `company:teams`; this board is gated on nothing — any authenticated member of the
            company may open any team's board (§6k), and §84 found there is no key to gate it on
            that would not be a 403 nobody could grant their way out of. A screen every member may
            open, filed under a prefix that reads "administration", teaches the opposite of what is
            true.

            `/teams/:teamId/board` ~~mirrors `/projects/:projectId/board` deliberately~~ mirrored
            the project's composite board until 021 R9 retired that one; it outlives it because a
            team's board is the one place executions, reviews and flagged cases still have to be
            read together across projects. That is not the collision `/my-work` refused: a bare
            `/board` would have been one name for two scopes, while a board whose subject is named
            by its own segment is unambiguous at both.
          */}
          <Route
            path="/teams/:teamId/board"
            element={
              <Suspense fallback={<RouteFallback />}>
                <TeamBoardPage />
              </Suspense>
            }
          />

          {/*
            One route for the epic, the story and the sub-task (011 T6) — and **outside the project
            segment**, which is the third route to sit there beside `/my-work` and
            `/teams/:teamId/board`.

            The contract addresses an issue by its display KEY rather than by a uuid, because that
            is what a person types into a commit message and what every screen shows; `project.key`
            is unique per company and the counter is per project, so the pair is unique in the only
            scope RLS lets a caller see. A project id in the path would therefore be a second copy
            of a fact the key already carries — and one a reader following `ACME-118` out of a
            commit message does not have.

            Which of the three screens it is depends on `type.level`, which the key does not say.
            That is the whole argument for one route rather than three: three would need a read to
            decide where to navigate, on the read being navigated to.
          */}
          <Route
            path="/issues/:key"
            element={
              <Suspense fallback={<RouteFallback />}>
                <IssueDetailPage />
              </Suspense>
            }
          />

          <Route element={<ProjectGuard />}>
          <Route path="/projects/:projectId" element={<Navigate to="today" replace />} />

          {/* Plan 051: the sprint and testing workspace. */}
          <Route
            path="/projects/:projectId/today"
            element={
              <Suspense fallback={<RouteFallback />}>
                <TodayPage />
              </Suspense>
            }
          />
          <Route
            path="/projects/:projectId/board"
            element={
              <Suspense fallback={<RouteFallback />}>
                <SprintBoardPage />
              </Suspense>
            }
          />
          <Route
            path="/projects/:projectId/ship-room"
            element={
              <Suspense fallback={<RouteFallback />}>
                <ShipRoomPage />
              </Suspense>
            }
          />
          <Route
            path="/projects/:projectId/ship-room/proof"
            element={
              <Suspense fallback={<RouteFallback />}>
                <ProofMapPage />
              </Suspense>
            }
          />

          {/* Repository */}
          <Route
            path="/projects/:projectId/cases"
            element={
              <Suspense fallback={<RouteFallback />}>
                <CaseListPage />
              </Suspense>
            }
          />
          {/*
            `new` is declared before `:caseId` so it is matched as a literal segment rather
            than as a case id — otherwise "New case" would fetch a case called "new" and 404.
          */}
          <Route
            path="/projects/:projectId/cases/new"
            element={
              <Suspense fallback={<RouteFallback />}>
                <CaseEditorPage mode="create" />
              </Suspense>
            }
          />
          {/*
            `import` is declared before `:caseId` for `new`'s reason above and with the same
            consequence if it is not: the segment would be matched as a case id, and the entry
            point would fetch a case called "import" and 404 (§255).
          */}
          <Route
            path="/projects/:projectId/cases/import"
            element={
              <Suspense fallback={<RouteFallback />}>
                <FeatureImportPage />
              </Suspense>
            }
          />
          <Route
            path="/projects/:projectId/cases/:caseId"
            element={
              <Suspense fallback={<RouteFallback />}>
                <CaseDetailPage />
              </Suspense>
            }
          />
          <Route
            path="/projects/:projectId/cases/:caseId/edit"
            element={
              <Suspense fallback={<RouteFallback />}>
                <KeyedByCase>
                  <CaseEditorPage mode="edit" />
                </KeyedByCase>
              </Suspense>
            }
          />
          <Route
            path="/projects/:projectId/cases/:caseId/history"
            element={
              <Suspense fallback={<RouteFallback />}>
                <CaseHistoryPage />
              </Suspense>
            }
          />
          {/*
            Suites, at last with routes of their own (021 §1, brief §8.6). `…/suites/:suiteId/history`
            below has existed since §52 — a detail route hanging under a list route that did not
            exist, which is how a shipped feature ends up reachable only by typing the URL.

            **The list and the "detail" are two different components on purpose.** `…/suites` is a
            table of the project's suites; `…/suites/:suiteId` is `CaseListPage` — *the same case
            list*, with that suite selected. A suite is a named collection of cases, so its detail
            view IS the case list scoped to it, and a second grid over the same rows would be a
            second place for the filters, the bulk bar and the empty states to drift.

            Declared before `:suiteId/history` for readability only: React Router 7 ranks static
            segments above dynamic ones, so the order does not decide the match — reading them
            together is what stops somebody adding a third spelling.
          */}
          <Route
            path="/projects/:projectId/suites"
            element={
              <Suspense fallback={<RouteFallback />}>
                <SuiteListPage />
              </Suspense>
            }
          />
          <Route
            path="/projects/:projectId/suites/:suiteId"
            element={
              <Suspense fallback={<RouteFallback />}>
                <CaseListPage />
              </Suspense>
            }
          />
          <Route
            path="/projects/:projectId/suites/:suiteId/history"
            element={
              <Suspense fallback={<RouteFallback />}>
                <SuiteHistoryPage />
              </Suspense>
            }
          />

          {/* Execution */}
          <Route
            path="/projects/:projectId/plans"
            element={
              <Suspense fallback={<RouteFallback />}>
                <PlanListPage />
              </Suspense>
            }
          />
          <Route
            path="/projects/:projectId/plans/:planId"
            element={
              <Suspense fallback={<RouteFallback />}>
                <PlanStatisticsPage />
              </Suspense>
            }
          />
          <Route
            path="/projects/:projectId/runs"
            element={
              <Suspense fallback={<RouteFallback />}>
                <RunListPage />
              </Suspense>
            }
          />
          {/*
            `/run-schedules`, NOT `/runs/schedules`. A schedule is not a run and is not nested under
            one — it outlives every run it makes, and the runs outlive it. The path is kept beside
            the run routes so the family reads together and the nested spelling cannot be added
            without seeing this one.
          */}
          <Route
            path="/projects/:projectId/run-schedules"
            element={
              <Suspense fallback={<RouteFallback />}>
                <RunSchedulePage />
              </Suspense>
            }
          />
          <Route
            path="/projects/:projectId/runs/:runId"
            element={
              <Suspense fallback={<RouteFallback />}>
                <RunDetailPage />
              </Suspense>
            }
          />
          <Route
            path="/projects/:projectId/runs/:runId/executions/:executionId"
            element={
              <Suspense fallback={<RouteFallback />}>
                <ExecutionPage />
              </Suspense>
            }
          />
          {/*
            → `…/board` superseded (051): the address is declared above again, as the sprint Board,
            which is not the composite screen this records the end of.

            ~~`/projects/:projectId/board` — the **composite** board (`GET /board`, four card
            kinds), which stayed reachable because a link that leads nowhere is worse than a tab
            that explains itself.~~ → **retired (021 R9, D-n, T8).** It was one screen making two
            statements: its issue half duplicated the Dev board card for card, and its QA half —
            linked cases and their latest result — is what a tester wanted on the card rather than
            on a screen of its own. Both halves now have homes (the Work board's segments; the card
            face's linked-cases line), which is the condition D-n set for removing it, so the
            route goes rather than lingering as a second answer to "where is the board".

            **Only the project-scoped screen goes.** `Board`, the composite renderer, is still
            `/teams/:teamId/board`'s — a team's board genuinely mixes executions, reviews and
            flagged cases across projects, and there is no per-project board that could replace it.

            §5's Work screen (011 D34) — **one route for five views**, which switch on `?view=` so
            the filter travels between them in the query string rather than in a store the URL
            cannot restore. Four of the five are not built in M1 and say which module builds them.

            `new` is declared before nothing here — the sub-path is a literal segment with no
            sibling parameter to be mistaken for, unlike `/cases/new`. It is still a child route
            rather than a `?new` on this one, because the create form is a page with its own title,
            its own breadcrumb and its own back-out.
          */}
          <Route
            path="/projects/:projectId/work"
            element={
              <Suspense fallback={<RouteFallback />}>
                <WorkTablePage />
              </Suspense>
            }
          />
          <Route
            path="/projects/:projectId/work/new"
            element={
              <Suspense fallback={<RouteFallback />}>
                <IssueNewPage />
              </Suspense>
            }
          />

          {/*
            Releases (013 M3, re-based on stacks by 036). The list, the detail and two redirects, all
            **routed for everybody**: `project:contribute` is held by every project-scoped role that
            renders a rail at all, and the writes (the edit, Move in and out) are gated on the
            controls rather than on the route.

            ~~`/releases/new` was the New release form~~ → **superseded (036): releases are no longer
            created by hand**, so the route redirects to the list. It stays declared, before
            `/releases/:releaseId`, so a saved link and the old Create entry land somewhere true.
            `/releases/:releaseId` with no project is the address an issue's Release field links
            to; it reads the release and redirects under its project.

            The roadmap and the calendar are **not** here. They are `?view=timeline` and
            `?view=calendar` under `/projects/:projectId/work` — one entry, five views, one shared
            filter (D34) — so a route of their own would be a second address for the same screen with
            the filter left behind.
          */}
          <Route
            path="/projects/:projectId/releases"
            element={
              <Suspense fallback={<RouteFallback />}>
                <ReleaseListPage />
              </Suspense>
            }
          />
          <Route
            path="/projects/:projectId/releases/new"
            element={
              <Suspense fallback={<RouteFallback />}>
                <ReleaseNewRedirect />
              </Suspense>
            }
          />
          <Route
            path="/projects/:projectId/releases/:releaseId"
            element={
              <Suspense fallback={<RouteFallback />}>
                <ReleaseDetailPage />
              </Suspense>
            }
          />
          <Route
            path="/projects/:projectId/releases/:releaseId/cut"
            element={
              <Suspense fallback={<RouteFallback />}>
                <CutReleasePage />
              </Suspense>
            }
          />
          {/* Plan 044 S2: one part's sheet; `?area=<id|none>&part=<n>` says which. */}
          <Route
            path="/projects/:projectId/releases/:releaseId/pack"
            element={
              <Suspense fallback={<RouteFallback />}>
                <PackViewPage />
              </Suspense>
            }
          />
          {/* Plan 045: one runbook run's record, and each area's runbook (`none` for No area). */}
          <Route
            path="/projects/:projectId/releases/:releaseId/runs/:runId"
            element={
              <Suspense fallback={<RouteFallback />}>
                <RunPage />
              </Suspense>
            }
          />
          {/* Plan 046 S2 and S3; `findings/new?runId=&testId=` writes one from a run. */}
          <Route
            path="/projects/:projectId/releases/:releaseId/findings"
            element={
              <Suspense fallback={<RouteFallback />}>
                <FindingsPage />
              </Suspense>
            }
          />
          <Route
            path="/projects/:projectId/releases/:releaseId/findings/:findingId"
            element={
              <Suspense fallback={<RouteFallback />}>
                <FindingPage />
              </Suspense>
            }
          />
          <Route
            path="/projects/:projectId/runbooks"
            element={
              <Suspense fallback={<RouteFallback />}>
                <RunbooksPage />
              </Suspense>
            }
          />
          <Route
            path="/projects/:projectId/runbooks/:areaId"
            element={
              <Suspense fallback={<RouteFallback />}>
                <RunbookPage />
              </Suspense>
            }
          />
          <Route
            path="/releases/:releaseId"
            element={
              <Suspense fallback={<RouteFallback />}>
                <ReleaseRedirect />
              </Suspense>
            }
          />

          {/*
            This project's staffing (017 M7) — story S1's *"I open a project's staffing"*, and the
            screen the two company ones name when they refuse a Manager.

            **Project-scoped, unlike `/staffing` and `/directory`**, and the difference is what the
            three answer: an allocation spans every project a person is on, so the company views sit
            outside the switcher, while *who is on THIS project* is a question about one project and
            nothing else. It names no other project either (017 D-f) — each person's row carries a
            company-wide total and the flag, and a `time:approve` grant discloses no project the
            caller cannot already see.

            Routed for everybody and gated on the controls, which is this file's standing shape. The
            two company screens pre-gate because their refusal has something bespoke to say; this
            one has not, so `DataRegion`'s Refused state — which names the permission and offers the
            org chart — is the better refusal.
          */}
          <Route element={<ModuleRoute module="staffing" />}>
            <Route
              path="/projects/:projectId/staffing"
              element={
                <Suspense fallback={<RouteFallback />}>
                  <ProjectStaffingPage />
                </Suspense>
              }
            />
          </Route>

          {/* Plan 039 S4. */}
          <Route
            path="/projects/:projectId/ai"
            element={
              <Suspense fallback={<RouteFallback />}>
                <AiWorkPage />
              </Suspense>
            }
          />

          {/*
            The import offramp (014 M4). Three routes: the project's past imports, the wizard, and
            one run's report.

            **`/imports/new` is declared before `/imports/:importRunId`** for the releases block's
            reason one section up: React Router 7 ranks static segments above dynamic ones, so the
            order is not what makes this work — reading it in this order is what stops somebody
            "fixing" it later.

            Routed for everybody and gated on the controls, which is this file's standing shape.
            **The rail entry is a different question** and D-e answers it the other way: every
            operation in this module costs `project:contribute`, so the entry is gated and un-listed
            without it — the report names the source site, the account that connected to it and the
            person who ran the migration, and that belongs with the people who can run one. The
            precedent is the Notifications entry (005 C2): an entry leading to a screen whose whole
            content is a refusal.
          */}
          <Route
            path="/projects/:projectId/imports"
            element={
              <Suspense fallback={<RouteFallback />}>
                <ImportsListPage />
              </Suspense>
            }
          />
          <Route
            path="/projects/:projectId/imports/new"
            element={
              <Suspense fallback={<RouteFallback />}>
                <ImportWizardPage />
              </Suspense>
            }
          />
          <Route
            path="/projects/:projectId/imports/:importRunId"
            element={
              <Suspense fallback={<RouteFallback />}>
                <ImportReportPage />
              </Suspense>
            }
          />

          {/* Documentation & artifacts */}
          <Route
            path="/projects/:projectId/docs"
            element={
              <Suspense fallback={<RouteFallback />}>
                <DocsPage />
              </Suspense>
            }
          />
          <Route
            path="/projects/:projectId/docs/:pageId"
            element={
              <Suspense fallback={<RouteFallback />}>
                <DocsPage />
              </Suspense>
            }
          />
          {/*
            A route rather than a mode flag on the page above: editing a specification is a long
            form, and `ui-rules` puts those on a URL — bookmarkable, back-button-friendly, and
            reload-safe. The same call `CaseEditorPage` makes.
          */}
          <Route
            path="/projects/:projectId/docs/:pageId/edit"
            element={
              <Suspense fallback={<RouteFallback />}>
                <DocPageEditorPage />
              </Suspense>
            }
          />
          {/*
            Project administration (034). `/admin/teams` is the company's view of the same access
            model; these are the project's own. `/access` was Access & roles and redirects, so a
            saved link still lands. Both screens are routed for everybody: each says for itself what
            the reader may not do.
          */}
          <Route path="/projects/:projectId/access" element={<AccessRedirect />} />
          <Route
            path="/projects/:projectId/settings/people"
            element={
              <Suspense fallback={<RouteFallback />}>
                <PeopleSettingsPage />
              </Suspense>
            }
          />
          <Route
            path="/projects/:projectId/settings/ci-credentials"
            element={
              <Suspense fallback={<RouteFallback />}>
                <CiCredentialsSettingsPage />
              </Suspense>
            }
          />

          {/* Plan 039 S3: routed for everybody, refused on the page. */}
          <Route
            path="/projects/:projectId/settings/server-agent"
            element={
              <Suspense fallback={<RouteFallback />}>
                <ServerAgentPage />
              </Suspense>
            }
          />

          {/*
            The settings landing (021 §5) — `/projects/:projectId/settings`, one rail row where
            eleven stood. Each card carries one live fact, so the page answers "what is configured
            here?" before a click.

            **No route below it moved**, and that is the constraint the whole section was built
            under: every pasted `/settings/*`, `/access`, `/imports` and `/audit` link still lands
            where it always did (`/access` by redirect since 034). Two sections are not under this
            prefix at all — `Imports` and `Project audit` — and they stay where they are. The
            grouping the landing page expresses is a navigation fact, not a URL one, and renaming
            addresses to match a menu is how bookmarks die.

            Routed for everybody, like everything under it: the landing itself reads nothing that
            costs a permission, and each card is drawn only for a caller who can read the section
            behind it.
          */}
          <Route
            path="/projects/:projectId/settings"
            element={
              <Suspense fallback={<RouteFallback />}>
                <SettingsLandingPage />
              </Suspense>
            }
          />

          {/*
            The project's own vocabulary. Under `/settings/` rather than at a flat path, because
            it is the first of several — statuses and configurations are the same kind of screen and
            have no writer yet — and a flat `/classification` would have to be renamed the day the
            second one lands, breaking every link anyone had saved to the first.
          */}
          <Route
            path="/projects/:projectId/settings/classification"
            element={
              <Suspense fallback={<RouteFallback />}>
                <ClassificationSettingsPage />
              </Suspense>
            }
          />

          {/*
            011 T7's two tracker settings screens. `general` is the project's identity and its issue
            types; `workflow` is story B1's statuses, their kinds and the legal moves between them.

            **Routed for everybody**, like Review beside them and for the same reason: both reads are
            gated on project visibility alone — every screen that renders a status picker needs the
            workflow document — and each page disables its controls for a caller without
            `project:settings`. A route guarded by a permission would be the
            client deciding an authorization question the server already answers, and it would make
            one pasted link behave differently for two people with no explanation shown to either.
          */}
          <Route
            path="/projects/:projectId/settings/general"
            element={
              <Suspense fallback={<RouteFallback />}>
                <GeneralSettingsPage />
              </Suspense>
            }
          />
          <Route
            path="/projects/:projectId/settings/workflow"
            element={
              <Suspense fallback={<RouteFallback />}>
                <WorkflowSettingsPage />
              </Suspense>
            }
          />

          {/*
            012 T9's board settings — `settings-boards.html`. Routed for everybody, like General and
            Workflow above and for their reason: `listBoards` and `getBoardConfig` cost `project:read`,
            which every role holds, and the page renders read-only for a caller without
            `project:settings`. It is also the screen that explains what a board IS — a lens, owning
            no issue — which is the sentence a reader needs most when they cannot change one.
          */}
          <Route
            path="/projects/:projectId/settings/boards"
            element={
              <Suspense fallback={<RouteFallback />}>
                <BoardSettingsPage />
              </Suspense>
            }
          />

          {/*
            015 T5's repositories, at `settings-repositories.html`'s position in that subnav —
            *General · Workflow · Boards · Repositories · Imports*, which is now complete.

            Routed for everybody, like the three above it: the list costs `project:read` and the
            writes cost `project:settings`, so a reader without the key still learns where the code
            is, which is the entire purpose of the page.
          */}
          {/*
            Plan 036 S1. Routed for everybody and gated inside, like Notifications: the subnav hides
            the entry from a caller without `project:settings`, and a pasted link gets the page with
            a sentence naming who can manage stacks.
          */}
          <Route
            path="/projects/:projectId/settings/stacks"
            element={
              <Suspense fallback={<RouteFallback />}>
                <StacksSettingsPage />
              </Suspense>
            }
          />

          <Route
            path="/projects/:projectId/settings/repositories"
            element={
              <Suspense fallback={<RouteFallback />}>
                <RepositoriesSettingsPage />
              </Suspense>
            }
          />

          {/*
            The second screen the comment above predicted. §6g's four review settings — the opt-in
            that decides whether the review panel exists at all, and the three rules that decide what
            approval requires. Under `/settings/` for the same reason, and the path shape is now
            carrying its weight rather than being speculative.
          */}
          <Route
            path="/projects/:projectId/settings/review"
            element={
              <Suspense fallback={<RouteFallback />}>
                <ReviewSettingsPage />
              </Suspense>
            }
          />

          {/*
            The third, and the one the `/settings/` shape was worth having for (§218). Where this
            project sends word that a run finished or a task landed on somebody.

            **Routed for everybody, unlike the data behind it.** Every operation under it costs
            `project:settings`, reads included, so a contributor reaching this URL gets the page
            and a sentence saying who can configure it — not a redirect and not a 404. A route
            guarded by a permission would be the client deciding an authorization question the
            server is already answering, and it would make a pasted link behave differently for two
            people with no explanation shown to either.
          */}
          <Route
            path="/projects/:projectId/settings/notifications"
            element={
              <Suspense fallback={<RouteFallback />}>
                <NotificationSettingsPage />
              </Suspense>
            }
          />

          {/*
            The fourth (004 Phase 1) — which tracker this project links and files into, and who on
            the team has connected to it. Routed for everybody for the reason above: the reads cost
            `project:settings`, and a contributor who pastes this link gets the page and the
            sentence rather than a redirect nobody can explain.

            The credential itself is deliberately NOT here. It is a person's, and it lives at
            `/account/trackers`.
          */}
          <Route
            path="/projects/:projectId/settings/trackers"
            element={
              <Suspense fallback={<RouteFallback />}>
                <TrackerSettingsPage />
              </Suspense>
            }
          />

          {/*
            §6e's reports (§89). Under the project segment, unlike the two boards outside it: a
            report is computed over one project's facts and says so in its own header — "this
            report covers <project> in full and no other project" — so switching projects genuinely
            changes what this screen is about, which is the test the rail's own headings apply.
          */}
          <Route
            path="/projects/:projectId/reports"
            element={
              <Suspense fallback={<RouteFallback />}>
                <ReportsPage />
              </Suspense>
            }
          />

          {/*
            Delivery analytics (020, M9) — the burn-up, cycle time and the flow.

            **A second route beside `reports` rather than a replacement for it**, and the mockup
            disagrees: `reports.html` carries `data-projnav="reports"`, so the render puts delivery
            analytics in the slot the shipped execution-reports screen already occupies. That screen
            is real, has saved definitions pointing at its route, and nothing in plan 009 or the
            scope document asks for it to go — so this is `analytics` and the divergence is recorded
            rather than resolved silently (020 D-l).

            The two are genuinely different questions filed under different headings: `reports` is
            *of* execution results, this is *of* the project's delivery.
          */}
          <Route
            path="/projects/:projectId/analytics"
            element={
              <Suspense fallback={<RouteFallback />}>
                <AnalyticsPage />
              </Suspense>
            }
          />

          {/*
            One report on screen (§90, F2). A route rather than a dialog because a report is a
            document somebody reads and refers back to — and because a job id in the address bar is
            the only durable handle a report has while nothing lists jobs: the cards on the screen
            above live in component state and a reload loses them, where this URL survives one and
            can be sent to a colleague. It resolves through the server's own job-by-id operation, so
            it is not the client-side register §89 refused.
          */}
          <Route
            path="/projects/:projectId/reports/jobs/:jobId"
            element={
              <Suspense fallback={<RouteFallback />}>
                <ReportViewPage />
              </Suspense>
            }
          />

          {/*
            CI ingestion (§119). Under the project segment for the reason Reports is: what a report
            was posted *to* is one project, and switching projects genuinely changes what this
            screen is about.

            Two routes rather than a dialog over the list, because the two ENDPOINTS serve
            different shapes — the list carries no unmatched names at all — so opening a job is a
            fetch and not an expansion, and a job's URL is something a person pastes to whoever
            owns the tests that did not bind.
          */}
          <Route
            path="/projects/:projectId/ingestions"
            element={
              <Suspense fallback={<RouteFallback />}>
                <IngestionsPage />
              </Suspense>
            }
          />
          <Route
            path="/projects/:projectId/ingestions/:jobId"
            element={
              <Suspense fallback={<RouteFallback />}>
                <IngestionJobPage />
              </Suspense>
            }
          />

          {/*
            Generated cases (§138). Under the project segment like every other content screen, and
            the path says `generated-cases` where the API says `ai-proposals`: the URL is read by
            people, and what is waiting there is a case somebody's agent wrote. `ai-proposal` is the
            table's name and belongs in the contract, not in a breadcrumb.

            Two routes rather than a dialog, for the ingestion pair's reason — the two endpoints
            serve different shapes, so opening a proposal is a fetch, and its URL is something a
            reviewer pastes to whoever owns the agent that filed it.
          */}
          <Route
            path="/projects/:projectId/generated-cases"
            element={
              <Suspense fallback={<RouteFallback />}>
                <ProposalsPage />
              </Suspense>
            }
          />
          <Route
            path="/projects/:projectId/generated-cases/:proposalId"
            element={
              <Suspense fallback={<RouteFallback />}>
                <ProposalPage />
              </Suspense>
            }
          />

          <Route
            path="/projects/:projectId/artifacts"
            element={
              <Suspense fallback={<RouteFallback />}>
                <ArtifactsPage />
              </Suspense>
            }
          />
          </Route>

          {/*
            The org chart (§6k) — **beside `/admin/teams`, not beneath it**, and the third route
            outside the project segment for the same reason as the second: it is company-wide and
            does not change when the rail's project switcher does.

            Every affordance on `/admin/teams` is gated on `company:teams`. This screen is gated on
            NOTHING — any member of the company may read the chart, and §84 found there is no key to
            gate it on that would not be a 403 nobody could grant their way out of. A screen every
            member may open, filed under a prefix that reads "administration", teaches the opposite
            of what is true, and the URL is the part of a screen people quote to each other.
            `/teams/:teamId/board` is the existing precedent for exactly this placement.
          */}
          <Route
            path="/org-chart"
            element={
              <Suspense fallback={<RouteFallback />}>
                <OrgChartPage />
              </Suspense>
            }
          />

          {/*
            Staffing and the directory (017 M7) — company-wide, so outside the project segment for
            `/timesheets`' reason: a person's allocation spans every project they are on, and
            scoping either under the switcher would say the opposite of what the screens answer.

            Both cost `staffing:directory`, which is COMPANY scope, and both are **routed for
            everybody** as every readable screen in this app is. A Manager holds neither
            company key and is refused by a sentence that names the screen they can use — a
            project's own Staffing, ~~which arrives in T5~~ which is
            `/projects/:projectId/staffing`, below.

            **`/directory/:userId` is the person page, and it is NOT a member page** (017 D-g).
            `/admin/teams` is a list; there is no `/admin/teams/:userId` and no `MemberPage`, so
            `member.html`'s Profile, Skills and Absence panels land on the directory's own detail
            view — the route `directory.html`'s `Profile` button already pointed at. Its gate is the
            contract's own: `staffing:directory`, **or the caller is that person**, which is why it
            is routed for everybody and refused by the server rather than pre-empted here.
          */}
          <Route element={<ModuleRoute module="staffing" />}>
            <Route
              path="/staffing"
              element={
                <Suspense fallback={<RouteFallback />}>
                  <StaffingPage />
                </Suspense>
              }
            />
            <Route
              path="/directory"
              element={
                <Suspense fallback={<RouteFallback />}>
                  <DirectoryPage />
                </Suspense>
              }
            />
            <Route
              path="/directory/:userId"
              element={
                <Suspense fallback={<RouteFallback />}>
                  <PersonPage />
                </Suspense>
              }
            />
          </Route>

          {/*
            Clients (018 Mc) — company-wide, so outside the project segment: one client has many
            projects, and scoping the list under the project switcher would say the opposite of what
            it answers.

            **Routed for everybody, and refused by a sentence rather than by the router**, as every
            readable screen in this app is. The RAIL entry is the exception to that pattern and is
            gated on `client:read` — `AppShell` carries the reason, which is `ApiTokenService`'s:
            an empty list is a claim about the company told to somebody who may not ask.

            `/clients` stays reachable for a company with **no clients at all**, and that is the
            module's acceptance criterion rather than a convenience. It is the only trace such a
            company ever sees; every other client surface renders nothing (scope D1 rule 3), and
            `clients-empty.html` exists so the first one can still be created.
          */}
          <Route element={<ModuleRoute module="clients" />}>
            <Route
              path="/clients"
              element={
                <Suspense fallback={<RouteFallback />}>
                  <ClientsPage />
                </Suspense>
              }
            />
            <Route
              path="/clients/:clientId"
              element={
                <Suspense fallback={<RouteFallback />}>
                  <ClientPage />
                </Suspense>
              }
            />
          </Route>

          {/*
            Billing (019 M8) — company-wide, so outside the project segment for `/clients`' reason:
            an invoice is the company's and spans projects, and scoping it under the switcher would
            say switching projects changes which invoices you are looking at.

            **Routed for everybody, and refused by a sentence rather than by the router**, as every
            readable screen in this app is. The RAIL entry is the exception and is ABSENT without
            `billing:read` (019 D-o) — `AppShell` carries the argument, which is `ApiTokenService`'s
            and is sharpest here: the read is refused rather than narrowed, so the screen behind the
            entry exists only to say no.

            The route staying open is not in tension with that. A link to an invoice can be pasted
            into a message, and a caller who follows one must land on a sentence naming who holds
            the key rather than on a 404 that says the invoice does not exist — which would be a
            different and false claim about the company.
          */}
          <Route element={<ModuleRoute module="billing" />}>
            <Route
              path="/billing"
              element={
                <Suspense fallback={<RouteFallback />}>
                  <BillingPage />
                </Suspense>
              }
            />
            <Route
              path="/billing/invoices/:invoiceId"
              element={
                <Suspense fallback={<RouteFallback />}>
                  <InvoicePage />
                </Suspense>
              }
            />
          </Route>

          {/* Administration */}
          <Route
            path="/admin/teams"
            element={
              <Suspense fallback={<RouteFallback />}>
                <TeamsPage />
              </Suspense>
            }
          />

          <Route
            path="/admin/modules"
            element={
              <Suspense fallback={<RouteFallback />}>
                <ModulesPage />
              </Suspense>
            }
          />

          {/*
            API tokens (§118). Company-scoped like `/admin/teams` and for the same reason: a token
            belongs to the company that issued it even when its `projectId` pins it to one project,
            so a route under `/projects/:projectId` would make the rail's project switcher appear
            to change a list it cannot change.
          */}
          <Route
            path="/admin/tokens"
            element={
              <Suspense fallback={<RouteFallback />}>
                <ApiTokensPage />
              </Suspense>
            }
          />

          {/*
            Single sign-on (§222). Company-scoped like `/admin/teams` and `/admin/tokens`, and for
            the same reason: a provider belongs to the company, so a project segment would make the
            rail's switcher appear to change a list it cannot change.
          */}
          <Route
            path="/admin/sso"
            element={
              <Suspense fallback={<RouteFallback />}>
                <SsoProvidersPage />
              </Suspense>
            }
          />

          {/*
            Disk use (035). Outside the project segment: the figures are the company's and the
            instance's. Routed for everybody, like the audit trails below; the page refuses.
          */}
          <Route
            path="/admin/storage"
            element={
              <Suspense fallback={<RouteFallback />}>
                <StoragePage />
              </Suspense>
            }
          />

          {/*
            The two audit trails (§242). Routed for everybody, like every other route in this file:
            a caller without the permission gets the page and a sentence saying who to ask, because
            a route guarded by a permission would be the client deciding an authorization question
            the server already answers — and would make a pasted link behave differently for two
            people with no explanation shown to either.

            The project one is under the project segment because what an act was performed *on* is
            one project, and switching projects genuinely changes what the screen is about. The
            company one is beside `/admin/tokens` for that entry's reason: `audit:view` is a
            company-wide key, so a project segment would make the rail's switcher appear to change
            a list it cannot change.
          */}
          <Route element={<ProjectGuard />}>
            <Route
              path="/projects/:projectId/audit"
              element={
                <Suspense fallback={<RouteFallback />}>
                  <AuditLogPage />
                </Suspense>
              }
            />
          </Route>
          <Route
            path="/admin/audit"
            element={
              <Suspense fallback={<RouteFallback />}>
                <AuditLogPage />
              </Suspense>
            }
          />

          <Route path="*" element={<NotFoundPage />} />
        </Route>
      </Route>

      {/* Unmatched public URL: send them to sign in rather than showing a chromeless 404. */}
      <Route
        path="*"
        element={
          <div className="p-8">
            <NotFoundPage />
          </div>
        }
      />
    </Routes>
  );
}
