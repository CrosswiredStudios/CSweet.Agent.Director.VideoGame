# Director 0.23.0

[Version 0.23.0](releases/0.23.0.md) uses SDK 5.80.0 for shared ticket discussions and recovery within existing permissions.

[Version 0.22.0](releases/0.22.0.md) carries the recorded pitch approval into planning. With Headquarters supporting Work Management Contracts 5.35.0, the Director can withdraw its own unanswered request through the existing decision request grant when the exact approval settles the whole question.

[Version 0.21.1](releases/0.21.1.md) Bind owner questions to the affected work with SDK 5.76.0. Keep unrelated reminders with the team and preserve completed work when reports are replayed.

[Version 0.21.0](releases/0.21.0.md) · The Director checks the approved pitch inside a production bundle and asks the owner once to correct a duplicate requirement. The Director also verifies a nominated repository deployment against its current development site and completed evaluation.

[Version 0.20.0](releases/0.20.0.md) · The Director uses the affected ticket's requirements and can clarify an earlier QA direction after a tooling review.

[Version 0.19.1](releases/0.19.1.md) · The Director spells out production brief and review requirements, accepts concise documents that meet the approved scope, and checks that draft corrections belong to the original review.

[Version 0.19.0](releases/0.19.0.md) · The Director offers the Producer a catalog of milestones and reviews its selection against the accepted scope. The proposal limits manager approval to selected routine milestones. Public launch remains an owner decision.

Use with Producer 6.35.1 and Work Management Contracts 5.27.0.

Install this update before Producer 6.31.1 to let the manager reassess a returned QA staffing request on the original blocked task. The manager checks the current draft and outstanding QA responsibility before requesting a correction. [Release notes](releases/0.18.1.md)

New projects track the repository pipeline through Project Delivery. Tool and library use requires owner approval or explicit software delegation. Certified provider setup instructions apply only to legacy projects.

Marcus can resume a returned staffing revision under the existing manager recovery process. [Release notes](releases/0.16.6.md)

When Marcus's project identity or baseline document review comes back malformed, he tells the model exactly what was wrong and asks once for a corrected answer. [Release notes](releases/0.15.6.md)

Run `dotnet test -c Release --filter Category=AgentHarness` from the repository root to exercise the Director's review of a Producer pitch. The cases cover approved pitch recovery, a licensing choice and a mismatched brief hash. They use a scripted model and platform through the packed `CSweet.Agent.Testing` host. Standalone restore requires `CSweet.Agent.SDK` and `CSweet.Agent.Testing` 5.76.0 and `CSweet.WorkManagement.Contracts` 5.35.0. [Pilot measurements](docs/pitch-review-harness-pilot.md) · [Release notes](releases/0.14.3.md)

# Director 0.14.2

Recorded requirement decisions complete the Director’s answer commitment while their scoped directions remain in force. See the [0.14.2 release notes](releases/0.14.2.md).

Staffing judgments retain full explanations and required corrections. Initial coverage follows
approaching work without historical-velocity or default-team requirements. Accountability describes
responsibility; permissions, staffing and spending retain their separate platform authority.

Current blocked-operation facts (`work.recovery.read.v1`) and `work.recovery.changed.v1` wake
recovery without treating historical denial text as current authority. Read-only planning findings
use `work.issues.propose.v1` for the current owner to decide through
`work.issues.proposal.decide.v1`. Independent project and planning-context continuations still run
when another fails, while preserving the failure for diagnosis. These interactions grant no new
editing, staffing, spending or scope authority.

Shared SDK manager recovery discovers blocked work on current directly reporting boards, creates a durable review commitment and binds justified retries to the retained task and revision. Communication mentions wake discovery; normal attention reviews recover missed notifications. No permissions or approvals are inferred from a mention. See [release notes](releases/0.14.1.md).

# Video Game Director 0.8.3

Staffing review decides whether the exact submitted package can proceed. A justified capacity gap
does not approve a different role or a package that still needs corrections. Required changes return
to the Producer, while hiring and spending retain their separate authorization.

GDD review evaluates substantive coverage across prose, tables, alternative outlines or other readable structures. It uses evidence-backed model judgments rather than heading or length gates, while code binds the decision to the exact authorized revision. Finalization retains the latest blocker; an explicit retry relays retained feedback after a typed generation failure. Uses `CSweet.Agent.SDK.VideoGame.Contracts` 1.1.0 and Creative Director 4.1.4. Publish the contracts package first, then update both agents through published releases and Installed Agents.

## Video Game Director 0.6.7

When Naomi's creative review of the production brief uses up its attempts, Marcus asks the owner how to continue (retry the review, ask Gabriel to revise the brief, or keep it paused) instead of leaving the review blocked.

## Video Game Director 0.6.6

Request ownership is read with the SDK's `AgentModelJson`, so an invalid owner or reason is corrected in the same conversation instead of failing the request. A Creative Director that appends the exact reason to an incomplete review (" Reason: ...") is still retried, and the reason is shown in the retry and in the final blocked status.

## Video Game Director 0.6.5

Uses the optional `CSweet.Agent.SDK.VideoGame.Contracts` 1.0.0 NuGet package for the shared video-game contracts instead of compiling its own `extensions/video-game/VideoGameContracts.cs` copy.

## Video Game Director 0.6.4

Every leadership handoff the Director starts now has an owning card on the game board: the production brief, the creative review, the build-capacity request and the toolchain feasibility review, alongside the proposal and the design document. A handoff that is waiting on someone shows who and why; a failed one is Blocked with Retry.

The game board now opens before the project proposal starts even when the first hires arrive within seconds of the team approval: opening is retried inside the same pass, and the reason is reported when it still cannot open. The pitch and staffing-plan cards are found by the ids the Director already records, so they join the board for games started from chat.

The design-document commission to the Creative Director now has an owning card, "Get the game design document from the Creative Director", made with the SDK's `TrackedCollaboration` helper (SDK 5.15.0) and shown on the game board. A blocked collaboration card returns to the queue as soon as a turn arrives on its collaboration. A status answer now names blocked leadership work.

The proposal collaboration on the game board now has an owning card on the Director's agenda, "Get the Producer's project proposal approved", bound to the board and the exact session. The card is Blocked while the collaboration is blocked; moving it back to To Do, or updating the Producer, asks the Producer for a fresh proposal through the platform's board recovery. The board is named after the game, with the pitch document label and quotes removed.

The Director opens the game's one board as soon as the studio team is approved, before the project proposal. The Producer's project proposal then runs as a collaboration on that board, and the platform hands the board to the Producer when the approved project asks for its board. Two team-scoped grants are new: `work.board.create` and `communication.coordination.start-board.v1`. Without them the previous chat collaboration continues unchanged.

Project-proposal failures now retain a visible, manager-owned wait. A previously rejected field becoming accepted by the current granted broker contract permits one journaled resume of the same collaboration. Duplicate wakes, unchanged failures and lost resume responses preserve its pitch, team, proposal identity and retry boundary. Existing proposal receipts are recovered before considering submission recovery. Uses SDK 5.12.0 and Work Management Contracts 5.3.0.

Attention reviews recover the retained legacy four-draft Producer block after an upgrade. Recovery verifies current participants, project/team, accepted pitch/GDD, latest submitted brief and exact independent findings; respects pending/paused decisions; journals one idempotent resume; and relays a bounded correction in the resumed Director callback. Already structured or exhausted corrections remain subject to their existing limits. A queued resume rechecks the current draft before acting.

Production reviews relay candidate-bound correction receipts with stable creative finding IDs. Existing concrete review findings can receive a bounded correction without inventing an owner decision; further correction requires evidenced progress and remains subject to the Producer's allowance. Blocked refinement retains a specific manager-recovery explanation.

New compact briefs link one project-owned `video-game.production-sources.v1` document. Before creative review and acceptance, the Director verifies its exact project/team, original pitch/GDD identities, accepted revisions, hashes and full contents. Source acceptance certifies that provenance only; it does not amend scope. The source evidence and brief are accepted independently and included together in downstream planning. Existing source appendices remain supported.

Update together with Producer 6.2.0 and Creative Director 4.1.0 through published releases and Installed Agents. No new permissions are requested.

Approved-project requests retain the exact pitch and project context through SDK tracked delegation. Creative direction goes to the Creative Director; staffing, technical coordination and sprint delivery go to the Producer. Platform administration installs and certifies build capacity. Decision replies are reconciled with the recorded widget decision and never become creative assignments or new approvals.

Route post-pitch creative work through SDK tracked delegation. Require exact Naomi creative review before production-brief approval, resume durable coordination after review, and publish production profile 8 with Creative Director task eligibility. Retain exact CEO pitch approval before leadership hiring.

CEO communication and material business decisions belong to the Video Game Director. Specialists preserve independent discipline evidence; no role may manufacture another role's acceptance.


`CSweet.Agent.Director.VideoGame` / `com.csweet.video-game-director` version **0.19.1** is the business-wide video game leader, reporting to the CEO. The Chief of Staff recommends this role first for a game studio.

## Responsibilities and approval flow

1. Work with the CEO on the high-level concept, audience, platforms, technical constraints, budget, non-goals and success criteria.
2. Create an official game pitch and submit its exact revision for CEO approval. Delegated involvement never bypasses pitch approval.
3. Recommend one shared Creative Director and one shared Producer, both reporting to the Director. Reuse the studio leadership and team across approved games.
4. Review the Producer's project-foundation proposal against the accepted pitch. Request corrections or escalate material changes. The Producer owns delivery and boards; the Director remains the formal studio-team lead and resource approver.
5. Commission the Creative Director's GDD, review its exact revision, and request bounded revisions when necessary. Pass the accepted pitch and GDD to the Producer for production planning.
6. Review subordinate staffing, planning, milestones, risks and decisions throughout the portfolio. Publication and launch retain their separate human approval gates.

Each concept has independent durable state. Project-scoped work uses its explicit workstream; a conversation with multiple games asks for a game selection when ambiguous. Background tasks retain their original concept or project context. Coordination, document creation and decisions use persisted evidence and stable idempotency keys.

## CEO reporting

After the first pitch approval, Marcus sends messages when project phases, approvals, status, team evidence or sprint reviews change. Attention reviews recover missed changes. No reporting setup is needed.

Use `report now` for an immediate update or `send me a report document` for a one-time document. To change future delivery, use `report format: documents`, `report format: both` or `report format: messages`. Existing explicit schedules and on-request preferences remain supported. Use `reports at milestones` to resume change-driven delivery.

## Contract and authority

The manifest provides `game-direction.game-vision.v1` and `management.check-in.v1`, subscribes to lifecycle, communication, coordination, artifact, workforce and management events, and ships immutable `video-game-production.v2` profile version 7. It requests brokered model, state, documents, personal agenda, project, team, resource-change and management capabilities. These declarations request authority; the host still validates grants and exact approval bindings. No credentials or direct web access are requested.

## Verification and release

```powershell
dotnet test -c Release -p:UseLocalCSweetAgentSdk=false -p:UseLocalCSweetWorkManagementContracts=false -p:UseLocalCSweetMemory=false
dotnet run --project src/CSweet.Agent.Director.VideoGame -c Release --no-build -- --self-test
dotnet pack src/CSweet.Agent.Director.VideoGame -c Release --no-build --no-restore -o .artifacts/packages
```

CI verifies extension hashes, public package dependencies, tests and identity. `agent-release.yml` builds the reviewed `.csab` release through `scripts/pack-csab.py`. Deploy through published releases and Installed Agents. This is a fresh-install role split; no persisted Creative Director state is migrated and no installed payload is patched.

## Initial pitch recovery (0.1.1)

The Director saves the CEO source and pitch task before generating the official pitch. The task
can resume after a provider/document interruption without asking the CEO to repeat direction;
cached drafts and stable document keys prevent duplicate documents. A current authorized source
read is required. Exact CEO document approval still gates the shared Creative Director and Producer
recommendations. Attention review wakes legacy 0.1.0 tasks that waited for another chat message.
Portfolio review tasks retain
both source conversation and message references.

## Sequential onboarding and upgrade recovery (0.1.3)

`HandleOnboardedAsync` asks only about collaboration. Its answer leads to
`InitialGameDirectionPrompt`: the kind of game, player experience, deployment platforms,
technical choices, budget and other constraints. `PersistPitchAsync` creates and submits
the Official Game Pitch to the CEO; an accepted exact revision gates `EnsureStaffingTodoAsync`
and the shared Creative Director/Producer proposal. Specialist staffing follows the approved
requirements and the Producer's planning, rather than an unconditional catalog roster.

The platform's `ExecutiveDecisionService.CreateAsync` supersedes an agent's previous ordinary
question in the same conversation. Releases 0.1.0â€“0.1.2 asked reporting immediately after
collaboration, superseding discovery before the CEO could answer. `ContinueDirectorOnboardingAsync`
repairs that saved state during attention review.
It preserves confirmed preferences, skips unfinished reporting questions,
and restores collaboration or game discovery according to the saved involvement preference.
`OnboardingFlowVersion` and stable message/question keys prevent repeated upgrade prompts.
`ReportMilestoneChangesAsync` tracks delivered changes across restarts. No new capabilities are needed.

`PitchContinuationTests` models the platform's question supersession and verifies fresh
onboarding in all involvement modes, existing-install recovery, exact CEO document approval,
and the subsequent two-role hiring proposal. Update through Installed Agents; no rehire or
manual database repair is needed.

## Identity

Marcus Vale is the Video Game Director. His portrait uses the rosterâ€™s softly sculpted clay-like style, with a midnight-teal blazer and teal-gray background. Branding assets live in `assets/branding/`; the manifest links to published repository assets and the app includes an offline copy.

Director follow-through resolves business scope, resources and portfolio priorities. Authenticated project leads use SDK interactions; unsupported raw coordination cannot create a CEO decision. SDK delegation cancellation stops tracking only and does not withdraw another owner's executable work.

## Existing project onboarding

Recognize explicitly selected imported games from current owner-accepted project profiles. Retain the imported project ID through the Director/Producer foundation and approved staffing handoff. Preserve normal exact pitch, creative-review, staffing and project-setup decisions; do not create a duplicate game project.

## Planning and runner flow (0.4.2)

Rename the build-runner choice to Authorize build-runner setup and explain that recording direction does not install or certify capacity. Link setup follow-through to Build runners with the exact business selected. Pausing keeps build work paused; custom answers do not imply setup authorization.

Existing readiness discovery still checks actual certified provider/image eligibility before reporting capacity. Platform administration must install the provider and review/certify the exact environment. The matching C-Sweet UI change recognizes authorized business deep links; no new agent capabilities or grants are requested.

Project build capacity uses durable resource fulfillment. The Director delegates the requirement
to technical leadership; the Technical Director requests a project-scoped exact plan; the Producer
reviews it within current authority. Published provider installation and real certification run
as host-owned work. Resource-change events wake continuation; attention reads recover missed wakes.
An approval is not a completed installation or a passing build.

## CI dependency fallback

GitHub Actions uses the pinned SDK and WorkManagement.Contracts versions from NuGet when available.
An unpublished version is packed from its reviewed full commit in `build/ci-dependencies.json`.
Update that commit pin together with any SDK or contracts dependency bump; CI rejects mismatched versions.
Packages stay local to the job and are never pushed to NuGet. The job summary and dependency-provenance
artifact record origins, source commits and SHA-256 hashes. Private source repositories require the optional
`CSWEET_DEPENDENCY_READ_TOKEN` Actions secret with read access to the dependency repositories.
Run `python3 scripts/test-ci-dependencies.py` for the offline resolver regression tests.

Bundled extension text uses LF checkout bytes pinned in `.gitattributes`. After an intentional
extension edit, refresh the matching SHA-256 in `extensions/video-game/extension.json` and run
`python3 scripts/verify-bundled-extension.py --self-test`. CI and release jobs verify exact bytes;
line endings and unexpected source edits cannot bypass provenance checks.

## Project pipelines (0.17.1)

Offer the current development build on explicit project requests. Keep verified gameplay invitations separate. Review `platform.pipeline.read.v1` when updating the installation.
