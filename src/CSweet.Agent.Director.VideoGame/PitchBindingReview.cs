using System.Text.Json;
using CSweet.Agent.SDK;
using CSweet.WorkManagement.Contracts;
using CrosswiredStudios.VideoGame.ProductionReview;

namespace CSweet.Agent.Director.VideoGame;

public sealed partial class VideoGameDirectorAgent
{
    private sealed record PitchApprovalReceipt(Guid Id, Guid ArtifactRevisionId, Guid DecidedByOrganizationUserId,
        Guid? DecidedByAgentInstallationId, DateTimeOffset DecidedAt, string EmployeeType, string PermissionLevel,
        bool IsActive, string? CurrentRole);
    private sealed record PitchApprovalDocument(Guid Id, Guid? WorkstreamId, string DocumentType, Guid? AcceptedRevisionId,
        ArtifactRevision[] Revisions, PitchApprovalReceipt[]? AcceptedDecisions);

    // A planning answer cannot itself resolve a reserved document decision.
    // Use the current board, current returned attempt and accepted sources for the owner's question.
    private static async Task<DecisionRequest?> PitchBindingQuestionAsync(DecisionRecord request,
        WorkBoardDetail board, GameDirectorOperatingState state, AgentRuntimeContext context, CancellationToken token)
    {
        if (request.TypeData is not { ValueKind: JsonValueKind.Object } data ||
            !data.TryGetProperty("facts", out var facts) || facts.ValueKind != JsonValueKind.Object ||
            !facts.TryGetProperty("latestOutcome", out var latest) || latest.ValueKind != JsonValueKind.Object ||
            !latest.TryGetProperty("output", out var output) || output.ValueKind != JsonValueKind.Object ||
            TryGetMetadataString(output, "kind") != "video-game.pitch-approval-mismatch.v1") return null;

        if (state.AcceptedVision is not { } vision || state.ProducerEmployeeId != request.RequestedByOrganizationUserId ||
            board.Board.ManagerOrganizationUserId != request.RequestedByOrganizationUserId ||
            !TryGetMetadataGuid(facts, "boardId", out var ownerBoard) || ownerBoard != board.Board.Id ||
            !TryGetMetadataGuid(facts, "workItemId", out var id) || !TryGetMetadataGuid(facts, "stageId", out var stageId) ||
            !TryGetMetadataGuid(latest, "attemptId", out var attempt) ||
            board.Items.SingleOrDefault(t => t.Id == id) is not { SprintId: Guid sprint, Planning: { } plan } ticket ||
            plan.ArtifactPackageDigest?.Members.Where(m => m.TypeKey == ProductionSources.DocumentType).ToArray() is not [var member] ||
            !output.TryGetProperty("source", out var source) ||
            source.Deserialize<ArtifactPackageMemberDigest>(JsonSerializerOptions.Web) != member) return null;

        var execution = await context.Platform.Work.ReadOrchestrationAsync(new(ownerBoard, SprintId: sprint), token);
        var item = execution?.Items.SingleOrDefault(i => i.WorkItemId == id);
        if (execution?.Status != "Active" || item?.Status != "Blocked" ||
            item.Stages.SingleOrDefault(s => s.Id == stageId && s.Traversal == item.Traversal && s.StageKey == item.CurrentStageKey)
                is not { Status: "Blocked", LatestOutcome: { Disposition: WorkExecutionDispositions.Blocked } stopped } stage ||
            stage.OrganizationUserId != request.RequestedByOrganizationUserId || stopped.AttemptId != attempt ||
            !JsonElement.DeepEquals(stopped.Output, output) ||
            stopped.Diagnostics?.Contains(WorkExecutionDiagnostics.DecisionRequired) != true) return null;

        var document = await context.Platform.Artifacts.GetAsync(member.ArtifactId, token);
        if (document.WorkstreamId != request.WorkstreamId || document.TeamId != state.TeamId ||
            document.DocumentType != member.TypeKey || document.AcceptedRevisionId != member.AcceptedRevisionId ||
            document.Revisions.SingleOrDefault(r => r.Id == member.AcceptedRevisionId && r.Status == "Accepted" &&
                r.ContentSha256 == member.Sha256) is not { } revision ||
            ProductionSources.Parse(revision.Content) is not { Version: 1, Pitch: { } pitch } pair ||
            pair.TeamId != state.TeamId || pair.WorkstreamId != request.WorkstreamId ||
            pitch.DocumentId != vision.ArtifactId || pitch.RevisionId != vision.ArtifactRevisionId ||
            pitch.Sha256 != vision.ArtifactRevisionHash || pitch.DocumentId == member.ArtifactId) return null;

        var original = new ArtifactPackageMemberDigest(pitch.DocumentId, pitch.RevisionId, pitch.DocumentType, pitch.Sha256);
        // A reviewer can verify the embedded text and the decision without browsing the original file.
        // Carry the authorized receipt in the owner's question, independently of the author's report.
        var approved = await context.Platform.InvokeAsync<object, PitchApprovalDocument>(PlatformCapabilities.ArtifactRead,
            new { artifactId = original.ArtifactId, includeArchived = false, includeAcceptedDecisions = true }, token);
        if (approved.Id != original.ArtifactId || approved.WorkstreamId != request.WorkstreamId ||
            approved.DocumentType != original.TypeKey || approved.AcceptedRevisionId != original.AcceptedRevisionId ||
            approved.AcceptedDecisions is not [{ EmployeeType: "Human", PermissionLevel: "Owner", IsActive: true,
                CurrentRole: "CEO", DecidedByAgentInstallationId: null } approval] ||
            approval.Id == Guid.Empty || approval.DecidedAt == default || approval.DecidedByOrganizationUserId == Guid.Empty ||
            approval.ArtifactRevisionId != original.AcceptedRevisionId ||
            !approved.Revisions.Any(r => r.Id == original.AcceptedRevisionId && r.Status == "Accepted" &&
                r.Content == pitch.Content && r.ContentSha256 == original.Sha256)) return null;
        var question = $"{ticket.Identifier} cites source bundle {member.ArtifactId:D}, revision {member.AcceptedRevisionId:D}, " +
            $"SHA-256 {member.Sha256}. Its pitch matches the original approved pitch {pitch.DocumentId:D}, " +
            $"revision {pitch.RevisionId:D}, SHA-256 {pitch.Sha256}. Should the team use that existing approval " +
            "for the unchanged pitch separately from planning approval? Hiring and production remain on hold for independent verification.";
        return new(request.WorkstreamId, request.TypeKey, question, "material-strategy-change",
            [new("hold", "Keep the gate open", "Withhold approval and keep hiring and production blocked."),
             new("use-original-pitch", "Use the original approval for the unchanged pitch",
                $"I confirm my existing CEO approval of the unchanged pitch applies to source {member.ArtifactId:D}, revision {member.AcceptedRevisionId:D}, SHA-256 {member.Sha256}. This is separate from planning approval.")
                { Impact = "Correct the duplicate requirement. QA must verify both revisions. No new spending or release authority is granted." },
             new("provide-direction", "Return a correction", "Clarify the required source without recording approval.")],
            "hold", [.. request.Evidence, new("artifact", member.ArtifactId, revision.Id, member.Sha256, member.TypeKey, "Accepted"),
                new("artifact", pitch.DocumentId, pitch.RevisionId, pitch.Sha256, pitch.DocumentType, "Accepted")],
            request.DueAt, "Hiring and production remain blocked until a matching CEO record is verified.",
            request.Id, $"pitch-binding-review:{request.Id:N}:{attempt:N}",
            JsonSerializer.SerializeToElement(new { kind = "video-game.pitch-binding-review.v1", boardId = ownerBoard,
                workItemId = id, stageId, attemptId = attempt, source = member, original, approval }, JsonSerializerOptions.Web));
    }
}
