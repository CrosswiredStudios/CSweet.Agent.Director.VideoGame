using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using CSweet.Agent.SDK;
using CSweet.WorkManagement.Contracts;
using CrosswiredStudios.VideoGame.AgentKit;

namespace CSweet.Agent.Director.VideoGame;

public sealed partial class VideoGameDirectorAgent
{
    private const string ReportingKey = "director-ceo-reporting";
    private const string ReportingTodo = "director-ceo-report";
    internal sealed record ReportingPreferences(Guid ConversationId, string? Cadence = null, string? Format = null,
        string? TimeZone = null, string LocalTime = "09:00", DateTimeOffset? NextDue = null, string? LastMilestoneDigest = null);

    // Older versions persisted each questionnaire step separately. Only a complete
    // schedule should suppress immediate delivery.
    private static ReportingPreferences EffectivePreferences(ReportingPreferences saved) =>
        saved is { Cadence: "Daily" or "Weekdays" or "Weekly", NextDue: not null, TimeZone: not null }
            ? saved with { Format = saved.Format ?? "Messages" }
            : saved with { Cadence = saved.Cadence == "OnRequest" ? "OnRequest" : "Milestones",
                Format = saved.Format ?? "Messages", TimeZone = "UTC", NextDue = null };

    private async Task<bool> HandleReportingPreferenceAsync(CommunicationMessageReceivedEvent incoming, Guid chat,
        string text, AgentTurnStreamWriter stream, AgentRuntimeContext context, CancellationToken token)
    {
        var state = await context.Platform.ReadOperatingStateAsync<ReportingPreferences>(ReportingKey, token);
        var prior = EffectivePreferences(state?.Payload ?? new ReportingPreferences(chat));
        text = ReportingAnswer(text);
        var cadence = ReportingCadence(text);
        var format = text.Trim().ToLowerInvariant() switch
        {
            "report format: messages" => "Messages", "report format: documents" => "Documents",
            "report format: both" => "Both", _ => null
        };
        if (text.Equals("change reporting preferences", StringComparison.OrdinalIgnoreCase))
        {
            await stream.CommitAsync("I send messages as updates become available by default. Use 'report now' for a summary, 'report document now' for a document, or 'report format: documents' for future reports.", token);
            return true;
        }
        var document = Regex.IsMatch(text, @"^(?:please )?(?:(?:send|create|generate|make)(?: me)? (?:a )?)?(?:portfolio )?report document(?: now)?[.!]?$", RegexOptions.IgnoreCase);
        if (document || text.Equals("report now", StringComparison.OrdinalIgnoreCase))
        {
            await PublishCeoReportAsync(prior with { ConversationId = chat, Format = document ? "Documents" : prior.Format }, $"on-request:{incoming.MessageId:N}", context, token);
            await stream.CommitAsync("The current portfolio update is recorded in this conversation.", token);
            return true;
        }
        var schedule = Regex.Match(text.Trim(), @"^(?:Report time:\s*)?(\d{2}:\d{2})\s+([A-Za-z_+\-/]+)$", RegexOptions.IgnoreCase);
        if (cadence is null && format is null && !(schedule.Success && state?.Payload.Cadence is "Daily" or "Weekly" or "Weekdays")) return false;
        var updated = prior with { ConversationId = chat };
        if (cadence is not null)
            updated = updated with { Cadence = cadence, TimeZone = null, NextDue = null };
        else if (format is not null)
            updated = state?.Payload is { Cadence: "Daily" or "Weekly" or "Weekdays", NextDue: null } pending
                ? pending with { ConversationId = chat, Format = format }
                : updated with { Format = format };
        else
        {
            if (!TimeOnly.TryParseExact(schedule.Groups[1].Value, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out _) ||
                !TimeZoneInfo.TryFindSystemTimeZoneById(schedule.Groups[2].Value, out _))
            {
                await stream.CommitAsync("The schedule needs a valid time and timezone, for example: Report time: 09:00 America/Los_Angeles.", token);
                return true;
            }
            updated = updated with { Cadence = state!.Payload.Cadence, LocalTime = schedule.Groups[1].Value, TimeZone = schedule.Groups[2].Value };
        }
        if (updated.Cadence is "Milestones" or "OnRequest") updated = updated with { TimeZone = "UTC" };
        if (updated.Format is not null && updated.TimeZone is not null)
            updated = updated with { NextDue = NextReportAt(updated, DateTimeOffset.UtcNow) };
        await SaveReportingAsync(updated, $"reporting-preference:{incoming.MessageId:N}", context, token);
        if (updated.TimeZone is null)
        {
            await stream.CommitAsync("Updates will continue as news arrives. To activate the requested schedule, send 'Report time: 09:00 America/Los_Angeles' with your local time and timezone.", token);
            return true;
        }
        await EnsureReportingTodoAsync(updated, context, token);
        await ContinueDirectorOnboardingAsync(context, token);
        var timing = updated.Cadence switch
        {
            "Milestones" => "as new information becomes available",
            "OnRequest" => "on request",
            "Weekly" => $"on Fridays at {updated.LocalTime} {updated.TimeZone}",
            _ => $"{updated.Cadence!.ToLowerInvariant()} at {updated.LocalTime} {updated.TimeZone}"
        };
        await stream.CommitAsync($"I will send portfolio updates {timing} using {updated.Format!.ToLowerInvariant()}.", token);
        return true;
    }

    internal static string ReportingAnswer(string text)
    {
        const string marker = "\nAnswer: ";
        var index = text.LastIndexOf(marker, StringComparison.Ordinal);
        return text.StartsWith("Decision: ", StringComparison.Ordinal) && index >= 0
            ? text[(index + marker.Length)..].Trim() : text.Trim();
    }

    internal static string? ReportingCadence(string text) => text.Trim().ToLowerInvariant() switch
    {
        "report at milestones" or "reports at milestones" => "Milestones",
        "report daily" or "reports daily" => "Daily",
        "reports weekly" => "Weekly", "reports weekdays" => "Weekdays", "reports on request" => "OnRequest", _ => null
    };

    internal static DateTimeOffset? NextReportAt(ReportingPreferences preferences, DateTimeOffset after)
    {
        if (preferences.TimeZone is null || preferences.Cadence is not ("Daily" or "Weekdays" or "Weekly")) return null;
        var zone = TimeZoneInfo.FindSystemTimeZoneById(preferences.TimeZone);
        var local = TimeZoneInfo.ConvertTime(after, zone).Date;
        var time = TimeOnly.ParseExact(preferences.LocalTime, "HH:mm", CultureInfo.InvariantCulture);
        for (var day = 0; day < 9; day++)
        {
            var date = local.AddDays(day);
            if (preferences.Cadence == "Weekly" && date.DayOfWeek != DayOfWeek.Friday ||
                preferences.Cadence == "Weekdays" && date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) continue;
            var candidate = DateTime.SpecifyKind(date.Add(time.ToTimeSpan()), DateTimeKind.Unspecified);
            while (zone.IsInvalidTime(candidate)) candidate = candidate.AddMinutes(1);
            var utc = new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(candidate, zone));
            if (utc > after) return utc;
        }
        throw new InvalidOperationException("No next report occurrence could be determined.");
    }

    private static async Task SaveReportingAsync(ReportingPreferences preferences, string key,
        AgentRuntimeContext context, CancellationToken token) =>
        _ = await new RevisionSafeProjectState(context.Platform).MergeAsync<ReportingPreferences>(ReportingKey,
            "video-game.director-reporting.v1", 1, _ => preferences, new Dictionary<string, string>(), key, token);

    private static async Task EnsureReportingTodoAsync(ReportingPreferences preferences, AgentRuntimeContext context, CancellationToken token)
    {
        if (preferences.NextDue is null) return;
        await context.Platform.PersonalTodo.AddAsync(new AddPersonalTodoItemRequest(
            "Send CEO portfolio update", "Read current project and subordinate evidence and deliver the confirmed report format.",
            WorkPriorities.Medium, preferences.NextDue, $"{ReportingTodo}:{preferences.NextDue:O}", CorrelationId: $"{ReportingTodo}:{preferences.NextDue:O}"), token);
    }

    private async Task<PersonalTodoResult> ExecuteReportingAsync(PersonalTodoItem item, AgentRuntimeContext context, CancellationToken token)
    {
        var state = await context.Platform.ReadOperatingStateAsync<ReportingPreferences>(ReportingKey, token);
        var preferences = state?.Payload;
        if (preferences?.NextDue is not { } due || preferences.Format is null || preferences.TimeZone is null)
            return PersonalTodoResult.Completed("No confirmed recurring reporting schedule is active.");
        if (item.CorrelationId != $"{ReportingTodo}:{due:O}") return PersonalTodoResult.Completed("This report occurrence was replaced by the current CEO schedule.");
        if (due > DateTimeOffset.UtcNow) return PersonalTodoResult.WaitingUntil(due, "Waiting for the confirmed CEO reporting time.");
        await PublishCeoReportAsync(preferences, $"scheduled:{due:O}", context, token);
        var next = NextReportAt(preferences, DateTimeOffset.UtcNow)!.Value;
        await SaveReportingAsync(preferences with { NextDue = next }, $"reporting-next:{due:O}", context, token);
        await EnsureReportingTodoAsync(preferences with { NextDue = next }, context, token);
        return PersonalTodoResult.Completed("Portfolio update delivered and the next occurrence is scheduled.");
    }

    private async Task PublishCeoReportAsync(ReportingPreferences preferences, string occurrence, AgentRuntimeContext context, CancellationToken token)
    {
        var key = "director-report:" + Digest(occurrence);
        var retained = await context.Platform.ReadOperatingStateAsync<CeoReportDraft>(key, token);
        if (retained is null)
        {
            var text = new StringBuilder("# Video game portfolio report\n\n");
            var index = await ReadPortfolioIndexAsync(context, token);
            foreach (var entry in index.Projects)
            {
                var state = (await ReadStateByKeyAsync(entry.StateKey, context, token)).State;
                text.AppendLine($"## {entry.WorkingTitle}\n\nPhase: {state.Phase}.");
                if (state.WorkstreamId is { } projectId)
                {
                    var project = await context.Platform.ReadWorkstreamAsync(new CSweet.WorkManagement.Contracts.ReadWorkstreamRequest(projectId), token);
                    text.AppendLine($"Project: {project.Name}. Status: {project.Status}.");
                }
                text.AppendLine(state.AcceptedVision is null ? "Pitch approval: pending." : "Pitch: approved exact revision retained.");
                var sprintReviews = state.SubordinateReports.Where(r => r.WorkstreamId == state.WorkstreamId &&
                    r.ReporterRole == "game-producer" && r.ConversationTopics.Contains("game-sprint-review"))
                    .DistinctBy(r => r.CycleId).OrderBy(r => r.ReportedAt).ToArray();
                foreach (var review in sprintReviews)
                    text.AppendLine($"\n{review.Summary} Next goal: {string.Join(" ", review.InProgress)}. Evidence: {review.Markdown}");
                var reports = state.SubordinateReports.Except(sprintReviews).GroupBy(x => x.ReporterOrganizationUserId)
                    .Select(group => group.MaxBy(x => x.ReportedAt)!).OrderByDescending(x => x.ReportedAt).Take(20).ToArray();
                if (reports.Length == 0 && sprintReviews.Length == 0) text.AppendLine("Delivery and creative evidence: no subordinate report received yet.");
                foreach (var report in reports)
                {
                    if (DateTimeOffset.UtcNow - report.ReportedAt > TimeSpan.FromDays(1)) text.AppendLine("Evidence freshness: this report is over 24 hours old; current delivery health is unconfirmed.");
                    text.AppendLine($"\n{report.ReporterDisplayName ?? "Team report"} ({report.ReportedAt:O}): {report.Summary}");
                    text.AppendLine("Risks: " + string.Join("; ", report.Risks));
                    text.AppendLine("Decisions: " + string.Join("; ", report.DecisionsNeeded));
                    text.AppendLine("Blockers: " + string.Join("; ", report.Blockers));
                }
                text.AppendLine("\nConstraints: " + string.Join("; ", state.ManagerPreferences.PlanningConstraints.Select(x => x.Text)));
                text.AppendLine("\nNext step: " + GameDirectorNextStep.Describe(state) + ".\n");
            }
            if (index.Projects.Count == 0) text.AppendLine("No game concepts or projects are recorded yet.");
            retained = await new RevisionSafeProjectState(context.Platform).MergeAsync<CeoReportDraft>(key,
                "video-game.director-report-draft.v1", 1, prior => prior ?? new(text.ToString()),
                new Dictionary<string, string>(), key + ":draft", token);
        }
        var markdown = retained.Payload.Markdown;
        string? link = null;
        if (preferences.Format is "Documents" or "Both")
        {
            var document = await context.Platform.Artifacts.CreateAsync(new("Game portfolio report", markdown,
                "video-game.portfolio-report.v1", key + ":document", OriginConversationId: preferences.ConversationId,
                StewardOrganizationUserId: Guid.Parse(context.Identity!.ManagerEmployeeId!)), token);
            link = $"[Official portfolio report](/organizations/{context.BusinessId}/documents?artifact={document.Id:D})";
        }
        await context.Platform.Communication.SendMessageAsync(preferences.ConversationId,
            preferences.Format == "Documents" ? link! : preferences.Format == "Both" ? "The portfolio report covers current phases, approval status, latest team evidence, risks and decisions.\n\n" + link : markdown, key + ":message", token);
        if (Guid.TryParse(context.Identity?.ManagerEmployeeId, out var ceo))
        {
            var demos = (await context.Platform.ReadOperatingStateAsync<DemoConversation>(DemoConversationKey(ceo), token))?.Payload;
            if (demos is { Hold: false })
                foreach (var group in demos.Invitations.Where(i => i.Chat == preferences.ConversationId && i.Recipient == ceo).GroupBy(i => i.Demo.ProjectId))
                {
                    var candidate = group.OrderByDescending(i => i.CandidateAt).ThenByDescending(i => i.Demo.BuildId).First();
                    if (await DemoStillPlayableAsync(candidate.Demo, context, token)) await SendDemoAsync(candidate, demos, context, token);
                }
        }
    }

    private async Task ReportMilestoneChangesAsync(AgentRuntimeContext context, CancellationToken token)
    {
        var stored = await context.Platform.ReadOperatingStateAsync<ReportingPreferences>(ReportingKey, token);
        var preferences = stored is null ? null : EffectivePreferences(stored.Payload);
        if (preferences is { Cadence: not "Milestones" }) return;
        Guid? approvedChat = null;
        var index = await ReadPortfolioIndexAsync(context, token);
        var facts = new List<string>();
        foreach (var entry in index.Projects.OrderBy(x => x.StateKey))
        {
            var current = (await ReadStateByKeyAsync(entry.StateKey, context, token)).State;
            if (current.AcceptedVision is not null) approvedChat ??= current.IntakeConversationId;
            var status = current.WorkstreamId is { } id
                ? (await context.Platform.ReadWorkstreamAsync(new ReadWorkstreamRequest(id), token)).Status : "Concept";
            facts.Add($"{entry.StateKey}:{current.Phase}:{status}:{current.AcceptedVision?.ArtifactRevisionId}");
            facts.AddRange(current.SubordinateReports.Where(r => r.ConversationTopics.Contains("game-sprint-review"))
                .Select(r => r.CycleId.ToString("N")).Distinct().Order());
            // Include substantive team changes without treating a new timestamp as news.
            facts.AddRange(current.SubordinateReports.Where(r => !r.ConversationTopics.Contains("game-sprint-review"))
                .GroupBy(r => r.ReporterOrganizationUserId).OrderBy(g => g.Key)
                .Select(g => g.MaxBy(r => r.ReportedAt)!)
                .Select(r => System.Text.Json.JsonSerializer.Serialize(new { r.ReporterOrganizationUserId, r.Summary, r.Risks, r.DecisionsNeeded, r.Blockers })));
        }
        if (approvedChat is null && (stored is null || stored.Payload.Cadence is null)) return;
        preferences ??= EffectivePreferences(new ReportingPreferences(approvedChat!.Value));
        var digest = Digest(string.Join("\n", facts));
        if (digest == preferences.LastMilestoneDigest || facts.Count == 0) return;
        await PublishCeoReportAsync(preferences, "milestone:" + digest, context, token);
        // A schedule or document request can arrive while the message is being sent.
        await new RevisionSafeProjectState(context.Platform).MergeAsync<ReportingPreferences>(ReportingKey,
            "video-game.director-reporting.v1", 1, latest =>
                (latest is { Cadence: not null } ? latest : preferences) with { LastMilestoneDigest = digest },
            new Dictionary<string, string>(), "milestone-sent:" + digest, token);
    }

    private sealed record CeoReportDraft(string Markdown);
}
