# 02 · Shape Cutter and non-destructive modeling

[Guide index](README.md) · [Notion source](https://app.notion.com/p/43d6c5aa6f33814ca4f5ed1237e68037)

**Stage B · First implementation reference.** Requires 01.02–01.06. Ship the planar wall workflow before general solid modeling. The editable outline is the source of truth. Rendering, collision, frames and baked exports are derived from it.

## First build sequence

1. Create a clean test project and a wall fixture. Write Edit Mode tests for profile validation, numerical tolerances and deterministic output.
2. Add a wall authoring component, local opening records, a generated mesh child and material slots. Render the plain wall before subtraction.
3. Implement a rectangle reaching the floor and a separate window. Test boundary handling and a Play Mode capsule sweep.
4. Add stepped polygon editing, grouped Undo, scene persistence and prefab overrides. Run the walkthrough below from both a command and Scene view.
5. Only then add curved profiles, linked instances, depth, frames and arbitrary mesh operations.

## 02.01 · Wall and opening model

Store width, height, thickness and front, back, reveal and edge materials. Each opening has an ID, host, local origin, ordered points, optional curve handles, depth mode and link overrides. Show a selectable hierarchy child for each opening. Keep generated geometry separate from shared source assets.

**Acceptance test** — Create two doors and a window. Disable one door, save and reopen. The wall fills only that cut and its control points remain available.

**Forma** — A child transform and an opening record can disagree. Choose the wall document as the sole writer. Convert handle motion to a local command and regenerate child proxies on Undo. Treat orphaned proxies as repairable and never subtract them twice.

## 02.02 · Draw and measure

Select a wall, intersect the cursor ray with the face plane, drag opposite corners and enter exact dimensions. Support grid, centre, axis, vertex, edge and adjacent opening snaps with a visible priority cue. Show width, sill, head height and clearance. Escape cancels and Apply commits.

**Acceptance test** — Draw a 1.2 × 2.2 m doorway on a rotated wall. Type a new width and snap to the floor without moving the opposite edge.

**Unity + Forma** — Scene navigation and drawing compete for mouse events. Capture a control only after a valid face hit, release on Escape or focus loss and ignore camera navigation. If the ray is parallel, keep the last valid preview. Test inside Prefab Mode and a rotated scene.

## 02.03 · Vertex, edge and face editing

Double-click an edge to split it. Drag a point, select several, slide along an edge or move the entire profile. Segment extrusion inserts connecting corners so only that interval moves. Support weld, equal subdivisions, mirror, soft selection falloff and per-corner radius. Preserve semantic IDs through edits where correspondence exists.

**Acceptance test** — Pull a middle segment 0.25 m sideways. Verify four new corners, no diagonal taper, fixed top and bottom, and exact restoration after Undo.

**Forma** — Splitting twice makes three segments. Extruding the middle preserves its two endpoints and inserts two offset points, four extra corners total relative to the original straight edge. Track the parent interval and outward direction into solid material. Collapse zero offset without duplicate edges.

## 02.04 · Shape library and curves

Start with rectangle and polygon. Derive circle, arch, hexagon, triangle, freehand and custom Bézier profiles from editable controls. Simplify traces within a specified error. Tessellate curves using chord tolerance and a segment cap. Save modern, industrial, gothic, fantasy and sci-fi presets with previews.

**Acceptance test** — Resize an arch, change curve resolution and reopen it. Source control points and opening dimensions stay constant.

**Forma** — A fixed segment count distorts small radii. Bound chord error in wall units, retest intersections after tessellation and flag when the cap cannot meet tolerance. Mirror orientation once and compare arc endpoints before and after scaling.

## 02.05 · Subtraction and mesh generation

For rectangles split wall strips at opening boundaries and retain solid spans. For polygons calculate the planar difference, including interior holes and boundary notches, then triangulate the solid regions. Extrude front and back with opposite winding and bridge every solid boundary. Emit reveal faces only where solid meets the cut. Keep UV scale in metres and hard normals at corners.

**Acceptance test** — Check the numerical areas below. No threshold face spans a door, the window has four reveals and the back face is visible from behind.

**Prototype** — Unity consumes indexed triangles. Forma must compute the contour difference. Floor contact makes a notch in the outer loop, never a hole touching its boundary. Use one triangulation on both sides with reversed winding. Weld positions conceptually for edge-incidence checks even when UV seams split render vertices.

## 02.06 · Geometry validation and repair

Define one scale-aware tolerance policy for duplicate points, collinearity and minimum webs. Reject non-finite values, crossings, tiny edges, out-of-bounds cuts and unsupported overlaps. Highlight the exact offending edge IDs and keep the last valid mesh. Preview weld, winding correction, duplicate removal and hole filling separately.

**Acceptance test** — Drag one corner across another edge. The invalid preview explains why, Apply is unavailable, and moving it back restores a valid preview.

**Forma** — Area alone can hide a missing face balanced by an overlap. Check signed loop areas, nonzero triangles, winding, bounds and exactly two incident triangles per closed solid edge after positional matching. Keep the last valid revision for point-only contact and tiny webs.

## 02.07 · Depth and automatic frames

Support through cuts, blind recesses, tapered reveals and stepped profiles. Generate each inset ring from the prior contour. Stop if offset loops cross or a recess consumes the remaining wall. Sweep a trim profile around the opening, optionally omitting the sill. Expose offset, thickness, material and jamb treatment.

**Acceptance test** — Recess a niche halfway through a 0.3 m wall. The back stays solid. Switch to through mode and confirm its trim follows a later vertex edit.

**Prototype** — Concave offsets can split a trim ring. Limit mitres and switch to bevel joins where possible. If ring count changes, block only the trim, report the largest valid inset found and retain the opening. Test a narrow inward corner and a recess approaching full depth.

## 02.08 · Linked openings and shape variants

Share a definition across multiple hosts with instance transforms, parameter overrides and a detach operation. Preview affected instances and incompatible hosts. Permit proportional width, fixed sill, array count and minimum spacing rules. Block an incompatible batch before committing.

**Acceptance test** — Link five windows and detach one. Edit the master and confirm four update. Shrink a host below minimum width and get a conflict with no lost overrides.

**Forma** — A shared profile is an asset edit and can affect unopened scenes. Build an explicit consumer index and invalidate it on moves. Offer a local copy if consumers are unknown. Preview the master change across two scenes before committing.

## 02.09 · Collider and bake

Use non-overlapping box colliders for rectangular solid regions. For arbitrary static profiles use a validated static mesh collider or compound decomposition. Rebuild expensive collision on commit. Dynamic objects need compatible simplified collision. Bake a new prefab and keep a source manifest for re-editing.

**Acceptance test** — Sweep a capsule through the opening and into each jamb. Confirm the passage, solid sides and window sill still behave after baking and after a scene reload.

**Unity + Forma** — A single convex hull fills a door. Use boxes for the stepped fixture or a static concave mesh. For moving walls require validated compounds. Use a ray at X 2.35 through Z at Y 1.10 for a miss and Y 1.50 for a hit. Flush transform changes before physics probes.

## 02.10 · General modeling and surface projection

Extend to union, difference, intersection, slice, merge, hollow, inset, extrude, bevel, array, mirror, engrave and cylindrical cutters. Project onto sloped and curved surfaces with explicit depth and normal direction. Validate manifold input, UV seams, submeshes and transforms. Evaluate a robust geometry library and its distribution license before committing to arbitrary meshes.

**Acceptance test** — Test a pipe hole on a sloped panel and a slice through a two-material cube. Reject a self-intersecting imported model while preserving the original.

**Research** — Arbitrary CSG needs solid classification and attribute transfer. Restrict the first trial to closed, readable, consistently oriented meshes. Compare coplanar, near-parallel, disjoint and nested solids. Keep projection-only decals or manual remodeling available if robust subtraction fails.

## Unity references

[Mesh triangle data](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/Mesh.SetTriangles.html) · [Concave and convex collision](https://docs.unity3d.com/6000.0/Documentation/Manual/mesh-colliders-introduction.html) · [Undo integration](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/Undo.RecordObject.html)

## Golden fixture · The offset doorway

Use a 6 × 3 × 0.30 m wall. Local X runs from 0 to 6 and Y from 0 to 3. Start with a door from X 1.00 to 2.20 and Y 0 to 2.20. Add a 1 × 1 m window at X 4 to 5 and Y 1 to 2.

- [ ] The solid area of one broad face is 14.36 m² before editing.
- [ ] Split the right jamb at Y 0.90 and 1.30. Extrude that interval to X 2.45. This enlarges the void by 0.10 m². The remaining face area is 14.26 m² and solid volume is 4.278 m³.
- [ ] Reverse the extrusion toward the opening to make solid material protrude instead. Preview the reduced clearance and Undo.
- [ ] Walk a 0.4 m radius, 1.8 m tall capsule through the centre. Probe the stepped section with a small ray on each side of the new boundary.
- [ ] Close and reopen Unity. Move the same segment again. Confirm the window, UV density and manual trim override survive.
- [ ] Compare the authored source, mesh bounds, area and collider probes after replay. Do not require identical triangulation when equivalent surfaces pass.

**Decision before general polygons** — Compare a maintained clipping and triangulation library with a constrained in-house implementation. Include floor contact, nested holes, thin webs and coincident edges in the evaluation. Document license and numerical limits.
