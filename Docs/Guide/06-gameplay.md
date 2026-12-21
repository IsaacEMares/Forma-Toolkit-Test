# 06 · Characters, gameplay, narrative and direction

[Guide index](README.md) · [Notion source](https://app.notion.com/p/43d6c5aa6f3381d9b5abf80c060fcb96)

**Stages D–F · Start with a reference player and one accessible room.** Bind actor definitions to independent runtime state. Route actions through input, ability, animation and interaction interfaces. Use events for UI and persistence. A headless gameplay test must work without a camera.

## 06.01 · Player and traversal

Configure capsule dimensions, grounded checks, walk speed, slopes, step height, jump buffer, gravity, crouch and sprint. Extend with vault, ledge, climb, swim and parkour probes. Resolve checkpoints on solid ground. Use one movement authority per actor.

**Acceptance test** — Walk, jump, land and fall out of bounds. Restore at a safe checkpoint with cleared velocity. An obstructed ceiling prevents standing.

**Unity + Forma** — CharacterController.Move takes a displacement and supplies no gravity. Integrate velocity explicitly, pick either root motion or scripted displacement and reject blocked respawns with a safe fallback. Test the same jump across frame rates and capsule sizes.

## 06.02 · Health, combat and abilities

Use versioned ability definitions for target rules, cost, windup, active time, recovery and effects. Separate hit confirmation, damage mitigation, stamina, status stacking, blocking, dodge and knockback. Drive melee, projectile and magic actions from common events.

**Acceptance test** — Cancel a windup, block an attack and apply a timed effect. Verify resource costs, single damage application, expiry and death events.

**Forma** — Animation events may be skipped or replayed during blends. Advance ability phases on the simulation clock and use per-action hit IDs. Interrupt at each phase boundary and verify cost and damage never double-apply.

## 06.03 · Survival and progression

Model needs such as hunger, thirst, stamina and temperature through clock-driven rates and environment samples. Apply experience curves and prerequisite-based skill unlocks. Record permanent upgrades separately from temporary buffs.

**Acceptance test** — Advance a cold night in accelerated time. Compare resource totals with normal time within tolerance. Save and reload an acquired skill.

**Forma** — Simple elapsed-time multiplication fails when a rate changes at a threshold. Split long advances at weather, buff or need transitions. Compare one large advance with many small ones and round using documented tolerances.

## 06.04 · Inventory, equipment, crafting and loot

Separate item definitions from unique instances. Validate stack limits, weight, equipment sockets, recipe inputs and destination capacity before committing transfers. Generate seeded weighted loot with explicit guaranteed rewards.

**Acceptance test** — Fill a bag and attempt a craft. Failure consumes nothing. Equipping, dropping and reloading preserves unique item identity.

**Forma** — A shared item asset can leak quantity changes between owners. Keep live stacks and durability in instance records. Reserve all recipe inputs, verify output slots, then commit. Retry an interrupted transaction after reload.

## 06.05 · Economy and businesses

Track currencies, shops, prices, supply, demand, production, wages, regional stock and property ownership. Use bounded pricing rules and a transaction ledger. Simulate unloaded regions at coarse intervals with a recorded clock.

**Acceptance test** — Trigger a shortage and restock. Prices remain in bounds. A failed purchase leaves money and stock unchanged.

**Forma** — Floating-point rounding and background catch-up can create money. Use integer minor units, explicit rounding and a balanced ledger with named sources and sinks. Compare stock and funds before and after replaying a trade ID.

## 06.06 · Navigation and perception

Use a Unity navigation adapter, per-agent radii, links for doors and climbs, patrol routes and obstacle updates. Cache hearing and visibility queries by budget. Revalidate paths on door, breach or streaming changes. Expose blocked links in the inspector.

**Acceptance test** — Route a small agent and a large agent through the same hallway. Only the small one fits. Open a breach and verify a new route.

**Integration** — SetDestination can accept a request before finding a path. Wait until pathPending clears, then distinguish complete, partial and invalid results. Validate the endpoint, agent type and current navigation revision. Timeout with diagnostics rather than reporting success.

## 06.07 · Behavior, memory and factions

Offer state machines first, with behavior tree or utility providers later. Separate sensory facts, expiring memories, needs, schedules, faction attitudes and personal relationships. Decrease distant update rates. Expose the chosen action and rejected alternatives.

**Acceptance test** — A merchant follows a work schedule, remembers a trade, reacts to a closed route and resumes work after a reload.

**Forma** — A sleeping NPC may wake with obsolete memories or object handles. Store IDs and expiry ticks, reacquire live targets and use a safe idle action if unavailable. Test a shopkeeper returning after the shop is destroyed.

## 06.08 · Dialogue, quests and narrative

Use stable node IDs, localized text keys, conditional choices, reputation, objectives and one-time rewards. Store decisions separately from scene objects. Handle missing quest actors with alternate paths and allow cutscene skipping without losing required flags.

**Acceptance test** — Complete two branches from the same checkpoint. Verify independent endings, exactly one reward and a valid fallback if a character is unavailable.

**Forma** — A skipped scene and a dialogue callback can trigger the same outcome. Route both through an idempotent quest transition keyed by actor, quest and milestone. Validate missing localization and a removed actor on load.

## 06.09 · Progression and puzzles

Model locks, keys, clues, circuits, inventory combinations, pressure plates and moving parts as transitions with prerequisites and consumed resources. Explore reachable states with a configurable cap. Report unknown if the cap is reached and show a witness path on success.

**Acceptance test** — Place a key behind its own lock and flag the dead end. Add a shortcut and exhibit the completion path. Test consumable keys as well.

**Forma** — Room reachability alone misses consumable dead ends. Include key counts, consumed flags and lock state. Distinguish a solution from guaranteed recoverability. Test wasting the only key on a side room and report the irreversible choice.

## 06.10 · Director and encounter designer

Place exploration beats, danger windows, escape paths, spawn conditions, reinforcement limits and recovery zones on a timeline. Sample tension and resource availability with bounded difficulty changes. Maintain encounter seeds and never silently invalidate required objectives.

**Acceptance test** — Run beginner and experienced routes. Compare duration, damage, retreats and supply use. A designated safe room remains safe under both profiles.

**Forma** — An adaptive director can undermine authored encounters. Reserve story-critical actors and resources. Enforce caps and cooldowns only on optional spawns. Log the seed, decisions and observed inputs so a reported difficulty spike can be reproduced.

## 06.11 · Horror and alternate realities

Overlay authored versions of the same room using shared anchors and state-specific lighting, audio, geometry and paths. Schedule looping corridors, moving shadows, perception effects and hallucinations. Offer low-flash and reduced-motion alternatives.

**Acceptance test** — Swap to a decayed room while standing at its doorway. Validate a safe pose, persistence of the quest item and a reachable exit in both versions.

**Prototype** — Changing geometry under the player can trap the capsule. Stage destination collision, resolve a common anchor, check clearance and escape paths, then transfer actors. Abort the transition if no safe match exists. Preserve a low-sensory alternative.

## 06.12 · Balance laboratory

Run repeatable simulations of loot, encounter outcomes, economy and leveling across strategy profiles. Keep raw seeds and distributions. Compare median and worst-case outcomes against design targets. Flag sparse or inconclusive evidence.

**Acceptance test** — Replay an outlier seed and explain the cause. Human review decides whether difficulty, pacing and fear feel right.

**Forma** — A simplified simulation can optimize for a fictional player. Compare simulation distributions with recorded Play Mode sessions, retain divergent cases and show sample counts. Escalate uncertain balance decisions for playtesting.

## Unity references

[CharacterController movement](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/CharacterController.Move.html) · [Asynchronous paths](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/AI.NavMeshAgent.SetDestination.html) · [AI Navigation](https://docs.unity3d.com/6000.0/Documentation/Manual/com.unity.ai.navigation.html) · [Input System](https://docs.unity3d.com/6000.0/Documentation/Manual/com.unity.inputsystem.html)
