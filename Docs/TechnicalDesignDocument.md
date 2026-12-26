# CricketVR: Technical Design Document

**Updated 2026-12-23 against `master` at `b37319e7`.** For anyone, person or Claude session, about to change the code.

This describes how the game is built today. What the game does is in
[GameDesignDocument.html](GameDesignDocument.html), the state of each feature in
[ProjectStatus.md](ProjectStatus.md), and the plan in [Roadmap.md](Roadmap.md). The September version, about the
Unity 2022 code, is in git history (`bbde3410`).

Files are named without line numbers, because those go stale. Most classes open with a comment that explains the
design and the reason for it. **Read that comment before changing a class.**

---

## 1. Start here

- **What it is:** a VR cricket batting game for Meta Quest, plus a browser page (or second headset) from which another
  person can bowl.
- **Engine:** Unity `6000.3.24f1`, URP 17.3, OpenXR with Meta's extensions. Android, IL2CPP, ARM64.
- **Size:** about 64,000 lines in `Assets/Scripts` (366 files) and 40,000 in `Assets/Editor`, including 121 test files.
- **Orchestrator:** `Main`, a partial class over four files, owns the ball's state machine. Other systems listen for its
  state changes.
- **Rules are pure code:** most rules and maths have no scene in them, and have EditMode tests. Scene components call them.
- **Scenes and prefabs are saved assets:** editor builders wrote them. Almost nothing is built in code at load.

### Before you change something

1. Do not edit `Assets/Oculus`, `Assets/Plugins/Pixelplacement`, `Assets/TextMesh Pro` or `Assets/MobileDependencyResolver`. They are third-party.
2. To change a generated prefab or menu, change its builder and rerun it. A hand edit is lost at the next rebuild (section 12).
3. Put a new rule in a pure class with a test, and keep the scene component thin.
4. A new way of being out needs a case in `Dismissals`, `HUD` and `BallLedger` (section 5).
5. Anything that moves the ball must use `BallFlight`, or aim, flight and fielding will disagree (section 4).
6. If a Local Match message changes meaning, raise `LocalVersion.Current` and keep old peers working (section 9).
7. Run the checks in section 13. A clean compile does not prove that scene references still resolve.

---

## 2. Repository layout

| Path | Contents |
|---|---|
| `Assets/Scripts/` | The game. The root holds the oldest and most central classes |
| `Assets/Scripts/Match/`, `Match/Running/` | Match flow, formats, umpiring, dismissals, conditions, running |
| `Assets/Scripts/Bowling/`, `Fielding/` | Bowling choices and bodies; fielding choices and bodies |
| `Assets/Scripts/Career/` | Career, in `World`, `Match`, `Partner`, `Drills`, `Goals`, `Locker`, `Replay` |
| `Assets/Scripts/LocalMatch/` | Two-player match: protocol, headset side, bowler side |
| `Assets/Scripts/Family/` | Family profiles and handicaps |
| `Assets/Scripts/UI/`, `Replay/`, `Audio/`, `Rendering/`, `Sky/`, `ClubGround/`, `Nets/` | As named |
| `Assets/Editor/` | Builders, bakers, play tests, build commands |
| `Assets/Editor/Tests/` | EditMode tests |
| `Assets/Resources/` | Prefabs, models, animations, sounds. **All of it ships in the APK, used or not** |
| `Assets/Scenes/` | The scenes in section 3 |
| `server/` | Node relay, which also hosts the laptop page locally |
| `cloudflare/` | The live relay and page host (Worker and Durable Object) |
| `Tools/` | Compile and reference checks, motion capture, sound and texture generators |
| `Docs/` | Documentation |

First-party code has no assembly definitions, so it compiles into `Assembly-CSharp` and `Assembly-CSharp-Editor`.
Only `LocalMatch` uses a namespace (`CricketVR.LocalMatch`).

---

## 3. Scenes and startup

| Scene | In the APK | Purpose |
|---|---|---|
| `Splash` | Yes, first | Main menu, in the dressing room |
| `CricketVR` | Yes | Every match: Quick Play, Career, Local Match (batter), replay theatre |
| `Nets` | Yes | Open nets, the career trial, drills, measured practice |
| `LocalBowlerVR` | Yes | Bowling from a second headset |
| `LocalBowlerWeb` | No: WebGL build | Bowling from a laptop browser |
| `BatOffsetDebug` | No | Editor-only grip check |

`CricketVR` is one scene dressed for the occasion:

- **`Main` prefab:** ball, bat, bowler, fielders, stumps, colliders, pitch, displays.
- **`Systems` object:** one child per system. Children that only sometimes apply are saved switched off, and
  `SceneSystems` turns them on for a career match, a Test, and so on.
- **`ClubGroundVenue`** swaps the stadium for the club ground. `StadiumConditions` and `StadiumLighting` set the pitch,
  crowd and light.
- **`Running`:** `RunPlay` and `RunView`.

Choices made in `Splash` reach the match through static classes that survive the load: `GameSettings`, `MatchSetup`,
`MatchFormat`, `CareerMatchSession`, `NetsSession`, `LocalMatchSession`, `QuickPlaySlots.PendingResume`.
`ModeMenus.Current` says which mode is being played.

---

## 4. The ball

### World frame

The pitch runs along X. The striker's stumps are at x = 10.30 and the bowler's at -10.36. Y is up. Off side is +Z for a
right-hander and -Z for a left-hander. The rope is a circle of about 56.6 m.

This frame never moves. When the ends change, `EndChange` turns the ground around the pitch instead.

### State machine

`Main.gameState` steps through `eGameState` in `MainStates.cs`, one step a frame. Setting it raises
`Main.onGameStateChanged`.

```mermaid
flowchart TD
    R[Ready] -->|A or Bowl| S[SelectDelivery, run-up]
    S -->|release event| D[DeliverBall]
    D --> L[DeliverBallLoop]
    L -->|bat| H[BallHit, BallHitLoop]
    L -->|stumps| B[Bowled]
    L -->|keeper, wide, LBW, stumped, hit wicket| M[BallMissed]
    L -->|byes and leg byes played on| H
    H -->|caught, settled or run out| F[BallFielded]
    H -->|over the rope| P[BallPastBoundary]
    H -->|hit wicket setting off| M
    B --> Z[ResetToReady]
    M --> Z
    F --> Z
    P --> Z
    Z --> R
```

- `StartNextBall` is the only way to begin a ball. `OverBreak`, `MatchFlow`, `MatchGate` and Local Match can each hold it back.
- LBW, stumped and hit wicket all end as `BallMissed`. The reason is in `Dismissals.Pending`.
- Listeners run inside the state change. Most must not change the state themselves.

### Flight

`BallFlight` is the only model of how a ball moves: drag, swing, bounce, turn and roll. It drives the live Rigidbody,
aims deliveries, and predicts for the fielders.

- `BallDelivery.Solve` finds the release velocity that pitches the ball at the chosen spot and line.
- The release point is the bowler's hand as posed on the release frame (`AnimatedBowlerRelease`), not the ball's transform.
- `BowlingParams.speedX` is an old "impulse" unit: m/s is the value divided by 0.2, and km/h is the value times 18.
- `PitchConditions` (in `StadiumConditions.cs`) changes bounce, grip, seam and turn for flat, green and dusty pitches.

**Physics step.** The project default is 0.01 s. On the headset `DisplayRate` sets it to one step a frame at 120 and
90 Hz, and two at 72. Anything that integrates must read `Time.fixedDeltaTime`.

### Weather and wear

`PitchWear` holds the rules, with no scene: what each `eWeather` does to swing, seam, turn and bounce, and how worn the
strip is after a number of balls. `StadiumConditions.BeforeBall` puts the result on the ground before each delivery is
aimed (`Main.StartNextBall`): `StadiumConditions.Current`, `BallFlight.SetPitch` and the pitch collider change together,
because the aim is worked out from the same bounce the physics will give. `MatchFlow.BallsOnPitch` counts both sides'
innings. `WeatherLook` changes the light, the sky and the rain; `ProceduralClouds` thickens the clouds.

---

## 5. Batting, umpiring and scoring

### Bat

| Class | Job |
|---|---|
| `Bat`, `BatPose`, `BatSweep` | Follows the hand and calls the contact code each frame |
| `BatContact` | Pure. Sweeps the ball against the blade in the bat's frame, then works out the exit velocity |
| `BatGeometry` | Toe, sweet spot, shoulder and faces, fitted from the mesh |
| `BattingHelp` | The Easy bat's extra help |
| `RealBlade` | What the contact would have been on a real-width blade |
| `BatGripCalibration` | Per-controller grip, set over passthrough |

PhysX does not resolve bat contact, which is how a fast swing avoids passing through the ball. Bat width is a
multiplier on the blade (4, 2 or 1). Swing speed is used at 90%, except that Easy uses it all.

### Who decides a dismissal

| Out | Judged by |
|---|---|
| Bowled | `Stump`, `Bail` (state `Bowled`) |
| Caught | Fielder takes the ball before it bounces; `CatchJudge` checks the rope |
| LBW | `BodyContact` finds the leg (`LegGuard`), `LbwRules` judges |
| Stumped | `KeeperCatcher` (in `KeeperStumping.cs`) with `CreaseRules` |
| Run out | `RunPlay` with `RunningRules` |
| Hit wicket | `HitWicket` |
| Retired | `HUDRetire` |

`Dismissals.Give` refuses a wicket off a no-ball or free hit. `GiveRunOut` does not.

`Appeal` sits between a judgment and its result. It delays the decision, offers reviews (`Reviews`, `BallTracking`),
and sends close run outs and stumpings to the third umpire. Without an `Appeal` object, as in the nets, decisions come
at once.

### Scoring

`HUD` is the scorebook as well as the scoreboard. It listens to the game state and scores the ball from the end state,
`Dismissals`, `Extras`, `NoBalls` and `RunPlay.Completed`.

- `HUD.BowledBalls` is the ball list: `*`, `1`, `4`, `W`, `wd`, `3wd`, `2b`, `1lb` and so on. Several screens read it.
- `HUD.BallScored` tells the umpire, crowd, field captain and Local Match what happened.
- `MatchFlow` (and `MatchFlowTest` for Tests) decides when an innings or match ends. `AIInnings` simulates the other side.
- `FormatRules` holds powerplays, bowler quotas, field limits and phases for each length.

`BallLedger` separately turns every ball faced into one `BallRecord`, raised on `BallFeed.Faced`. The career is built on it.

`NoBalls` gives a free hit after a no-ball in limited-overs matches only. `HUD` passes it the innings' length as each ball is scored.

---

## 6. Bowling

```mermaid
flowchart LR
    FC[FieldCaptain: plan and field] --> BA[BowlingAttack.Next]
    OP[OverPlanner: stock or variation] --> BA
    BL[BowlingLevels, FacedPace] --> BA
    BA --> BP[BowlingParams]
    LM[Local Match delivery] -->|LocalDeliveryOverride| BP
    BP --> BD[BallDelivery.Solve] --> BF[BallFlight]
```

- **Who bowls:** `BowlingAttack.PickNextBowler`, from quota, phase and spell length.
- **What he bowls:** `BowlerRepertoire` has the five kinds and their variations. `DeliveryPicker` picks line and length.
- **How good he is:** `BowlingLevels` scales pace, movement and the share of bad balls.
- **Plans:** `BowlingPlans` pairs a line of attack with a field. `BatterBook` remembers what has worked.
- **Overriding a ball:** `ForceKind`, `ForceDelivery` and `ForceShape` for tests and drills, and `LocalDeliveryOverride`
  for a person bowling.

**The body.** `AnimatedBowler` is a partial class over several files: arm, release, follow-through, round the wicket.
`MocapDelivery` plays captured actions. Each is an FBX in `Resources/Animations/Bowling/Mocap` with a `.mocap.json`
file beside it holding its measurements. There are 23, of which 22 are full actions. `BowlerGrip` poses the fingers for
the delivery. The capture pipeline is in [Tools/mocap/README.md](../Tools/mocap/README.md).

Quick Play team names and bowler kinds are in `Resources/Data/QuickPlayTeams.asset`.

---

## 7. Fielding and running

### Fielding

`AnimatedFielderManagement` predicts the hit ball's path with `BallFlight`, sends one man to meet it and one to back up,
and plans again every 0.1 s. Fielders see the ball 0.22 s late. The keeper and the bowler join the plan through `IFielder`.

| Concern | Classes |
|---|---|
| Moving, catching, picking up | `AnimatedFielder` and its partial files |
| Reaching with the whole body | `HumanoidReach`, `ReachMath`, `BodySelfCollision` |
| Falling and getting up | `FielderRagdoll` |
| Keeper | `KeeperCatcher`, and the `Keeper*` files |
| Drops and misfields | `FieldingErrors` |
| Field settings and limits | `FieldCaptain`, `FieldSets`, `FieldPlan` |
| Dead ball going home | `ThrowBack`, `ThrowFlight` |

Throws follow a planned arc; they are not simulated. `RunOutRules.HitChance` decides whether one hits.

### Running

- `RunningRules` is pure. Both batters share one progress value from crease to crease. It counts runs and says who is out.
- `RunPlay` steps it, takes the player's calls, chooses the end, and handles throws, cover, relays and overthrows.
  **It keeps the ball live after it is picked up.**
- `RunView` draws the batters and moves the view: glide, blink or stay, with a vignette.

`RunPlay` is used in every mode with running, so a change there affects Career and Quick Play as well as Local Match.

---

## 8. Career

A career is a `CareerProfile` (version 3) in one of six slots. Rules work on the profile with no scene.

| Part | Classes |
|---|---|
| Ladder, leagues, seasons | `Ladder`, `LeagueBuilder`, `CareerProgress` |
| Offers, selection | `Scouting`, `Selection` |
| Everything not played | `CareerSim` |
| Special matches | `CareerSituations` |
| Ratings | `CareerRatings`, from the last 300 counting `BallRecord`s |
| Playing a match | `CareerMatchSession` carries the plan; `CareerMatch` runs it in the scene |
| Watching the partner | `PartnerDirector`, `PartnerShotPlanner`, `PartnerSwing`, `NonStrikerView` |
| Nets | `NetsTrial`, `NetsDrillRun`, `DrillDefs`, `DrillScoring` |
| Extras | `CareerRecords`, `CoachGoals`, `Cosmetics`, `ReplayTheatre` |

- `CareerSettingsGuard` puts the career's own settings on for a match and restores the player's afterwards.
- Random choices are seeded with `StableHash`, because `string.GetHashCode` can differ between runtimes.
- `CareerMatchRecovery` deals with a match that never ended, such as one cut off by a flat battery.
- To change the save's shape, raise `CareerProfile.CurrentVersion` and migrate in `CareerSaves.Migrate`.

---

## 9. Local Match

The batter's headset is in charge. It runs the physics, the rules and the score. The bowler's side sends choices and
draws what it is told.

```mermaid
flowchart LR
    W["Bowler: laptop page or second headset<br/>WebMatchApp, WebLiveStage"] <-->|WebSocket| R["Relay: rooms by 4-digit code"]
    R <-->|WebSocket| V["Batter's headset<br/>LocalMatchVRBridge, game"]
```

### Messages

JSON for control, all in one flat class (`LocalWireMessage`). Binary for the live picture.

| Direction | Types |
|---|---|
| Room | `create_room`, `room_created`, `join_room`, `room_joined`, `leave_room`, `peer_status`, `ping`, `error` |
| Bowler to batter | `field_update`, `bowler_selected`, `delivery_locked`, `ai_bowling`, `howzat`, `review_request`, `throw_end`, `rematch`, `swap_roles_ok` |
| Batter to bowler | `batter_ready`, `ball_started`, `ball_result`, `ball_report`, `match_state`, `appeal`, `review_show`, `review_end`, `swap_roles` |
| Both | `hello`, `innings_ready`, `super_over_choice` |

A new message field goes in `LocalMatchProtocol.cs`. `JsonUtility` ignores unknown fields, so adding one is safe;
changing the meaning of an existing one is not.

### Live picture

`LocalTelemetryFrame` (version 2) carries the ball, bat, head, stumps, and 19 bones for each player. Frames go out at
up to 40 a second with the ball live and 30 otherwise, at about 2 KB each. `LivePlayoutClock` smooths uneven arrival by
playing 0.06 to 0.25 s behind. Frames are dropped, not queued, when the connection falls behind.

### Rules on the bowler's side

`LocalMatchStateMachine` runs innings, Super Over and result. `TimingMeter` turns the marker into scatter. `BowlerSpell`
has tiredness and form. `BallReports` writes the report. `SavedFields` keeps four fields on the bowler's device.

### Versions

The headset and the page are updated separately. Each sends `LocalVersion.Current` (now 5) when they meet. They can
still play when the numbers differ; the players are told which side to update, and newer features are held back.

### Relays

| | `server/` | `cloudflare/` |
|---|---|---|
| Runs on | Node with `ws`, port 8080 | Worker with one Durable Object |
| Use | Local testing, or any Node host | The live address, in `LocalMatchSession.DefaultRelayUrl` |
| Page files | `server/public` | Copied from the WebGL build by `prepare-assets.js` |

Both hold a room for 10 minutes after a drop, use a token to prove a rejoin, and limit how fast codes can be made or
guessed. **The room logic exists twice**, in `server/rooms.js` and `cloudflare/src/index.js`. Change both.

The relay address can be overridden with a `relay_url.txt` file in the app's data folder or a saved preference.

### Highlights and commentary on the laptop

`MatchReel` picks the balls worth keeping from each `ball_result` and `WebLiveStage.TakeBall` hands over their telemetry
packets, cut to the ball. `WebMatchHighlights` plays them through the ordinary replay and records the page's canvas as they
play (`Plugins/WebGL/LocalMatchReel.jslib`). Nothing is uploaded. Sharing to another app needs https or localhost, a rule of
browsers; otherwise only "Save video" is offered.

`ball_result.say` is the commentator's line by its clip's name ("four_2"). The words are in
`Resources/Commentary/lines.json`, read by `Commentary` and by the script that renders the voice, so they cannot differ.

### Second headset

`LocalBowlerVR` reuses `WebMatchApp` and `WebLiveStage`, with `HeadsetBowler` adding controller buttons. At the innings
break `swap_roles` makes the two headsets change jobs. "Web" in a class name therefore means "bowler's side", not
only a browser.

---

## 10. Player, input and interface

- **Rig:** `XRRigSetup` sets a floor-level origin. `RoomFacing` and `RoomSpot` remember which way the pitch runs in the
  real room, and where the crease is.
- **Controllers:** `XRControllerTracker` reads poses again just before rendering, so the bat matches the view.
- **Buttons:** in a match or the nets, read them through `Main.GetButton`, not `XRInput` directly. It holds presses back while a menu or the
  grip calibration is open (`GameButtons`). `HeadsetBowler` reads `XRInput` itself, because its scene has no `Main` script.
- **Editor keys:** right Shift is A, `/` is B, left Shift is X, `Z` is Y, Escape is Menu, `Q` and `E` are the left and right triggers.
- **Menus:** `MenuRoot` hosts named `MenuScreen`s, and `MenuStack` decides what Back does. `OpenXRMenuInputModule` drives
  the laser. `MenuLayout` fixes where panels appear, and `GrabbablePanel` lets the player move them.
- **Settings:** `GameSettings` is the only thing the settings screens edit. It raises `Changed`, and `Main` applies it.
- **Family:** `FamilyProfiles.Select` stores the live settings with the last batter, then puts the new person's in.
  Everything else keeps reading `GameSettings`.

---

## 11. Saved data

| What | Where | Owner |
|---|---|---|
| Settings, grip, match set-up, match history | PlayerPrefs | `GameSettings`, `MatchSetup`, `MatchHistory`, others |
| Family | `family.json` | `FamilyProfiles` |
| Careers | `career/slotN.json`, with a `.bak` | `CareerSaves` |
| Record replays | `clips/slotN/*.cvrclip` | `ReplayVault` |
| Quick Play matches | `quickplay/<format>.json` | `QuickPlaySlots`, `QuickPlayAutosave` |
| Bowler's fields | PlayerPrefs, or browser storage | `SavedFields` |

Files are under `Application.persistentDataPath`. Careers, family and Quick Play files are written to a temporary file
first. `eMatchFormat` is saved by number, so add new values at the end.

**Uninstalling the app deletes all of this.** Install updates over the top with `adb install -r`.

---

## 12. Assets made by builders

Editor commands wrote the prefabs, menus and scene objects. Each explains itself in its class comment.

| Menu | Makes |
|---|---|
| `Tools > CricketVR` | Menus, settings pages, scoreboards, ragdolls, audio mixer, club ground, far-away meshes, APK, WebGL |
| `CricketVR > Scene Objects` | Umpire, pitch surfaces, lighting, running, appeals, replay overlay. See its [README](../Assets/Editor/SceneObjects/README.md) |
| `CricketVR > Bowling` | Captured actions and their measurements |

Both Local Match bowler scenes are generated from `CricketVR` by `LocalMatchSceneBuilder`. After changing the stadium or
players, rebuild both, or the bowler will see the old ones.

---

## 13. Build and test

### Checks without the Editor

```bash
python3 Tools/verify_compile.py
```

```bash
python3 Tools/scan_guids.py
```

The first compiles the runtime code as a player build sees it, with no `UnityEditor`. The second finds scripts that
scenes and prefabs can no longer resolve; four are known and expected.

### Tests

| Kind | How |
|---|---|
| EditMode | Window > General > Test Runner. State on 2026-12-25: 1,233 tests, 1 skipped, 2 failed (bowling animation, see [ProjectStatus.md](ProjectStatus.md)) |
| Play tests | `GameLoopTest`, `DismissalPlayTest`, `AppealPlayTest`, `RunningPlayTest` bowl real balls in Play mode |
| Relay | `npm test` in `server/`; `cloudflare/test-worker.js` against a running Worker |

There is no automatic check on pull requests yet (roadmap J1).

### Builds

| Build | How | Output |
|---|---|---|
| Quest | `Tools > CricketVR > Build Quest APK`, or `-executeMethod BuildAndroidApk.Build` | `Builds/Android/CricketVR.apk` |
| Laptop page | `Tools > CricketVR > Build Local Match WebGL` (needs the WebGL module) | `server/public` |
| Publish the page | `npm run deploy` in `cloudflare/`, by the account's owner | The live address |

Before a Quest build, check that the Meta Quest features and controller profiles are still on in
`Assets/XR/Settings/OpenXR Package Settings.asset`. That file has drifted before.

### Problems that only happen on the headset

```bash
adb logcat -s Unity
```

`PerfLog` writes frame rate, slow frames and memory there regularly.

---

## 14. Rendering and performance

- One URP asset, `Assets/Settings/URP-Quest.asset`, at every quality level: 4x MSAA, no HDR, one shadow cascade to 25 m.
- `DisplayRate` starts each scene at 120 Hz and steps down to 90 or 72 if the game cannot hold it. It never steps up mid-scene.
- `PersonLod` swaps people for lighter meshes with distance.
- The crowd moves in its shader, so it costs little on the processor.
- Replays are rebuilt from recorded poses (`ShotRecorder`), not filmed frames.

Measured: a steady 90 fps in career on a Quest 3S (2026-12-22). Local Match has not been measured on a headset.

---

## 15. Script order

Bodies are posed in a fixed order. Break it and hands miss the ball, or replays record the wrong pose.

| Order | Script |
|---|---|
| -200 | `PartnerBatter` |
| -100, -90 | `XRRigSetup` and `PartnerContact`, then `RunView` |
| -80 to -10 | `SeatedPose`, `HumanoidReach` (-50), `BodySelfCollision` (-40), `BowlerGrip` (-10) |
| 0 | Everything else; fielders and keeper carry the ball |
| 100 | `FielderRagdoll` |
| 850, 900 | `PartnerBatterBody` and wicket celebrations, then `FielderLook` |
| 1000 | `ShotRecorder` |
| 1050 | `LocalMatchVRBridge`, sends the final poses |
| 1100 | `BallLedger` |

---

## 16. Technical debt

| Item | Effect |
|---|---|
| Most features added since 2026-12-21 are untried in a headset | Tuning numbers are first guesses |
| `Main`, `HUD` and `AnimatedBowler` are reached through `Instance` everywhere | Hard to test; more than one per scene would break |
| `HUD` mixes scorebook and display | Scoring changes risk the board, and the other way round |
| Room logic is duplicated in two relays | They can drift apart |
| The vendored Oculus SDK remains, with OpenXR doing the work | Size, and a build step to undo its manifest change (`RestoreLauncherCategory`) |
| 714 MB in `Assets/Resources`, 1.3 GB of git history | Large app, slow clones (J7) |
| Old code: `Fielder.cs`, the disabled `Old Fielders`, unused `Main` fields, `BallDiagnostics` | Misleads readers |
