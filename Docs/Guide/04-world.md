# 04 · World, terrain, climate and streaming

[Guide index](README.md) · [Notion source](https://app.notion.com/p/43d6c5aa6f338177a2f1ca2bdc011104)

**Stages E–F · Depends on stable IDs, seeds, spatial queries and runtime state.** Use a shared world coordinate system, cell IDs, simulation clock and environment samples. Separate the weather at a location from the camera effects used to depict it.

## 04.01 · Terrain and foundations

Store brush layers for elevation, smoothing, erosion, biome paint, cliffs, islands and building pads. Use heightfields for continuous surfaces and separate geometry for caves, arches and tunnels. Bind pads to footprint revisions with graded edges and retaining options.

**Acceptance test** — Move a house uphill. Its old pad disappears, its new foundation touches terrain and a nearby hand-sculpted cave stays intact.

**Unity + Forma** — A heightfield cannot represent two heights at one horizontal point. Cut a terrain hole, attach a separate cave mesh and reconcile terrain, collision and navigation at its lip. Stage changes on copied TerrainData. Delay LOD work during a stroke and synchronize at commit.

## 04.02 · Roads, rivers and paths

Represent a spline with node IDs, tangents, width, banking and elevation. Sweep cross-sections for roads, rails, rivers, cables and pipes. Place repeated sockets for fences and bridge supports. Rebuild intersections and adjacent terrain along changed spans.

**Acceptance test** — Drag a road junction and inspect lane continuity, curb gaps, fence spacing and endpoint links.

**Integration** — Spline sampling alone cannot form a junction. Resample by distance, transport a stable frame through bends, trim crossing strips and generate a junction patch. Flag impossible turn radii. Check closed loops for a twist seam.

## 04.03 · Time, calendars and sky

Drive a simulation clock with configurable day length, seasons, lunar cycles, suns, moons, events, pause and acceleration. Store an absolute tick plus calendar configuration. Rewind only supported systems from snapshots and input logs.

**Acceptance test** — Advance across midnight, save and reload. A scheduled shop opens once. Pause leaves real-time menus usable.

**Forma** — Time acceleration can skip triggers. Enumerate events in the interval after the last tick through the current tick, with persistent occurrence IDs. Record resumption boundaries. Rewind from an explicit checkpoint or disable it for unsupported systems.

## 04.04 · Atmosphere and regional weather

Blend zone profiles for temperature, humidity, wind, precipitation, cloud cover, fog, lightning and visibility. Schedule seeded fronts and fantasy effects such as spores. Separate cosmetic storms from simulated hazards. Use exposure masks and local roof checks to exclude interiors.

**Acceptance test** — Walk from dry weather into rain and through a doorway. Break one roof tile. Only exposed areas receive rain and wetness. Repair restores shelter.

**Prototype** — Render-pipeline fog is visual. Use an independent zone sampler and a roof exposure grid with local probes. Invalidate cells on damage or repair. Test a bridge above an open courtyard and two cameras in different zones. Provide particles and material masks when advanced fog is unavailable.

## 04.05 · Nature and ecosystems

Distribute vegetation by slope, elevation, moisture, light, biome and seed. Keep painted exclusions and authored trees. Simulate growth, seasonal change and harvesting by patch. Feed nearby interactions and distant instances into separate render paths.

**Acceptance test** — Unload a harvested patch, advance the clock and revisit. Growth follows elapsed time without duplicating plants.

**Forma** — Instanced plants lack durable individual scene objects. Persist stable patch and sample IDs plus harvest deltas. Promote only interactive specimens to actors. Migrate regenerated patches explicitly to keep removed trees from reappearing.

## 04.06 · Water and custom liquids

Describe a liquid by level or flow curve, surface appearance, density, drag and gameplay tags. Offer cheap planes, spline rivers, waves, waterfalls, underwater cameras and optional connected-room filling. Sample buoyancy at stable points and cap simulation work.

**Acceptance test** — Float a crate, open a flood connection and close it. Check bounded volume transfer and a dry adjacent room. Low quality retains the gameplay waterline.

**Research** — Start with connected reservoirs and a shared surface sampler. Bound transfer by available volume, destination capacity and elapsed simulation time. Track inflows and outflows. Waves are cosmetic unless a buoyancy provider samples the same field. Test sealed and overflowing rooms.

## 04.07 · Environmental reactions

Translate samples and events into wetness, ice, fire, snow, wind response, damage and power changes. Use threshold hysteresis, cooldowns and a maximum propagation count. Keep gameplay state independent of particle visibility.

**Acceptance test** — Rain wets exposed ground, freezing changes its surface response and thaw restores it. Switching off VFX leaves the same state transitions.

**Forma** — Feedback between wetness, electricity and fire can loop. Queue state transitions by tick and source ID, deduplicate and defer overflow. Test simultaneous rain, power loss and repair in two event orders against a declared priority rule.

## 04.08 · Streaming and persistence

Partition large scenes by cell and building interior. Use preload margins, unload hysteresis and a memory budget. Load collision before admitting the player, restore saved deltas before showing a cell and cancel obsolete requests. Coordinate with 09 HLOD and 07 saves.

**Acceptance test** — Cross a boundary repeatedly, teleport away and return. Exactly one copy of each object exists and a damaged door remains damaged.

**Unity + Forma** — A scene load held at 0.9 can stall queued operations. Avoid waiting for a queued unload before allowing activation. Treat cancellation as loss of interest, complete and release obsolete loads, then enable gameplay only for the current generation after restoring colliders and state.

## 04.09 · Planet and large coordinates

Research a spherical patch hierarchy, radial gravity, local tangent frames, atmosphere and seeded continents. Keep persistent positions in a high-precision world frame and shift local Unity coordinates together. Prototype one surface patch and orbit transition before global generation.

**Acceptance test** — Cross a patch seam during an origin shift. Verify character orientation, anchor stability, physics continuity and save positions against a recorded tolerance.

**Research** — Floating origins affect trails, navigation, shaders, cameras and physics caches. Prototype two adjoining patches with a coordinated rebase between simulation ticks. Keep small local worlds available if gravity or navigation adapters cannot follow a radial frame.

## Unity references

[Terrain editing](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/TerrainData.SetHeights.html) · [Terrain holes](https://docs.unity3d.com/6000.0/Documentation/Manual/terrain-PaintHoles.html) · [Splines](https://docs.unity3d.com/6000.0/Documentation/Manual/com.unity.splines.html) · [Asynchronous scene loading](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/SceneManagement.SceneManager.LoadSceneAsync.html) · [Activation queue](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/AsyncOperation-allowSceneActivation.html)
