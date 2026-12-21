# Forma Toolkit Test

Forma is a Unity toolkit for building editable geometry. This project includes **Forma Core 0.9.2** and **Shape Cutter 0.8.0**, with linked openings through section 02.08.

## Try the wall editor

1. Open the repository root in Unity Hub with Unity **6000.7.1f1** and let the embedded packages compile.
2. Open a regular scene in Edit Mode. Choose **Tools → Forma → Shape Cutter → Create Example Wall**.
3. Select the window under **Forma Wall**. In **Depth**, choose **Recess**, set the depth to **0.15 m**, and enable **Automatic frame**. This leaves 0.15 m of backing in the example wall.
4. Expand **Linked openings** to save a definition. Preview the link before applying it. To publish a change across scenes, open all affected scenes additively and review the list of consumers.

## Development guide

The [Notion guide snapshot](Docs/Guide/README.md) includes the overview and all ten design chapters. It covers planned capabilities as well as implemented tools. The [original Notion workspace page](https://app.notion.com/p/43d6c5aa6f3381d99290f8d9a8a264a7) follows its existing access permissions.

| Reference | What it covers |
| --- | --- |
| [Core](Packages/com.forma.core/README.md) | Hub, records, transactions and recovery |
| [SDK](Packages/com.forma.core/SDK.md) | Integrating tools with Core |
| [Shape Cutter](Packages/com.forma.cut/README.md) | Editing openings, depth, trim and shared variants |
| [Shape Cutter roadmap](Docs/Guide/02-shape-cutter.md) | Acceptance criteria and the next planned section, 02.09 Collider and bake |

## Testing

The packages include [Core checks](Packages/com.forma.core/Tests~/) and [Shape Cutter checks](Packages/com.forma.cut/Tests~/). Run them in a disposable Unity project. Some checks create or replace scenes, write assets, reload scripts or exit the editor. See the package guides for setup and run order.
