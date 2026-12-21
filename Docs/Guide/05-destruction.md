# 05 · Destruction, physics and interactive systems

[Guide index](README.md) · [Notion source](https://app.notion.com/p/43d6c5aa6f3381ca9047d7948a142d96)

**Stage D and optional advanced simulation · Depends on 01–03.** Start with a single pre-fractured wall. Separate cosmetic damage, structural connectivity and collision. Gameplay approximations must have explicit limits. Use event IDs so replay or network retries cannot apply an impact twice.

## 05.01 · Interaction and mechanisms

Describe hinges, sliding panels, drawers, lifts, ladders, cabinets, gates, switches and moving platforms with pivots, motion limits, prompts, locks and obstruction policies. Drive them through closed, opening, open, closing, blocked and unavailable states.

**Acceptance test** — Approach a powered door from either side. Interrupt motion with an obstacle and verify safe recovery and correct interaction prompts.

**Forma** — Two actors can request opposite motions in one tick. Use a single transition owner with explicit interrupt rules. Check the swept volume before advancing, release claims on cancellation and validate a power loss mid-motion.

## 05.02 · Visual logic and utilities

Connect typed events, predicates, timers and actions. Use ports for electricity, water, ventilation, fuel and conveyors. Recompute only affected networks and reject instantaneous cycles. Expose a live event trace and manual simulation controls.

**Acceptance test** — Disconnect a generator. Lights and lifts stop, an emergency circuit stays active and reconnection fires one restore event.

**Forma** — Distinguish connection topology from flow and signal state. Recompute affected islands, then propagate changes once per tick with cycle detection and bounded work. A disconnected backup battery must retain only its own downstream loads.

## 05.03 · Damage profiles and painting

Resolve a gameplay impact into local point, radius, strength, type and event ID. Accumulate damage per region with configurable resistance, decay and thresholds. Paint protected areas and layer materials such as plaster over stone. Route cracks, fracture, dust and sound through transitions.

**Acceptance test** — Repeated small hits affect one marked region. A larger event affects several. A protected support survives and replaying the same ID has no effect.

**Forma** — Streaming or replacement can invalidate triangle indices. Convert hits to stable surface regions and layer IDs before queuing. Store event sequence numbers with the affected revision. Test duplicate delivery after a save and a late impact on repaired geometry.

## 05.04 · Fracture authoring

Preview seeded brick grids, irregular cells, splinters, glass patterns and artist-drawn seams. Bake chunk IDs, cut surfaces, support contacts, mass estimates, material slots and simplified colliders. Check for slivers and disjoint fragments. Keep source edits reversible.

**Acceptance test** — Bake twice with the same inputs. Compare chunk IDs and total volume. Reject invalid fragments before publishing assets.

**Prototype** — A fracture library can generate thin, uncookable pieces. Preflight scale, winding, cap material, minimum volume and collider cooking. Merge slivers into a neighbouring chunk or use an intact staged swap. Test a thin jamb against a full wall.

## 05.05 · Runtime breach and debris

Begin with decals and staged swaps, then activate only nearby baked chunks. Remove blocked collision when the hole opens. Pool limited rigidbodies, sleep settled fragments and downgrade distant debris. Reserve runtime Boolean and voxel modes for measured prototypes.

**Acceptance test** — Open a passage and walk through it. Verify the same opening from behind and at distant LOD. Exhaust the debris pool without losing gameplay collision.

**Unity + Forma** — Rendering, colliders and navigation update on different schedules. Publish a breach revision at a physics boundary, replace the intact collider and verify with probes before allowing traversal. Keep a navigation blocker until its update completes. Cosmetic pool exhaustion cannot close the hole.

## 05.06 · Structural integrity and repair

Build a graph from supports, sockets and foundation anchors. After a break, traverse affected components to find supported sections. Optionally add authored capacity rules. Queue falling groups under a physics budget. Persist broken links separately from debris and support repair or regeneration.

**Acceptance test** — A roof with two valid supports remains after removing one and falls after removing both. Reset restores all original links and repair clears stale rubble collision.

**Forma** — A cyclic group can appear supported by its own members. Compute reachability from valid foundations only. Invalidate anchors in one batch before evaluating a cascade. Ignore decorative attachments. Test a floating ring, two supports and an unloaded foundation marked unknown.

## 05.07 · Physics and vehicles

Author joint limits, springs, hinges, pulleys, ropes, chains, fields, local gravity and buoyancy. Prototype a wheeled chassis with steering, seat and suspension sockets. Extend through providers for boats, trains, aircraft, bikes, hovercraft, mechs and spacecraft. Treat cloth and soft bodies as optional solvers.

**Acceptance test** — Run a suspension course, enter and leave the seat, break a joint and restore the vehicle. Changing visual detail preserves the physical assembly.

**Integration** — Joints and scripted transforms can fight. Give each body one owner per simulation step and transfer velocity explicitly on handoff. Specify the intended force model for each vehicle. Gate advanced solvers on stability tests at multiple fixed time steps.

## 05.08 · Runtime construction

Expose a constrained catalogue of preview pieces. Validate ownership, range, socket compatibility, overlap, support and resources before atomic placement. Store build, edit, upgrade, repair and demolition as events. A multiplayer authority repeats the checks.

**Acceptance test** — Two users reserve the same socket. Only one piece commits and only its owner pays. Removing the support triggers the configured collapse rule.

**Forma** — Preview validity can become stale before placement. Recheck socket revision, authority, overlaps and available inventory together. Commit cost and placement once per request ID. Roll back both on rejection or disconnect. Test two simultaneous placements.

## 05.09 · Simulation and replay

Provide Build, Simulate and Explore modes. Use a disposable copy for experiments. Record seed, events, version, snapshots and frame costs. Scrub from checkpoints and let the author keep selected transforms or a damaged variant with a conflict preview.

**Acceptance test** — Collapse a structure, retain one prop pose and reset. Only that pose changes in the source. Verify event outcomes rather than identical physics trajectories.

**Unity + Forma** — Manual physics simulation does not run the entire gameplay loop. Step a dedicated simulation interface and local physics scene together. Use Play Mode for systems requiring engine callbacks. Replay snapshots with tolerances and reset static listeners even when domain reload is disabled.

## Unity references

[Mesh collider restrictions](https://docs.unity3d.com/6000.0/Documentation/Manual/mesh-colliders-introduction.html) · [Collision baking](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/Physics.BakeMesh.html) · [Transform synchronization](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/Physics.SyncTransforms.html) · [Manual simulation](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/Physics.Simulate.html) · [PhysicsScene](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/PhysicsScene.Simulate.html) · [Domain reload](https://docs.unity3d.com/6000.0/Documentation/Manual/domain-reloading.html)
