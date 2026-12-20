using System.Text.Json;
using CSweet.Agent.SDK;
using CSweet.WorkManagement.Contracts;
using CrosswiredStudios.VideoGame.PitchCollaboration;
using CrosswiredStudios.VideoGame.ProductionReview;

namespace CSweet.Agent.Director.VideoGame;

public sealed partial class VideoGameDirectorAgent
{
    internal const string CreativeReviewRequestType = "video-game.creative-review.request.v1";
    internal const string CreativeReviewResultType = "video-game.creative-review.result.v1";
    internal const string InvalidCreativeReview = "Creative review did not return actionable, consistent findings.";
    internal const string InvalidCreativeReviewReasonPrefix = InvalidCreativeReview + " Reason: ";

    private const string ReviewFailureType = "video-game.creative-review.failure.v1";
    private const string ReviewReplyInstructions =
        "Use version 1.0, final page 1 keyed by the document sha256. Return video-game.creative-review.result.v1 " +
        "with the unchanged request and a review containing disposition, summary, findings[], requiredChanges[] and " +
        "requiresDirector. For accepted use no changes and false. For changes-required give concrete changes and " +
        "include findings when Director input is required. For escalate provide findings and set requiresDirector true. " +
        "The checklist extension is optional. For a correctable local draft failure only, return Blocked with " +
        "video-game.creative-review.failure.v1 carrying the unchanged request and code draft-correction-required:v1.";
    private sealed record ReviewFailure(CreativeReviewRequest Request, string Code);

    internal static bool IsReviewDraftFailure(AgentCoordinationTurn? turn, CreativeReviewRequest? input)
    {
        if (turn is not { Disposition: "Blocked" }) return false;
        if (turn.Artifact is null) return IsInvalidCreativeReview(turn.Content);
        if (input is null || turn.Artifact is not { Type: ReviewFailureType, SchemaVersion: "1.0",
                PageOrdinal: 1, IsFinalPage: true, Payload.ValueKind: JsonValueKind.Object } artifact ||
            artifact.Key != input.Sha256) return false;
        try
        {
            var failure = artifact.Payload.Deserialize<ReviewFailure>(ProjectApprovalJson);
            return failure?.Code == WorkExecutionDiagnostics.DraftCorrectionRequired && failure.Request == input;
        }
        catch (JsonException) { return false; }
    }

    // Retained sessions predating the typed failure artifact.
    internal static bool IsInvalidCreativeReview(string? content) => content == InvalidCreativeReview ||
        content?.StartsWith(InvalidCreativeReviewReasonPrefix, StringComparison.Ordinal) == true;

    internal static string? InvalidCreativeReviewReason(string? content) =>
        content?.StartsWith(InvalidCreativeReviewReasonPrefix, StringComparison.Ordinal) == true
            ? content[InvalidCreativeReviewReasonPrefix.Length..].Trim() : null;
    private const string CreativeReviewIndexKey = "director-creative-review-parents";
    internal sealed record CreativeReviewRequest(Guid WorkstreamId, Guid TeamId, Guid PitchArtifactId, Guid PitchRevisionId,
        string PitchSha256, Guid DocumentId, Guid RevisionId, string Sha256, string Purpose, Guid? ParentSessionId = null)
    {
        public CollaborationDocumentReference? SourceEvidence { get; init; }
    }
    internal sealed record CreativeReviewResult(string Disposition, string Summary, IReadOnlyList<string> Findings,
        IReadOnlyList<string> RequiredChanges, bool RequiresDirector)
    {
        public string? ChecklistVersion { get; init; }
        public IReadOnlyList<CreativeCheck> Checklist { get; init; } = [];
        public IReadOnlyList<CreativeIssue> Issues { get; init; } = [];
    }
    private sealed record CreativeReviewReceipt(CreativeReviewRequest Request, CreativeReviewResult Review);
    private sealed record CreativeReviewIndex(IReadOnlyList<Guid> Parents);
    private static string ReviewKey(CreativeReviewRequest input) => $"director-creative-review:{input.WorkstreamId:N}:{input.RevisionId:N}:{input.PitchRevisionId:N}";

    private async Task<CreativeReviewResult?> EnsureCreativeReviewAsync(GameDirectorOperatingState state,
        ArtifactDocument document, ArtifactRevision revision, Guid? parentSession,
        AgentRuntimeContext context, CancellationToken token, CollaborationDocumentReference? sources = null)
    {
        if (state.CreativeDirectorEmployeeId is not { } creative || state.AcceptedVision is not { } pitch ||
            state.WorkstreamId is not { } project || state.TeamId is not { } team)
            throw new InvalidOperationException("Creative acceptance requires the assigned Creative Director and approved project pitch.");
        var input = new CreativeReviewRequest(project, team, pitch.ArtifactId, pitch.ArtifactRevisionId,
            pitch.ArtifactRevisionHash, document.Id, revision.Id, revision.ContentSha256,
            "Review creative consistency and player experience within the approved pitch.", parentSession) { SourceEvidence = sources };
        var key = ReviewKey(input);
        var receipt = await context.Platform.ReadOperatingStateAsync<CreativeReviewReceipt>(key, token);
        if (receipt is not null) return receipt.Payload.Review;
        if (parentSession is { } parent)
        {
            var index = await context.Platform.ReadOperatingStateAsync<CreativeReviewIndex>(CreativeReviewIndexKey, token);
            if (index?.Payload.Parents.Contains(parent) != true)
                await context.Platform.WriteOperatingStateAsync(new(CreativeReviewIndexKey, "director.creative-review-index.v1", 1,
                    "Active", new Dictionary<string, string>(), [], key, [], parent,
                    JsonSerializer.SerializeToElement(new CreativeReviewIndex((index?.Payload.Parents ?? []).Append(parent).TakeLast(100).ToArray())),
                    index?.Revision, $"creative-review-parent:{parent:N}:{revision.Id:N}:{pitch.ArtifactRevisionId:N}"), token);
        }
        var reviewSession = await context.Platform.Communication.StartCoordinationAsync(new(creative,
            "Creative review of exact project evidence", input.Purpose, ["An evidence-backed creative disposition"],
            "Return creative findings only. Do not approve budget, delivery, technical correctness, QA or launch. " + ReviewReplyInstructions,
            pitch.ConversationId, pitch.ChatTurnId, pitch.MessageId, key + ":session",
            CollaborationActions.WithDocuments(new(CreativeReviewRequestType, "1.0", input.Sha256, 1, true,
                JsonSerializer.SerializeToElement(input, ProjectApprovalJson)),
                sources is null ? [new(pitch.ArtifactId, pitch.ArtifactRevisionId, pitch.ArtifactRevisionHash), new(document.Id, revision.Id, revision.ContentSha256)]
                    : [new(pitch.ArtifactId, pitch.ArtifactRevisionId, pitch.ArtifactRevisionHash), new(document.Id, revision.Id, revision.ContentSha256), sources]))
            { WorkContext = ProjectWorkContext(state, context, document.Id) }, token);
        await QueueHandoffCardAsync(state, reviewSession, pitch,
            "Get the Creative Director's creative review",
            "Tracks the Creative Director's review of the exact project evidence against the approved pitch.",
            context, token);
        return null;
    }

    private async Task<AgentCoordinationTurnResult> ReceiveCreativeReviewAsync(AgentCoordinationTurnRequest request,
        AgentRuntimeContext context, CancellationToken token)
    {
        var state = (await ReadStateForCoordinationAsync(request, context, token)).State;
        var initial = request.Transcript.FirstOrDefault(x => x.SpeakerOrganizationUserId == request.Self.OrganizationUserId &&
            x.Artifact?.Type == CreativeReviewRequestType)?.Artifact?.Payload.Deserialize<CreativeReviewRequest>(ProjectApprovalJson);
        var target = request.Transcript.LastOrDefault(x => x.SpeakerOrganizationUserId == state.CreativeDirectorEmployeeId);
        if (initial is not null && request.Counterpart.OrganizationUserId == state.CreativeDirectorEmployeeId &&
            initial.WorkstreamId == state.WorkstreamId && initial.TeamId == state.TeamId &&
            initial.PitchSha256 == state.AcceptedVision?.ArtifactRevisionHash &&
            target is not null && IsReviewDraftFailure(target, initial))
        {
            var (latest, decisionCount) = await ReadCreativeReviewDecisionAsync(initial.WorkstreamId, request.SessionId, context, token);
            if (CreativeReviewHold(latest) is { } hold) return AgentCoordinationTurnResult.Blocked(hold);
            var failures = CreativeReviewFailuresSince(request.Transcript, request.Counterpart.OrganizationUserId, CreativeReviewRoundStart(latest), initial);
            var reason = InvalidCreativeReviewReason(target.Content) is { Length: > 0 } problem ? $" It was rejected because {problem}." : "";
            if (!request.IsFinalization && failures < CreativeReviewAttempts)
                return AgentCoordinationTurnResult.Continue(
                    $"Naomi, retry the exact creative review after the response-contract failure (attempt {failures + 1}/3).{reason} Return substantive findings and a consistent disposition; unresolved Director questions may accompany changes-required. Do not approve incomplete evidence. " + ReviewReplyInstructions,
                    request.Transcript.First(x => x.Artifact?.Type == CreativeReviewRequestType).Artifact is { } original
                        ? new(CreativeReviewRequestType, "1.0", initial.Sha256, 1, true, original.Payload) : null);
            if (request.IsFinalization)
                return AgentCoordinationTurnResult.Blocked("Naomi's creative review response is incomplete; the exact evidence is retained for bounded recovery. " + target.Content);
            // The round is used up: the owner chooses whether to retry, revise the brief or keep it paused.
            return await RaiseCreativeReviewDecisionAsync(request, initial, InvalidCreativeReviewReason(target.Content), decisionCount, context, token);
        }
        // A later blocker or unknown response must never expose an older passing receipt.
        var artifact = target is { Disposition: not "Blocked", Artifact.Type: CreativeReviewResultType } ? target.Artifact : null;
        var receipt = artifact?.Payload.Deserialize<CreativeReviewReceipt>(ProjectApprovalJson);
        if (initial is null || receipt is null || initial != receipt.Request || request.Counterpart.OrganizationUserId != state.CreativeDirectorEmployeeId ||
            initial.WorkstreamId != state.WorkstreamId || initial.TeamId != state.TeamId || artifact!.Key != initial.Sha256 ||
            initial.PitchSha256 != state.AcceptedVision?.ArtifactRevisionHash || !ValidCreativeReview(receipt.Review))
            return AgentCoordinationTurnResult.Blocked("Creative review must match the assigned reviewer, exact evidence and current approved pitch.");
        var document = await context.Platform.Artifacts.GetAsync(initial.DocumentId, token);
        if (document.WorkstreamId != initial.WorkstreamId || document.TeamId != initial.TeamId ||
            !document.Revisions.Any(x => x.Id == initial.RevisionId && x.ContentSha256 == initial.Sha256))
            return AgentCoordinationTurnResult.Blocked("The creative review evidence is unavailable or outside the project.");
        await PitchProtocol.CachedAsync(ReviewKey(initial), context, () => Task.FromResult(receipt), token);
        if (initial.ParentSessionId is { } parent) await ResumeCreativeParentAsync(parent, initial, context, token);
        await QueueProducerDocumentationAsync(state, context, token);
        return AgentCoordinationTurnResult.Completed("Naomi's creative findings are recorded; business approval and delivery remain with their accountable owners.");
    }

    internal static bool ValidCreativeReview(CreativeReviewResult review) =>
        !string.IsNullOrWhiteSpace(review.Summary) && review.Findings is not null && review.RequiredChanges is not null &&
        (review.ChecklistVersion is null || review.ChecklistVersion == CreativeChecklist.Version &&
            CreativeChecklist.Valid(review.Checklist, review.Issues) && CreativeChecklist.MatchesDisposition(review.Disposition, review.RequiresDirector, review.RequiredChanges, review.Issues)) &&
        (review.Disposition == "accepted" ? !review.RequiresDirector && review.RequiredChanges.Count == 0 :
         review.Disposition == "changes-required" ? review.RequiredChanges.Count > 0 && (!review.RequiresDirector || review.Findings.Count > 0) :
         review.Disposition == "escalate" && review.RequiresDirector && review.Findings.Count > 0);

    private static async Task ResumeCreativeParentAsync(Guid parent, CreativeReviewRequest evidence, AgentRuntimeContext context, CancellationToken token)
    {
        var session = await context.Platform.Communication.ReadCoordinationAsync(parent, token);
        if (CanResumeCreativeParent(session, evidence))
            await context.Platform.Communication.ResumeCoordinationAsync(parent, session.Revision,
                "Exact creative review evidence is available.", $"creative-review-resume:{parent:N}:{session.Revision}", token);
    }

    internal static bool CanResumeCreativeParent(AgentCoordinationSession parent, CreativeReviewRequest evidence)
    {
        if (parent.Id != evidence.ParentSessionId || parent.WorkContext?.WorkstreamId != evidence.WorkstreamId ||
            parent.WorkContext.TeamId != evidence.TeamId || parent.Status != "Blocked" ||
            parent.Turns.LastOrDefault()?.Content.StartsWith("Awaiting Naomi's creative review", StringComparison.Ordinal) != true) return false;
        var current = parent.Turns.LastOrDefault(x => x.SpeakerOrganizationUserId == parent.Target.OrganizationUserId &&
            x.Artifact?.Type == PitchProtocol.ReviewType)?.Artifact?.Payload.Deserialize<PitchReview>(PitchProtocol.Json);
        return current is not null && current.DocumentId == evidence.DocumentId && current.RevisionId == evidence.RevisionId &&
            current.RevisionSha256 == evidence.Sha256;
    }

    internal static async Task RecoverIncompleteCreativeReviewAsync(Guid sessionId, AgentRuntimeContext context, CancellationToken token)
    {
        // Discovery is a wake hint. Re-read authoritative state and recheck exact ownership before resuming.
        var session = await context.Platform.Communication.ReadCoordinationAsync(sessionId, token);
        if (session.Status != "Blocked" || session.Initiator.OrganizationUserId.ToString("D") != context.Identity?.EmployeeId) return;
        var last = session.Turns.LastOrDefault(x => x.SpeakerOrganizationUserId == session.Target.OrganizationUserId);
        var input = session.Turns.FirstOrDefault(x => x.SpeakerOrganizationUserId == session.Initiator.OrganizationUserId &&
            x.Artifact?.Type == CreativeReviewRequestType)?.Artifact?.Payload.Deserialize<CreativeReviewRequest>(ProjectApprovalJson);
        if (input is null || !IsReviewDraftFailure(last, input) || input.WorkstreamId != session.WorkContext?.WorkstreamId || input.TeamId != session.WorkContext?.TeamId) return;
        // While the owner's choice is pending or says not to retry, nothing resumes. A used-up round with no pending
        // choice (for example one blocked before owner decisions existed) resumes once so my turn raises that choice.
        var (latest, _) = await ReadCreativeReviewDecisionAsync(input.WorkstreamId, session.Id, context, token);
        if (CreativeReviewHold(latest) is not null) return;
        var exhausted = CreativeReviewFailuresSince(session.Turns, session.Target.OrganizationUserId, CreativeReviewRoundStart(latest), input) >= CreativeReviewAttempts;
        var current = await ReadStateByKeyAsync(ProjectStateKey(input.WorkstreamId, null), context, token);
        if (current.State.CreativeDirectorEmployeeId != session.Target.OrganizationUserId ||
            current.State.HandoffSessionId != input.ParentSessionId || current.State.AcceptedVision is not { } pitch ||
            pitch.ArtifactId != input.PitchArtifactId || pitch.ArtifactRevisionId != input.PitchRevisionId || pitch.ArtifactRevisionHash != input.PitchSha256) return;
        await context.Platform.Communication.ResumeCoordinationAsync(session.Id, session.Revision,
            exhausted ? "Ask the owner how to continue the creative review after its attempts were used up."
                : "Recover the incomplete creative response for the same approved pitch and exact brief revision.",
            $"creative-response-recovery:{session.Id:N}:{session.Revision}", token);
    }

    private static async Task RecoverCreativeReviewParentsAsync(AgentRuntimeContext context, CancellationToken token)
    {
        var index = await context.Platform.ReadOperatingStateAsync<CreativeReviewIndex>(CreativeReviewIndexKey, token);
        if (index is null) return;
        // Bounded reconnect discovery repairs a completion racing its parent's blocked transition.
        var sessions = await context.Platform.Communication.ListCoordinationAsync(token: token);
        foreach (var child in sessions.Sessions.Where(x => x.Status is "Completed" or "Blocked"))
        {
            var input = child.Turns.FirstOrDefault(x => x.Artifact?.Type == CreativeReviewRequestType)?.Artifact?.Payload.Deserialize<CreativeReviewRequest>(ProjectApprovalJson);
            if (input?.ParentSessionId is not { } parent || !index.Payload.Parents.Contains(parent)) continue;
            if (child.Status == "Blocked")
                await RecoverIncompleteCreativeReviewAsync(child.Id, context, token);
            else if (await context.Platform.ReadOperatingStateAsync<CreativeReviewReceipt>(ReviewKey(input), token) is not null)
                await ResumeCreativeParentAsync(parent, input, context, token);
        }
    }
}
