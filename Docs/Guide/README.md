# Forma | Unity toolkit design and implementation plan

[Notion source](https://app.notion.com/p/43d6c5aa6f3381d99290f8d9a8a264a7)

**Design review 0.2 · Unity toolkit · Planning only**

Start with one wall. Draw a doorway, pull just the middle of one jamb outward, close Unity, reopen it and adjust the same points. A player can walk through the opening, the solid wall still blocks them and Undo restores the prior shape. This is the first release test.

## What the design review established

All 96 numbered sections include an acceptance test and a capability or failure note. **Unity + Forma** identifies engine behaviour that needs toolkit logic. **Integration** flags a version, platform or provider boundary. **Forma** assigns responsibility to our own design. **Prototype** and **Research** mark feasibility questions. These labels describe the planned approach. None is a passed implementation test.

## Decisions that affect more than one chapter

| Conflict | Resolution | Evidence to collect |
| --- | --- | --- |
| Undo versus saved files | Store source in serialized objects. Give derived files revisioned manifests. Rebuild on reload. | Fail during a write, Undo, reopen and compare IDs and files (01.04, 09.09) |
| Stable shapes versus changing topology | Anchor to source edges. Use an explicit remap or report a conflict when a split removes the host. | Extrude the same jamb, resize a linked wall and rebind a handle (01.06, 02.03, 03.04) |
| Partial damage versus fixed proxies | Commit one damage revision. Invalidate collision, exposure, navigation, audio and distant representations. Keep conservative fallbacks until each consumer catches up. | Break, unload, reload, reconnect and repair one roof or wall (04.04, 05.05, 06.06, 07.02, 08.09, 09.02) |
| Repeatability versus live physics | Require exact source IDs and operation ordering. Compare physical outcomes within declared tolerances. Replay authoritative events for multiplayer. | Run the same fracture twice and compare supported regions, passage and saved state (05.06, 05.09, 07.02) |
| Automation versus ongoing edits | Bind every preview to the project, scene and expected revisions. Commit once or return a conflict. | Change a protected object between preview and commit. Restore the prior manifest (10.04–10.06) |

## Prototype decisions before expanding scope

1. **Geometry** — Compare the rectangular reference against polygon clipping and triangulation on the golden fixture. If the polygon path fails, retain rectangle editing and keep the stepped-door milestone open. Arbitrary mesh CSG remains separate.
2. **Editor durability** — Exercise duplicate prefab instances, reload, Undo and interrupted output in a throwaway project. If recovery cannot restore the source and references, block writes beyond previews.
3. **Runtime handoff** — Use a static opening and a pre-fractured wall before procedural destruction. Hold unsupported features outside the supported matrix until their fallback and integration tests pass.
4. **Portability** — Test Core alone, each optional adapter alone with Core and representative combinations. Record exact Unity patch, package lock, target, graphics API, scripting backend and render pipeline. A single passing configuration establishes only that combination.

## Where to start scripting

Read 01 for the package boundaries and 02 for the first feature. Use 03 for the construction workflow, 04–08 for optional game systems, 09 for rendering and builds, and 10 for automation. Each numbered section has a stable ID. Search for that ID when changing a requirement or writing a test.

## Delivery order

| Stage | Deliverable | Evidence needed to advance |
| --- | --- | --- |
| A · Foundation | Local package, isolated sample scene, stable IDs, command history | Clean import, edit, Undo, reload and player compilation |
| B · Shape Cutter | Editable wall, door, window and irregular stepped profile | Complete the numerical walkthrough in 02 using handles and the same commands from a test |
| C · Construction | Modular room, roof, stairs, reusable openings and linked details | Resize a room without losing a manual edit. Bake a playable copy |
| D · Runtime | Interactions, player, collision, one destructible wall and save data | Walk through a breach, save, reload and reset |
| E · World | Terrain, weather, visibility, lighting, LOD and streaming | Profile a furnished district in the editor and a standalone build |
| F · Game systems | Genre modules, narrative, AI, presentation, optional networking | Complete an original playable scenario and document failures |
| G · Automation | Full agent workflow, extension SDK and distribution | Regenerate in isolation, compare, approve, build and reproduce |

Stages describe delivery order. A later chapter can supply an earlier fixture through a small interface. Use a test capsule in B, a local save provider in D and synthetic events before networking. Keep runtime assemblies independent of editor tooling. Start command tests, performance measurement, accessibility and documentation in A. Add the relevant checks with every feature. Advanced simulation, planet scale and multiplayer remain optional research tracks.

## Working agreement

- Unity remains the editor and runtime. Prefer a Unity feature or package adapter when it satisfies the contract. Keep the minimum install small enough for a single door project.
- Use C# and a renderer-independent Core. The Unity 6 manuals linked in each chapter provide a reference baseline. Pin exact editor patches and package versions in test projects before declaring support. URP is a proposed first rendering adapter. Platform, hardware, input, rendering pipeline and performance targets belong to the consuming project.
- Source geometry and player state have separate owners. A bake, simulation or AI proposal cannot silently replace authored content. Write previews to an isolated scene or output folder.
- All names and thresholds are design proposals. Record approved changes under the affected ID. Keep status at Planned until a test run supplies evidence. No implementation is claimed here.

## Definition of done

For each ID record the package version, source revision, fixture, command or manual steps, expected and actual outcomes, test results and remaining limits. Editor tools need Undo, reload and prefab tests. Runtime tools need a player build and performance measurements. Visual features need a human review of the captured result.

## Design chapters

- [01 · Foundation, Unity packages and editing contracts](01-foundation.md)

- [02 · Shape Cutter and non-destructive modeling](02-shape-cutter.md)

- [03 · Architecture, blueprints and interior design](03-architecture.md)

- [04 · World, terrain, climate and streaming](04-world.md)

- [05 · Destruction, physics and interactive systems](05-destruction.md)

- [06 · Characters, gameplay, narrative and direction](06-gameplay.md)

- [07 · Save data, multiplayer and game templates](07-save-and-multiplayer.md)

- [08 · Art, assets, animation and presentation](08-art-and-animation.md)

- [09 · LOD, performance, baking and release engineering](09-performance-and-release.md)

- [10 · AI integration, autonomous testing and scripting handoff](10-automation.md)
