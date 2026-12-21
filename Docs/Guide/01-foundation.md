# 01 · Foundation, Unity packages and editing contracts

[Guide index](README.md) · [Notion source](https://app.notion.com/p/43d6c5aa6f338146b7d6d9261abf02fe)

**Stage A · Shared by every module.** Keep the geometry library independent of editor windows. A handle drag, a recipe and an agent command must resolve to the same operation. Names below are proposed interfaces.

## Package layout

| Location | Owns | May depend on |
| --- | --- | --- |
| Packages/com.forma.core/Runtime | IDs, source records, math, results and optional runtime interfaces | Unity runtime and standard libraries |
| Core Editor assembly | Commands, validation, preferences, Undo and migrations | Core Runtime and UnityEditor |
| com.forma.cut | Profile math, wall evaluator, editor handles and bake adapter | Core only |
| Optional packages | Build, World, Simulation, Gameplay, Presentation, Engineering and Intelligence | Explicit lower-level interfaces |
| Tests and Samples\~ | Edit Mode and Play Mode fixtures, example project | Packages under test |

Use separate assembly definitions. Keep editor references out of player assemblies. Begin with one local package and split modules when their dependency boundaries are tested. Never install a networking or AI dependency to draw a wall.

## 01.01 · Hub and module manager

Open a UI Toolkit EditorWindow from Tools → Forma. Show installed versions, missing dependencies, active rendering pipeline and last validation. Provide searchable tools, documentation, keyboard remapping, a Scene view radial menu and accessible text alternatives. Require explicit action to modify packages.

**Acceptance test** — Import Core alone. Unavailable tools explain their prerequisites and no missing types break the Inspector.

**Integration** — A missing assembly can prevent the Hub itself from opening. Keep discovery in Core and provider references in separate assemblies with package constraints. Import the project with every provider absent and with each provider removed individually.

## 01.02 · Source records and object identity

Use scene components for instance data, ScriptableObjects for shared definitions and serialized lists for ordered operations. Store schemaVersion, documentId, localId, revision, semantic role, parent, local pose, parameters, seed, protected fields and links. Resolve shared assets by durable asset references. Duplicate instances get new instance IDs while retaining shared definitions.

**Acceptance test** — Duplicate a prefab twice, unload and reload the scene, rename one instance and edit its window. Only the intended occurrence changes.

**Forma** — Unity serialization limits nested collections and dictionaries. Persist flat ID records and rebuild lookup maps after loading. Scope prefab child IDs by occurrence. Remap internal references on duplication and preserve external references. Test additive copies of the same scene.

## 01.03 · Geometry and coordinates

Use metres, Y up and wall-local XY profiles with Z depth. Retain control point and edge IDs independently of generated vertex indices. Evaluate constraints before tessellation. Convert scene rays through the owner transform. Reject unsupported mirrored, sheared or singular transforms with an actionable diagnostic.

**Acceptance test** — Rotate a wall 90 degrees and repeat a local edit. Compare dimensions and normals with an unrotated fixture.

**Forma** — Local distances change under inherited nonuniform scale. Check the full transform chain before a cut. Offer a separate scale-normalized copy with transformed anchors. Test a rotated child under a scaled parent and reject shear before any write.

## 01.04 · Commands, transactions and history

Each request supplies operation ID, schema, target IDs, expected revisions, parameters, seed and preview flag. Validate, compute a change set, preview, then commit in one Undo group. Record prefab overrides and scene changes. Stage generated files separately with a manifest for rollback. Return affected IDs, warnings and before/after revisions.

**Acceptance test** — Cancel a drag, force a file write failure and submit a stale edit. All leave the last committed source intact. A valid drag takes one Undo and one Redo.

**Unity + Forma** — RecordObject alone misses hierarchy operations. Register creation, destruction and reparenting with their dedicated Undo APIs. Record prefab property changes after modification. Stage files in a new output revision and switch one manifest pointer only on success. Undo restores the pointer. Keep referenced artifacts until history expires.

## 01.05 · Modifiers and incremental evaluation

Store ordered modifiers with typed inputs and outputs. Enable, disable, duplicate, reorder or branch them. Build a dependency graph, reject cycles, cache by source hash and evaluator version. Dirty only affected descendants. Evaluate pure math away from Unity objects where practical and apply verified results on the main thread.

**Acceptance test** — Move a window in building A. Its trim and collider refresh. Building B retains its cache. Reorder an invalid dependency and get the offending IDs.

**Forma** — A slow worker can finish after a later edit or Undo. Tag results with document generation and revision, cancel superseded jobs and discard mismatches. Reproduce by completing two edits in reverse order. Always release abandoned buffers.

## 01.06 · Anchors, constraints and overrides

Bind an attachment to a source face, edge or socket using local coordinates, relative fractions and offsets. Apply project rules for height, clearance, grid and symmetry. Respect protected points, locked objects and manual overrides. Present unresolved anchors for rebinding instead of guessing.

**Acceptance test** — Resize a wall carrying a lamp and a hand-edited window. The lamp follows the wall and the protected window survives. Removing its host reports a conflict.

**Forma** — Two locked dimensions can demand different solutions. Apply hard constraints first, expose the conflicting IDs and offer a preview that relaxes only an explicitly chosen preference. Reject cycles and never silently detach a lamp.

## 01.07 · Selection and recipes

Support face loops, rings, connected or coplanar sets, material or angle filters and semantic queries scoped to a scene, room or floor. Record valid commands as a recipe with exposed parameters and versioned inputs. Show a dry run with matches, exclusions and conflicts.

**Acceptance test** — Select exterior windows on floor two and apply a frame recipe. Locked objects remain unchanged and a second run does not duplicate frames.

**Forma** — Generated face indices drift with triangulation. Store semantic selections and a snapshot of matched IDs. Preview changes to the selection before replay. Use an operation key per target to prevent repeated trim on retry.

## 01.08 · Sandbox, recovery and migration

Use isolated previews, per-object revision snapshots and serialized source backups. Compare branches by stable ID. Run sequential migrations on a copy, retaining original input and recording changes. Never edit an unknown newer schema. Recover interrupted writes from a journal.

**Acceptance test** — Interrupt a bake, restart and restore the source. Migrate the same old fixture twice without drift. Verify unknown schemas open read-only.

**Prototype** — A preview scene still shares project assets. Copy mutable dependencies, redirect writes to private outputs and refuse unsafe external callbacks. Test reload with domain reload disabled and check for duplicate static event subscriptions.

## 01.09 · SDK and compatibility

Register commands, inspectors, serializers, validators and bake steps with versioned capabilities. Separate optional adapters for rendering, camera, navigation, networking and external formats. Publish examples, supported versions and deprecation notes. A missing plugin retains opaque source data.

**Acceptance test** — Disable an optional provider, open and save its document, then reinstall. Provider parameters survive and unrelated tools still work.

**Integration** — Removing a provider may make serialized provider classes unreadable. Keep a Core-owned envelope with provider ID, format version and opaque payload. Round-trip it without loading provider types. Test older and newer schema readers.

## Unity references

[Undo and prefab changes](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/Undo.RecordObject.html) · [Serialization limits](https://docs.unity3d.com/6000.0/Documentation/Manual/script-serialization-rules.html) · [Assembly boundaries](https://docs.unity3d.com/6000.0/Documentation/Manual/assembly-definition-files.html) · [Domain reload](https://docs.unity3d.com/6000.0/Documentation/Manual/domain-reloading.html) · [Asset import batching](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/AssetDatabase.StartAssetEditing.html)
