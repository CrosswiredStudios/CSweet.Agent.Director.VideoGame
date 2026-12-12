using System.Text.RegularExpressions;
using CSweet.Agent.SDK;
using CSweet.WorkManagement.Contracts;

namespace CSweet.Agent.Director.VideoGame;

public sealed partial class VideoGameDirectorAgent
{
    private const string DeliveryFollowup = "director-delivery-followup:";

    private async Task<PersonalTodoResult> VerifyDeliveryAsync(PersonalTodoItem card, AgentRuntimeContext context, CancellationToken ct)
    {
        if (card.WorkContext is not { BoardId: Guid board, WorkItemId: Guid itemId, WorkstreamId: Guid project, TeamId: Guid team } ||
            card.SourceConversationId is not Guid chat || card.SourceMessageId is not Guid message ||
            card.CorrelationId != DeliveryFollowup + message.ToString("N"))
            return PersonalTodoResult.Blocked("Reconcile the source conversation and project for this delivery report.");
        var state = (await ReadStateForTodoAsync(card, context, ct)).State;
        var detail = await context.Platform.Work.ReadBoardAsync(board, ct);
        var item = detail.Items.SingleOrDefault(i => i.Id == itemId);
        if (state.AcceptedVision is null || state.WorkstreamId != project || state.TeamId != team ||
            state.ProducerEmployeeId is not Guid producer || detail.Board.ManagerOrganizationUserId != producer ||
            detail.Board.Id != board || detail.Board.IsArchived || detail.Board.TeamId != team || detail.Board.WorkstreamId != project ||
            item is null)
            return PersonalTodoResult.Blocked("The ticket or accountable Producer changed. Reconcile the current project assignment.");
        if (item.Status is "Completed" or "Done" or "Cancelled")
            return PersonalTodoResult.Completed($"Verified {item.Identifier} is {item.Status} on the current board.");
        if (item.SprintId is not Guid sprint)
            return PersonalTodoResult.Blocked($"Producer must reconcile the sprint assignment for {item.Identifier}.");
        var run = await context.Platform.Work.ReadOrchestrationAsync(new(board, SprintId: sprint), ct);
        var execution = run?.Items.SingleOrDefault(i => i.WorkItemId == itemId);
        var stage = execution?.Stages.SingleOrDefault(s => s.StageKey == execution.CurrentStageKey && s.Traversal == execution.Traversal);
        if (run is null || run.BoardId != board || run.SprintId != sprint || stage is null || execution is null)
            return PersonalTodoResult.Blocked($"Producer must verify the current execution for {item.Identifier}.");
        if (run.Status == "Active" && execution.Status == "Running" && stage.Status == "Running" && stage.AttemptCount > 0)
            return PersonalTodoResult.Completed($"Verified {item.Identifier} resumed at {stage.StageKey}, attempt {stage.AttemptCount}. Review and QA still apply.");
        var reason = $"{item.Identifier} is {execution.Status} at {stage.StageKey}, attempt {stage.AttemptCount}.";
        if (stage.Status is "Blocked" or "Failed")
        {
            var action = stage.LatestOutcome?.Output is { ValueKind: System.Text.Json.JsonValueKind.Object } result &&
                result.TryGetProperty("reviewProcessingError", out _)
                ? "Review processing stopped before a verdict. Verify the reviewer update before retrying that stage once."
                : "Recheck the current prerequisites and ticket discussion. Resume unchanged work only with new evidence. Route scope changes for an explicit decision.";
            await context.Platform.Communication.SendMessageAsync(chat,
                $"{reason} {action} Preserve the candidate and independent QA. Report the new attempt or the exact outstanding decision.",
                $"director-delivery:{stage.Id:N}:{stage.AttemptCount}:{stage.AssignmentRevision}", ct);
        }
        return PersonalTodoResult.WaitingUntil(DateTimeOffset.UtcNow.AddMinutes(15),
            $"{reason} Waiting for a verified worker start or a terminal ticket outcome.", producer);
    }

    // Direct conversations deliberately have no project scope. Resolve a named blocked
    // ticket from authorized current reads, never by trusting a scope claim in chat text.
    internal async Task<bool> RecoverUnscopedDeliveryReportAsync(CommunicationMessageReceivedEvent incoming,
        Guid chat, AgentTurnStreamWriter stream, AgentRuntimeContext context, CancellationToken token)
    {
        if (incoming.WorkContext is not null ||
            incoming.Context?.GetValueOrDefault(CommunicationMessageContextKeys.SenderEmployeeType) != "Agent" ||
            !Guid.TryParse(incoming.Context.GetValueOrDefault(CommunicationMessageContextKeys.SenderOrganizationUserId), out var sender)) return false;
        var identifiers = Regex.Matches(ExtractCurrentMessage(incoming.Message), @"(?<![A-Z0-9-])[A-Z][A-Z0-9]{1,31}-[1-9][0-9]{0,8}(?![A-Z0-9-])",
            RegexOptions.IgnoreCase).Select(x => x.Value).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        if (identifiers.Length != 1 || !Regex.IsMatch(incoming.Message, @"\b(blocked|blocker|failed|can't start)\b", RegexOptions.IgnoreCase)) return false;
        var boards = (await context.Platform.Work.ListBoardsAsync(cancellationToken: token))
            .Where(x => !x.IsArchived && x.ManagerOrganizationUserId == sender && x.WorkstreamId.HasValue && x.TeamId.HasValue).ToArray();
        if (boards.Length > 8) return false;
        var matches = new List<(WorkBoardSummary Board, GameDirectorOperatingState State, WorkItem Ticket)>();
        foreach (var board in boards)
        {
            var detail = await context.Platform.Work.ReadBoardAsync(board.Id, token);
            if (detail.Board.Id != board.Id || detail.Board.ManagerOrganizationUserId != sender ||
                detail.Board.WorkstreamId != board.WorkstreamId || detail.Board.TeamId != board.TeamId || detail.Board.IsArchived) continue;
            var tickets = detail.Items.Where(x => string.Equals(x.Identifier, identifiers[0], StringComparison.OrdinalIgnoreCase) &&
                x.Status is "Blocked" or "Failed").Take(2).ToArray();
            if (tickets is not [var ticket]) continue;
            var state = (await ReadStateAsync(context, token, board.WorkstreamId)).State;
            if (state.AcceptedVision is null || state.WorkstreamId != board.WorkstreamId ||
                state.TeamId != board.TeamId || state.ProducerEmployeeId != sender) continue;
            matches.Add((board, state, ticket));
        }
        if (matches.Count != 1) return false;
        var match = matches[0];
        var key = DeliveryFollowup + incoming.MessageId.ToString("N");
        var task = await context.Platform.PersonalTodo.AddAsync(new AddPersonalTodoItemRequest(
            $"Verify delivery recovery for {match.Ticket.Identifier}",
            "Check the current sprint stage with the Producer. Preserve completed implementation, reviews and independent QA.",
            WorkPriorities.Critical, null, key, SourceConversationId: chat, SourceMessageId: incoming.MessageId,
            CorrelationId: key, CausationId: incoming.MessageId.ToString("D"))
        {
            WorkContext = TodoContext(match.State) with { BoardId = match.Board.Id, WorkItemId = match.Ticket.Id }
        }, token);
        await stream.CommitAsync($"I verified the blocked ticket and your Producer assignment against the approved project. " +
            $"I recorded Director follow-through as task {task.Id:D}; recovery is not yet confirmed.", token);
        return true;
    }
}
