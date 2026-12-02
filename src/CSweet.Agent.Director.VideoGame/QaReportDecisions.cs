using System.Text.Json;
using CSweet.Agent.SDK;
using CSweet.WorkManagement.Contracts;

namespace CSweet.Agent.Director.VideoGame;

public sealed partial class VideoGameDirectorAgent
{
    private static async Task<bool> HandleQaReportDecisionAsync(DecisionRecord decision, WorkBoardDetail board,
        AgentRuntimeContext context, CancellationToken token)
    {
        if (!decision.Options.Any(x => x.Id == "provide-direction") ||
            decision.TypeData is not { ValueKind: JsonValueKind.Object } data ||
            TryGetMetadataString(data, "contract") != RequirementDecisions.Contract ||
            !data.TryGetProperty("facts", out var facts) || facts.ValueKind != JsonValueKind.Object ||
            !TryReadQaReportReference(facts, board.Board.Id, out var itemId, out var stageId)) return false;

        var item = board.Items.SingleOrDefault(x => x.Id == itemId);
        if (item?.SprintId is not Guid sprint) return false;
        var run = await context.Platform.Work.ReadOrchestrationAsync(new(board.Board.Id, sprint), token);
        if (run?.BoardId != board.Board.Id || run.SprintId != sprint) return false;
        var execution = run.Items.SingleOrDefault(x => x.WorkItemId == itemId);
        if (execution is null || !execution.Stages.Any(x => x.Id == stageId && x.StageKey == "quality")) return false;

        string direction;
        if (VerifiedPlanningEvidence(item, execution) is { } passed)
            direction = $"Independent QA passed {item.Identifier} on integrated commit {passed.CommitSha}. " +
                $"All {passed.Validations.Count} recorded validations passed. Close the earlier report-processing follow-up and continue the approved plan.";
        else
        {
            var stage = execution.Stages.SingleOrDefault(x => x.Id == stageId && x.Traversal == execution.Traversal);
            if (execution.CurrentStageKey != "quality" || stage is null) return false;
            // A wake can arrive before the retried stage has written its verdict.
            if (stage.Status is "Running" or "Ready" or "Queued") return true;
            if (stage.Status != "Blocked" ||
                !(IsReportError(stage.LatestOutcome?.Output) || stage.LatestOutcome is null &&
                    stage.LastOutcomeCode == "blocked" && MissingQaVerdict(stage.LastSummary))) return false;
            direction = stage.AttemptCount == 1 && stage.AssignmentRevision > 0 &&
                (stage.MaximumAttempts == 0 || stage.AttemptCount < stage.MaximumAttempts)
                ? $"Producer: retry the existing QA stage once on {item.Identifier} using the same integrated candidate. " +
                  "Have QA check the retained browser evidence and record its verdict. If report processing fails again, escalate the validator error with the failed assertions."
                : $"Producer: investigate the recurring or unavailable QA retry on {item.Identifier}. " +
                  "Attach the report-processing error and browser assertion receipts and route the validator issue for repair.";
        }
        await context.Platform.DecideDecisionAsync(new(decision.Id, decision.Revision, "provide-direction", direction,
            $"creative-planning-direction:{decision.Id:N}:{decision.Revision}"), token);
        return true;
    }

    private static bool IsReportError(JsonElement? output) => output is { ValueKind: JsonValueKind.Object } value &&
        !string.IsNullOrWhiteSpace(TryGetMetadataString(value, "qaProcessingError"));

    private static bool MissingQaVerdict(string? summary) =>
        summary?.Contains("No QA verdict was accepted.", StringComparison.Ordinal) == true;

    private static bool TryReadQaReportReference(JsonElement facts, Guid boardId, out Guid itemId, out Guid stageId)
    {
        itemId = stageId = Guid.Empty;
        // The Producer sends either a stopped-stage outcome or a bounded set of planning observations.
        if (TryGetMetadataGuid(facts, "boardId", out var board))
            return board == boardId && TryGetMetadataGuid(facts, "workItemId", out itemId) &&
                TryGetMetadataGuid(facts, "stageId", out stageId) &&
                facts.TryGetProperty("latestOutcome", out var outcome) && outcome.ValueKind == JsonValueKind.Object &&
                outcome.TryGetProperty("output", out var output) && IsReportError(output);

        if (!facts.TryGetProperty("observations", out var observations) || observations.ValueKind != JsonValueKind.Array ||
            observations.GetArrayLength() != 1 || !facts.TryGetProperty("items", out var items) ||
            items.ValueKind != JsonValueKind.Array || items.GetArrayLength() != 1) return false;
        var observation = observations[0];
        return TryGetMetadataGuid(observation, "WorkItemId", out itemId) && TryGetMetadataGuid(items[0], "Id", out var affected) &&
            itemId == affected && TryGetMetadataGuid(observation, "Id", out stageId) &&
            TryGetMetadataString(observation, "LastOutcomeCode") == "blocked" &&
            MissingQaVerdict(TryGetMetadataString(observation, "LastSummary"));
    }
}
