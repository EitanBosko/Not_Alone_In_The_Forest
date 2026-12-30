# Not Alone in the Forest

Unity 6.3 (URP) VR experiment for Meta Quest 2/3, built by three students. It tests whether a
humorous virtual companion reduces avoidance of unpleasant animals, compared with a neutral one.
Background and methodology: `README.md`.

## Experiment
- The participant physically walks a 7 m forest path back and forth, 10 passes. No joystick, no teleport.
- One animal per pass, beside the path.
- The avatar greets the participant face to face, then follows 1.5-2 m behind and plays one
  Hebrew clip before each animal.
- Conditions: Humorous or Neutral. Avatar, voice and timing must be identical in both.
- Main measure: how much participants avoid the animals (minimum horizontal distance).

## Design decisions
- Default is one condition per participant (between subjects). Two conditions are supported, 10 passes each.
- Path length stays 7 m but must be configurable; the room is not decided yet. Never hard-code it.
- Animals stand about 1.3 m from the path centre, between Z=2.5 and Z=4.5.
- 5 animals per side in random order, never more than 2 in a row on the same side.
- Each clip is linked to its animal by the `animal` id from `stimuli_pipeline/` (for example `01_wolf`),
  never by pass number.
- Matched pairs: two participants, one per condition, can run with the same animal order, sides and
  positions. The layout therefore depends only on the seed, never on the condition or participant ID.
- CSV rows include the sentence ID and the seed.

## Folders
- `stimuli_pipeline/`: Python filtering scripts and the Hebrew sentence CSVs.
- `unity_project/`: the Unity project (Editor 6000.3.31f1).
  - `Assets/Scenes/`: `XR_SimulatorTest` (simulator check), `Experiment` (stage 2).
  - `Assets/Prefabs/`: `ForestEnvironment`, `PathMarkers`, `Avatar`. Change content inside the prefab, not in the
    scene. Keep the pivot on the ground and forward as +Z.
  - `Assets/Prefabs/Animals/`: one prefab per animal, named by its id (`01_wolf` to `10_vulture_eagle`). See Animal rules.
    `Animal_Dummy` is only the placeholder for a new animal that has no prefab yet.
  - `Assets/Scripts/Experiment/`: session logic. `TrialManager` runs the flow; `TrialPlanner` (layout) and
    `PassMetrics` (measures) have no scene dependencies and are tested in `Assets/Tests/EditMode/`.
  - `Assets/Settings/ExperimentConfig.asset`: every experiment setting, animal and sentence.
  - `Assets/Audio/` (not created yet): recordings named by sentence id, for example `01_wolf_H1.wav`. Then run
    Tools > Not Alone > Import Sentences and Audio.
  - `Assets/Materials/`: placeholder materials.
  - `Assets/Settings/`: URP assets. Quest uses `Mobile_RPAsset`.
  - `Assets/XR/`, `Assets/XRI/`: OpenXR and XR Interaction Toolkit settings.
  - `Assets/Samples/`: package samples (the simulator). Do not edit.

## Animal rules
To replace an animal, edit only its prefab in `Assets/Prefabs/Animals/`. Do not rename or move it, and do not edit
`ExperimentConfig` or the scene. Then run Tools > Not Alone > Check Animals. The same check runs in the tests and when
Play starts.
- Root: rotation 0, scale 1. Put the model inside it, and rotate, scale and move only the model.
- Pivot: on the floor, under the front of the body. The lowest visible point is at Y=0 (5 cm tolerance). Only `07_bees` may
  be above the floor (`flies` in the config).
- Direction: the face looks along +Z. In the experiment +Z always points at the path.
- Path: nothing may pass 0.3 m in front of the pivot (animal distance 1.3 m minus half of the 2 m path), including during
  animation, which the check cannot see. A long body continues backwards (-Z). The forest walls are 1.2 m behind the pivot
  for now, so long animals need the forest moved back.
- Size: real size, 1 unit = 1 m. Approximate targets: wolf 0.8 m high; polar bear 1.3 m at the shoulder, 2.2 m long;
  leopard 0.65 m high, 1.3 m long; hyena 0.8 m high; lion 1.1 m high, 1.8 m long without the tail; coiled snake 0.6 m wide;
  bees about 0.5 m for the group; scorpion 0.15 m long; crocodile 3 m long, 0.5 m high; vulture 0.9 m high.
- Collider: one to three Box, Sphere or Capsule Colliders that fit the body. Tails and wings may stay outside. No detailed
  Mesh Collider, no disabled Collider, no Rigidbody.
- No sound on the animal. Every animal must look the same in both conditions.

## XR setup
- OpenXR is enabled for Android only. In the Editor, Play mode uses the XR Interaction Simulator,
  which starts automatically and is not included in builds.
- Camera height: every XR Origin uses Floor tracking plus the `SimulatedEyeHeight` component
  (`Assets/Scripts/XR/`). It sets 1.6 m only with the simulator in the Editor. On the headset the
  height comes from tracking, so never add a fixed camera height.
- Android: IL2CPP, ARM64, Vulkan.
- Keep SH Evaluation Mode on Per Pixel in `Mobile_RPAsset`. Auto caused green blocks and white dots in the
  Editor on an Intel GPU.

## Session flow
- Start screen (calibration, codes A/B only) > dark, operator confirms > greeting > dark > passes.
- Each pass: turn in the dark > sentence in the dark > screen opens > walk. The screen starts to open `sentenceWindow`
  seconds after the sentence starts, in every pass and both conditions. The window must be longer than every recording.
- Temporary decision: playing the sentence in the dark still has to be tested on the headset and agreed with the lecturer.
- Calibration: the operator touches the start and end marks with a controller and pulls the trigger. It is required on
  the headset, lasts until the app closes or the headset is recentred, and can be skipped only in the simulator.
- Controller: trigger = select, A/X = confirm, hold B/Y 1.5 s = stop. In the Editor: mouse, Enter, Escape.
- Seed = base seed + order number. Side is left/right as the participant sees it.
- Time 0 is when the screen is fully open, so sentence times in the CSV are negative. Nothing is measured in the dark or while turning.
- Data: `ExperimentData/` in `Application.persistentDataPath`. Files are never overwritten.
- Test mode (animal names) must be off with real participants.
- Test a full session: start one in Play mode, then Tools > Not Alone > Auto-walk Current Session.

## Rules
- Never edit `.unity`, `.prefab`, `.asset` or `.meta` files as text. Use the Unity Editor through the
  Unity CLI, or Editor scripts.
- Do not download assets or run `git push` without asking.
- Work on a feature branch, in stages. Stop after each stage for testing.
- After each stage, check the Unity console for errors, then explain in simple Hebrew what changed and
  how to test it. Commit only after the user confirms.
- Commit each new asset together with its `.meta` file.
- Never commit participant data.

## Stages
1. Setup: CLAUDE.md, OpenXR, XR Interaction Toolkit, simulator.
2. Placeholder scene `Assets/Scenes/Experiment.unity` and prefabs.
3. Logic: ExperimentConfig, TrialManager, AvatarController, TelemetryLogger.
4. Sentence in the dark, controller calibration, first Quest test build (`unity_project/Builds/`, not in Git).
