using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CSweet.Agent.Testing;
using CSweet.Agent.SDK;
using CSweet.Agent.SDK.VideoGame.Contracts;
using CSweet.WorkManagement.Contracts;

namespace CSweet.Agent.Director.VideoGame.Tests;

public sealed class CreativeDesignTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task Blocked_revision_supersedes_an_older_submission_without_review_or_acceptance(bool finalization, bool olderAccepted)
    {
        var f = new Fixture(olderAccepted);
        var request = f.Request(finalization);
        var first = await f.Agent.HandleCoordinationTurnAsync(request, f.Context, default);
        var replay = await f.Agent.HandleCoordinationTurnAsync(request, f.Context, default);
        Assert.Equal("Blocked", first.Disposition);
        Assert.Equal(first, replay);
        Assert.Contains(Fixture.IncidentBlocker, first.Content);
        Assert.Contains("Video Game Director owns recovery", first.Content);
        Assert.Null(first.Artifact);
        Assert.Equal(0, f.ArtifactReads);
        Assert.Equal(0, f.Decisions);
    }

    [Fact]
    public async Task Finalization_of_a_fresh_rejected_submission_retains_findings_without_continuing()
    {
        var f = new Fixture(false);
        await f.Configure();
        var request = f.Request(true);
        request = request with { Transcript = request.Transcript.Take(2).ToArray() };
        var result = await f.Agent.HandleCoordinationTurnAsync(request, f.Context, default);
        Assert.Equal("Blocked", result.Disposition);
        Assert.Contains("still requires changes", result.Content);
        Assert.Contains("Video Game Director", result.Content);
        Assert.Null(result.Artifact);
        Assert.Equal(1, f.ArtifactReads);
        Assert.Equal(1, f.Decisions);
    }

    [Fact]
    public async Task Ordinary_review_can_still_request_a_revision()
    {
        var f = new Fixture(false);
        await f.Configure();
        var request = f.Request(false);
        request = request with { Transcript = request.Transcript.Take(2).ToArray() };
        var result = await f.Agent.HandleCoordinationTurnAsync(request, f.Context, default);
        Assert.Equal("Continue", result.Disposition);
        Assert.Equal("video-game.creative-design.feedback.v1", result.Artifact!.Type);
    }

    [Fact]
    public async Task Explicit_resume_relays_exact_feedback_after_invalid_design_instead_of_replaying_the_old_review()
    {
        var f = new Fixture(false);
        var request = f.Request(false);
        var feedback = request.Transcript[2].Artifact! with { Key = new string('a',64) };
        request = request with { Transcript = [..request.Transcript.Take(2), request.Transcript[2] with { Artifact = feedback }, request.Transcript[3]] };
        var result = await f.Agent.HandleCoordinationTurnAsync(request, f.Context, default);
        Assert.Equal("Continue", result.Disposition);
        Assert.Equal(feedback.Type, result.Artifact!.Type);
        Assert.Equal(feedback.Payload.GetRawText(), result.Artifact.Payload.GetRawText());
        Assert.Equal(0, f.ArtifactReads);
        Assert.Equal(0, f.Decisions);
    }

    [Theory]
    [InlineData("valid",false,"Continue")]
    [InlineData("valid",true,"Blocked")]
    [InlineData("project",false,"Blocked")]
    [InlineData("team",false,"Blocked")]
    [InlineData("pitch",false,"Blocked")]
    [InlineData("code",false,"Blocked")]
    [InlineData("malformed",false,"Blocked")]
    public async Task Typed_generation_failure_drives_retry_without_matching_human_prose(string fault,bool finalization,string expected)
    {
        var f=new Fixture(false);
        var request=f.Request(finalization);
        var pitchHash=new string('a',64);
        var failure=new GameCreativeDesignFailureV1(fault=="project" ? Guid.NewGuid() : request.WorkContext!.WorkstreamId,
            fault=="team" ? Guid.NewGuid() : request.WorkContext!.TeamId!.Value, fault=="pitch" ? new string('c',64) : pitchHash,
            fault=="code" ? "vendor.unknown" : GameCreativeDesignFailureCodes.EmptyGeneration,"Aucun contenu fourni.");
        var feedback=request.Transcript[2].Artifact! with {Key=pitchHash};
        var artifact=new AgentCoordinationArtifact(GameCreativeDesignProtocolV1.FailureType,"1.0",pitchHash,1,true,
            fault=="malformed" ? JsonSerializer.SerializeToElement("invalid") : JsonSerializer.SerializeToElement(failure,new JsonSerializerOptions(JsonSerializerDefaults.Web)),"failure");
        request=request with {Transcript=[..request.Transcript.Take(2),request.Transcript[2] with {Artifact=feedback},request.Transcript[3] with {Content="Aucun contenu fourni.",Artifact=artifact}]};
        var result=await f.Agent.HandleCoordinationTurnAsync(request,f.Context,default);
        Assert.Equal(expected,result.Disposition);
        Assert.Equal(0,f.ArtifactReads);
        Assert.Equal(0,f.Decisions);
    }

    [Theory]
    [InlineData("counterpart")]
    [InlineData("team")]
    public async Task A_blocked_reply_from_another_scope_is_not_treated_as_authoritative(string mismatch)
    {
        var f = new Fixture(false);
        var request = f.Request(true);
        request = mismatch == "counterpart"
            ? request with { Counterpart = request.Counterpart with { OrganizationUserId = Guid.NewGuid() } }
            : request with { WorkContext = request.WorkContext! with { TeamId = Guid.NewGuid() } };
        var result = await f.Agent.HandleCoordinationTurnAsync(request, f.Context, default);
        Assert.Equal("Blocked", result.Disposition);
        Assert.DoesNotContain(Fixture.IncidentBlocker, result.Content);
        Assert.Equal(0, f.ArtifactReads);
    }

    [Fact, Trait("Category", "AgentHarness")]
    public async Task Naomi_revision_one_retry_cites_separate_art_and_audio_passages_and_queues_producer()
    {
        var content = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "Fixtures", "naomi-gdd-revision-1.md"));
        const string digest = "4ab3d7925737dab90a3c147c813fa97f5a82fa119aca9703f9bdd6f98fc1cc3b";
        Assert.Equal(digest, Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(content))));
        var f = new Fixture(false, content);
        await f.Configure();
        var original = f.Request(false);
        // The retained incident message is available even when Headquarters omits model response bodies.
        var blocked = original.Transcript[2] with { Disposition = "Blocked", Artifact = null,
            Content = "presentation claims sufficient coverage without a supporting passage present in this GDD" };
        var request = original with { Transcript = [..original.Transcript.Take(2), blocked] };
        var submitted = request.Transcript[1].Artifact!.Payload;
        var host = new AgentTestHost(f.Agent, f.Runtime, f.Context.Identity,
            businessId: request.WorkContext!.OrganizationId.ToString(), installationId: request.Self.AgentInstallationId.ToString());
        var replies = new List<RespondToAgentCoordinationRequest>();
        f.Runtime.RegisterCapability<RespondToAgentCoordinationRequest, AgentCoordinationSession>(
            CommunicationCapabilities.CoordinationRespond, (reply, _) =>
            {
                replies.Add(reply);
                return Task.FromResult(new AgentCoordinationSession(request.SessionId, Guid.NewGuid(), Guid.NewGuid(),
                    Guid.NewGuid(), Guid.NewGuid(), request.Self, request.Counterpart, request.Subject, request.Objective, [],
                    reply.Disposition, 4, 3, null, false, reply.Content, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, []));
            });
        var handoffs = new List<AddPersonalTodoItemRequest>();
        f.Runtime.RegisterCapability<AddPersonalTodoItemRequest, PersonalTodoItem>(PersonalTodoCapabilities.Add, (todo, _) =>
        {
            handoffs.Add(todo);
            return Task.FromResult(new PersonalTodoItem(Guid.NewGuid(), request.WorkContext.WorkstreamId, request.Self.OrganizationUserId,
                request.Self.OrganizationUserId, "Marcus", todo.Title, todo.Description!, "Ready", todo.Priority, 1, 1,
                null, todo.SourceConversationId, todo.SourceMessageId, [], null, null, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow));
        });
        const string visual = "- Procedural neon-vector / pixel-hybrid look.";
        const string audio = "- Square/triangle/noise voices.";
        var modelCalls = 0;
        f.Runtime.RegisterCapability<JsonElement, JsonElement>(PlatformCapabilities.LlmChatStream, (call, _) =>
        {
            modelCalls++;
            using var submission = JsonDocument.Parse(call.GetProperty("messages")[1].GetProperty("text").GetString()!);
            var passages = submission.RootElement.GetProperty("document").EnumerateArray().ToArray();
            int Id(string needle) => passages.First(p => p.GetProperty("text").GetString()!.Contains(needle, StringComparison.Ordinal))
                .GetProperty("id").GetInt32();
            object Covered(string reason, params string[] citations) => new { sufficient = true, reason, passageIds = citations.Select(Id) };
            var review = new {
                summary = "The planning document covers the approved arcade prototype.",
                creativeIntent = Covered("The first rally prioritizes feel.", "whose primary product is"),
                playerExperience = Covered("Reactivity rewards hits.", "Every hit feels bright"),
                gameplay = Covered("The paddle launches a ball to break bricks.", "The player launches", "The ball breaks bricks"),
                presentation = Covered("Procedural neon graphics and chiptune voices define presentation.", visual, audio),
                acceptanceCriteria = Covered("Observe the initial rally in Chromium.", "Observe initial launch"),
                constraints = Covered("Desktop web is the target.", "Desktop web only."),
                openDecisions = Covered("Technical leadership owns the feasibility recommendation.", "Technical Director feasibility recommendation."),
                scopeConcerns = Array.Empty<object>()
            };
            return Task.FromResult(JsonSerializer.SerializeToElement(new { role = "assistant", text = JsonSerializer.Serialize(review) }));
        });

        Assert.True((await host.DeliverCoordinationTurnAsync(request)).Succeeded);
        Assert.Equal("Completed", Assert.Single(replies).Disposition);
        Assert.Equal(1, modelCalls);
        var decision = Assert.Single(f.SubmittedDecisions);
        Assert.Equal(submitted.GetProperty("documentId").GetGuid(), decision.ArtifactId);
        Assert.Equal(submitted.GetProperty("revisionId").GetGuid(), decision.RevisionId);
        Assert.Equal(digest, decision.RevisionDigest);
        Assert.Equal("accepted-with-findings", decision.Disposition);
        var presentation = Assert.Single(decision.Findings, x => x.Code == "gdd.coverage.presentation");
        Assert.Contains(visual + "\n" + audio, presentation.Summary);
        Assert.Equal("Prepare and share project documentation with the Producer", Assert.Single(handoffs).Title);
    }

    [Theory, Trait("Category", "AgentHarness")]
    [InlineData("QA verifica los controles el viernes tras la entrega del prototipo.", "accepted", 1)]
    [InlineData("TODO: definir el calendario", "changes-required", 0)]
    public async Task Independent_package_member_is_reviewed_without_a_private_outline(
        string content, string expected, int expectedCalls)
    {
        var f = new Fixture(false, content);
        await f.Configure();
        var work = f.Request(false).WorkContext!;
        var project = work.WorkstreamId;
        var documentId = Guid.NewGuid();
        var revisionId = Guid.NewGuid();
        var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(content)));
        var state = new GameDirectorOperatingState
        {
            WorkstreamId = project, TeamId = work.TeamId, CreativeDirectorEmployeeId = Guid.NewGuid(),
            ManagerPreferences = new() { InvolvementMode = ManagerInvolvementMode.Delegated, InvolvementWasExplicit = true },
            AcceptedVision = new(1, "pitch", "Document the controls check and its dependency.", Guid.NewGuid(),
                Guid.NewGuid(), new string('a', 64), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), DateTimeOffset.UtcNow)
        };
        var saved = new OperatingStateFixture(f.Runtime);
        saved.Seed(VideoGameDirectorAgent.ProjectStateKey(project, null), state);
        saved.Seed($"director-creative-review:{project:N}:{revisionId:N}:{state.AcceptedVision.ArtifactRevisionId:N}",
            CreativeReviewFixture.Accepted(state, documentId, revisionId, hash));
        var document = new ArtifactDocument(documentId, "Calendario", "independent.schedule.v1", "InReview",
            revisionId, revisionId, null, null, null,
            [new(revisionId, 1, null, content, hash, "Submitted", DateTimeOffset.UtcNow, null, null)])
            { WorkstreamId = project, TeamId = work.TeamId };
        var package = new ArtifactPackage(Guid.NewGuid(), "Planning", "planning.v1", 1, "Submitted",
            [new(documentId, 1, document.DocumentType)], null) { WorkstreamId = project, TeamId = work.TeamId };
        var modelCalls = 0;
        f.Runtime.RegisterCapability<JsonElement, ArtifactPackage>(PlatformCapabilities.ArtifactPackageRead,
            (_, _) => Task.FromResult(package));
        f.Runtime.RegisterCapability<JsonElement, ArtifactDocument>(PlatformCapabilities.ArtifactRead,
            (_, _) => Task.FromResult(document));
        var approvals = new List<Guid>();
        f.Runtime.RegisterCapability<JsonElement, ArtifactPackage>(PlatformCapabilities.ArtifactPackageDecide,
            (request, _) =>
            {
                approvals.Add(request.GetProperty("packageId").GetGuid());
                return Task.FromResult(package with { Status = "Approved" });
            });
        f.Runtime.RegisterCapability<StructuredArtifactDecisionRequest, ArtifactDocument>(PlatformCapabilities.ArtifactDecideV2,
            (decision, _) => { f.SubmittedDecisions.Add(decision); return Task.FromResult(document); });
        f.Runtime.RegisterCapability<JsonElement, JsonElement>(PlatformCapabilities.LlmChatStream, (call, _) =>
        {
            modelCalls++;
            var messages = call.GetProperty("messages");
            Assert.Contains("concise equivalent presentations", messages[0].GetProperty("text").GetString());
            Assert.Contains(content, messages[1].GetProperty("text").GetString());
            var review = new SemanticArtifactReview("accepted", "The owner, date and dependency are clear.", []);
            return Task.FromResult(JsonSerializer.SerializeToElement(new { role = "assistant",
                text = JsonSerializer.Serialize(review, JsonSerializerOptions.Web) }));
        });
        var host = new AgentTestHost(f.Agent, f.Runtime, f.Context.Identity,
            businessId: work.OrganizationId.ToString(), installationId: Guid.NewGuid().ToString());
        var submitted = new GenericResourceEvent(Guid.NewGuid(), DateTimeOffset.UtcNow, work, "package", package.Id,
            1, package.PackageType, "submitted", JsonSerializer.SerializeToElement(new { memberArtifactIds = new[] { documentId } }));
        var result = await host.DeliverEventAsync(WorkstreamEventNames.ArtifactPackageSubmittedV1, submitted, submitted.EventId);
        Assert.True(result.Succeeded, result.ToString());
        Assert.Equal(expectedCalls, modelCalls);
        if (expected == "accepted") Assert.Equal(package.Id, Assert.Single(approvals));
        else Assert.Empty(approvals);
        var actual = Assert.Single(f.SubmittedDecisions);
        Assert.Equal((documentId, revisionId, hash, expected), (actual.ArtifactId, actual.RevisionId, actual.RevisionDigest, actual.Disposition));
    }

    private sealed class Fixture
    {
        // Super Awesome Games, 2026-11-12: this terminal reply followed a submitted GDD
        // and Director feedback. Finalization then replayed the earlier submission three times.
        public const string IncidentBlocker = "The GDD is missing required creative sections; no document was submitted.";
        private readonly Guid _director = Guid.NewGuid(), _creative = Guid.NewGuid(), _project = Guid.NewGuid(), _team = Guid.NewGuid();
        private readonly Guid _session = Guid.NewGuid(), _document = Guid.NewGuid(), _revision = Guid.NewGuid();
        private readonly GameDirectorOperatingState _state;
        public readonly VideoGameDirectorAgent Agent = new();
        public AgentRuntimeContext Context { get; }
        public int ArtifactReads, Decisions;
        private static JsonElement E(object value) => JsonSerializer.SerializeToElement(value, new JsonSerializerOptions(JsonSerializerDefaults.Web));

        public AgentTestRuntime Runtime { get; } = new();
        public List<StructuredArtifactDecisionRequest> SubmittedDecisions { get; } = [];
        private readonly string _digest;

        public Fixture(bool accepted, string content = "## Gameplay\\nIncomplete")
        {
            _digest = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(content)));
            _state = new() { WorkstreamId = _project, TeamId = _team, CreativeDirectorEmployeeId = _creative,
                AcceptedVision = new(1, "pitch", "Approved game", Guid.NewGuid(), Guid.NewGuid(), new string('a',64),
                    Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), DateTimeOffset.UtcNow) };
            var document = new ArtifactDocument(_document, "GDD", "video-game.gdd.v1", "InReview", _revision, _revision, null, null, null,
                [new(_revision,1,null,content,_digest,accepted ? "Accepted" : "Submitted",DateTimeOffset.UtcNow,null,null)])
                { WorkstreamId = _project, TeamId = _team };
            Runtime
                .RegisterCapability<JsonElement, PersonalTodoDirectory>(PersonalTodoCapabilities.Read, (_, _) => Task.FromResult(new PersonalTodoDirectory([], _director)))
                .RegisterCapability<AgentOperatingStateReadRequest, AgentOperatingStateReadResponse>(PlatformCapabilities.AgentOperatingStateRead,
                    (r, _) => Task.FromResult(new AgentOperatingStateReadResponse(r.StateKey != VideoGameDirectorAgent.ProjectStateKey(_project,null) ? null :
                        new(Guid.NewGuid(),r.StateKey,"fixture",1,"Active",new Dictionary<string,string>(),[],"fixture",[],Guid.NewGuid(),E(_state),1,DateTimeOffset.UtcNow,DateTimeOffset.UtcNow))))
                .RegisterCapability<AgentOperatingStateWriteRequest, AgentOperatingStateResponse>(PlatformCapabilities.AgentOperatingStateWrite,
                    (r, _) => Task.FromResult(new AgentOperatingStateResponse(Guid.NewGuid(),r.StateKey,r.SchemaId,r.SchemaVersion,r.Status,r.SourceRevisions,
                        r.ConditionCodes,r.DecisionFingerprint,r.OpenCommitmentCorrelations,r.AttentionReviewId,r.Payload,1,DateTimeOffset.UtcNow,DateTimeOffset.UtcNow)))
                .RegisterCapability<JsonElement, ArtifactDocument>(PlatformCapabilities.ArtifactRead, (_, _) => { ArtifactReads++; return Task.FromResult(document); })
                .RegisterCapability<JsonElement,JsonElement>(PlatformCapabilities.LlmChatStream,(_,_)=>Task.FromResult(E(new {text=MissingCoverage(),role="assistant"})))
                .RegisterCapability<StructuredArtifactDecisionRequest, ArtifactDocument>(PlatformCapabilities.ArtifactDecideV2,
                    (r, _) => {
                        Decisions++;
                        SubmittedDecisions.Add(r);
                        if (r.Disposition is "accepted" or "accepted-with-findings")
                            document = document with { AcceptedRevisionId = _revision,
                                Revisions = [document.Revisions[0] with { Status = "Accepted" }] };
                        return Task.FromResult(document);
                    });
            Context = Runtime.CreateContext(identity: new(_director.ToString(),"Marcus",null,"Video Game Director",null,[],null,Guid.NewGuid().ToString(),"CEO"));
        }

        public async Task Configure() => Assert.True((await Agent.ExecuteCapabilityAsync(new(Guid.NewGuid(),AgentConfigurationCapabilities.Update,
            E(new UpdateAgentConfigurationRequest(new Dictionary<string,JsonElement> { ["llmProviderId"]=E(Guid.NewGuid()),["llmModel"]=E("review") }))),Context,default)).Succeeded);
        private static string MissingCoverage()
        {
            var missing = new { sufficient=false,passageIds=Array.Empty<int>(),reason="Describe the planned game and its acceptance methods." };
            return JsonSerializer.Serialize(new { summary="The GDD needs substantive planning coverage.",creativeIntent=missing,playerExperience=missing,gameplay=missing,
                presentation=missing,acceptanceCriteria=missing,constraints=missing,openDecisions=missing,scopeConcerns=Array.Empty<object>() });
        }

        public AgentCoordinationTurnRequest Request(bool finalization) => new(_session, 5, 4, "Develop creative direction and GDD", "Develop approved game", [],
            new(_director,Guid.NewGuid(),"Marcus","Initiator"),new(_creative,Guid.NewGuid(),"Naomi","Target"),finalization,
            [new(Guid.NewGuid(),0,_director,"Continue","Develop GDD",DateTimeOffset.UtcNow,
                new("video-game.creative-design.request.v1","1.0","pitch",1,true,E(new {}),"request")),
             new(Guid.NewGuid(),1,_creative,"Continue","GDD submitted",DateTimeOffset.UtcNow,
                new("video-game.creative-design.result.v1","1.0","pitch",1,true,E(new {pitchSha256=_state.AcceptedVision!.ArtifactRevisionHash,
                    documentId=_document,revisionId=_revision,revisionSha256=_digest}),"submission")),
             new(Guid.NewGuid(),2,_director,"Continue","Revise against retained findings",DateTimeOffset.UtcNow,
                new("video-game.creative-design.feedback.v1","1.0","pitch",1,true,E(new {}),"feedback")),
             new(Guid.NewGuid(),3,_creative,"Blocked",IncidentBlocker,DateTimeOffset.UtcNow)])
            { WorkContext = new(Guid.NewGuid(),_project,_team,null,null,null,null,_session,null,null) };
    }
}
