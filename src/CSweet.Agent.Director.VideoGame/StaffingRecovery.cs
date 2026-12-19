using CSweet.Agent.SDK;
using CSweet.WorkManagement.Contracts;

namespace CSweet.Agent.Director.VideoGame;

public sealed partial class VideoGameDirectorAgent
{
    public override async Task<WorkRecoveryAssessment> AssessWorkRecoveryAsync(ManagerWorkRecoveryContext recovery,
        AgentRuntimeContext context, CancellationToken token)
    {
        // The SDK owns the changed-basis check, retry receipt and final revision-bound requeue.
        // A returned staffing request is work for the requester, never permission to hire.
        var work = recovery.Work;
        if (!recovery.PreviousRetry && work.Status == PersonalTodoStatuses.Blocked &&
            recovery.CurrentOperation is { Eligibility: "Unknown" } operation &&
            operation.ItemId == work.Id && operation.OwnerEmployeeId == work.OwnerOrganizationUserId &&
            (operation.FailedCapability == PersonalTodoCapabilities.Defer ||
                operation is { FailureCode: "unknown", FailedCapability: null, FailureEventId: not null,
                    OwnerInstallationId: not null } && recovery.PreviousReason is not null &&
                operation.BoardId == work.WorkContext?.BoardId && work.WorkContext?.WorkItemId is null) &&
            work.WorkContext is { WorkstreamId: Guid project, TeamId: Guid team, BoardId: Guid board,
                DecisionId: null, CoordinationSessionId: null } &&
            recovery.ProjectBoard?.Board is { IsArchived: false } current && current.Id == board &&
            current.WorkstreamId == project && current.TeamId == team && current.ManagerOrganizationUserId == work.OwnerOrganizationUserId &&
            Guid.TryParse(context.Identity?.EmployeeId, out var manager))
        {
            var history = await context.Platform.ReadResourceChangesAsync(new ResourceChangeReadRequest(), token);
            var latest = StaffingReviews.Latest(history.Requests, work.OwnerOrganizationUserId, manager, team, project);
            if (latest is { Status: "RevisionRequested" } && latest.Evidence.Any(e => e.Kind == "scope-capability-gap") &&
                work.BlockReason?.Contains(latest.Id.ToString("D"), StringComparison.OrdinalIgnoreCase) == true &&
                (operation.FailedCapability == PersonalTodoCapabilities.Defer ||
                    await HasOutstandingQualityRevisionAsync(latest, recovery.ProjectBoard, context, token)))
                return new("Retry", "My staffing review still requests a revision from the current board manager. Reassess the original work against current assignments and return the corrected package for review. No hiring, grant or scope change is authorized.");
        }
        return await base.AssessWorkRecoveryAsync(recovery, context, token);
    }

    // Legacy business-level stops did not carry a capability code. The historical request ID
    // alone cannot justify a retry. Require an outstanding delegation on the current draft.
    private static async Task<bool> HasOutstandingQualityRevisionAsync(ResourceChangeRequestResponse returned,
        WorkBoardDetail board, AgentRuntimeContext context, CancellationToken token)
    {
        if (returned.Deltas is not [{ ChangeKind: "Add", Role: { RoleKey: "game-quality-assurance", Headcount: 1 } }] ||
            string.IsNullOrWhiteSpace(returned.DecisionComment)) return false;
        var sprints = await context.Platform.Work.ListSprintsAsync(board.Board.Id, token);
        if (sprints.Any(s => s.Status is "Active" or "Paused" or "AwaitingAcceptance")) return false;
        var draft = sprints.Where(s => s.Status == "Planned").OrderBy(s => s.Sequence).ThenBy(s => s.Id).FirstOrDefault();
        return draft is { CapacityPoints: null or 0 } && board.Items.Any(t =>
            t.SprintId == draft.Id && t.ExecutionMode == WorkItemExecutionModes.Executable &&
            t.Status is not ("Done" or "Completed" or "Cancelled") &&
            t.Planning?.DelegationRecommendations.Any(d => d.StageKey == "quality" &&
                d.RequiredRoleKey == "game-quality-assurance") == true &&
            !t.StageAssignments.Any(a => a.StageKey == "quality" && a.AgentInstallationId.HasValue));
    }

    internal static async Task EnsureStaffingReplacementAsync(GameDirectorOperatingState state,
        ResourceChangeRequestResponse resource, IReadOnlyList<ResourceChangeRole> missingRoles,
        AgentRuntimeContext context, CancellationToken token)
    {
        if (resource.TeamId is not { } teamId || state.StaffingRequestId != resource.Id || state.AcceptedVision is null) return;
        // Initial hires remain owned by the approved plan. Prior staffed state is evidence to
        // request replacement; the platform still verifies actual fulfilled capacity and authority.
        var lostRoles = missingRoles.Where(role => WasPreviouslyStaffed(state, teamId, role.RoleKey)).ToArray();
        if (lostRoles.Length == 0) return;
        var lostKey = string.Join('|', lostRoles.Select(x => x.RoleKey).Order(StringComparer.Ordinal));
        var fingerprint = Digest($"{resource.Id:N}:{teamId:N}:{lostKey}");
        var existing = await context.Platform.ReadStaffingReplenishmentsAsync(
            new StaffingReplenishmentReadRequest(SourceResourceChangeRequestId: resource.Id), token);
        if (existing.Requests.Any(x => string.Equals(x.DecisionFingerprint, fingerprint, StringComparison.OrdinalIgnoreCase) &&
            x.Status is StaffingReplenishmentStatuses.Pending or StaffingReplenishmentStatuses.Approved)) return;
        _ = await context.Platform.ProposeStaffingReplenishmentAsync(new StaffingReplenishmentProposalRequest(
            resource.Id, teamId, state.AcceptedVision.ConversationId,
            lostRoles.Select(role => new StaffingReplenishmentGap(role.RoleKey, role.Title, 1, 0, 1,
                ["The previously staffed project role has no distinct active eligible installation on this team."])).ToArray(),
            "Producer-led planning is waiting for its approved Producer installation. Missing delivery specialists block only their dependent work.",
            ["No required specialist may absorb another required role; the Video Game Director remains a supervisor rather than a delivery-team member."],
            fingerprint, $"video-game-studio-replenishment:{fingerprint}"), token);
    }
}
