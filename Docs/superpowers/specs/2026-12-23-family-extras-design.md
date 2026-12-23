# Family extras: profiles, handicaps, short formats (roadmap H1, H2, H5)

Approved by Rao on 2026-12-23 ("Build it this way").

## Why

Two family members of different size and skill share one headset. Today it holds one grip, one
batting hand and one running choice, forgets eye height when the game closes, and gives both
players of a Local Match the same bat. The second batter plays with the first one's grip.

## Approaches

1. **Everything on the headset (chosen).** Works without a new laptop page, which cannot be
   published for now. The bowler cannot see or change the handicap.
2. Handicaps on the laptop. The bowler sees them, but nothing works until the page is published,
   and grip and height would still have to be on the headset.

## Profiles

- Up to eight people. Each has a name, batting hand, bat controller, grip (both controllers), eye
  height, bat width, pace faced and running choice.
- The live settings stay where they are (GameSettings, the grip's PlayerPrefs). Choosing a person
  first stores the live settings with the person who was batting, then puts the new person's in.
  So a grip calibrated or a height changed in play belongs to whoever is batting.
- The first profile is made from the settings already on the headset: nothing is lost.
- A new person starts with no saved grip (the game's own) and normal eye height.
- One JSON file on the headset, written through a temporary file, as the career saves are.

## Handicaps

- **Bat width:** the three widths there are now. In a Local Match the batter's own replaces the
  laptop's bat setting.
- **Pace faced:** gentle, normal or quick. It scales the ball's speed in Quick Play and Local Match,
  on top of the bowling level. The keeper stands closer to a gentle ball, so it still carries.
- A career keeps its own hand and bat width and ignores the pace. It uses the person's grip and height.

## Choosing

- "Who's batting?" is opened from the main menu, and shows on the Local Match join screen.
- At the innings break the card names who bats next, and a button steps through the people.
  A person whose name matches the laptop's player name is picked without asking.

## Short formats

- Quick Play gains 1 over, 2 overs and Last over: chase a target off six balls.
- Existing saved matches keep working: the new lengths go after the old ones in the saved numbering.
- The laptop gets 1 over and Last over in its own setup. They appear once its page is published.

## Not in this step

Leaderboards and head-to-head records (H3), tutorial (H4), tournaments (H6), team play (H8).

## Left to the builder

Exact pace factors, last-over target range, and screen layout, all to be tuned in the headset.
