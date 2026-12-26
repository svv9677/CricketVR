# CricketVR: Full Backlog for Family Play

**Drafted 2026-12-21, last updated 2026-12-25.** Steps 1 to 5 of the suggested order are built;
step 5, the family extras, batch 7, more fun for the bowler, the teams and watching (H7, H9), all 2026-12-23, and the look and sound (I2, I4 to I8, J5), 2026-12-25, are still to be tried in a headset. The state of each item is in the Priority column; an empty one is waiting for a priority.

**Goal:** two family members play each other in Local Match (one bats in the headset, one bowls from the
laptop), with most of the real rules of cricket working.

**Size** is how much of the game a change touches. It is an estimate from reading the code.

- **S**: one or two files, little to tune
- **M**: one system, plus tests and a headset check
- **L**: several systems, several rounds of headset tuning

**Needs** lists the items that must come first. Mark a priority (1, 2, 3 or "no") in the last column.

---

## How it works today

- **The ball stays live until the running is over** (added with running, 2026-12-22). Runs are the ones the
  batters finish (`RunPlay.cs`, `RunningRules.cs`), not a stopwatch, and a throw can run either batter out.
- **A wicket carries its reason** (added with LBW): how, who was out and who bowled (`Dismissals.cs`). New ways of
  getting out need a reason of their own there.
- **The ball now hits the batter's legs** (added with LBW). The headset does not track legs, so their position
  is estimated from the head.
- **Useful parts already exist:** the game predicts whether a ball would have hit the stumps (used by
  career coaching), an animated batting partner runs in every mode, and replays have a ball trail.
- **The laptop is told how the batter was out**, but not shown the partner or the umpire. New rules may need a
  matching laptop change (C1), and nothing new on the laptop shows until its page is published again.
- **Easy is easier than it was** (2026-12-22, not a roadmap item): the wide bat forgives timing, and the Easy quicks
  bowl a third slower.

---

## Controls on the Quest

![CricketVR controls on the Meta Quest controllers](quest-controls.png)

| Control | What it does |
|---|---|
| **A** (right) | Bowl the next ball; continue past a card |
| **B** (right) | Close an open menu; cancel grip calibration |
| **Right trigger** | Call a run, and another while running (ignored for 0.3 s after the shot, as the hands tighten on the bat); select what the laser points at |
| **Left trigger** | Stop a run and send the batters to their nearest ends; select what the laser points at |
| **X** (left) | Ask for a review, for 6 seconds after you are given out LBW |
| **Push a hand out** | Near the crease on a run: slide the bat in |
| **Y** (left) | Local Match, innings break: next family member, or switch batting hand when there is only one |
| **Menu button** (left, three lines) | Pause and resume, during a run too |
| **Either grip** | Point at a panel and hold to move it (not in the main menu) |
| **Thumbsticks** | Not used |
| **Meta button** (right) | Belongs to the headset, not the game |

**Bowling from a second headset** (Local Match, "Bowl from this headset instead"):

| Control | What it does |
|---|---|
| **Either trigger** | Select what the laser points at: bowler, spot on the pitch, delivery, field |
| **A** (right) | Bowl, and again to stop the timing marker |
| **B** (right) | Howzat; ask for a review when one is offered |
| **X** / **Y** (left) | Throw to the keeper's end / the bowler's end |

The bat follows your batting hand; there is nothing to hold down. While a menu or the grip
calibration is open, the game ignores every button except the ones that work the menu.

---

## A. Get it playable between two people

| ID | Item | Size | Needs | Priority |
|---|---|---|---|---|
| A1 | Fix the two failing tests | S | | Done |
| A2 | Build the current game for the Quest; check it starts and check frame rate | S | | Done: runs on a Quest 3S at 90 fps in career |
| A3 | Install Unity's WebGL module and build the laptop side | S | | Done: built into server/public |
| A4 | Play a full match between headset and laptop over the live relay; list what breaks | S | A2, A3 | Done with the Editor as the headset (two innings and a Super Over); needs a real headset and laptop |
| A5 | Fix what A4 finds | ? | A4 | Done: live view fell 20 s behind, unseen fielders in T-pose, needless reconnects |
| A6 | Give the laptop side a web address the family can simply open | S to M | A3 | Exists already: the Cloudflare address |
| A7 | Check that both devices run the same version, with a clear message if not | S | | Done: both sides are told what to update; they can still play |
| A8 | Option to run the relay on the home network, with no internet | M | A4 | Lowest |

## B. Foundations for the rules

| ID | Item | Size | Needs | Priority |
|---|---|---|---|---|
| B1 | **Keep the ball live after it is fielded**, until it is settled with the keeper or bowler | L | | Done |
| B2 | **Proper dismissal records**: how, who was out, who bowled, who fielded | M | | Done, without naming the fielder |
| B3 | **Ball hits the batter's body and pads** | M | | Done: legs only, not the upper body |
| B4 | Crease judging at both ends, from the batter's position and the grounded bat | M | | Done |
| B5 | A batting partner in Local Match and Quick Play, reusing the career one | M | | Done: he stands and runs; the headset player still faces every ball |

## C. Ways to be out

| ID | Item | Size | Needs | Priority |
|---|---|---|---|---|
| C1 | Send the dismissal, runs run, partner and umpire to the laptop | M | B2 | Done for dismissals: the laptop shows how the batter was out |
| C2 | **LBW**: pitching, impact in line, hitting the stumps, shot offered, bat first | M | B2, B3 | Done, needs headset tuning |
| C3 | Fielders and keeper appeal; the umpire pauses, then decides | M | C2 | Done for LBW, stumpings and close run outs, needs headset tuning; catches are given at once |
| C4 | **Stumping**: the keeper gathers and breaks the stumps while the batter is out of the crease | M | B2, B4 | Done, needs headset tuning |
| C5 | **Run out** at either end, including which batter is out | L | B1, B2, B4, D1 | Done, needs headset tuning |
| C6 | Hit wicket: the batter's bat or body breaks the stumps | S to M | B2 | Done with the bat, needs headset tuning; the body is not tracked |
| C7 | Correct rules on free hits and no-balls: only a run out counts | S | C5 | Done |
| C8 | Stumping off a wide | S | C4 | Done, needs headset tuning |
| C9 | Run out at the bowler's end when the partner backs up too far, or a shot deflects off the bowler | M | C5 | Lowest |
| C10 | Obstructing the field, hitting the ball twice, timed out | M | B1, B2 | Lowest |

## D. Running between the wickets

| ID | Item | Size | Needs | Priority |
|---|---|---|---|---|
| D1 | **Runs come from batters crossing**, not from a stopwatch | L | B1, B5 | Done |
| D2 | **How the player runs** (see the decision below) | M to L | D1 | Done: call and watch, with the view drawn back |
| D3 | Calling: "Yes", "No", "Wait", by button or voice, and the partner calls too | M | D1 | Done by button (right trigger run, left trigger stop); no voice, and the partner does not call |
| D4 | Turning for a second or third run; sending the partner back | M | D2 | Done |
| D5 | Sliding or reaching the bat in to beat the throw | S | B4, D2 | Done, needs headset tuning: push a hand out near the crease to slide the bat in |
| D6 | Motion comfort: viewpoint choice, vignette, short blink | M | D2 | Done, needs headset tuning: Settings, View & Comfort: glide, blink or stay put, and dark edges |
| D7 | Keep automatic running as an option for new or younger players | S | D1 | Done: Settings, Batting, Running |
| D8 | Short runs, and batters who crossed before a catch | S | D1 | Lowest |

## E. Fielders playing for run outs

| ID | Item | Size | Needs | Priority |
|---|---|---|---|---|
| E1 | **Choose the right end**, from where both batters are and how long the throw takes | M | B1, D1 | Done |
| E2 | **Real throws at the stumps**: direct hits and misses, by distance and pressure | L | B1 | Done |
| E3 | Keeper or bowler takes the throw and breaks the stumps | M | B1 | Done |
| E4 | A fielder covers the empty end | M | E1 | Done |
| E5 | Backing up, and **overthrows** when a throw beats everyone | M | E2 | Done, needs headset tuning. Overthrows are always run, never four |
| E6 | Quicker pick-ups and throws when a run out is on; relaxed when it is not | M | E1 | Done, needs headset tuning |
| E7 | Relay throws and boundary saves flicked back by a second fielder | M | B1 | Done, needs headset tuning |
| E8 | Fielders with different arms, speed and hands | M | E2 | Lowest |
| E9 | Misfields and dropped catches at a believable rate | M | B1 | Done, needs headset tuning: at most one error a ball |
| E10 | Laptop player picks the end to throw to, or triggers the throw | M | C1, E1 | Done: K the keeper's end, B the bowler's, or the two buttons |

## F. The rest of the rules

| ID | Item | Size | Needs | Priority |
|---|---|---|---|---|
| F1 | Leg byes, with the umpire signal that already exists | S | B3, D1 | Done |
| F2 | Follow-on in Test matches | S | | Lowest |
| F3 | Reviews (DRS) for both players, with ball tracking on headset and laptop | L | C2, C3 | Done, needs headset tuning: LBWs only, two each an innings (one in 1 and 2 over matches). Batter asks with X, bowler with R |
| F4 | Third umpire replay for close run outs and stumpings | M | C4, C5 | Done, needs headset tuning: close run outs and stumpings go up by themselves |
| F5 | Penalties for a slow over rate or too many short balls | S | | Lowest |
| F6 | Powerplays and fielding limits shown clearly to the bowler | S | | Done: limits by the field radar, and what is wrong with a field that breaks them |
| F7 | Retired out or retired hurt, for swapping players mid-innings | S | B2 | Done: Pause, Swap batter. Retired hurt can bat again; retired out is a wicket |

## G. More fun for the bowler

| ID | Item | Size | Needs | Priority |
|---|---|---|---|---|
| G1 | See why a ball was good or bad: where it pitched, where it would have gone | M | | Done: a picture of the stumps, what the ball did, and one tip, after each ball |
| G2 | Bowler appeals and calls for the review | S | C3, F3 | Done, needs headset tuning: Howzat (H), LBWs only, once a ball. A ball dead off the pad waits up to 2.4 s for it |
| G3 | Drag fielders between balls, and save favorite fields | S to M | | Done: four fields, kept on the bowler's device. They turn round for a left-hander and are brought inside the limits |
| G4 | Bowl from a phone or tablet instead of a laptop | M to L | A6 | Lowest |
| G5 | Bowler tiredness and form through a spell | M | | Done, needs tuning in play: a tired man is up to 10% slower with a narrower green; wickets widen it, runs narrow it; rest brings him back |
| G6 | Second headset: the other player bowls or fields in VR | L+ | A4 | Bowling done, needs two headsets to check: the laptop's panels in the stadium, behind the bowler's arm; the headsets change jobs at the break. Not done: bowling with your own arm, fielding by hand |

## H. More fun for the family

| ID | Item | Size | Needs | Priority |
|---|---|---|---|---|
| H1 | Family profiles: name, hand, height, difficulty, and quick switching | M | | Done, needs a headset check. Up to 8 people; batting difficulty is the bat and the pace each one faces |
| H2 | Handicaps: easier bat for some, faster bowling for others, in the same match | S to M | H1 | Done, needs headset tuning: a bat each, and gentle, normal or quick pace. Not in career |
| H3 | Family leaderboard, head-to-head record, best innings and best bowling | M | H1 | Lowest |
| H4 | Short first-time tutorial: grip, stance, first ball, running | M | D2 | Lowest |
| H5 | Short formats: 1 over, 2 overs, last-over chase | S | | Done, needs a headset check. The laptop's own menu gets them once its page is published again |
| H6 | Family tournament across several people | M | H3 | Lowest |
| H7 | Two sets of real teams, with their squads and kit colors: the IPL's ten and the twelve Test nations | M | | Done 2026-12-23, needs a headset check. IPL teams are the default in every quick match. Where the squads come from: [TeamSources.md](TeamSources.md). Not done: teams of family names |
| H8 | Team play: two or more people a side, passing the headset on each wicket | M | F7, H1 | Lowest |
| H9 | Watch a match on a laptop: a Local Match, or a quick match on the headset, by code or found on the home network | M | A4 | Done 2026-12-23, needs a headset check. The public relay needs publishing again first; the home relay (`server/`) works now |

## I. Look, sound and atmosphere

| ID | Item | Size | Needs | Priority |
|---|---|---|---|---|
| I1 | Quick Play fielders in a proper kit, not plain black | S | | Done: maroon |
| I2 | Replace the green panels in the stand | S | | Done 2026-12-25: switched off; the seats and crowd behind them show |
| I3 | Scoreboard and scorecard show the full dismissal, such as "lbw b Khan" or "run out (Smith)" | S | B2 | Done: run outs name the fielder's position, "run out (Mid-off)", as catches do |
| I4 | Celebrations and crowd reaction for each new way of getting out | S | B2 | Done 2026-12-25, needs a headset check. Stumpings and run outs have shouts of their own |
| I5 | Commentary | L | B2 | Done 2026-12-25, needs a listen in the headset: 87 lines chosen by what happened, spoken and as captions, in the headset and on the laptop. Volume and captions are in Settings, Audio |
| I6 | Match highlights at the end, sharable from the laptop | L | | Done 2026-12-25, tried in a browser with a scripted match (played, and gave a working video); needs trying after a real match. Up to 12 balls, saved or shared as a video without sound; not in the headset |
| I7 | Weather, and a pitch that wears through a match | M | | Done 2026-12-25, needs headset tuning: sunny, overcast or drizzle. Career is always sunny; the laptop's picture does not show the weather |
| I8 | Full bowling actions round the wicket | M | | Done 2026-12-25 for 20 of the 22 actions, needs a headset check. Lyon's and Kuldeep's run-ups would have to turn too far, and keep the older action |

## J. Keeping the project healthy

| ID | Item | Size | Needs | Priority |
|---|---|---|---|---|
| J1 | Automatic compile and tests on each pull request | M | A1 | |
| J2 | Automated test matches that cover each new rule | M | B1, B2 | |
| J3 | Frame-rate check in the headset after each large item | S | A2 | |
| J4 | Merge or close Tarun's Anderson branch; settle the stashed XR settings | S | | Anderson merged; stash still to decide |
| J5 | Raise the app version on every test build | S | | Done 2026-12-25: each Quest build raises it, and the main menu shows it |
| J6 | Refresh the technical and design documents | M | | Done 2026-12-23: both rewritten from the current code |
| J7 | Reduce app and repository size | M | | |
| J8 | Trace the fielding animation warning | S | | |

---

## A suggested order, as a starting point

1. ~~**Prove two people can play:** A1 to A5, J4~~ Built
2. ~~**First new wickets, no running needed:** B2, B3, B4, C1, C2, C4~~ Built
3. ~~**Running and run outs:** B1, B5, D1, D2, D7, E1, E2, E3, C5~~ Built
4. ~~**Finish the feel:** C3, E5, F1, I1, I3~~ Built
5. ~~**Family extras:** H1, H2, H5~~ Built
6. ~~**Rules and fielding:** F6, F4, F3, A7, C6, C8, D5, D6, E4, E6, E7, E9, F7, E10~~ Built 2026-12-23
7. ~~**More for the bowler:** G1, G2, G3, G5, G6~~ Built 2026-12-23
8. ~~**Teams and watching:** H7, H9~~ Built 2026-12-23
9. ~~**Look and sound:** I2, I4, I5, I6, I7, I8, J5~~ Built 2026-12-25

**Everything in this order is built, apart from settling the stashed XR settings (J4).** Most of it still needs trying in a
headset. Not started and waiting for a priority: J1, J2, J3, J7, J8.

Lowest priority, not planned: A8, C9, C10, D8, E8, F2, F5, G4, H3, H4, H6, H8.

Group 3 is the biggest and riskiest: it changes how every run is scored, so career and Quick Play are
affected too. Groups 1 and 2 stand on their own if group 3 runs over.

## Biggest decision: how should the headset player run? (D2)

| Option | How it feels | Trade-off |
|---|---|---|
| **Call and watch (suggested first)** | Press to run or stop. The batters run as animated figures while you watch from your crease | No motion sickness, needs little space; less physical |
| Pump your arms | You move down the pitch as you swing your arms | Most exciting; may cause motion sickness and needs clear space |
| Run on the spot | Your head movement drives the run | Active; tiring and harder to detect reliably |

"Call and watch" gives working run outs soonest. Arm pumping can be added later on the same rules.
