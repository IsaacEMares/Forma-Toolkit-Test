# Forma Shape Cutter 0.8.0

Version 0.7.1 clears temporary opening previews when Unity reloads scripts. A stale draft no longer opens the repair panel for a different opening. To test in a disposable Unity project, copy Tests~/ReloadProbe.cs to Assets/Editor and run ReloadProbe.Run in graphics-enabled batch mode without -quit. The probe creates a new scene and exits the test editor.

Sections 02.01–02.08 provide a planar wall with editable through openings and recesses. Requires Forma Core 0.9.2. The combined archive includes both package folders. Put the two folders directly under Packages in a Unity project. Unity 6000.7.1f1 on Windows was used for tests.

## Try the example

Choose Tools → Forma → Shape Cutter → Create Example Wall in a regular scene in Edit Mode. A 6 × 3 × 0.30 m wall appears at the world origin with two doors and one window. If you are looking along its edge, click the Z axis on the Scene gizmo. One Undo removes the example.

For a plain wall use Create Wall in that menu or Shape Cutter wall → Create in the Hub. The bottom left front corner is the local origin. X runs across, Y runs up and the thickness extends along positive Z. Set wall dimensions in metres on Wall Authoring. Assign front, back, reveal, edge and trim materials there. Empty slots use the front or pipeline default material.

- Add door tries a 1.20 × 2.20 m opening on the floor. Add window tries a 1 × 1 m opening with a 1 m sill. If there is no space at the suggested positions, move existing openings or enlarge the wall.
- Select Edit next to an opening or select its child in the Hierarchy. Set Left, Sill, Width and Height. Press Enter after typing. Drag the centre dot to move an opening on the local wall plane. Escape cancels. Positive uniform scale is required for the Scene handle.
- Uncheck Cut enabled to fill just that opening. Re-enable it to restore the original points. Undo and Redo work on the wall document. Repair children recreates missing handles and a missing generated surface. Duplicated handles reference the same opening and do not produce extra holes.
- Save the scene normally. Keep both packages installed. Opening coordinates and point IDs live in the Core record under com.forma.cut.wall, format 1. The generated child owns a temporary mesh and a static non-convex mesh collider. Mesh vertices and the collider are regenerated from that source. Place scripts and authored material settings on the wall, away from the generated child.

## Limits

This release edits Forma walls in regular scenes and edits existing walls in Prefab Mode. Arbitrary mesh cutting is still pending. Active openings must be separated and leave solid side and top borders. Only doors can meet the floor. Very dense opening grids may be expensive. This is intended for stationary walls.

## Checks

Use a disposable Unity project with both packages and the physics module. Copy the Tests~ scripts into Assets/Editor. Run WallCheck.Run and then WallCheck.Reopen in separate batch sessions with -quit. Run WallPlayCheck.Run without -quit so the capsule checks can enter Play Mode and exit. Never run these scene fixtures in a working project.


## Draw and measure

Select the Forma Wall root. If you selected a door or window child, choose Select wall first. In Wall Authoring click Draw door or Draw window. Drag from one corner to the diagonally opposite corner on either broad face. Release to keep a preview. Use the Inspector to type a width, height or sill in local metres. Press Enter after typing. Apply commits one Undo step. Escape or Cancel discards the draft. Losing focus during the drag cancels it. The source stays unchanged until Apply.

- To keep the right jamb and head fixed, start at the upper right and drag down and left. Changing width moves the left jamb. Snap to floor moves the lower edge of a door to zero while keeping its head fixed. The window sill must remain above zero.
- Snap numbers show priority independently for X and Y. Hold Shift partway through the drag to lock one coordinate (#1). Vertex (#2) and finite edge (#3) precede alignment with an adjacent opening beyond its edges (#4), centre lines (#5) and grid (#6). Ctrl or Command bypasses automatic snaps. The grid starts at 0.1 m. Set spacing to zero to skip just the grid.
- Alt remains available for camera movement. If the wall is edge-on or the starting point lies inside a hole, turn the view to see a solid face. A parallel ray during the drag keeps the last point. Red indicates a rejected shape. Snaps are positioning aids and do not allow touching or overlapping openings.
- Sill and head are measured from the wall base. Space above is measured to the wall top. Minimum clearance measures the closest wall border or active opening, excluding the floor for a floor-level door. This is geometry spacing, not a building code or player-fit check.
- Only positive uniform scale supports drawing. Edits in Prefab Mode target the currently open prefab contents and follow Unity's prefab save settings. New walls start in regular scenes.

For disposable Edit Mode checks run DrawCheck.Run and DrawCheck.Prefab in separate Unity batch sessions. They create test scenes and prefab assets.


## 02.03 Shape editing

Select a Door or Window child. On the example wall, choose the first door → Edges → 2 → 3 (the right jamb in wall-local coordinates). With Only part of edge enabled, set Start 0.90 m, End 1.30 m and Offset 0.25 m. Preview step cuts a square-sided pocket from the wall. Use a negative offset to leave a protruding section instead. The preview changes only the display. Apply step commits the shape and collision together. Escape or Cancel restores the display.

- In Edges mode click the desired edge. Numbers show its direction. Distances run from its first point. The yellow dots delimit the interval. Alternatively double-click twice to insert two points, select the middle segment and turn off Only part of edge. Preview an offset from the original line. Select a previously offset segment and use zero to collapse its two connectors, retaining the split points.
- Subdivide inserts equally spaced points. Weld end to start removes the directed edge's end. Invalid loops are rejected.
- In Points mode drag dots, Shift-click to toggle selection or enter an exact X and Y for one selected point. A positive slide goes towards the next point, a negative slide goes towards the previous point. Soft selection uses a smooth falloff in metres. Zero affects selected points only. Corner radius is a circular fillet with the selected chord tolerance. Enter zero to sharpen the corner again.
- Move changes the whole opening. Drag its central handle, hold Shift to constrain movement or type dimensions. Mirror left/right or top/bottom reflects about the bounding box centre and retains a counterclockwise outline.
- The editor keeps original point IDs where possible. Inserted points store their source endpoint IDs and split fraction. Parent information records edit history, not live constraints. Undo the whole step to restore the exact starting outline.
- Existing format 1 rectangles load directly. Keep version 0.3.0 or later for scenes with polygon edits. Older Shape Cutter readers only understand rectangles.

### Geometry decision

[Clipper2](https://www.angusj.com/clipper2/Docs/Overview.htm) provides C# clipping, triangulation and fill rules under the [Boost Software License](https://www.angusj.com/clipper2/Docs/License.htm). Its broader Boolean operations could support intersecting contours later. No external geometry code is bundled.

This release uses a constrained horizontal sweep for simple, disjoint cuts. Sorted crossings delimit solid spans. Shared junctions split adjacent spans and only unpaired edges become reveals or wall edges. This preserves a door notch without a threshold. Nested or coincident cuts, crossings, point-only floor contacts and thin webs are rejected. The separation tolerance in metres is max(0.00001, 0.000001 × max(wall width, wall height)). Each opening supports 3–256 control points. Uses single-precision Unity positions, with double precision for selected predicates. Prefer local, metre-scale geometry. Large numbers of rounded points increase intersection checks and mesh size.

Run ProfileCheck.Run and ProfileCheck.Reload in that order in separate disposable editor sessions for the stepped doorway fixture. The second run requires the fixture saved in the first run.

## 02.04 Shape library and curves

Select an opening under a Forma wall and open Shapes. Click a thumbnail to preview a rectangle, polygon (3–32 sides), circle, arch, hexagon, triangle or custom Bézier outline. The gallery also includes Modern, Industrial, Gothic, Fantasy and Sci-fi designs. Apply shape updates the outline and collision. Cancel or Escape discards the preview.

- Circles fit the smaller dimension and stay centered. Raise the sill if a curved bottom touches the floor. A floor-level door needs a flat base.
- In Edges, pick a segment and convert a straight edge to a cubic Bézier. Drag the yellow handles or enter offsets. Arches use weighted quadratic curves. Handles may extend past the anchor bounds. Straighten a segment before splitting it or adding a fillet at its endpoint.
- Trace freehand in the Scene view. The trace closes automatically. Adjust simplification in metres (default 0.015). A trace allows 4096 samples and the simplified profile allows 256 points.
- Chord tolerance controls curve error in millimetres (default 2, range 0.01–1000). The segment cap per opening defaults to 512 (range 3–2048). If a curve exceeds the cap, increase the cap or relax tolerance. Crossing outlines are rejected. Resolution changes preserve the source controls.
- Apply edits before saving a preset. Choose a saved asset and preview it on another opening to fit an independent copy to that opening.
- Use 0.4.0 or later for curved profiles. To check persistence in a disposable test project, run CurveCheck.Run and then CurveCheck.Reload from Tests~/CurveCheck.cs in separate editor sessions.

## 02.05 Subtraction and mesh generation

WallMesh.Build subtracts active through openings in horizontal strips. It joins shared strip boundaries, triangulates the solid spans and reverses the same triangles for the opposite face. The four material slots are front (-Z), back (+Z), reveals and exterior edges. UV distances use local metres. The front and back share vertices within each plane. Each side quad has separate vertices for hard corners. Floor doors leave a notch with no threshold.

Run MeshCheck.Run in a disposable Unity project with Tests~/MeshCheck.cs copied under Assets/Editor. It checks a plain box, the 6 × 3 × 0.30 m reference wall, the offset jamb and two nearly aligned sills. The offset changes each broad face from 14.36 to 14.26 square metres and leaves 4.278 cubic metres of wall.

## 02.06 Geometry validation and repair

In Points, drag a corner across a nonadjacent edge. The Scene view highlights the conflicting segments in red. The short labels identify the starting control of each directed edge. The Inspector shows the full IDs after release. Drag the point back to a valid position to commit, or press Escape to discard the rejected edit. The last valid mesh and collision remain in use while the edit is invalid.

Open Geometry repairs on a selected opening. Pick a directed edge in Edges for a weld. Winding correction reverses a clockwise outline. Duplicate removal merges adjacent controls within the wall tolerance. Fill opening disables the cut and retains its outline. Preview one operation, then Apply or Cancel. A repair that still fails validation cannot be applied. These tools operate on editable opening profiles, not arbitrary imported meshes.

The minimum separation is the greater of 0.01 mm and one millionth of the larger planar wall dimension. Active openings must leave that clearance from one another and the wall perimeter, except for flat door bases. The mesh audit checks bounds, orientation, face area, and paired directed edges before replacing the generated geometry. Run ValidationCheck.Run in a disposable test scene with the test script under Assets/Editor.

## 02.07 Depth and automatic frames

Select an opening and choose Depth. Cuts start on the front plane at local Z = 0 and extend towards positive Z. For a niche in a 0.30 m wall, choose Recess and enter 0.15 m. Remaining wall shows the backing thickness. Switch to Through to open the back. Existing cuts default to straight through openings.

- Straight keeps the same contour. Tapered narrows it continuously. Stepped makes one shoulder at the chosen percentage of the cut depth. Inset is the inward distance in metres. Floor edges remain on the floor.
- Enable Automatic frame. Offset is the gap outside the opening, width runs along the wall, and thickness projects towards negative Z. Choose square or chamfered jambs. Omit sill skips horizontal segments at the lowest height. Floor doors always omit that sill.
- Select the wall to assign a shared Trim material. Frames use the fifth material slot and are included in the generated collider. Each frame follows the current outline when edited.
- A collapsed inset or insufficient backing rejects the edit. Unsafe trim is skipped separately. Reduce width or offset to restore it. A width estimate is shown for the current clearance. Acute mitres can bevel where both contours have matching corners.
- Use version 0.7.0 or later for walls with depth or trim. In a disposable project, copy Tests~/DepthCheck.cs under Assets/Editor and run DepthCheck.Run followed by DepthCheck.Reload in a separate editor session. The test creates a scene in Assets.

## 02.08 Linked openings and shape variants

Select an opening in a regular scene and expand Linked openings. Save new definition creates a reusable asset. Select that asset on an unlinked opening of the same kind. Total including this counts the selected opening and the new copies to its right. Gap is the horizontal space between their bounding boxes in metres. Preview link / array shows the proposed outlines. Apply links them in one Undo step. The array creates individual editable openings.

- Local edits automatically mark overrides for width, height, sill, outline, depth or frame. Use Local overrides and Preview override changes to clear a field and inherit its master value again. Detach as local copy keeps the resolved geometry and drops the link.
- To publish, edit a linked opening and click Preview this opening as master. The selected instance supplies the new master and clears its own overrides when published. Other instances keep their overrides, horizontal placement, enabled state and wall transform. Review the scene and wall list, then publish or cancel. Cyan outlines show affected cuts. Red marks incompatible walls.
- Proportional width scales by the ratio between the receiving wall width and the source wall width. Fixed sill shares the source sill height unless locally overridden. Minimum wall width and opening separation are in metres. Incompatible walls block the entire publish.
- The consumer index uses loaded wall records and direct scene and prefab asset dependencies under Assets. It is rebuilt for preview and commit so moves invalidate stale paths. Open all affected scenes additively to publish. Unresolved dependencies block publishing. Linked editing targets regular scenes, not Prefab Mode. Detach for an independent local copy when another consumer is unavailable.
- Publishing updates the asset and loaded walls in one Undo group. Save the definition and affected scenes together. Builds use the geometry stored on each wall. Use version 0.8.0 or later for linked walls.

Run LinkCheck.Run and LinkCheck.Reload in separate sessions of a disposable Unity project with Tests~/LinkCheck.cs copied into Assets/Editor. These checks create a definition and two scenes, move the closed scene and verify the result after restart.
