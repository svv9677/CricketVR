# Running between the wickets and run outs

Rao's calls (2026-12-22): a button starts a run; the camera pulls back and slightly up so both
batters and the ball are in view; another button stops the run and both batters make for their
nearest end; back to first person when the running is over. The same in every mode, whether the
player is on strike or at the other end.

## What the player gets
- A runs (press again for another run). B stops the run. With no run in progress B is still the pause
  menu. Keyboard: right Shift, and /.
- No press, no run. A Settings switch-style preference, "automatic running" (off), runs for you.
- Fielded ball: thrown at the likelier end. It hits, misses, or goes to the keeper or bowler, who
  breaks the stumps. Short of the crease when they are broken: run out, with the finished runs counted.
- Fours, sixes, catches, LBW, bowled and stumped are unchanged.

## Rules (RunningRules, no Unity scene)
- Both batters move on one progress value, crease to crease. A run counts when it is finished.
- Stop: under halfway they go back, otherwise they finish. A called next run is cancelled.
- Stumps broken: the batter nearer that end is out unless he, or his bat, is in his ground.
- A run out is not the bowler's wicket, and is allowed off a no-ball and a free hit.

## Approaches considered
1. Real physics for throws: natural misses, but unpredictable and hard to balance.
2. **Planned throws with accuracy by distance and pressure (chosen):** reuses the existing throw arcs.
3. Keep the stopwatch and animate it: cheapest, but no decision for the player and no run outs.

## Left for later
Overthrows, sliding the bat, fielders covering an empty end, the laptop player choosing the throw.
