# 03 · Architecture, blueprints and interior design

[Guide index](README.md) · [Notion source](https://app.notion.com/p/43d6c5aa6f3381499761cbac48ded4ed)

**Stage C · Depends on 01 and 02.** Represent a building as floors, rooms, shared walls, apertures, anchors and connections. Generate geometry from these records. A room on either side of one wall must resolve to the same wall ID.

## 03.01 · Blueprint mode and tracing

Import a permitted floor-plan image as a locked underlay. Set scale from two points and a known distance, choose orientation and opacity, then trace walls in orthographic view. Keep the image outside player output. Warn about dangling segments and ambiguous junctions.

**Acceptance test** — Trace a measured rectangle, hide the image and compare its dimensions with the source measurement.

**Forma** — One reference length cannot correct perspective. Mark traced images as orthographic or uncalibrated. Verify using a second known dimension on another axis and report residual error. Keep guide textures in editor-only storage.

## 03.02 · Walls, corners and rooms

Draw straight or curved centre lines with thickness, elevation and junction rules. Split at intersections, join corners and identify closed room loops. Derive floor and ceiling boundaries. Allow hollow boxes to seed a room. Report gaps before generating slabs.

**Acceptance test** — Draw adjacent rooms. Move the partition and verify both floor outlines update with no double wall or gap.

**Forma** — Near-coincident T junctions create slivers. Snap by tolerance, split both edges at each junction and traverse bounded faces. Test a courtyard hole and a dangling wall. Refuse automatic floor generation for ambiguous loops.

## 03.03 · Roofs, stairs and structural parts

Build flat, shed and gable roofs from footprints, then add pitch, overhang, ridge, columns and beams. Derive stair count from rise and preferred step height, calculate actual rise, reserve headroom and generate railings. Expose a smooth optional gameplay ramp.

**Acceptance test** — Connect two floors, vary floor height and test head clearance, landings, door swing and navigation. Unsupported roof intersections produce a preview warning.

**Prototype** — Gable geometry on nonconvex plans can self-intersect. Support rectangular roofs first, divide complex plans into reviewed subroofs and flag valleys. Treat a stair count as feasible only if available run and headroom also pass.

## 03.04 · Sockets and modular assembly

Describe connectors by type, pose, allowed rotation, clearance and occupancy. Preview compatible neighbours, align local frames and preserve offsets. Replace many prefabs using socket correspondence, maintaining IDs, ownership and overrides.

**Acceptance test** — Swap a door family across a corridor. Incompatible widths are listed and a connected switch still points at the correct door.

**Forma** — Matching by socket name alone can invert hinge direction. Compare orientation, occupancy, clearance and connection version. Dry-run a left-to-right hinge swap with a blocked swing. Preserve references through a stable wrapper.

## 03.05 · Plans, rules and variants

A versioned blueprint carries dimensions, floors, style, seed, room adjacency and asset requirements. Solve fixed constraints before random choices. Generate variations of roofs, openings, wear and clutter. Lock chosen features and regenerate only unlocked branches.

**Acceptance test** — Generate the same seed twice, then vary the roof alone. Room IDs and protected windows stay stable.

**Forma** — One global random stream changes every room after a small edit. Derive sub-seeds from stable IDs, generator version and rule name. Sort candidates and compare normalized records across two regenerations with one extra room.

## 03.06 · Interior furnishing

Choose room purpose, furnishing density and style. Reserve paths, opening sweeps, windows and interaction space before placing large furniture, then fill smaller surfaces. Use bounds from the asset library and report unplaced items.

**Acceptance test** — Furnish a six-seat dining room. Reach every chair and exit. Reduce the floor area and report the items that no longer fit.

**Forma** — Bounds can fit while access fails. Reserve door arcs and swept agent space, then verify paths after placement. Limit retries by seed and drop low-priority props first. Return unmet counts rather than shrinking furniture.

## 03.07 · Placement and object replacement

Offer brush, scatter, cluster, stack, fill and surface alignment. Use seeded samples, slope limits, clearance volumes and layer masks. Run physics drop in a sandbox and commit selected final poses only. Store each brush stroke as one operation.

**Acceptance test** — Scatter props twice from one seed. No overlaps violate the configured clearance. Undo a pile drop in one step.

**Unity + Forma** — Physics drops may move unrelated objects. Use a local physics scene with copied supports, fixed steps, sleep criteria and timeout. Undo committed poses together. Test overlapping initial states and an object that never settles.

## 03.08 · Section view and player scale

Clip previews in the Scene view by floor or arbitrary plane. Overlay reference character, doorway width, step reach, jump envelope and camera sweep. Distinguish a geometric estimate from an actual controller test.

**Acceptance test** — Expose the first floor without changing meshes. Find a low lintel, resize it and validate the route in Play Mode.

**Integration** — A visual clip plane does not change selection or collision. Apply the same plane to the selection filter, isolate shader variants and restore editor state on close. Run traversal on the unclipped physical scene.

## 03.09 · District and city generator

Use the path network to subdivide blocks into parcels. Apply setbacks, density, heights, style weights and frontage. Generate building shells first and interiors on demand. Retain parcel identity when regenerating neighbours and provide a conflict list.

**Acceptance test** — Build a 12-lot district with a locked tavern. Reroll neighbouring lots without losing the tavern, its entrance path or quest anchor.

**Forma** — Road edits can split a parcel into two. Track predecessor IDs and overlap. Require manual reassignment for protected buildings with ambiguous successors. Preserve hand-edited interiors if only the street surface changes.

## 03.10 · Level layout and sightlines

Define a room graph with optional loops, landmarks, elevation, encounter spaces, cover, safe rooms and shortcuts. Check visibility from player eye height, traversal time and alternative routes. Pass locked transitions to the puzzle solver.

**Acceptance test** — Generate a hub with two branches, a locked room and a shortcut. Demonstrate a valid first visit and a shorter return route.

**Integration** — A graph connection is a design promise. Validate final navigation separately by agent size and lock state after geometry settles. Report incomplete navigation data as pending. Check both directions on one-way shortcuts.

## Unity references

[Splines](https://docs.unity3d.com/6000.0/Documentation/Manual/com.unity.splines.html) · [Isolated physics scenes](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/PhysicsScene.Simulate.html) · [AI Navigation](https://docs.unity3d.com/6000.0/Documentation/Manual/com.unity.ai.navigation.html) · [Pending paths](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/AI.NavMeshAgent.SetDestination.html)
