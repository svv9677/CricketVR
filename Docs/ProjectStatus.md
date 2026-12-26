# CricketVR: Project Status and Feature Checklist

**As of 2026-12-21, `master` at `231348ee`** (includes Tarun's PRs 3 to 7: 276 commits since `1a0ea4d5`).

This is the starting point for the two-week roadmap. The technical and design documents were rewritten on
2026-12-23 and describe the current game. The revival plan, issue backlog, baseline and scene realism plan date
from September: useful history, but where they disagree with this file, trust this one.

**How to read the checkboxes**

- `[x]` The feature is in the code. Unless a line says otherwise, that comes from reading the code and
  commit notes and from automated tests. It has **not** been re-tested in a headset for this document.
- `[~]` Present, but incomplete or with a known problem.
- `[ ]` Not built.

---

## 1. Health check

Run on 2026-12-21 in Unity 6000.3.24f1 with Android as the active platform, on Rao's Intel Mac.

| Check | Result |
|---|---|
| Project opens, all assets import | Pass, no errors |
| Editor compile | Pass, 0 errors, 3 minor warnings |
| Player-view compile (`Tools/verify_compile.py`) | Pass, 427 sources, 0 errors |
| Script reference scan (`Tools/scan_guids.py`) | Pass, 4 dangling, the known baseline |
| Missing scripts, prefabs, materials in Splash, CricketVR, Nets, LocalBowlerWeb | None |
| Prefabs under `Assets/Resources` (29) | None with missing scripts |
| Android setup: OpenXR loader, Meta Quest feature, Touch / Pro / Plus controllers, foveation | On |
| Android SDK levels, backend | Min 32, target 34, IL2CPP, ARM64 |
| EditMode tests (1,233 on 2026-12-25) | All but 3: 1 skipped, 2 failed: `MocapDeliveryTests.FullActionsAreWiredFromIdleAtTheirOwnSpeed` (Bhuvneshwar) and `FullActionSidecarsHoldWhatIsMeasured` (Starc). Both date from the bowling animation change in `987de415`; for Tarun to check |
| LBW, stumping and leg byes (`DismissalPlayTest`, 9 balls) | Pass |
| Appeals, close run outs and overthrows (`AppealPlayTest`, 4 balls) | Pass |
| Running and run outs (`RunningPlayTest`, 7 balls; and a career match from both ends) | Pass |
| Full Local Match, Editor as the headset, scripted bowler, local relay | Pass: two innings and a Super Over |
| Two headsets changing jobs, both ways, Editor and a scripted player, local relay (2026-12-23) | Pass |
| Play test: 4 balls in CricketVR (`GameLoopTest`) | Pass, none stuck |
| Splash and Nets start in Play mode | Pass, no errors |
| Local Match relay server tests (`server/test.js`) | Pass (run with `ws` 8.13; the lockfile has 8.23) |
| Quest APK build | Pass, 188 MB (2026-12-23, with the headset bowler scene) |
| Laptop client build | Pass (2026-12-22, `server/public`) |
| Live Cloudflare relay | Pass: rooms, messages, 400 of 400 live frames; median delay 0.25 s, 95% within 0.75 s |
| **Headset test and frame rate** | Quest 3S, 2026-12-22: career loads and saves, a steady 90 fps over 48 s. LBW, stumping and Local Match not yet tried in the headset |

### Two tests that failed on 2026-12-21, since fixed

1. **`MocapDeliveryTests.CapturedActionsFollowTheTable`: the test is out of date.** Commit `f76d72e8`
   changed the bowling type of three bowlers, but the test's tables still have the old types:
   Anderson (now Medium), Boult (now Medium) and Narine (now Mystery). The game data matches the commit's
   stated intent. Fix: update the test tables.
2. **`CareerSituationsTests.AShortenedGame_...`: a rounding difference.** Expected 0.663919449, got
   0.663919389. The test compares two decimals for exact equality. Tarun's commits record the suite
   passing, so the likely cause is a different processor (this Mac is Intel). Fix: allow a tiny tolerance.

### Local change set aside during the pull

`Assets/XR/Settings/OpenXR Package Settings.asset` had an uncommitted local edit that turned **off** the
Meta Quest feature, the Touch Plus and Touch Pro controllers and the AR session for Android. That would
have broken a Quest build, and it conflicted with Tarun's version. It is saved in `git stash` as
`stash@{0}`. Unless it was deliberate, it can be dropped.

---

## 2. Features in the game

### Game modes
- [x] **Quick Play**: the last over, 1, 2, 5, 10, 20 or 50 overs, or a Test match; one saved match per length, Continue or New Game
- [x] **Career**: club to international (section below)
- [x] **Nets**: open practice; choose bowler, action, delivery, over or round the wicket
- [~] **Local Match**: one player bats in VR, the other bowls from a laptop browser, joined by a 4-digit code
  (section below)

### Teams (2026-12-23, not yet tried in a headset)
- [~] **Two sets of real sides**: the ten IPL teams and the twelve Test nations, sixteen players each with hand, role and
  bowling style. New Game's first step picks both from sliding rows; two IPL teams unless changed. Local Match has the
  same rows, one for each player. Edit them in `Assets/Scripts/Teams/`; sources in `Docs/TeamSources.md`
- [~] **The players look like cricketers** (they were in hoodies): jersey with the team's second colour as trim, cricket
  trousers, trainers. Same skeleton and animations. Non-commercial licence: `Docs/Cricketer.md`
- [~] **Skin tones**: six, spread at random over both sides (by name, so each player keeps his). Umpires, and the career
  player's own choice, are unchanged
- [~] **Kit colours** on the batters and the fielding side, in the match and on the laptop. When both sides wear much the
  same, the fielders change. Career keeps its own sides, and a Test match its whites

### Family (2026-12-23, not yet tried in a headset)
- [~] **Profiles**: up to 8 people, each with a name, hand, height, bat, pace faced, running choice and bat grip;
  switched from the main menu, or with Y at a Local Match innings break
- [~] **Handicaps**: a bat each, and gentle, normal or quick pace, in Quick Play and Local Match (career ignores them)
- [~] **Short formats**: 1 over, 2 overs, and a last-over chase
- [~] **Pause** is on the left controller's menu button; the right trigger calls
  a run and the left one stops it; B closes a menu or cancels.
  All the controls are in `Docs/Roadmap.md`
- [~] **Comfort**: while running, the view glides, blinks or stays put, with dark edges; kept for each person

### Batting
- [x] Bat in either hand, right- or left-handed batting
- [x] Bat contact worked out from the swept path of the real blade (edges, middle, timing)
- [x] Shot power independent of frame rate
- [x] Grip calibration using passthrough, reachable from the main menu
- [x] Ball marks build up on the bat face
- [x] Shaped controller vibration per contact; swing whoosh
- [x] Room direction and crease position remembered; recentre supported

### Bowling
- [x] Five bowler types: fast, medium, off-spin, leg-spin, mystery
- [x] Variations: in/outswing, cutters, slower ball, off/leg break, top-spinner, slider, flighted, googly, carrom
- [x] 23 captured or hand-made actions, 22 of them full run-up to follow-through; both arms
- [x] Fingers and seam positioned per delivery
- [x] Four attack levels (Easy to Pro) with bowling plans that adapt to format and phase
- [x] Bowler choice by captain, with over limits per format
- [~] Round the wicket (2026-12-25, not yet tried in a headset): 20 of the 22 full actions are used; Lyon's and Kuldeep's
  fall back to an older action

### Weather, pitch wear and commentary (2026-12-25, not yet tried in a headset)
- [~] **Weather** in Match Setup and on the laptop: sunny, overcast (more swing and seam) or a drizzle (swings, skids on,
  spinners lose their grip). Career matches are always sunny
- [~] **The pitch wears** with every ball of the match: lower, slower, more turn, less seam, uneven bounce. Hardly felt in
  five overs; a lot by the end of a Test
- [~] **Commentary**, spoken and as captions over the stumps and on the laptop (Settings > Audio). Not yet heard in the headset
- [~] **Each way of getting out** has its own celebration, shouts and crowd reaction
- [~] The crowd and the players answer a four or six off a no-ball (they were silent)

### Fielding
- [x] Real field settings with fielding restrictions per format; field changes between balls
- [x] Catches, dives, boundary-rope catch judging, throws back to keeper and bowler
- [x] Wicketkeeper: footwork, dives, fetches, throws
- [x] Bowler fields his own bowling
- [x] Fielders call "Mine!" and "Keeper's!"; team chatter and clapping
- [~] Added 2026-12-23, not yet tried in a headset: a fielder covers the empty end; quicker pick-ups and throws when a
  run out is on; long throws relayed; boundary saves flicked back; misfields and dropped catches

### Rules and scoring
- [x] Runs (the ones the batters finish), fours, sixes, wides, no-balls, free hits, byes
- [x] Dismissals of the player: bowled, caught, caught behind, caught and bowled
- [~] LBW and stumping (added 2026-12-21): correct in Editor play tests, not yet tried in a headset
- [~] Leg byes (same change)
- [x] Chasing or setting a target, computer innings, required rate, match result screen
- [x] Test match: two innings a side, declarations, innings wins, draws
- [x] Ends change every over
- [~] Appeals for LBW, stumpings and close run outs, with the umpire pausing before he answers and "NOT OUT"
  with the reason; backing up and overthrows; the fielding side in maroon in Quick Play (added 2026-12-22).
  Correct in Editor play tests, not yet tried in a headset; nobody has listened to the "Howzat!" shouts yet
- [~] Running between the wickets and run outs, in every mode (added 2026-12-22): the right trigger runs, the left sends them back,
  the view draws back to show both batters. Correct in Editor play tests, not yet tried in a headset
- [~] Added 2026-12-23, not yet tried in a headset: hit wicket (bat only), stumping off a wide, sliding the bat in,
  LBW reviews with ball tracking, a third umpire for close run outs and stumpings, retired hurt and retired out
- [ ] Follow-on, short runs, run out backing up, obstructing the field

### Career
- [x] Create a player: name, nation, look, hand, shirt number; six save slots
- [x] Ladder: Club, State, Pro League, International, with promotion and relegation
- [x] Seasons with fixtures, table, final, scouts, offers, selection and an inbox
- [x] Seven ratings measured from how you actually bat
- [x] 30-ball nets trial, measured practice, 10 drills with a coach's pick
- [x] Match situations: chase, rain-shortened, rescue, final
- [x] Batting partner played live while you watch from the other end
- [x] Record book, replay theatre, coach's goals, unlockable bats, gloves and trims
- [x] Leave a match and continue it later

### Local Match (VR batter against laptop bowler)
- [x] Room codes, reconnecting, relay server (Node and Cloudflare versions)
- [x] Laptop bowler picks bowler, delivery, pitch spot, field and a timing meter
- [x] Limit of three special balls an over; innings swap, Super Over, rematch
- [~] Played end to end on 2026-12-22 with the Editor as the headset; a real headset and laptop still to do
- [~] Added 2026-12-23: the bowler can review an LBW (R), choose the end to throw to (K or B), and sees the fielding
  limits; each device says so when the other runs a different version
- [~] Added 2026-12-23, more for the bowler: a report on each ball, Howzat (H) for an LBW, four saved fields, and
  bowlers who tire and gain or lose form
- [~] **Highlights** (2026-12-25) on the laptop's match-over screen: wickets, sixes, fours and the last ball, up to 12, played
  as a reel and saved or shared as a video (no sound). Not yet tried after a real match
- [~] **Watching on a laptop** (2026-12-23): "Watch a match" on the laptop page, with the match's code, or with none to list
  what is being played on the home network. Works for a Local Match, and for a quick match when "Watch on a laptop" is
  on (ground step, or the pause card, which shows the code). Up to eight can watch, and they cannot affect the match.
  The public relay cannot do this until it is published again
- [~] **A second headset can bowl** (2026-12-23): "Bowl from this headset instead" on the join screen
  (`LocalBowlerVR.unity`, `HeadsetBowler.cs`). It needs no laptop page. The two headsets change jobs at the innings
  break. Checked with the Editor and a scripted player only; bowling with your own arm and fielding by hand are not done
- [~] The Cloudflare address serves an older laptop page; the new build has not been deployed

### Presentation
- [x] Two grounds: stadium and club ground, each with its own scoreboard and crowd
- [x] Day, evening and night; flat, green and dusty pitches; packed, half-full or empty crowd
- [x] Test match look: red ball, whites, white sightscreen
- [x] Umpire with full signals; wicket celebrations; batting side in the dugout
- [x] Replays on request, with a six-distance card
- [x] Batting scorecard, shot card, field preview, dressing-room main menu
- [x] Recorded and synthesised sound for bat, crowd, players and ground
- [~] In Quick Play, bowler and fielders wear the base character's black outfit, not a team kit
- [~] Green panels show in the stand behind the bowler; they look like unfinished stadium screens
- [x] Commentary (2026-12-25)
- [ ] First-time tutorial

### Performance
- [x] Targets 120 Hz, stepping down to 90 or 72 when it cannot keep up
- [x] Foveated rendering, lighter models for distant people, on-device performance log
- [~] One frame-rate result from a headset: 90 fps in career on a Quest 3S (2026-12-22)

---

## 3. Known issues and technical debt

| Priority | Item | Why it matters |
|---|---|---|
| High | No headset confirmation of the current game | The new APK is `Builds/Android/CricketVR.apk`, installed on the Quest 3S on 2026-12-23; the bowler features (G1, G2, G3, G5, G6), teams and watching (H7, H9) have not been tried in a headset |
| Medium | Repo size: 1.3 GB of history, 714 MB in `Assets/Resources` | Slow clones. Everything in `Resources` ships in the APK, used or not |
| Medium | No automatic checks on GitHub | Both failures reached `master` through a merge |
| Low | `Animator.GotoState: State could not be found` during fielding | One warning in 4 balls, no visible effect, cause not traced |
| Low | Stray files `oga.html`, `cloud.patch`; untracked `.pdb.meta` files; commented-out code | Clutter |

**Fixed since the September documents:** boundary detection, catching and throwing, match endings and
results, wides counted as extras, frame-rate-dependent shot power and fielder speed, the stump
registration bug, and unlimited replay memory use.

**Unmerged work:** none of Tarun's; `tarun/anderson-arm-wider` and `tarun/steyn-transitions` are in `master`.

---

## 4. What's next

Candidates for the roadmap discussion, in suggested order. Nothing here is agreed yet.

**The full backlog, with sizes and dependencies, is in [Roadmap.md](Roadmap.md).** Rao chose the goal on
2026-12-21: family members playing each other in Local Match, with most real rules working.

### First: establish a trusted baseline
- [x] Fix the two failing tests
- [ ] Decide on the stashed XR settings (Tarun's Anderson branch was merged 2026-12-21)
- [x] Build the APK
- [ ] Install it on the Quest
- [ ] Play each mode in the headset; log frame rate at both grounds, facing the bowler
- [ ] Play one full Local Match between headset and laptop

### Then: finish what is nearly done
- [ ] Give the Quick Play fielding side a proper kit
- [x] Replace or hide the green stadium screens (2026-12-25)
- [x] Full bowling actions round the wicket, 20 of 22 (2026-12-25)
- [ ] Trace the animator warning

### Gameplay candidates
- [x] LBW, the most noticeable missing dismissal
- [x] Stumping, since the keeper already moves and gathers the ball
- [x] Running between the wickets with run outs. The largest item; it changes how runs are scored
- [ ] First-time tutorial
- [x] Commentary (2026-12-25)

### Housekeeping candidates
- [ ] Run the compile check and tests automatically on each pull request
- [x] Refresh the technical and design documents (2026-12-23)
- [ ] Reduce `Assets/Resources` and the repo history

### Decisions needed before the roadmap
1. ~~Who is this for over the next two weeks?~~ Family play (Rao, 2026-12-21).
2. ~~Which is the main mode?~~ Local Match, playing against each other (Rao, 2026-12-21).
3. Should runs stay automatic, or should the player run them?
4. The game uses real sponsors' boards and bowlers modelled on named players. That is fine privately, but
   does it need replacing before any public release?
5. How will Rao and Tarun split the work and review each other's changes?
