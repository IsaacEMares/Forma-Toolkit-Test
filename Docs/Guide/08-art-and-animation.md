# 08 · Art, assets, animation and presentation

[Guide index](README.md) · [Notion source](https://app.notion.com/p/43d6c5aa6f33810c8a2ac573b904edfe)

**Stages C–F · Shared inputs are approved references, asset IDs, style profiles and target budgets.** Keep source media, editable settings and imported derivatives separate. Record ownership, permitted uses and generation history. Review artistic quality in context.

## 08.01 · Art direction and references

Store palettes, era, silhouette, proportions, saturation, contrast, mood, detail density and examples. Associate permitted sketches, mood boards, plans and reference views with object IDs. Flag deviations for review without automatically recolouring manual work.

**Acceptance test** — Compare three assets in one lighting setup. A palette exception can be accepted and survives regeneration.

**Forma** — Automatic colour comparisons confuse lighting with art style. Capture one neutral reference and one in-scene view with recorded exposure, colour space and camera. Compare material values separately. Require a visual decision for subjective style.

## 08.02 · Asset library and Foundry

Index prefabs, materials, props, clothing and modular kits by tags, bounds, sockets, preview, pipeline compatibility, cost, provenance and license. Prefer reuse. For missing assets stage geometry, UVs, textures, rig, animation, collision and LOD. Keep optional external modeling adapters behind an import preview.

**Acceptance test** — Find a table that fits a room, reject one with insufficient clearance and flag an unverified license before distribution.

**Integration** — Reimport can regenerate sub-assets. Store source GUID, local file ID, import signature and provenance. Detect changed submesh mapping before replacement. Test a renamed mesh and preserve the prior mapped prefab until reviewed.

## 08.03 · Surfaces, UVs and weathering

Assign material slots per face, reveal and layer. Preserve texel density through scale changes. Derive paints and wear masks from exposure, curvature, moisture, age and artist edits. Keep rust, dirt, moss, cracks and chipped edges as seeded layers.

**Acceptance test** — Double wall width without stretching bricks. Hide moss, reroll damage and verify a protected painted area remains intact.

**Forma** — Per-face edits can multiply material slots or mutate shared materials. Store logical regions, map to a small palette at bake time and preserve UV seams explicitly. Check a repeated brick texture on both sides of a mirrored wall.

## 08.04 · Shaders, texture baking and VFX

Provide pipeline-specific variants for outlines, stylization, wetness, glass, emission, holograms, snow and dissolve. Bake colour, normals, occlusion, height, metallic, smoothness and emission with padding and channel metadata. Pool particles for dust, impacts, smoke, magic and weather.

**Acceptance test** — Bake brick relief to a low-detail surface. Check seams, normal orientation, distant mip levels, unsupported shader diagnostics and reduced-effect mode.

**Integration** — Render features and shader passes differ across Built-in, URP and HDRP. Declare a capability per pipeline. Start with plain material fallback and a URP adapter. Verify depth, transparency, colour-space conversion and required shader variants in a player build.

## 08.05 · Character and creature studio

Use body plans, proportions, limb attachment rules, symmetry, clothing slots and facial controls. Start with a biped and one quadruped. Extend to wings, radial limbs, mechanical and alien bodies only with matching locomotion providers. Mark skeleton changes as potentially invalidating clips.

**Acceptance test** — Swap clothing on a resized character. A six-limbed variant reports missing gait bindings instead of silently using a biped rig.

**Research** — Skeleton generation cannot infer reliable deformation from every silhouette. Require labelled joints and validated templates before auto-binding. Fall back to manual rig guides for unmatched anatomy. Review extreme poses for skin penetration and detached clothing.

## 08.06 · Rigging and motion

Support skeleton guides, weight inspection, compatible retargeting, blend trees, root-motion ownership, foot and hand IK, facial tracks, lip sync, animation events, ragdoll recovery and imported motion. Use pivots and splines for mechanical sequences. Evaluate motion matching separately.

**Acceptance test** — Approach a door from both directions. Align the hand to its handle, avoid foot sliding, cancel safely and return to locomotion. Check the animation at different frame rates.

**Integration** — Animation Rigging supplies constraints. Automatic weights, gait generation and retargeting need their own workflow. Define one root-motion owner, run IK against final targets and release constraints on interruption. Test a missing hand target during a blend.

## 08.07 · Lighting and sky previews

Define room light groups, baked versus live policy, sun path, probes, switches, flicker, outages, exposure and shadow limits. Preview indoor and outdoor views across the clock. Flag stale bakes when geometry changes.

**Acceptance test** — Destroy a powered lamp and switch to night. Verify fallback visibility, emergency lights and flash-reduction settings.

**Prototype** — Turning off a lamp leaves baked indirect illumination behind. Separate switchable direct lights from baked ambience. Use authored lighting variants for major state changes or label residual illumination as an approximation. Compare night captures before and after a breach.

## 08.08 · Cameras and cinematics

Offer first-person, third-person, isometric, side, top-down, spectator and photo rigs. Add collision probes, aim targets, shake limits and optional Cinemachine and Timeline adapters. Sequence shots, blocking, focus and handoff events with explicit skip behaviour.

**Acceptance test** — Run a doorway tracking shot, skip midway and check framing, camera collision, restored input and exactly one story transition.

**Integration** — A timeline skip can bypass events or leave two active cameras. Resolve required narrative changes through the same idempotent completion operation. Restore input, previous camera, audio listener and control state on skip, unload and cancellation.

## 08.09 · Audio and adaptive score

Map surfaces to footsteps and rooms to ambience, obstruction, reverb and portals. Route sound through mixer groups. Crossfade score layers with director state and cooldowns. Support deliberate silence, dialogue priority, subtitles and reduced peaks.

**Acceptance test** — Close a door, breach a wall and listen from both rooms. Occlusion updates once, captions remain synchronized and a rapid state change avoids repeated music starts.

**Forma** — Straight-line obstruction misses an open route around a wall. Use bounded room-portal traversal for important voices and a cheap direct check for others. Smooth gain changes, invalidate on door revision and test simultaneous listeners or document single-listener scope.

## 08.10 · UI and localization

Use reusable themes, typography, layout tokens and shared view models for menus, HUD, inventory, minimap, quests, dialogue, settings and notifications. Support focus navigation, safe areas, text expansion and missing-string fallbacks.

**Acceptance test** — Complete a menu-to-inventory flow on keyboard and controller with enlarged text, a long translation and a narrow display.

**Integration** — Hover-only actions and clipping can block keyboard or translated layouts. Define explicit focus order, accessible names and minimum layout constraints. Test long translated text, safe areas, right-to-left requirements and a missing glyph fallback.

## 08.11 · Input and accessibility

Separate gameplay, UI, vehicle and cinematic action maps. Support keyboard, pointer, controller and optional touch or XR adapters. Persist remaps, sensitivity, hold or toggle choices, subtitles, colour-safe cues, shake, field of view, difficulty and reduced flashing.

**Acceptance test** — Remap Interact, restart, open a menu and verify no gameplay action leaks through. Complete a colour-based puzzle using its redundant symbol cues.

**Integration** — Multiple action maps can process one press twice. Bind actions to player and device, consume context changes and restore maps on close. Test unplugging a controller during a rebind. Offer a keyboard-only recovery path.

## Unity references

[Animation Rigging](https://docs.unity3d.com/6000.0/Documentation/Manual/com.unity.animation.rigging.html) · [Cinemachine](https://docs.unity3d.com/6000.0/Documentation/Manual/com.unity.cinemachine.html) · [Timeline](https://docs.unity3d.com/6000.0/Documentation/Manual/com.unity.timeline.html) · [Input System](https://docs.unity3d.com/6000.0/Documentation/Manual/com.unity.inputsystem.html) · [URP full-screen passes](https://docs.unity3d.com/6000.0/Documentation/Manual/urp/renderer-features/renderer-feature-full-screen-pass.html)
