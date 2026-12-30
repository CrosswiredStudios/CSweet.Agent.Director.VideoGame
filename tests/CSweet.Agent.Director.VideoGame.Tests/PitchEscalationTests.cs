using System.Text.Json;
using CSweet.Agent.SDK;
using CSweet.Agent.Testing;
using CSweet.WorkManagement.Contracts;
using CrosswiredStudios.VideoGame.PitchCollaboration;

namespace CSweet.Agent.Director.VideoGame.Tests;

public sealed class PitchEscalationTests
{
    [Theory, Trait("Category", "AgentHarness")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Pitch_review_escalates_audio_licensing_only_for_the_exact_brief(bool staleHash)
    {
        var f = new Fixture(seedCachedReview: false);
        var review = staleHash ? f.Review with { RevisionSha256 = new string('b', 64) } : f.Review;
        var artifact = PitchProtocol.Artifact(PitchProtocol.ReviewType, review.PitchDigest, review);
        var turn = new AgentCoordinationTurn(Guid.NewGuid(), 1, f.Request.Counterpart.OrganizationUserId,
            "Continue", review.Rationale, DateTimeOffset.UtcNow,
            new(artifact.Type, artifact.SchemaVersion, artifact.Key, artifact.PageOrdinal, artifact.IsFinalPage, artifact.Payload, "fixture"));
        var request = f.Request with { Transcript = [turn] };
        var modelSteps = new List<string>();
        var replies = new List<RespondToAgentCoordinationRequest>();
        f.Runtime.RegisterCapability<object, PersonalTodoDirectory>(PersonalTodoCapabilities.Read,
            (_, _) => Task.FromResult(new PersonalTodoDirectory([])));
        f.Runtime.RegisterCapability<JsonElement, JsonElement>(PlatformCapabilities.LlmChatStream, (call, _) =>
        {
            modelSteps.Add(call.GetProperty("telemetry").GetProperty("invocationKind").GetString()!);
            if (modelSteps.Last() == "director-pitch-question")
                return Task.FromResult(JsonSerializer.SerializeToElement(new { text = JsonSerializer.Serialize(
                    new VideoGameDirectorAgent.PitchQuestion(false, f.CachedAnswer.OwnerQuestion, "The music needs a paid license."), PitchProtocol.Json) }));
            Assert.Contains("owner approved this exact game pitch", call.GetProperty("messages")[1].GetProperty("text").GetString());
            return Task.FromResult(JsonSerializer.SerializeToElement(new { text = JsonSerializer.Serialize(f.CachedAnswer, PitchProtocol.Json) }));
        });
        f.Runtime.RegisterCapability<RespondToAgentCoordinationRequest, AgentCoordinationSession>(
            CommunicationCapabilities.CoordinationRespond, (reply, _) =>
            {
                replies.Add(reply);
                return Task.FromResult(f.Session with { FinalSummary = reply.Content });
            });
        var host = new AgentTestHost(new VideoGameDirectorAgent(), f.Runtime, f.Context.Identity,
            businessId: request.WorkContext!.OrganizationId.ToString("D"), installationId: request.Self.AgentInstallationId.ToString("D"));
        var settings = new UpdateAgentConfigurationRequest(new Dictionary<string, JsonElement>
        {
            ["llmProviderId"] = JsonSerializer.SerializeToElement(Guid.NewGuid()),
            ["llmModel"] = JsonSerializer.SerializeToElement("scripted-director")
        });
        Assert.True((await host.ExecuteCapabilityAsync(AgentConfigurationCapabilities.Update, settings)).Succeeded);

        Assert.True((await host.DeliverCoordinationTurnAsync(request)).Succeeded);

        var reply = Assert.Single(replies);
        Assert.Equal(request.SessionId, reply.SessionId);
        Assert.Equal(request.ExpectedRevision, reply.ExpectedRevision);
        Assert.Equal(request.TurnOrdinal, reply.ExpectedTurnOrdinal);
        Assert.Equal($"coordination-turn:{request.SessionId:N}:{request.TurnOrdinal}", reply.IdempotencyKey);
        Assert.Equal(AgentCoordinationDispositions.Blocked, reply.Disposition);
        Assert.Null(reply.Artifact);
        var cached = await f.Context.Platform.ReadOperatingStateAsync<DirectorReview>(f.ReviewKey);
        if (staleHash)
        {
            Assert.Contains("exact shared planning document", reply.Content);
            Assert.Null(cached);
            Assert.Empty(modelSteps);
            Assert.Equal(0, f.Requests);
            return;
        }

        Assert.Equal(f.CachedAnswer, cached!.Payload);
        Assert.Equal(1, cached.Revision);
        Assert.Equal(["director-production-baseline-review", "director-pitch-question"], modelSteps);
        Assert.Equal(1, f.Requests);
        var decision = Assert.IsType<DecisionRecord>(f.Decision);
        Assert.Equal(DecisionStatuses.Pending, decision.Status);
        Assert.StartsWith(f.CachedAnswer.OwnerQuestion, decision.Summary);
        Assert.Equal(f.State.WorkstreamId, decision.WorkstreamId);
        var binding = VideoGameDirectorAgent.PitchDecision(decision);
        Assert.Equal(new VideoGameDirectorAgent.PitchDecisionContext(request.SessionId, review.DocumentId,
            review.RevisionId, review.RevisionSha256, request.Counterpart.OrganizationUserId, review.PitchDigest), binding);
        Assert.Contains(decision.Id.ToString("D"), reply.Content);
    }

    [Fact]
    public async Task DecisionEventBeforePauseCommitIsRecoveredByNormalDiscovery()
    {
        var f = new Fixture(); var agent = new VideoGameDirectorAgent();
        await agent.ReviewProducerPitchAsync(f.Request, f.State, f.Review, f.Context, default);
        f.Decision = f.Decision! with { Status = DecisionStatuses.Decided, SelectedOptionId = "provide-direction", Rationale = "Use supplied assets.", Revision = 2 };
        f.SetSessionStatus("Active");
        var resource = new GenericResourceEvent(Guid.NewGuid(), DateTimeOffset.UtcNow, f.Request.WorkContext!,
            "Decision", f.Decision.Id, 2, f.Decision.TypeKey, "decided", JsonSerializer.SerializeToElement(new { }));
        var notification = new AgentEventEnvelope(Guid.NewGuid(), Guid.NewGuid(), WorkstreamEventNames.DecisionDecidedV1,
            JsonSerializer.SerializeToElement(resource), DateTimeOffset.UtcNow);
        await agent.HandleEventAsync(notification, f.Context, default);
        Assert.Equal(0, f.Resumes);
        f.SetSessionStatus("Blocked");
        await agent.ReconcilePitchDecisionAsync(f.State, f.Context, default);
        await agent.HandleEventAsync(notification, f.Context, default);
        Assert.Equal(1, f.Resumes);
    }

    [Fact]
    public async Task ManagerCreatesOneDecisionParksProducerAndRelaysAuthoritativeAnswerBeforeResumingRefinement()
    {
        var f = new Fixture();
        var agent = new VideoGameDirectorAgent();
        var first = await agent.ReviewProducerPitchAsync(f.Request, f.State, f.Review, f.Context, default);
        Assert.Equal("Blocked", first.Disposition);
        Assert.Contains("Keep this draft", first.Content);
        Assert.Equal(1, f.Requests);
        Assert.Null(f.Decision!.DueAt);
        var repeated = await agent.ReviewProducerPitchAsync(f.Request, f.State, f.Review, f.Context, default);
        Assert.Equal("Blocked", repeated.Disposition);
        Assert.Equal(1, f.Requests);
        Assert.True(await agent.ReconcilePitchDecisionAsync(f.State, f.Context, default));
        Assert.Equal(0, f.Resumes);
        f.Decision = f.Decision with { Status = DecisionStatuses.Decided, SelectedOptionId = "provide-direction",
            Rationale = "Use supplied audio only. No additional spending is authorized.", Revision = 2 };
        await agent.ReconcilePitchDecisionAsync(f.State, f.Context, default);
        await agent.ReconcilePitchDecisionAsync(f.State, f.Context, default);
        Assert.Equal(1, f.Resumes); // Duplicate discovery reads Active and leaves it alone.
        var relay = await agent.ReviewProducerPitchAsync(f.Request, f.State, f.Review, f.Context, default);
        Assert.Equal("Continue", relay.Disposition);
        Assert.Contains(f.Decision.Rationale, relay.Content);
        var reply = relay.Artifact!.Payload.Deserialize<PitchReply>(PitchProtocol.Json)!;
        Assert.Equal(f.Decision.Id, reply.OwnerDecisionId);
        Assert.False(reply.Accepted);
        Assert.Equal(f.Review.RevisionId, reply.RevisionId);
        // The fixture deliberately provides no artifact mutation or message-send tools.
    }

    [Fact]
    public async Task OwnerPauseAndUnrelatedSessionNeverResumeWork()
    {
        var f = new Fixture(); var agent = new VideoGameDirectorAgent();
        await agent.ReviewProducerPitchAsync(f.Request, f.State, f.Review, f.Context, default);
        f.Decision = f.Decision! with { Status = DecisionStatuses.Decided, SelectedOptionId = "pause-affected-work", Rationale = "Wait for licensing." };
        Assert.True(await agent.ReconcilePitchDecisionAsync(f.State, f.Context, default));
        Assert.Equal(0, f.Resumes);
        Assert.False(await agent.ReconcilePitchDecisionAsync(f.State with { HandoffSessionId = Guid.NewGuid() }, f.Context, default));
        Assert.Equal(0, f.Resumes);
    }

    [Fact]
    public async Task ARealExternalConstraintIsRetainedWhileMissingDatesNeedNoEscalation()
    {
        var f = new Fixture(cachedAnswer: new(false, "No deadline is required. Plan feasibility first within existing authority.", ""));
        var result = await new VideoGameDirectorAgent().ReviewProducerPitchAsync(f.Request, f.State, f.Review, f.Context, default);
        Assert.Equal("Continue", result.Disposition);
        Assert.Equal(0, f.Requests);
    }

    [Theory, Trait("Category", "AgentHarness")]
    [InlineData("new")]
    [InlineData("pending")]
    [InlineData("withdrawn")]
    [InlineData("changed")]
    [InlineData("other-author")]
    [InlineData("licensing")]
    public Task Exact_pitch_receipt_reopens_only_the_original_unanswered_fact_question(string scenario) =>
        ExerciseApprovalAsync(scenario);

    [PlanningContextRecoveryTests.LocalPlanningFact, Trait("Category", "LocalInference")]
    public async Task Local_model_distinguishes_the_recorded_pitch_from_new_licensing_permission()
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(4) };
        await ExerciseApprovalAsync("pending", http);
        await ExerciseApprovalAsync("licensing", http);
    }

    private static async Task ExerciseApprovalAsync(string scenario, HttpClient? http = null)
    {
        var retained = JsonSerializer.Deserialize<DirectorReview>(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "stackfall-pitch-director-6.json")), PitchProtocol.Json)!;
        var f = new Fixture(cachedAnswer: scenario == "licensing" ? null : retained, receipt: true);
        var request = f.Request;
        var director = request.Self.OrganizationUserId;
        var producer = request.Counterpart.OrganizationUserId;
        var pitch = f.State.AcceptedVision!;
        var now = DateTimeOffset.UtcNow;
        var brief = new PitchBrief(new(pitch.Digest, "Play", "Loop", "Web", "Arcade", "One arena", [], "Score", [])
            { HighLevelGddArtifactId = Guid.NewGuid(), HighLevelGddAcceptedRevisionId = Guid.NewGuid(), HighLevelGddRevisionSha256 = new string('c', 64) },
            pitch.ArtifactId, pitch.ArtifactRevisionId, pitch.ArtifactRevisionHash);
        AgentCoordinationTurn Turn(int index, Guid speaker, AgentCoordinationArtifactSubmission a) =>
            new(Guid.NewGuid(), index, speaker, "Continue", "Review", now,
                new(a.Type, a.SchemaVersion, a.Key, a.PageOrdinal, a.IsFinalPage, a.Payload, "fixture"));
        var first = Turn(0, director, PitchProtocol.Artifact(PitchProtocol.BriefType, pitch.Digest, brief));
        var submitted = Turn(1, producer, PitchProtocol.Artifact(PitchProtocol.ReviewType, pitch.Digest, f.Review));
        request = request with { Transcript = [first, submitted] };
        var calls = 0;
        var replies = new Dictionary<string, RespondToAgentCoordinationRequest>();
        f.Runtime.RegisterCapability<object, PersonalTodoDirectory>(PersonalTodoCapabilities.Read,
            (_, _) => Task.FromResult(new PersonalTodoDirectory([])));
        f.Runtime.RegisterCapability<JsonElement, JsonElement>(PlatformCapabilities.LlmChatStream, (call, ct) =>
        {
            calls++;
            Assert.Equal("director-pitch-question", call.GetProperty("telemetry").GetProperty("invocationKind").GetString());
            if (http is not null) return PlanningContextRecoveryTests.RunLocalModelAsync(http, call, ct);
            var result = scenario == "licensing"
                ? new VideoGameDirectorAgent.PitchQuestion(false, "May we pay for music?", "The proposed track needs a paid license.")
                : new VideoGameDirectorAgent.PitchQuestion(true, null, null);
            return Task.FromResult(JsonSerializer.SerializeToElement(new { text = JsonSerializer.Serialize(result, PitchProtocol.Json) }));
        });
        f.Runtime.RegisterCapability<RespondToAgentCoordinationRequest, AgentCoordinationSession>(CommunicationCapabilities.CoordinationRespond, (r, _) =>
        {
            if (!replies.TryAdd(r.IdempotencyKey, r)) Assert.Equal(replies[r.IdempotencyKey].Content, r.Content);
            return Task.FromResult(f.Session);
        });
        async Task<(VideoGameDirectorAgent Agent, AgentTestHost Host)> Restart()
        {
            var agent = new VideoGameDirectorAgent();
            var host = new AgentTestHost(agent, f.Runtime, f.Context.Identity, request.WorkContext!.OrganizationId.ToString(), request.Self.AgentInstallationId.ToString());
            Assert.True((await host.ExecuteCapabilityAsync(AgentConfigurationCapabilities.Update, new UpdateAgentConfigurationRequest(
                new Dictionary<string, JsonElement> { ["llmProviderId"] = JsonSerializer.SerializeToElement(Guid.NewGuid()),
                ["llmModel"] = JsonSerializer.SerializeToElement("scripted") }))).Succeeded);
            return (agent, host);
        }
        if (scenario is not ("new" or "licensing"))
        {
            var decisionId = Guid.NewGuid();
            var binding = new VideoGameDirectorAgent.PitchDecisionContext(request.SessionId, f.Review.DocumentId, f.Review.RevisionId,
                f.Review.RevisionSha256, producer, pitch.Digest);
            f.Decision = new(decisionId, f.State.WorkstreamId!.Value, "video-game.management-direction.v1", retained.OwnerQuestion!,
                "material-strategy-change", [], "continue-current-plan", null, "Pending", null,
                [new("artifact", binding.DocumentId, binding.RevisionId, binding.RevisionSha256, PitchProtocol.DocumentType, "Draft")],
                null, null, null, 1, now, now, JsonSerializer.SerializeToElement(new { pitchRefinement = binding }, PitchProtocol.Json))
                { RequestedByOrganizationUserId = scenario == "other-author" ? Guid.NewGuid() : director };
            var stopped = new AgentCoordinationTurn(Guid.NewGuid(), 2, director, "Blocked", $"Production brief paused for manager decision {decisionId:D}.", now);
            f.Session = f.Session with { Turns = [first, submitted, stopped], FinalSummary = stopped.Content };
            f.Changed = scenario == "changed";
            var card = new PersonalTodoItem(Guid.NewGuid(), Guid.NewGuid(), director, director, "Lead", "Plan", "Brief",
                "Running", "Normal", 1, 1, null, null, null, [], null, null, now, now)
                { CorrelationId = TrackedCollaboration.Correlation(request.SessionId), WorkContext = new(f.State.WorkstreamId, f.State.TeamId) };
            f.Interrupt = scenario == "withdrawn";
            if (f.Interrupt)
                await Assert.ThrowsAsync<IOException>(() => RestartAndReview());
            async Task RestartAndReview() => await (await Restart()).Agent.HandlePersonalTodoAsync(card, f.Context, default);
            await RestartAndReview();
            await RestartAndReview();
            if (scenario is "changed" or "other-author")
            {
                Assert.Equal("Pending", f.Decision.Status);
                Assert.Equal(0, calls + f.Resumes + f.Withdrawals);
                return;
            }
            Assert.Equal("Cancelled", f.Decision.Status);
            Assert.Null(f.Decision.SelectedOptionId);
            Assert.Equal(1, f.Resumes);
            Assert.Equal(1, f.Withdrawals);
            request = request with { Transcript = f.Session.Turns, TurnOrdinal = 3, ExpectedRevision = f.Session.Revision };
        }
        var eventId = Guid.NewGuid();
        for (var i = 0; i < 2; i++)
        {
            var delivery = await (await Restart()).Host.DeliverCoordinationTurnAsync(request, eventId);
            Assert.True(delivery.Succeeded, delivery.Error);
        }
        Assert.Equal(1, calls);
        var reply = Assert.Single(replies.Values);
        Assert.Equal(request.SessionId, reply.SessionId);
        if (scenario == "licensing")
        {
            Assert.Equal(1, f.Requests);
            if (http is null) Assert.Contains("paid license", f.Decision!.Summary);
            Assert.DoesNotContain(pitch.ArtifactRevisionHash, f.Decision!.Summary);
            Assert.Equal(2, f.Decision.Evidence.Count);
            Assert.Equal("Blocked", reply.Disposition);
            return;
        }
        Assert.Equal(0, f.Requests);
        Assert.Equal("Continue", reply.Disposition);
        var guidance = reply.Artifact!.Payload.Deserialize<PitchReply>(PitchProtocol.Json)!;
        Assert.Equal(f.Review.RevisionId, guidance.RevisionId);
        Assert.Contains("owner approved", guidance.Guidance);
        Assert.False(guidance.Accepted);
        Assert.Null(guidance.OwnerDecisionId);
    }

    private sealed class Fixture
    {
        public GameDirectorOperatingState State { get; }
        public AgentCoordinationTurnRequest Request { get; }
        public PitchReview Review { get; }
        public AgentRuntimeContext Context { get; }
        public AgentTestRuntime Runtime { get; }
        public DecisionRecord? Decision;
        public DirectorReview CachedAnswer { get; }
        public string ReviewKey => $"pitch-director:{Request.SessionId:N}:{Request.TurnOrdinal}";
        public int Requests, Resumes;
        public AgentCoordinationSession Session { get; set; }
        public bool Changed, Interrupt;
        public int Withdrawals;
        public void SetSessionStatus(string status) => Session = Session with { Status = status };
        public Fixture(bool seedCachedReview = true, DirectorReview? cachedAnswer = null, bool receipt = false)
        {
            CachedAnswer = cachedAnswer ?? new(false, "Audio licensing exceeds my authority.", "", true, "May we license the requested audio, or use supplied audio only?");
            var director = Guid.NewGuid(); var producer = Guid.NewGuid(); var project = Guid.NewGuid(); var team = Guid.NewGuid();
            var document = Guid.NewGuid(); var revision = Guid.NewGuid(); var session = Guid.NewGuid();
            var now = DateTimeOffset.UtcNow;
            State = new() { WorkstreamId = project, TeamId = team, ProducerEmployeeId = producer, CreativeDirectorEmployeeId = Guid.NewGuid(), HandoffSessionId = session,
                AcceptedVision = new(1, "pitch", "Game", Guid.NewGuid(), Guid.NewGuid(), "sha", Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), now) };
            Review = new("pitch", document, revision, new string('a', 64), false, ["Audio license authority?"], "Authority affects audio scope.");
            if (receipt)
            {
                const string digest = "368dfe3b5de63242360e5557e8c6d13a9040789e6740c81eb373be731009f138";
                State = State with { AcceptedVision = State.AcceptedVision with { Digest = digest, ArtifactRevisionHash = digest } };
                Review = Review with { PitchDigest = digest };
                if (cachedAnswer is not null) Review = Review with { Questions = ["Has CEO approval of the exact pitch revision been recorded outside the supplied material, or should this brief remain planning-only until that approval is recorded?"] };
            }
            Request = new(session, 2, 2, "Brief", "Plan", [], new(director, Guid.NewGuid(), "Marcus", "Director"),
                new(producer, Guid.NewGuid(), "Gabriel", "Producer"), false, []) { WorkContext = new(Guid.NewGuid(), project, team, null, null, null, null, session, null, null) };
            Session = new(session, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Request.Self, Request.Counterpart,
                "Brief", "Plan", [], "Blocked", 3, 3, null, false, "Production brief paused for manager decision", now, now, []) { WorkContext = Request.WorkContext };
            var markdown = string.Join("\n", new[] { "Scope", "Player experience", "Non-goals", "Acceptance criteria", "Deliverables", "Constraints", "Risks", "Open questions" }.Select(x => "## " + x + "\nDetails."));
            Runtime = new AgentTestRuntime()
                .RegisterCapability<JsonElement, ArtifactDocument>(PlatformCapabilities.ArtifactRead, (read, _) =>
                {
                    var accepted = State.AcceptedVision!;
                    if (read.GetProperty("artifactId").GetGuid() == accepted.ArtifactId)
                        return Task.FromResult(new ArtifactDocument(accepted.ArtifactId, "Pitch", "game.pitch", "Approved", accepted.ArtifactRevisionId,
                            null, Changed ? Guid.NewGuid() : accepted.ArtifactRevisionId, null, null,
                            [new(accepted.ArtifactRevisionId, 1, null, accepted.Markdown, accepted.ArtifactRevisionHash, "Accepted", now, now, now)]));
                    Assert.Equal(document, read.GetProperty("artifactId").GetGuid());
                    return Task.FromResult(new ArtifactDocument(document, "Brief", PitchProtocol.DocumentType, "Draft", revision, null, null, null, null,
                        [new(revision, 1, null, markdown, Review.RevisionSha256, "Draft", now, null, null)]) { WorkstreamId = project, TeamId = team });
                })
                .RegisterCapability<ReadDecisionRequest, IReadOnlyList<DecisionRecord>>(DecisionCapabilityNames.ReadV1,
                    (_, _) => Task.FromResult<IReadOnlyList<DecisionRecord>>(Decision is null ? [] : [Decision]))
                .RegisterCapability<JsonElement, DecisionRecord>(DecisionCapabilityNames.RequestV1, (payload, _) =>
                {
                    if (payload.TryGetProperty("withdrawDecisionId", out var id))
                    {
                        Assert.Equal(Decision!.Id, id.GetGuid());
                        Assert.Equal(Decision.Revision, payload.GetProperty("expectedRevision").GetInt64());
                        Withdrawals++;
                        Decision = Decision with { Revision = 2, Status = "Cancelled", Rationale = payload.GetProperty("reason").GetString() };
                        if (Interrupt) { Interrupt = false; throw new IOException("After withdrawal"); }
                        return Task.FromResult(Decision);
                    }
                    var r = payload.Deserialize<DecisionRequest>(PitchProtocol.Json)!;
                    Requests++; Assert.Equal("material-strategy-change", r.AuthorityRuleKey);
                    Decision = new(Guid.NewGuid(), r.WorkstreamId, r.TypeKey, r.Summary, r.AuthorityRuleKey, r.Options,
                        r.RecommendedOptionId, null, DecisionStatuses.Pending, null, r.Evidence, null, null, r.DueAt, 1, now, now, r.TypeData);
                    return Task.FromResult(Decision);
                })
                .RegisterCapability<ReadAgentCoordinationRequest, AgentCoordinationSession>(CommunicationCapabilities.CoordinationRead, (_, _) => Task.FromResult(Session))
                .RegisterCapability<ResumeAgentCoordinationRequest, AgentCoordinationSession>(CommunicationCapabilities.CoordinationResume, (r, _) =>
                {
                    Resumes++; Assert.Equal(Session.Revision, r.ExpectedRevision);
                    Session = Session with { Status = "Active", Revision = Session.Revision + 1 };
                    return Task.FromResult(Session);
                });
            var operatingState = new OperatingStateFixture(Runtime);
            operatingState.Seed(VideoGameDirectorAgent.ProjectStateKey(project, null), State);
            operatingState.Seed($"director-creative-review:{project:N}:{revision:N}:{State.AcceptedVision!.ArtifactRevisionId:N}",
                CreativeReviewFixture.Accepted(State, document, revision, Review.RevisionSha256));
            if (seedCachedReview) operatingState.Seed(ReviewKey, CachedAnswer);
            if (seedCachedReview && !receipt && CachedAnswer.OwnerQuestion is { } question)
                operatingState.Seed(VideoGameDirectorAgent.QuestionKey(session, State.AcceptedVision, Review, question),
                    new VideoGameDirectorAgent.PitchQuestion(false, question, "The music needs a paid license."));
            Context = Runtime.CreateContext(identity: new AgentIdentity(director.ToString("D"), "Marcus", null, "Director", null, [], null, Guid.NewGuid().ToString("D"), "Owner"));
        }
    }
}
