# 10 · AI integration, autonomous testing and scripting handoff

[Guide index](README.md) · [Notion source](https://app.notion.com/p/43d6c5aa6f3381e19378e7a53ad6e724)

**Begin with the command contract in A. Add an optional local MCP adapter only after direct C# tests pass.** The editor UI and an agent call the same validation, preview, commit and rollback paths. A project remains editable offline with no AI connection.

## 10.01 · Project memory and game specification

Store a human-editable brief with genre, original references, art direction, core loop, constraints, exclusions, project-defined target profiles, module versions, acceptance tests and decisions. Assign each requirement a stable ID and source revision. Surface conflicts before generation.

**Acceptance test** — Change the target camera in the brief. Identify impacted tasks and protected scenes without rewriting them automatically.

**Forma** — A stored brief can drift from the actual project. Pin the source revision, schema and approved decisions. Compare the brief with the current manifest and list disagreements before acting. Test a changed camera requirement against locked work.

## 10.02 · Capability registry and documentation

Every command declares its semantic version, parameter types, units, limits, required packages, side effects, outputs, diagnostic codes, example and test fixture. Generate searchable docs and an availability report from the registry. Missing modules include remediation instructions.

**Acceptance test** — Query a Core-only install. Scene inspection is available, water is unavailable and unsupported version requests return a structured explanation.

**Forma** — Registry entries can outlive a package reload. Discover only successfully initialized providers, advertise operation and schema versions separately and rebuild on reload. Run examples against the installed commands. Hide writes when compatibility is unknown.

## 10.03 · Scene awareness and spatial queries

Read document revision, hierarchy IDs, semantic roles, transforms, bounds, materials, components, constraints, dependencies and protected overrides. Page large results. Expose empty region, distance, overlap, line-of-sight, placement, fit and path tests. Distinguish broad bounds from detailed collision results.

**Acceptance test** — Find an empty patch beside a tavern. Check real clearance and door sweep. Return blocking object IDs for an oversized table.

**Forma** — An inspection result can become stale between pages. Stamp queries with scene and revision, include units, coordinate space and layer filters, and invalidate cursors on edit. Distinguish unloaded space from empty space. Test an additive unload during paging.

## 10.04 · C# API and local MCP bridge

Expose allowlisted inspect, plan, preview, apply, capture, test and rollback operations. Bind to a chosen project, verify request scope and revisions, process Unity object access on the main thread and use cancellable jobs. Log changes. Keep arbitrary shell execution, unrestricted paths and external publishing outside the bridge.

**Acceptance test** — Run the stepped door fixture via handles and via command API. Compare source records. A stale request, unsupported command or out-of-project write changes nothing.

**Prototype** — MCP is an optional external adapter. Keep the bridge local, explicitly enabled and scoped to one project. Queue main-thread jobs, pause during compilation or scene changes and journal request IDs. After a lost response, query the transaction before retrying. Test duplicate IDs with conflicting payloads.

## 10.05 · Blueprint interpreter and task orchestration

Map a brief to a dependency graph of bounded tasks. Store prerequisites, touched IDs, constraints, required capabilities, expected outputs, retry limits, checkpoint and evidence. Validate units and missing assets before placement. Resume from verified results when inputs match.

**Acceptance test** — Stop after building shells and resume. No duplicated rooms or tasks. A missing character rig blocks only animation-dependent work.

**Forma** — Retrying a partially applied generation task can multiply objects. Persist an input hash, target revisions, produced IDs and completion record. Reconcile the manifest after a restart. Invalidate dependent tasks only if a relevant output changed.

## 10.06 · Sandbox, comparison and intent preservation

Fork a disposable scene, stage generated assets separately and compare candidate designs by stable ID, screenshot, material count, performance and overrides. Merge chosen components only after revalidation. Highlight field conflicts when both author and agent edited the same source.

**Acceptance test** — Choose a roof from A and a window from B. Preserve an artist-locked handle. Reject a stale merge and recover the prior scene through one transaction.

**Forma** — A scene copy can still mutate shared materials. Create private copies for proposed asset edits, compare base, current and proposed values by ID and stop on conflicting fields. A rollback must also restore the previous output manifest. Test changes to the original during a preview.

## 10.07 · Visual inspector and references

Capture front, rear, side, plan, isometric, interior, player, day and night views using named camera poses. Include wireframe, object ID, depth, collision and lighting overlays where supported. Save image metadata, comparable crops and frame sequences. Flag uncertain aesthetic judgments for human review.

**Acceptance test** — Hide an exit behind a prop. A player-view ray and object ID capture identify the blocker. Reproduce the same view after correction.

**Integration** — Pixel comparisons can report false changes from temporal effects, fonts and renderer differences. Record renderer, frame, seed, exposure and viewport. Compare semantic masks and calibrated tolerances. Label a missing GPU capture unavailable and retain human review.

## 10.08 · Runtime inspector and troubleshooting

Expose selected actor state, graph transition history, targets, velocity, path status, animation, physics contacts, quest flags, errors and performance samples. Return an object ID, violated rule, evidence and proposed correction. Treat Play Mode overrides as temporary unless explicitly promoted.

**Acceptance test** — An actor appears to walk in place at a locked door. The trace identifies the blocked navigation link. Reset clears temporary changes.

**Forma** — Instrumentation can create the timing issue being investigated. Use bounded event buffers and opt-in samples. Associate data with frame, scene and actor revision. Compare tracing on and off, then verify an unloaded actor cannot receive an old inspector edit.

## 10.09 · Autonomous playtesting

Combine Edit Mode geometry tests, Play Mode scripted input, navigation probes and standalone smoke routes. Define explorer, completionist, beginner, speed, encounter, physics, random-input, multiplayer and performance profiles. Record seed, actions, expected predicates, screenshots and the shortest known failure sequence. Bound retries and mark timed-out tests inconclusive.

**Acceptance test** — Trigger a blocked spawn, unavailable quest item and camera clipping. Produce three reproducible reports. Rerun after fixes and retain previous evidence. A human reviews pacing and enjoyment.

**Integration** — A timeout or an unvisited branch cannot establish success. Separate Edit Mode, Play Mode and built-player checks. Report required versus visited states and exact failed predicates. Reproduce stochastic failures with recorded inputs and state snapshots. Stop at a declared search limit.

## 10.10 · Build evidence and handoff

Attach source revision, editor and package versions, changed IDs, scene paths, outputs, passing and failing checks, screenshots, benchmark settings and remaining limitations to each completed run. Give the next session a precise starting operation. Keep planned, implemented, tested and released statuses distinct.

**Acceptance test** — Hand the manifest to another session. It can locate the fixture, reproduce the failing test and identify what must remain unchanged.

**Forma** — Evidence can belong to a different build. Key results by package manifest, source hash, target, compiler settings, fixture and content revision. Invalidate only dependent claims after an edit. Verify a reopened report distinguishes stale evidence from a current failure.

## Unity references

[Unity Test Framework](https://docs.unity3d.com/6000.0/Documentation/Manual/com.unity.test-framework.html) · [Build reports](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/BuildPipeline.BuildPlayer.html) · [Domain reload](https://docs.unity3d.com/6000.0/Documentation/Manual/domain-reloading.html) · [AssetDatabase lifecycle](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/AssetDatabase.StartAssetEditing.html) · [Serialization rules](https://docs.unity3d.com/6000.0/Documentation/Manual/script-serialization-rules.html)

## First command contract to implement

| Proposed operation | Required data | Expected result |
| --- | --- | --- |
| scene.inspect | Scene ID, revision, optional role filter | Source objects, dimensions, IDs and supported capabilities |
| wall.create | Host transform, width, height, depth, materials | Wall ID, revision and mesh bounds |
| opening.create | Wall ID, local outline, through mode | Opening ID, stable point and edge IDs |
| opening.extrudeSegment | Opening ID, jamb edge ID, local interval, signed offset | New points, updated outline and clearance delta |
| document.preview | Proposed changes, expected revision | Diagnostics, affected IDs, old and new areas, visual diff |
| document.commit | Valid preview ID, matching revision and request ID | New revision, change set and Undo record |
| [test.run](http://test.run) | Fixture, seed, target and acceptance IDs | Pass, fail or inconclusive with evidence |

## Start here in a future scripting session

1. Read the hub and chapters 01 and 02. Check for a designated Unity project and existing package conventions. Use an isolated project if authorized. Do not assume any prior project still exists.
2. Confirm Unity and package versions. Choose the simplest supported wall representation and write the numerical tests before connecting handles.
3. Build the minimum package with a sample scene, a failing then passing rectangle test, a committed cut and a reversible stepped edit. Defer networking, generation services and optional integrations.
4. Verify Undo, invalid input, domain reload, prefab duplication, controller clearance and a clean player build. Record actual results and pending decisions under the matching IDs.
5. Stop at the first working slice for review before expanding the geometry scope.
