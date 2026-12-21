# Forma Core 0.6.0

Section 01.01 adds an Editor-only Hub. Section 01.02 adds serializable runtime records and a shared definition asset. The Hub and persistent key helpers stay in the Editor assembly. Tested editor target is Unity 6000.7.1f1. Earlier 6.x versions have not been verified.

## Installation

Forma Toolkit Test already contains this package in Packages/com.forma.core. For another project, extract the archive and use Package Manager → Install package from disk to select the enclosed package.json. Keep that folder in place. Alternatively copy com.forma.core into Packages as an embedded package. Use only one installation method per project.

## Controls

- Open Tools → Forma → Hub. The default Windows shortcut is Ctrl+Alt+Shift+F.
- Focus Scene and press Alt+Shift+F for the four-direction menu. Escape dismisses it.
- Remap either action in Unity Shortcuts by searching for Forma.
- Filter Tools or Modules by title, description or ID. Search for doors to see the Shape Cutter prerequisite.
- Validate reads registered com.forma.* package versions and checks declared direct dependency names. The result is a snapshot. Unity Package Manager resolves versions and handles all install and removal operations.
- Planned modules are roadmap entries. Cutters remain planned.

## Verification

Tests~/FormaCheck.cs is an optional batch smoke test. Copy it to Assets/Editor in an isolated test project with this package and no other Forma modules. Run Unity in batch mode with -projectPath pointing to that project, -executeMethod FormaCheck.Run, -quit and -logFile pointing at a writable log. Look for six FORMA PASS results and exit code zero. Then check Scene shortcuts and window layout interactively.

## Section 01.02

Select a scene object and open Tools → Forma → Attach Source Record, or use Attach in the Hub. Select its child and repeat to create a hierarchy. In the Inspector, set Role Override and add named numeric Parameters. Create a shared definition with Assets → Create → Forma → Shared definition and drag it to the Definition field. Instances use its role when the override is blank. The selected object owns its parameters and seed.

Save the scene and click Copy occurrence ID. Local ID describes the source, so copies can share that ID. The persistent occurrence key uses Unity GlobalObjectId including the scene asset and prefab instance. Moving between scene assets or recreating an object can change it. LiveId is temporary only. Index each loaded scene separately and rebuild its lookup after hierarchy changes. Never use a transient key as a save-game ID. Native component references support links within one scene. Cross-scene and player save resolution are future work.

The transform owns local pose and ancestry. Use RecordIdentity.SetParameter for editor changes with an expected revision. Author edits to serialized record fields advance the revision. Direct changes to transforms, linked assets or names are outside this counter. Protected parameter names block command writes. Manual Inspector edits remain possible. Operations are stored only and do not yet generate geometry.

For the extended tests copy the four files FormaCheck.cs, RecordCheck.cs, GeometryCheck.cs and TransactionCheck.cs from Tests~ into an isolated project's Assets/Editor. Use -executeMethod TransactionCheck.Run in batch mode. The test creates disposable prefab, scene and definition fixtures in a new Assets subfolder. Never run this test in a working project.

## 01.03 Geometry and coordinates

From Tools → Forma → Hub select Geometry profile → Create. Alternatively choose Tools → Forma → Create Geometry Profile. The new root sits at the origin. Select it, focus Scene view and press F to frame the origin. Use W for Move. Drag the four dots or type point coordinates in the Inspector. The solid outline is the XY source plane at Z = 0. Dotted lines show preview depth along positive local Z. Units are metres before transform scaling.

This profile is a selected-object editor guide. It has no mesh, renderer, collision or wall subtraction. The four starting corners are at (0,0), (4,0), (4,3) and (0,3). Straight edges run counterclockwise when viewed from positive Z. Local point IDs and outgoing edge IDs are scoped by the owning record. Move requests use the profile revision, which is separate from the record parameter revision. Check a fresh WallFrame before each ray query.

A positive uniform scale supports editing. For an orthogonal nonuniform frame, choose Create normalized profile copy. The new independent scene root has unit scale, retains world positions and bakes scale into the outline, Z depth and local anchor coordinates. It does not copy other components, children, linked assets or record parameters. Shear, negative axes and near-zero scale are blocked. Correct the parent transforms before editing. The control loop is validated before each point move. Full polygon clipping, snap constraints and anchor bindings are later sections.

The batch entry TransactionCheck.Run includes the Hub and identity checks. It requires a disposable project. Test files and generated fixtures must stay outside the working project.

## 01.04 Undo and transactions

Select a Geometry Profile in Edit Mode, choose Move (W) and drag a corner. The outline previews the proposed shape. Press Escape to cancel or release to commit a valid move. An invalid move leaves the source untouched. Use Ctrl+Z and Ctrl+Y to undo and redo. In the Inspector, confirm a coordinate with Enter. In the Hub, review Last transaction for the most recent successful batch in this editor session. Undo does not rewrite that receipt.

FormaTransaction accepts one point or parameter edit per component. Preview validates the entire batch without touching scene data. Commit rechecks revisions, source state and transforms. Start a new transaction after a cancellation or failed write. FormaHierarchy.Reparent and RemoveLeaf are separate editor API operations with individual Undo groups. They exclude prefab instances and refuse cycles, cross-scene parenting and deletion of objects with children.

An optional parameter payload for a saved target writes a numbered binary file using its zero-based change index under FormaGenerated/<operation ID> in the project root. The record references the last published manifest. Undo restores the previous reference. Later edits without a payload do not regenerate files. Compare the manifest revision against the source before reuse. Keep the generated folders with the project. Old and incomplete folders are retained without automatic cleanup. Unity Undo history is session-local.

## 01.05 Modifiers and incremental evaluation

1. Create a Geometry profile in the Hub. With it selected, choose Modifier stack → Attach.
2. In the Modifier Stack Inspector, add Offset. Type X and Y in local metres and confirm with Enter. Scale multiplies coordinates about the local origin using positive factors.
3. Add Trim Frame and Box Collider with the same Offset as Input. Change the offset again. The cyan profile, gold frame and green box follow it. To make an independent branch, select Source profile for another modifier.
4. Toggle a modifier, duplicate it with a new ID, or move it up and down. Duplicate preserves its input. To remove a parent, first point its dependants at another profile. A rejected edit reports IDs. Hover over the label for the full ID. Use Undo and Redo for accepted edits.

Each stack uses one local profile source. Offset and Scale produce profiles. Disabling them passes the input through. Trim Frame and Box Collider are terminal previews of local axis-aligned bounds. The frame expands the XY rectangle by a margin and the box spans the source depth. Disabling them hides their outputs. No mesh, physical collider component or cut is created. These modifiers live on ModifierStack, separate from legacy record operation data.

The editor caches the latest outputs for each active stack. A worker receives a snapshot of local values. A source hash plus equality checks, evaluator version, node settings and upstream cache identity control reuse. The editor rejects superseded results and verifies revisions and source values before displaying a result. Caches are transient. Reselect a profile to see its previews in Scene view.

For the additional isolated tests, copy only Tests~/ModifierCheck.cs into the disposable package's Editor folder so it can exercise internal evaluator code. Run -executeMethod ModifierCheck.Run separately from TransactionCheck.Run. Both create temporary scenes.

## 01.06 Anchors, constraints and overrides

1. Create a Geometry Profile. Select a separate scene object such as a lamp. Choose Hub → Anchor binding → Attach. Keep the attachment outside the host hierarchy if it must survive host deletion. Unity deletes child objects together with their parent.
2. Drag the profile to Host in the attachment Inspector. Face uses bilinear fractions from 0 to 1 on the four corners at local Z = 0. Edge uses a stable outgoing edge ID and a fraction. Socket uses an append-only local coordinate slot created with Add socket in the profile Inspector. Set local XYZ offset in metres. For the other face use a Z offset equal to profile depth.
3. Check the yellow target in Scene view and choose Apply binding. Editing the binding fields creates a draft. Changing selection discards an unapplied draft. Protect position is an immediate, undoable lock on the source record. Keep current position is a manual override saved with Apply. Profile point locks are immediate. Use the protected field geometry to protect all points.
4. Edit a profile corner through Forma. Bound positions update in the same Undo group. A manually moved attachment retains its local edit until explicitly realigned. Hub → Review anchors selects the first conflict or out-of-date attachment. Choose a replacement host or site and apply. Missing hosts retain the previous source ID. Repeated prefab instances can share a local ID, so the tool never relinks by ID alone.
5. Create a shared asset via Assets → Create → Forma → Anchor rules. Fixed height and X/Y locks use local coordinates. Positive clearance measures the pivot's minimum distance inside the XY outline. Horizontal symmetry centers X between the outline limits. Grid snaps XY relative to the local origin. To relax a preference, choose Grid or Symmetry and review the new preview before applying. This exception is stored on the binding. Hard locks and clearance remain in effect.

These are editor placement tools. They update position only. They do not change rotation, create joints or run a play-mode solver. Direct Unity Transform changes, rule asset edits and scripted changes outside Forma transactions require review and reapplication. Unity hierarchy changes can still move children, including locked children. The current implementation scans the affected scenes for anchor components during a profile transaction.

To run anchor checks, include Tests~/AnchorCheck.cs in Assets/Editor in the disposable test project and run -executeMethod AnchorCheck.Run. It creates test objects, saves a temporary scene and deletes a test host.
