# 07 · Save data, multiplayer and game templates

[Guide index](README.md) · [Notion source](https://app.notion.com/p/43d6c5aa6f338163b348d6ac3596844d)

**Stage D for local saves · Stage F for optional online play.** Keep the single-player build functional without a network package. Share identifiers, state transitions and test fixtures between local and networked variants.

## 07.01 · Save, load and world persistence

Store a versioned manifest, content revision, world seed, actor records, quest flags, clocks and changed cell data. Save owned state through registered providers. Write a temporary slot, verify it and retain the previous valid version. Support checkpoints, manual slots and autosave. Add cloud conflict comparison only with a configured provider.

**Acceptance test** — Interrupt a write, restore the prior slot and load a world with a repaired wall, moved prop and harvested plant. Missing optional providers preserve their data.

**Integration** — Persistent storage differs by platform and can be unavailable. Introduce a storage provider with capabilities for quotas, durable commits and backup recovery. Keep two checksummed versions where replacement cannot be atomic. Test interrupted writes, full storage, unsupported persistence and future-schema slots.

## 07.02 · Networking adapter

Abstract player identity, session lifecycle, ownership and state replication over an established Unity-compatible provider. Define authority for each command. Replicate authoritative outcomes and snapshot revisions. Late joiners receive the current baseline plus later events. Keep cosmetic debris local.

**Acceptance test** — Join after a bridge breaks and compare support IDs and traversability. Reconnect mid-trade without duplicate rewards.

**Integration** — A transport does not decide authority or restore late joiners. Have the authority sequence accepted commands, send a snapshot at revision N and buffer later events until acknowledgement. Retain an offline implementation. Test dropped acknowledgements and duplicate inventory requests.

## 07.03 · Match management

Configure lobby, ready check, teams, spawn points, round clock, objective scoring, elimination, respawn, spectating, conclusion and reset. Provide rules for arena, cooperative waves, extraction, racing, hide-and-seek, capture, team play and a last-player-standing mode with shrinking zones.

**Acceptance test** — Start a private match, disconnect the leader and test simultaneous final eliminations. Resolve a tie under explicit rules and reset all round state.

**Forma** — Disconnecting a lobby owner differs from losing the simulation host. Specify supported migration per provider. Without migration, end cleanly and preserve confirmed results. Apply deterministic tie rules and reject delayed messages from the previous round.

## 07.04 · Networking lab

Use a provider simulator or isolated local test clients to model latency, jitter, packet loss, reconnects and delayed loading. Measure bandwidth, convergence time, server tick cost and ownership conflicts. Begin with two clients. Record when larger tests require additional hardware.

**Acceptance test** — Place one structure under simulated lag, reconnect and compare authority and client snapshots. A mismatch identifies the first divergent event.

**Integration** — Local clients share resources and can hide network differences. Record topology and transport versions. Use Multiplayer Play Mode only within the installed version’s limits, then separate builds for real transport tests. Mark scale and cross-platform claims unverified until measured.

## 07.05 · Game Factory

Choose 2D or 3D, genre, target hardware, camera, input, modules and art profile. Resolve dependencies, display a file and package plan and generate a sandbox with scenes, prefabs, sample objectives and tests. Keep module versions and seed in a manifest. Never overwrite protected files on regeneration.

**Acceptance test** — Create a minimal platformer with no weather or networking dependencies. Regenerate after editing one platform and retain the override.

**Forma** — Changing packages can trigger compilation and reload halfway through creation. Persist a generation manifest, resume after successful import and fail on incompatible dependencies before writing scenes. Keep separate 2D and 3D physics providers. Start with one supported 3D template.

## 07.06 · Original genre fixtures

Build three small integration examples. A psychological mystery uses fog and room states. A survival puzzle uses finite inventory and a shortcut. A stylized arena uses placement, a shrinking zone and simulated competitors. Use original names, characters, layouts and art.

**Acceptance test** — For each fixture prove spawn, a meaningful decision, one failure and recovery path, a reachable ending and a successful reset. Record which modules were required.

**Forma** — A single showcase can hide dependencies on scripts from another sample. Import each genre fixture into a clean project, run the minimum catalogue first and verify missing optional services have a documented fallback. Capture a completion trace and reset diff.

## Unity references

[Platform save paths](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/Application-persistentDataPath.html) · [Netcode for GameObjects](https://docs.unity3d.com/6000.0/Documentation/Manual/com.unity.netcode.gameobjects.html) · [Multiplayer Play Mode](https://docs.unity3d.com/6000.0/Documentation/Manual/com.unity.multiplayer.playmode.html) · [Test Framework](https://docs.unity3d.com/6000.0/Documentation/Manual/com.unity.test-framework.html)
