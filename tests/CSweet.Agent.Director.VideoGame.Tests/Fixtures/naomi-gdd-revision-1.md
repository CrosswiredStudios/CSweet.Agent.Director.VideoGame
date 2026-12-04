Marcus, here is my initial game direction for **Prism Break**, drafted from the approved pitch. This is a **draft for your independent Director review**; it does not approve scope, claim build completion, playtest results, QA, profiling, or release readiness.

# Prism Break — Initial Creative Direction / Draft GDD v0.1

## 1. Working title and creative intent

**Prism Break** is a desktop-web Breakout-type arcade experiment whose primary product is **feel**. The game should give players a short, repeatable loop of aim, launch, ricochet, destruction, combo escalation, and board-clear payoff. The intended experience is:

> “Every hit feels bright, rhythmic, and rewarding. The screen responds to my play as if it is performing with me.”

The game should feel confident, playful, neon, and skill-forward. It is not a serious simulation, a narrative-driven game, or a mobile casual experiment. It is a short-session arcade PoC built to prove that a very simple core loop can feel deeply satisfying through juice, readability, and reactive procedural audiovisual feedback.

---

## 2. Player promise

The player promise is:

> The pure satisfaction of classic brick-breaking, amplified: every paddle hit, brick smash, and combo feeds a storm of procedural light and a chiptune score that plays itself in response to you.

The intended player experience is:

1. The player launches a ball from a paddle.
2. The ball breaks bricks and ricochets in ways the player can partially control.
3. Combos and cascades create escalating audiovisual intensity.
4. Power-ups and multiball create brief chaotic peaks, but never destroy readability.
5. Clearing a board produces a strong payoff and carries some score, streak, and music intensity into the next layout.
6. The next layout begins with a sense of rising momentum rather than a cold reset.

The key success experience is that a first-time player finds a single rally “feel-good” within roughly 30 seconds.

---

## 3. Target players

Primary target:

- Desktop web players.
- Arcade and retro enthusiasts.
- Short-session skill players.
- Players who enjoy immediate play, score-chasing, combo building, and expressive feedback.

Secondary expectation:

- Accessibility-conscious players who need readable motion, reduced intensity options, audio cues, and adjustable speed.

This is not aimed at mobile, touch, long-progression RPG, narrative, competitive multiplayer, or account-driven audiences.

---

## 4. Target platforms and deployment targets

Approved PoC target:

- **Desktop web only.**
- **Verification target: current desktop Chromium.**
- No other browser, device, OS, mobile, or touch certification is in scope.

Deployment assumption for PoC:

- The game is delivered as a browser-based desktop build.
- It should have instant start: no accounts, no launcher, no tutorial wall.
- The play surface is a single 2D screen with fixed side-on presentation.

There is no approved multi-platform rollout here. Desktop Chromium is the PoC validation target.

---

## 5. Genre, perspective, and spatial rules

- Genre: arcade action / brick-breaker / Breakout-type.
- Perspective: 2D single-screen.
- Camera: fixed side-on.
- No camera control.
- No 3D.
- No scrolling playfield unless later explicitly approved.

The game should remain spatially simple and legible. Visual spectacle must happen inside that fixed frame without breaking gameplay clarity.

---

## 6. Core gameplay loop

The intended MVP core loop is:

1. **Aim and launch the ball from the paddle.**
   - Player chooses the launch moment and initial trajectory.
   - This should feel like the first expressive action of the rally.

2. **Break bricks.**
   - Each hit should produce meaningful feedback.
   - Bricks should release stored light and sound as part of the theme.

3. **Ball ricochets and paddle tracks mouse.**
   - The player controls the paddle primarily with the mouse.
   - Keyboard movement is an accessible alternative, not a second primary platform.

4. **Trigger combos, power-ups, and cascades.**
   - Combos should feel like momentum, not mere score multiplication.
   - Power-ups should create short bursts of possibility.
   - Cascades should be readable even at peak intensity.

5. **Catch or lose the ball.**
   - Sticky paddle and multiball give recovery opportunities.
   - Losing the ball should still feel dramatic and visible, not opaque.

6. **Clear the board.**
   - Board clear should be the primary payoff beat.
   - Score, streak, and score-music intensity should carry into the next layout.

7. **Start the next layout.**
   - The next layout should feel like an escalation, not an unrelated reset.

The loop is intentionally small. Creative richness should come from feedback escalation, procedural audiovisual response, and escalating readability, not from added modes or systems.

---

## 7. Three creative pillars

### Pillar 1: Juice is the product

Impact feedback is not decoration. The headline feature is the feeling of hitting things.

Required juice categories:

- Particles.
- Screen shake.
- Hit-stop.
- Flashes.
- Trails.
- Combo callouts.
- Board-clear payoff.
- Reactive audio intensity.

Creative rule: every meaningful hit should have a visible and/or audible reaction. The quality of that reaction is the game.

### Pillar 2: Everything generated in code

Visuals and audio must be procedurally built at runtime.

This is a durable constraint:

- 100% code-generated graphical assets.
- 100% code-generated audio assets.
- No purchased or authored asset files.
- No image/audio asset pipeline for shipped content.

Layouts are hand-authored as design content, but the visual and audio material should still be generated procedurally unless an exception is explicitly approved by you.

### Pillar 3: Readable spectacle

Effects must never obscure the ball, paddle, or playfield.

This is the main creative constraint on juice. The game should look intense, but the player must always know:

- Where the ball is.
- Where the paddle is.
- Where remaining bricks are.
- What caused a hit.
- What power-up is active.
- What the score/combo state is.

If a beautiful effect hides the ball, it fails the pillar.

---

## 8. MVP gameplay scope

The MVP remains intentionally bounded:

- One mode.
- Approximately 10 hand-authored layouts across 3 difficulty bands.
- Core ball/paddle/brick physics.
- Wall-angle control.
- Combo system.
- Lives/score system.
- Win and lose states.
- Restart.
- Juice layer:
  - Particles.
  - Screen shake.
  - Hit-stop.
  - Flash.
  - Trails.
  - Combo callouts.
- Procedural chiptune:
  - Layered stems.
  - Reactive to combo.
  - Reactive to board-clear state.
- Power-ups:
  - Multiball.
  - Sticky paddle.
  - Laser.
  - Brick-spawn.
  - Extra-life.

Detailed mechanics, balance values, and level rules belong to the Game Designer. I will review against the pillars: readability, feel, escalation, and scope discipline.

---

## 9. Gameplay requirements and creative ownership boundaries

### Player controls

Required input model:

- Mouse paddle movement is primary.
- Keyboard movement is accessible alternate:
  - A/D.
  - Left/right arrows.
- Click or Space launches ball.
- R restarts.
- Esc pauses.

Creative intent:

- Mouse paddle should feel direct and tactile.
- Keyboard should feel playable but not necessarily the intended primary feel.
- Launch timing should feel like the start of a performance, not a mere start button.

### Ball and paddle

Creative expectations:

- Ball trajectory should have enough player agency to feel rewarding.
- Wall-angle control should allow skilled players to influence recovery and combos.
- The exact control rules are Game Designer-owned, but I require that the player never feels fully helpless after a reasonable paddle correction.

### Bricks and board state

Creative expectations:

- Bricks are the expressive material of the game.
- Destroying bricks should release light and sound.
- Layouts should create readable shapes and paths, not just random blocks.
- Board progression should produce visual escalation across the session.

Level and layout specialists own layout design; I review for difficulty pacing, readability, and thematic escalation.

### Combos

Creative expectation:

- Combo escalation should be legible and musically meaningful.
- Combo feedback should not rely on color alone.
- Combo intensity should affect visual density and audio layering.

Exact combo rules are Game Designer-owned.

### Power-ups

Creative expectations:

- Multiball: chaotic but readable; should feel like a crescendo.
- Sticky paddle: recovery and rhythm tool; should enable controlled relaunches.
- Laser: destructive catharsis; should not trivialize layouts or hide the ball.
- Brick-spawn: tension and visual complexity; must never make the playfield unreadable.
- Extra-life: forgiving but not a substitute for core readability.

Exact duration, spawn rates, stacking, and balance are Game Designer-owned.

---

## 10. Progression and “carry into next layout”

The approved pitch says that after clearing a board, **score, streak, and score-music intensity carry into the next layout**.

For creative purposes, that means:

- Clearing a board should not reset the session’s emotional temperature to zero.
- The next layout should begin with a sense of continuation.
- Music should remain in a higher-energy state or decay toward a baseline, depending on design choices.
- Score/streak carry rules must be designed carefully so they create anticipation rather than punishing early failure.

The precise carry system is Game Designer-owned. I require it to preserve momentum without making early layouts feel disconnected or later layouts feel unearned.

---

## 11. Accessibility and UX direction

Accessibility is not a late add-on here. It supports the readability pillar.

Required accessibility direction:

- Colourblind-safe palettes.
- Ball trail plus audio pitch cue for ball state.
- Reduced-motion toggle.
- Reduced-flash toggle.
- Adjustable game speed.
- Volume separation:
  - Music.
  - SFX.
- Visible score.
- Visible combo readout.

UX direction:

- Instant start.
- No accounts.
- No tutorial wall.
- Diegetic on-ramp.
- First session should be understandable through play, not instructional text.

Exact UX implementation is specialist-owned, but I will review for:

- Whether the ball remains findable.
- Whether effects remain intense when reduced-motion or reduced-flash is enabled.
- Whether adjustable speed changes gameplay and presentation consistently.
- Whether accessibility options preserve the core promise.

---

## 12. Art and visual direction

Desired visual identity:

- Procedural neon-vector / pixel-hybrid look.
- Tight palette.
- High contrast.
- Glow and bloom-style effects.
- Strong silhouette clarity.
- Clean score/UI layer.
- Visual language tied to a dormant prism-engine awakening and stored light being released.

Visual rules:

- The ball must remain the highest-priority readable element.
- The paddle must remain clear against any background or power-up effect.
- Remaining bricks must remain visible during intense cascade states.
- UI must not compete with the playfield unless the moment is explicitly a board-clear payoff.

Art Directors own visual specifications, palette values, particle look development, and presentation implementation. I review against readability, theme, and juice pillars.

---

## 13. Audio and chiptune direction

Desired audio identity:

- Chiptune.
- Square/triangle/noise voices.
- Composed and sequenced in code.
- Reactive to play state.
- Layered stems that respond to combo and board-clear state.

Creative requirements:

- The music must read as intentional music, not noise.
- It should respond clearly to:
  - Launching the ball.
  - Hitting bricks.
  - Combo escalation.
  - Board clear.
  - Power-up activation.
  - Losing the ball.
- It should support short-session satisfaction.
- It should avoid becoming chaotic or unidentifiable at high intensity.

Important open creative question:

- The pitch notes that “award-winning” or high-quality audio is subjective and needs an explicit quality bar agreed with you.

My recommended acceptance gate, as a creative recommendation only:

> After a short session, the reviewer should be able to describe the music’s character, recognize at least one recurring musical idea or rhythmic pattern, and confirm that intensity changes were understandable in response to play.

This is not approved acceptance unless you set or approve it.

---

## 14. Theme, world, narrative premise, and tone

Theme:

- A dormant prism-engine awakens.
- Each shattered block releases stored light and sound.

Narrative premise:

- Minimal narrative framing only.
- Story exists to justify the audiovisual spectacle.
- No cutscene burden, no story progression system, no narrative UI.

Tone:

- Exuberant.
- Neon arcade.
- Confident.
- Playful.
- Technically flashy but legible.

The theme must serve the juice. If narrative framing starts to compete with immediate play, it should be reduced.

---

## 15. Success criteria and prototype hypotheses

These are acceptance hypotheses, not results. A written plan is not a playable build.

### Criterion 1: First rally feels good within about 30 seconds

Planned evidence:

- First-time player in Chromium.
- Observe initial launch and short rally.
- Collect post-play note or reaction.
- Look for player satisfaction, repeat launching, or spontaneous attempt to continue the rally.

Not acceptable evidence:

- A document saying it should feel good.
- A code implementation note.
- A technical smoke test.

### Criterion 2: Playfield stays readable at maximum effect intensity

Planned evidence:

- Hardest layout with maximum juice, power-ups, and board-clear intensity.
- Playtest observation.
- Post-play readability check:
  - “Where is the ball?”
  - “Where are the remaining bricks?”
  - “Which effect happened last?”
  - “Could you see the paddle clearly?”

### Criterion 3: Procedural soundtrack reads as intentional music

Planned evidence:

- Session audio capture.
- Director or reviewer listening test.
- Confirmation that the music has:
  - recognizable rhythmic/musical character,
  - understandable intensity changes,
  - a non-noisy high-intensity state.

Quality bar still needs your explicit agreement.

### Criterion 4: Runs smoothly and is playable in current desktop Chromium

Planned evidence:

- Build running in current desktop Chromium.
- Keyboard and mouse input working.
- Pause, restart, and core session flow functioning.
- Observational smoothness in play.

Constraint conflict to resolve:

- The pitch explicitly says **no profiling or stress testing**.
- “Runs smoothly” still needs an accepted non-profiling verification method.

### Criterion 5: Accessibility options preserve playability and readability

Planned evidence:

- Reduced-motion mode.
- Reduced-flash mode.
- Colorblind-safe palette.
- Ball trail and audio pitch cue.
- Adjustable speed.
- Volume separation.
- Visible score and combo.

---

## 16. Approved constraints and guardrails

These are constraints from the approved pitch. They should remain intact.

### Platform and device constraints

- Desktop web only.
- Verification target: current desktop Chromium.
- No mobile.
- No touch.
- No other browsers.
- No other devices.
- No multi-browser or multi-device certification.

### Gameplay and product constraints

- No 3D.
- No multiplayer.
- No accounts.
- No monetisation.
- No analytics.
- One mode.
- Approximately 10 hand-authored layouts across 3 difficulty bands.
- Core MVP systems and juice only.

### Asset strategy constraint

Durable constraint:

- 100% code-generated graphical assets.
- 100% code-generated audio assets.
- No purchased or authored asset files.

This is not a temporary style preference; it is an explicit asset strategy.

### Testing constraint

- No profiling.
- No stress testing.

This means any acceptance method for “smoothness” must avoid those activities unless you change the constraint.

### Budget and time constraints

Recorded status:

- No stated budget cap.
- No stated time constraint.
- No external deadline.

Important:

- “No budget or time constraints” does not mean unlimited resource requests or unlimited scope.
- Scope remains bounded by the approved MVP.
- Resource planning still needs your and the Producer’s authority.

### Engine, language, library, or runtime decision

- Engine/language/library choice is deferred to the Technical Director.
- No engine preference has been given.
- I am not recommending an engine here.

---

## 17. Technical/resource constraints relevant to creative direction

I do not have authority to approve the engine or technical architecture, but I can state the creative requirements the runtime must ultimately support:

- 2D desktop web execution.
- Low-latency mouse and keyboard input.
- Precise arcade collision and rebound behavior.
- Dynamic particle rendering.
- Glow/bloom-style presentation or convincing equivalent.
- Code-generated graphics.
- Code-generated audio.
- Reactive music/sound layering.
- Accessibility toggles affecting:
  - motion,
  - flash,
  - speed,
  - audio volume,
  - visual palette.
- Current desktop Chromium target.

The Technical Director needs to provide feasibility and runtime recommendation. Until that recommendation exists, any completion forecast will remain rough and uncertainty-heavy.

No named staffing, budget, or calendar constraints are recorded in the supplied pitch.

---

## 18. Risks and mitigations

### Risk 1: Juice overwhelms readability

Likely failure:

- Ball is hidden.
- Bricks disappear under effects.
- Player cannot tell what hit what.
- The game looks spectacular but feels confusing.

Mitigations:

- Reduced-motion and reduced-flash toggles.
- Playfield readability gates.
- Effect priority rules:
  - ball visibility is highest priority,
  - paddle visibility is second,
  - remaining brick visibility is next,
  - decorative spectacle comes after.
- Playtest readability checks.

### Risk 2: Audio becomes noise rather than music

Likely failure:

- Combo layers stack chaotically.
- Chiptune becomes a pile of beeps.
- Intensity increases but musicality decreases.

Mitigations:

- Define an explicit audio quality bar with you.
- Use layered stems with intentional musical roles.
- Cap or duck layers at peak intensity.
- Preserve a rhythmic pulse or recurring motif.
- Conduct listening review before accepting audio.

### Risk 3: Scope creep via effects and power-ups

Likely failure:

- More layouts, more modes, more power-ups, more visual systems.

Mitigation:

- Keep effects and systems inside MVP bullets.
- Every added effect must support Juice or Readability.
- Any addition outside MVP bullets needs your approval.

### Risk 4: Performance acceptance conflict

Likely failure:

- The success criterion says “runs smoothly,” but profiling and stress testing are prohibited.

Mitigation options:

- Agree an observation-based Chromium playtest method.
- Use simple non-profiling runtime observations if you approve them.
- Defer performance confidence to Technical Director feasibility guidance.

### Risk 5: Carryover creates imbalance

Likely failure:

- Score/streak carry makes early play too forgiving or later layouts too punishing.

Mitigation:

- Game Designer to define carry rules.
- Creative Director review for momentum and fairness.
- Playtest evidence across difficulty bands.

---

## 19. Unresolved decisions

These should remain explicit until decided by the appropriate owner.

### A. Engine/runtime choice

Owner:

- Technical Director feasibility recommendation.
- You approve or reject the technical direction.

Creative Director position:

- No engine preference.
- Must meet approved desktop Chromium, code-generated assets, juice, audio, and accessibility needs.

### B. Explicit audio quality bar

Owner:

- You decide the quality bar.
- Creative/audio specialist proposes test method.

My current recommendation:

- Reviewer must perceive intentional musical structure and understandable intensity changes.

### C. Performance acceptance method without profiling or stress testing

Owner:

- You, likely with Technical Director input.

Open question:

- What evidence counts as “runs smoothly” when profiling and stress testing are excluded?

### D. Exact combo and carryover mechanics

Owner:

- Game Designer.
- Creative Director review.

Required creative outcome:

- Escalation without unreadable chaos.
- Carryover momentum without unfair advantage or punishing loss.

### E. Exact visual palette and effect appearance

Owner:

- Art Director.
- Creative Director review.

Required creative outcome:

- Tight, high-contrast, neon/pixel-hybrid look that stays readable.

---

## 20. What I would consider accepted creative scope for PoC

The creative scope I am treating as current and bounded:

- Single arcade mode.
- Desktop web.
- Chromium verification.
- One ball/paddle/brick core.
- ~10 layouts across 3 difficulty bands.
- Power-ups limited to the approved list.
- Juice layer focused on the approved effect categories.
- Procedural visual and audio generation.
- Procedural reactive chiptune.
- Accessibility options required by the pitch.
- No accounts, monetisation, analytics, mobile, multiplayer, 3D, or non-Chromium certification.
- No profiling or stress testing.
- No external deadline.

Anything beyond that is outside current approved creative scope unless you explicitly approve it.

---

## 21. Director direction summary from the supplied pitch

The pitch’s direction, as I understand it, is:

- Build a Breakout-like desktop web PoC.
- Make juice the product.
- Generate all audiovisual assets in code.
- Keep spectacle readable.
- Use procedural reactive chiptune.
- Support accessibility.
- Ship only to desktop Chromium.
- Do not add mobile, touch, other browsers, 3D, multiplayer, accounts, monetisation, analytics, profiling, or stress testing.
- Use no external deadline.
- Defer engine choice to Technical Director.
- No budget or time constraints are recorded.

I am treating that as the stable foundation for the PoC creative direction.

---

## 22. One short decision I would like from you

How should we judge **“runs smoothly”** when profiling and stress testing are excluded?

**A. Observed Chromium play only** — simplest evidence, but it is subjective and depends on your judgment while playing.  
**B. Non-profiling observation checklist** — clearer acceptance evidence, but it needs a little more review time to define and use.

**Impact for you:** your choice decides what evidence will count as acceptable performance in the PoC, and whether you will mainly rely on your own Chromium play experience or review a more structured non-profiling checklist.