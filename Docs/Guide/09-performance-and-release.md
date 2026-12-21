# 09 · LOD, performance, baking and release engineering

[Guide index](README.md) · [Notion source](https://app.notion.com/p/43d6c5aa6f33814ea41cf3baf829270a)

**Instrument in A · Optimize in C–E · Verify in G.** Forma has no fixed device, resolution or frame-rate target. Each consuming project defines supported platforms, renderer, graphics API, quality, resolution, frame budget and memory limits. Without a profile report measurements only.

Select fixtures by workload. Profile static rendering, active simulation, streaming and editing separately. Record hardware as test metadata only. Compare like-for-like baselines and never extrapolate one run to another platform.

## 09.01 · LOD generator and protection painting

Build a Unity LODGroup from authored or simplified meshes. Start with indicative triangle ratios of 100%, 50%, 16% and 3%. Select transitions by projected height with preview cameras, hysteresis and optional crossfade. Protect borders, UV seams, silhouettes, rig weights and painted detail. Report unreachable targets instead of closing a window.

**Acceptance test** — On a 50k-triangle fixture compare 25k, 8k and 1.5k targets. Orbit, change FOV and walk through a doorway. Capture actual triangle counts, transition artifacts and unchanged collision.

**Unity + Forma** — LODGroup handles renderer selection. Mesh reduction and protected edges need a separate generator. Validate screen-height ordering, shader fade support and transition overlap. If a simplification breaks a protected edge, retain the previous valid tier and report the achieved ratio.

## 09.02 · Architectural and damage-aware LOD

Resolve structural shape first. Remove handles and hidden furnishings, merge trim and bake window detail where visibility allows. Apply a damage mask or alternate shell keyed by structural revision. Invalidate changed chunks and use a conservative fallback during regeneration.

**Acceptance test** — Break a wall, move through all detail tiers and reload the cell. The missing wall never returns visually and the player path stays open.

**Forma** — A stale intact proxy can seal a newly broken wall at distance. Invalidate upward through the cluster tree on the damage event. Keep the damaged child visible until a matching revision is ready. Never change collision solely because a camera crossed a threshold.

## 09.03 · HLOD and impostors

Cluster compatible static objects by cell, material and visibility. Generate block proxies, then distant views with multi-angle colour, alpha, normal and depth captures. Respect changing doors, silhouettes and parallax limits. Keep proxies until a detailed cell is ready.

**Acceptance test** — Fly from skyline to street. Record transition costs, texture memory and draw submissions. No blank frame, duplicate building or stale silhouette at handoff.

**Research** — A block proxy can draw unloaded houses, duplicate shadows or omit moving doors. Include static geometry only and let one representation own each visibility pass. Compare all viewpoints during asynchronous replacement. Defer impostors on assets with unacceptable parallax.

## 09.04 · Visibility and occlusion

Combine frustum and distance tests, authored room portals, occlusion data and interior visibility. Maintain conservative bounds for doors, mirrors and breaches. Expose visibility heatmaps and a culling-disabled comparison route.

**Acceptance test** — View a furnished room through an opened door and then through a breach. Both reveal the room without making an off-screen gameplay actor stop updating.

**Unity + Forma** — Unity baked occlusion cannot anticipate arbitrary breaches. Exclude removable surfaces from permanent occluders. Use conservative portal visibility and retain an always-visible fallback for unresolved connections. Compare distant interiors with baked occlusion disabled after opening a wall.

## 09.05 · Instancing, batching and atlases

Group repeated props by mesh, shader, material and compatible variation data. Compare instancing, static batching and cell-local combining using the active render pipeline. Avoid grouping objects with different lifetimes. Check atlas padding and mip bleed.

**Acceptance test** — Render a seeded grove with and without the chosen optimization. Retain photographic comparisons, CPU and GPU timings, draw counts and memory. Reject regressions on the target device.

**Integration** — SRP Batcher compatibility changes whether instancing is selected. Inspect actual draw events in each pipeline. Benchmark a representative material variation set before altering shaders. Do not disable batching globally for a single prop family.

## 09.06 · Collision authoring

Fit primitives, compounds or validated static meshes. Paint exclusions and expose convex decomposition settings. Use an independent gameplay collision profile. Rebuild affected cutouts on commit and expose debug contours with controller clearance.

**Acceptance test** — Replace a detailed mesh with its proxy. Compare floor contact, door clearance, projectile queries and rigidbody behaviour across visual LOD transitions.

**Unity + Forma** — Convex hulls can bridge recesses and triangle collision may incur cooking delays. Validate colliders against actual body motion and scale. Precompute static collision where compatible and use simplified compounds for movable parts. Reject an unsafe bake before swapping.

## 09.07 · Asset and geometry diagnostics

Scan inverted normals, zero-area faces, non-manifold edges, accidental holes, duplicates, broken references, texture dimensions, unit scale, naming and unused asset candidates. Overlay triangles, overdraw, UV seams, lights, collider cost, LOD colour, memory and navigation. Show proof and a repair preview.

**Acceptance test** — Inject one broken reference and one intentional opening. Identify the reference without sealing the doorway. Mark assets with uncertain dynamic use for review.

**Forma** — An asset loaded by name, address or external catalogue may have no serialized reference. Treat unused results as candidates, include provider manifests and explain uncertainty. Test an indirectly loaded prefab. No scan automatically deletes an asset.

## 09.08 · Profiler, budgets and adaptive quality

Run fixed camera and actor routes with warmup, repeated trials and resolution labels. Measure CPU main and render threads, GPU time where available, memory, allocations, physics, batches, p50/p95/p99 frame times and slow frames. Use measured thresholds to adjust foliage, effects, shadows and LOD gradually. Provide a fixed mode.

**Acceptance test** — Run the same route twice, stress it and repeat baseline. Verify cooldowns prevent quality oscillation. Compute the frame budget in milliseconds as 1000 divided by the selected target FPS and compare p95 against the declared threshold. Mark unavailable counters explicitly.

**Integration** — Editor measurements include authoring overhead and unsupported counters can return misleading values. Record data availability and test a standalone player on each declared target. Compare percentiles with a project-selected frame budget. Disable adaptation in repeatability runs.

## 09.09 · Compiler and export

Freeze a source revision, validate, generate runtime meshes, materials, colliders, lighting dependencies, LODs and runtime metadata, then write a versioned output manifest. Strip editor-only history from player output. Export Unity prefabs and packages first, then test OBJ, FBX and glTF adapters for feature loss.

**Acceptance test** — Rebuild unchanged input and compare manifests. Reimport exports into an empty project and compare axes, bounds, material slots, normals and documented losses. Preserve editable originals.

**Integration** — Stripping can remove runtime types reached only through reflection. Generate explicit provider registration and narrowly preserve required types. Verify a stripped player loads every selected provider. Stage exports in a new folder and fail on unsupported channels before replacing a manifest.

## 09.10 · Distribution and build verification

Store platform, scene list, version, dependencies, license notes and development or release options in a build profile. Compile, validate, run tests, build to a fresh folder, launch and exercise a completion path. Record logs, file sizes, target settings and approved screenshots. Publication is a separate action.

**Acceptance test** — For each declared target verify boot, input, supported save and restore behaviour, scene transition, platform lifecycle and absence of editor references. A missing scene fails before publishing any output.

**Integration** — A build report can succeed while startup fails. Validate target modules and scenes first, record the build result, then exercise a release-equivalent player separately. Require platform-specific smoke evidence or report the platform as unverified.

## Unity references

[LODGroup](https://docs.unity3d.com/6000.0/Documentation/Manual/class-LODGroup.html) · [Occlusion culling](https://docs.unity3d.com/6000.0/Documentation/Manual/OcclusionCulling.html) · [Dynamic objects](https://docs.unity3d.com/6000.0/Documentation/Manual/occlusion-culling-dynamic-gameobjects.html) · [GPU instancing](https://docs.unity3d.com/6000.0/Documentation/Manual/GPUInstancing.html) · [Mesh cooking](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/Physics.BakeMesh.html) · [Managed stripping](https://docs.unity3d.com/6000.0/Documentation/Manual/managed-code-stripping.html) · [Player builds](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/BuildPipeline.BuildPlayer.html)

## Repeatable benchmark matrix

| Fixture | Vary one factor | Preserve |
| --- | --- | --- |
| Door edit | 1, 10 and 100 openings | Preview latency, committed rebuild time, allocations and Undo cost |
| Street | Near, middle, distant, damaged | Frame timings, actual mesh counts, captures and collider probes |
| Crowd | Visual copies, then active agents | Rendering and navigation costs separately |
| Collapse | Increasing fragment caps | Physics step time, active bodies, pool overflow and return to baseline |
| Rain and streaming | Dry, wet, moving between cells | Peak memory, stalls, exposure correctness and missing assets |

Keep editor and standalone results separate. Record power state, quality, resolution, frame cap, VSync, package versions, seed and camera path. Run a longer repeated route before making thermal or sustained-performance claims.
