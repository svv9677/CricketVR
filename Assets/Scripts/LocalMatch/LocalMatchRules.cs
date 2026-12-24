using System;
using System.Collections.Generic;
using UnityEngine;

namespace CricketVR.LocalMatch
{
    /// <summary>
    /// Tracks the "max 3 special/variation balls per over" rule across all five bowler kinds.
    /// Stock deliveries are always unlimited; non-stock variations consume 1 of 3 charges per over.
    /// </summary>
    public sealed class SpecialBallTracker
    {
        public const int MaxPerOver = 3;

        public int UsedThisOver { get; private set; }
        public int Remaining => Mathf.Max(0, MaxPerOver - UsedThisOver);

        public void ResetOver() => UsedThisOver = 0;
        public void SetUsed(int used) => UsedThisOver = Mathf.Clamp(used, 0, MaxPerOver);

        /// <summary>The unlimited base delivery for each bowler kind.</summary>
        public static eDelivery BaseDelivery(eBowlerKind kind)
        {
            switch (kind)
            {
                case eBowlerKind.OffSpin:
                case eBowlerKind.Mystery:
                    return eDelivery.OffBreak;
                case eBowlerKind.LegSpin:
                    return eDelivery.LegBreak;
                default:
                    return eDelivery.Stock;
            }
        }

        /// <summary>Ordered deliveries selectable by the laptop bowler (base ball first, then variations).</summary>
        public static eDelivery[] AvailableDeliveries(eBowlerKind kind)
        {
            switch (kind)
            {
                case eBowlerKind.Fast:
                    return new[] { eDelivery.Stock, eDelivery.OffCutter, eDelivery.LegCutter, eDelivery.InSwinger, eDelivery.OutSwinger, eDelivery.SlowerBall };
                case eBowlerKind.Medium:
                    return new[] { eDelivery.Stock, eDelivery.OutSwinger, eDelivery.InSwinger, eDelivery.OffCutter, eDelivery.LegCutter, eDelivery.SlowerBall };
                case eBowlerKind.OffSpin:
                    return new[] { eDelivery.OffBreak, eDelivery.TopSpinner, eDelivery.Slider, eDelivery.Flighted };
                case eBowlerKind.LegSpin:
                    return new[] { eDelivery.LegBreak, eDelivery.Googly, eDelivery.TopSpinner, eDelivery.Slider, eDelivery.Flighted };
                default: // Mystery
                    return new[] { eDelivery.OffBreak, eDelivery.LegBreak, eDelivery.Googly, eDelivery.Carrom, eDelivery.TopSpinner };
            }
        }

        public static bool IsSpecial(eBowlerKind kind, eDelivery delivery) => delivery != BaseDelivery(kind);

        public bool CanBowl(eBowlerKind kind, eDelivery delivery) => !IsSpecial(kind, delivery) || Remaining > 0;

        public bool TryConsume(eBowlerKind kind, eDelivery delivery)
        {
            if (!CanBowl(kind, delivery))
                return false;
            if (IsSpecial(kind, delivery))
                UsedThisOver++;
            return true;
        }
    }

    /// <summary>
    /// Skill-based timing/accuracy meter for locking a delivery on the laptop.
    /// Green = pinpoint; Yellow = moderate scatter; Red = heavy scatter + chance of front-foot No-Ball.
    /// </summary>
    public static class TimingMeter
    {
        public struct Outcome
        {
            public eTimingGrade grade;
            public float error;         // signed cursor in [-1, +1]
            public float scatterPitch;  // metres added to targetPitchX
            public float scatterLine;   // metres added to targetLineZ
            public bool isNoBall;
        }

        public static void ZoneBounds(eTimingDifficulty diff, out float greenHalf, out float yellowHalf, out float speedHz, out float redNoBallChance)
        {
            switch (diff)
            {
                case eTimingDifficulty.Easy:
                    greenHalf = 0.24f;
                    yellowHalf = 0.64f;
                    speedHz = 1.05f;
                    redNoBallChance = 0.25f;
                    break;
                case eTimingDifficulty.Hard:
                    greenHalf = 0.11f;
                    yellowHalf = 0.44f;
                    speedHz = 1.85f;
                    redNoBallChance = 0.45f;
                    break;
                default: // Medium
                    greenHalf = 0.17f;
                    yellowHalf = 0.54f;
                    speedHz = 1.40f;
                    redNoBallChance = 0.35f;
                    break;
            }
        }

        /// The green as wide as this bowler has it now (BowlerSpell), never the whole of the yellow.
        public static float Green(float greenHalf, float yellowHalf, float scale) => Mathf.Min(greenHalf * scale, yellowHalf * 0.8f);

        /// <summary>Triangle wave cursor in [-1, +1] at elapsed seconds `t`.</summary>
        public static float CursorAt(float t, eTimingDifficulty diff)
        {
            ZoneBounds(diff, out _, out _, out float speedHz, out _);
            float phase = Mathf.PingPong(t * speedHz * 2f, 2f);
            return phase - 1f;
        }

        public static Outcome Evaluate(float cursor, eTimingDifficulty diff, float randPitch01, float randLine01, float randNoBall01, float greenScale = 1f)
        {
            float clamped = Mathf.Clamp(cursor, -1f, 1f);
            float abs = Mathf.Abs(clamped);
            ZoneBounds(diff, out float greenHalf, out float yellowHalf, out _, out float noBallChance);
            greenHalf = Green(greenHalf, yellowHalf, greenScale);

            if (abs <= greenHalf)
            {
                return new Outcome
                {
                    grade = eTimingGrade.Green,
                    error = clamped,
                    scatterPitch = 0f,
                    scatterLine = 0f,
                    isNoBall = false,
                };
            }

            float signedPitch = (Mathf.Clamp01(randPitch01) * 2f) - 1f;
            float signedLine = (Mathf.Clamp01(randLine01) * 2f) - 1f;

            if (abs <= yellowHalf)
            {
                float t = Mathf.InverseLerp(greenHalf, yellowHalf, abs);
                return new Outcome
                {
                    grade = eTimingGrade.Yellow,
                    error = clamped,
                    scatterPitch = signedPitch * Mathf.Lerp(0.20f, 0.55f, t),
                    scatterLine = signedLine * Mathf.Lerp(0.06f, 0.16f, t),
                    isNoBall = false,
                };
            }

            float redT = Mathf.InverseLerp(yellowHalf, 1f, abs);
            return new Outcome
            {
                grade = eTimingGrade.Red,
                error = clamped,
                scatterPitch = signedPitch * Mathf.Lerp(0.70f, 1.45f, redT),
                scatterLine = signedLine * Mathf.Lerp(0.22f, 0.45f, redT),
                isNoBall = Mathf.Clamp01(randNoBall01) < noBallChance,
            };
        }
    }

    /// <summary>
    /// Over-quota and consecutive-over rules for laptop bowler selection.
    /// </summary>
    public static class LocalBowlerRules
    {
        public static int Quota(int totalOvers, bool isSuperOver)
        {
            if (isSuperOver) return 1;
            return Mathf.Max(1, totalOvers / 5);
        }

        public static bool CanSelect(int index, int lastOverBowler, int[] oversBowled, int bowlerCount, int totalOvers, bool isSuperOver)
        {
            if (index < 0 || index >= bowlerCount)
                return false;
            if (bowlerCount > 1 && index == lastOverBowler)
                return false;
            int quota = Quota(totalOvers, isSuperOver);
            int used = oversBowled != null && index < oversBowled.Length ? oversBowled[index] : 0;
            if (used < quota)
                return true;

            // Fallback: if every other bowler is also at quota, allow anyone except lastOverBowler.
            for (int i = 0; i < bowlerCount; i++)
            {
                if (i == lastOverBowler && bowlerCount > 1) continue;
                int otherUsed = oversBowled != null && i < oversBowled.Length ? oversBowled[i] : 0;
                if (otherUsed < quota)
                    return false;
            }
            return true;
        }
    }

    /// <summary>
    /// Field placement presets, radar-to-world conversion, and live FieldSets.Valid reporting.
    /// </summary>
    public static class LocalFieldRules
    {
        public const int FielderCount = 9;
        public const float DefaultBoundary = 56f;
        public const float PitchHalfX = 11.8f;
        public const float PitchHalfZ = 2.4f;

        public enum Preset
        {
            Standard = 0,
            Attack = 1,
            Defend = 2,
            SlipCordon = 3,
            Death = 4,
        }

        public struct Validation
        {
            public bool isValid;
            public int outside;
            public int maxOutside;
            public int leg;
            public int maxLeg;
            public int behindLeg;
            public int maxBehindLeg;
            public string reason;
        }

        public static FieldSets.Ground MakeGround(int over, int totalOvers, eBattingStyle battingStyle, eSwingType bowlerType, float boundary = DefaultBoundary)
        {
            return new FieldSets.Ground
            {
                maxOutside = FormatRules.MaxOutside(over, totalOvers),
                ringIn = 0f,
                strikerX = BallDelivery.BatsmanStumpsX,
                nonStrikerX = BallDelivery.BowlerStumpsX,
                boundary = boundary,
                keeperX = FieldSets.KeeperX(bowlerType),
                offSign = battingStyle == eBattingStyle.LeftHanded ? -1f : 1f,
            };
        }

        public static Vector3[] BuildPreset(Preset preset, FieldSets.Ground g)
        {
            FieldSets.Position[] raw;
            switch (preset)
            {
                case Preset.Attack:
                    raw = new[]
                    {
                        new FieldSets.Position("First slip", FieldSets.Kind.Slip, 170f, 1f),
                        new FieldSets.Position("Second slip", FieldSets.Kind.Slip, 165f, 2f),
                        new FieldSets.Position("Gully", FieldSets.Kind.Close, 130f, 11f),
                        new FieldSets.Position("Point", FieldSets.Kind.Ring, 92f),
                        new FieldSets.Position("Cover", FieldSets.Kind.Ring, 55f),
                        new FieldSets.Position("Mid-off", FieldSets.Kind.Ring, 18f),
                        new FieldSets.Position("Mid-on", FieldSets.Kind.Ring, -18f),
                        new FieldSets.Position("Midwicket", FieldSets.Kind.Ring, -62f),
                        new FieldSets.Position("Fine leg", FieldSets.Kind.Deep, -150f),
                    };
                    break;
                case Preset.SlipCordon:
                    raw = new[]
                    {
                        new FieldSets.Position("First slip", FieldSets.Kind.Slip, 170f, 1f),
                        new FieldSets.Position("Second slip", FieldSets.Kind.Slip, 165f, 2f),
                        new FieldSets.Position("Third slip", FieldSets.Kind.Slip, 160f, 3f),
                        new FieldSets.Position("Gully", FieldSets.Kind.Close, 128f, 11.5f),
                        new FieldSets.Position("Point", FieldSets.Kind.Ring, 88f),
                        new FieldSets.Position("Cover", FieldSets.Kind.Ring, 50f),
                        new FieldSets.Position("Mid-off", FieldSets.Kind.Ring, 16f),
                        new FieldSets.Position("Mid-on", FieldSets.Kind.Ring, -20f),
                        new FieldSets.Position("Square leg", FieldSets.Kind.Ring, -90f),
                    };
                    break;
                case Preset.Defend:
                    raw = new[]
                    {
                        new FieldSets.Position("Third man", FieldSets.Kind.Deep, 148f),
                        new FieldSets.Position("Deep point", FieldSets.Kind.Deep, 92f),
                        new FieldSets.Position("Deep cover", FieldSets.Kind.Deep, 55f),
                        new FieldSets.Position("Long-off", FieldSets.Kind.Deep, 16f),
                        new FieldSets.Position("Long-on", FieldSets.Kind.Deep, -16f),
                        new FieldSets.Position("Mid-off", FieldSets.Kind.Ring, 24f),
                        new FieldSets.Position("Cover", FieldSets.Kind.Ring, 65f),
                        new FieldSets.Position("Midwicket", FieldSets.Kind.Ring, -58f),
                        new FieldSets.Position("Square leg", FieldSets.Kind.Ring, -92f),
                    };
                    break;
                case Preset.Death:
                    raw = new[]
                    {
                        new FieldSets.Position("Third man", FieldSets.Kind.Deep, 145f),
                        new FieldSets.Position("Deep extra cover", FieldSets.Kind.Deep, 45f),
                        new FieldSets.Position("Long-off", FieldSets.Kind.Deep, 14f),
                        new FieldSets.Position("Long-on", FieldSets.Kind.Deep, -14f),
                        new FieldSets.Position("Deep midwicket", FieldSets.Kind.Deep, -58f),
                        new FieldSets.Position("Point", FieldSets.Kind.Ring, 92f),
                        new FieldSets.Position("Extra cover", FieldSets.Kind.Ring, 42f),
                        new FieldSets.Position("Short fine leg", FieldSets.Kind.Ring, -145f),
                        new FieldSets.Position("Square leg", FieldSets.Kind.Ring, -88f),
                    };
                    break;
                default: // Standard
                    raw = new[]
                    {
                        new FieldSets.Position("First slip", FieldSets.Kind.Slip, 170f, 1f),
                        new FieldSets.Position("Third man", FieldSets.Kind.Deep, 150f),
                        new FieldSets.Position("Point", FieldSets.Kind.Ring, 92f),
                        new FieldSets.Position("Cover", FieldSets.Kind.Ring, 55f),
                        new FieldSets.Position("Mid-off", FieldSets.Kind.Ring, 18f),
                        new FieldSets.Position("Mid-on", FieldSets.Kind.Ring, -18f),
                        new FieldSets.Position("Midwicket", FieldSets.Kind.Ring, -58f),
                        new FieldSets.Position("Deep square leg", FieldSets.Kind.Deep, -95f),
                        new FieldSets.Position("Fine leg", FieldSets.Kind.Ring, -148f),
                    };
                    break;
            }

            // Use existing FieldPlan enforcement so every preset obeys powerplay & Law 28.4 automatically.
            var plan = new FieldPlan(raw, g, new BatterBook.Record());
            var result = new Vector3[FielderCount];
            for (int i = 0; i < FielderCount && i < plan.places.Count; i++)
                result[i] = ClampOnField(plan.places[i], g.boundary);
            return result;
        }

        public static Vector3 ClampOnField(Vector3 pos, float boundary)
        {
            float maxR = Mathf.Max(10f, boundary - FieldSets.Inset);
            Vector2 flat = new Vector2(pos.x, pos.z);
            if (flat.magnitude > maxR)
                flat = flat.normalized * maxR;
            // Keep fielders off the centre pitch strip.
            if (Mathf.Abs(flat.x) < PitchHalfX && Mathf.Abs(flat.y) < PitchHalfZ)
                flat.y = flat.y >= 0f ? PitchHalfZ : -PitchHalfZ;
            return new Vector3(flat.x, 0f, flat.y);
        }

        /// The fielding limit of over `over` (0-based), for the bowler's status line: how long the
        /// powerplay has to go, and how many may stand outside the ring. "" when there is no limit.
        public static string LimitText(int over, int totalOvers)
        {
            if (FormatRules.IsTest(totalOvers))
                return "";
            int powerplay = FormatRules.PowerplayOvers(totalOvers), max = FormatRules.MaxOutside(over, totalOvers);
            return over < powerplay
                ? $"POWERPLAY {over + 1}/{powerplay} · max {max} outside ring"
                : $"Max {max} outside ring";
        }

        /// What to tell the bowler as over `over` begins with another limit than the one before. ""
        /// when it is the same.
        public static string LimitChange(int over, int totalOvers)
        {
            if (over <= 0 || over >= totalOvers)
                return "";
            int was = FormatRules.MaxOutside(over - 1, totalOvers), now = FormatRules.MaxOutside(over, totalOvers);
            if (was == now)
                return "";
            string why = over == FormatRules.PowerplayOvers(totalOvers) ? "Powerplay over: " : "New limit: ";
            return $"{why}{now} may stand outside the ring now";
        }

        /// This man is one of those breaking a limit (the radar shows him red).
        public static bool Offends(Vector3 place, FieldSets.Ground g, Validation v) =>
            (v.outside > v.maxOutside && !FieldSets.InsideRing(place, g)) ||
            (v.leg > v.maxLeg && FieldSets.LegSide(place, g)) ||
            (v.behindLeg > v.maxBehindLeg && FieldSets.BehindSquareLeg(place, g));

        public static Validation Validate(IList<Vector3> places, FieldSets.Ground g)
        {
            FieldSets.Count(places, g, out int outside, out int behindLeg, out int leg);
            int maxOut = g.MaxOutsideNow;
            string reason = "";
            if (outside > maxOut)
                reason = $"Max {maxOut} outside ring ({outside}/{maxOut})";
            else if (leg > FieldSets.MaxLegSide)
                reason = $"Max {FieldSets.MaxLegSide} on leg side ({leg}/{FieldSets.MaxLegSide})";
            else if (behindLeg > FieldSets.MaxBehindSquareLeg)
                reason = $"Max {FieldSets.MaxBehindSquareLeg} behind square leg ({behindLeg}/{FieldSets.MaxBehindSquareLeg})";

            return new Validation
            {
                isValid = string.IsNullOrEmpty(reason),
                outside = outside,
                maxOutside = maxOut,
                leg = leg,
                maxLeg = FieldSets.MaxLegSide,
                behindLeg = behindLeg,
                maxBehindLeg = FieldSets.MaxBehindSquareLeg,
                reason = reason,
            };
        }

        /// <summary>
        /// Converts world position to normalized radar coordinates in [-1, 1]^2 matching the
        /// bowler's broadcast view looking UP toward the batsman:
        /// +Y = toward batsman (+X world), -X = +Z world (OFF side for RHB), +X = -Z world (LEG side for RHB).
        /// </summary>
        public static Vector2 WorldToRadar(Vector3 world, float boundary)
        {
            float r = Mathf.Max(1f, boundary);
            return new Vector2(-world.z / r, world.x / r);
        }

        public static Vector3 RadarToWorld(Vector2 radarNorm, float boundary)
        {
            float r = Mathf.Max(1f, boundary);
            return ClampOnField(new Vector3(radarNorm.y * r, 0f, -radarNorm.x * r), r);
        }
    }

    /// <summary>
    /// Pure state machine managing Innings 1 -> Player Swap -> Innings 2 -> Optional Super Over -> Result.
    /// </summary>
    public sealed class LocalMatchStateMachine
    {
        public LocalMatchConfig Config { get; private set; }
        public LocalMatchState State { get; private set; }

        public bool IsSuperOver => State != null && State.inningsNumber >= 3;

        public LocalMatchStateMachine(LocalMatchConfig config)
        {
            Config = config ?? new LocalMatchConfig();
            State = new LocalMatchState();
            ResetMatch(swapOrder: false);
        }

        public void ResetMatch(bool swapOrder)
        {
            if (swapOrder)
                Config.player1BatsFirst = !Config.player1BatsFirst;

            State = new LocalMatchState
            {
                phase = (int)eLocalPhase.Lobby,
                inningsNumber = 1,
                target = Config.lastOverTarget,
                battingPlayer = Config.FirstBatter,
                bowlingPlayer = Config.FirstBowler,
                battingHand = (int)eBattingStyle.RightHanded,
                totalOvers = Config.IsLastOver ? 1 : Mathf.Max(1, Config.overs),
                maxWickets = Mathf.Clamp(Config.wickets, 1, 10),
                currentBowlerIndex = 0,
                lastOverBowlerIndex = -1,
                specialBallsUsedThisOver = 0,
                freeHitNext = false,
                bowlerOversUsed = new int[8],
                innings1 = new LocalInningsSummary(),
                innings2 = new LocalInningsSummary(),
                superOver1 = new LocalInningsSummary(),
                superOver2 = new LocalInningsSummary(),
                isTie = false,
                winnerName = "",
                resultText = "",
            };
        }

        public void BeginInnings()
        {
            State.phase = (int)eLocalPhase.Live;
            State.runs = 0;
            State.wickets = 0;
            State.overs = 0;
            State.balls = 0;
            State.specialBallsUsedThisOver = 0;
            State.freeHitNext = false;
            State.lastOverBowlerIndex = -1;
            State.vrReadyForInnings = false;
            State.webReadyForInnings = false;
            State.bowlerOversUsed = new int[8];
            State.energy = BowlerSpell.Fresh();
            State.form = new float[BowlerSpell.Men];
        }

        /// <summary>Updates score and checks whether the current innings or match has finished.</summary>
        public bool UpdateScoreAndCheckEnd(int runs, int wickets, int overs, int balls, int fours, int sixes)
        {
            State.runs = runs;
            State.wickets = wickets;
            State.overs = overs;
            State.balls = balls;

            int legalBalls = overs * 6 + balls;
            int totalBalls = State.totalOvers * 6;
            bool isChase = State.target > 0;
            bool chasedDown = isChase && runs >= State.target;
            bool allOut = wickets >= State.maxWickets;
            bool oversDone = totalBalls > 0 && legalBalls >= totalBalls;

            if (!chasedDown && !allOut && !oversDone)
                return false;

            var summary = new LocalInningsSummary
            {
                battingPlayer = State.battingPlayer,
                bowlingPlayer = State.bowlingPlayer,
                runs = runs,
                wickets = wickets,
                overs = overs,
                balls = balls,
                fours = fours,
                sixes = sixes,
            };

            switch (State.inningsNumber)
            {
                case 1:
                    State.innings1 = summary;
                    State.inningsNumber = 2;
                    State.target = Config.IsLastOver ? Config.lastOverTarget : runs + 1;
                    SwapRoles();
                    State.phase = (int)eLocalPhase.InningsBreak;
                    if (Config.IsLastOver)
                    {
                        State.resultText = $"{summary.battingPlayer} {LastOverText(summary)}. Now {State.battingPlayer} needs {State.target} off 6 balls.";
                        return true;
                    }
                    State.resultText = $"{summary.battingPlayer} scored {summary.ScoreText} ({summary.OversText}). {State.battingPlayer} needs {State.target} to win.";
                    return true;

                case 2:
                    State.innings2 = summary;
                    if (Config.IsLastOver)
                        DecideLastOver();
                    else if (chasedDown)
                    {
                        int wicketsLeft = Mathf.Max(1, State.maxWickets - wickets);
                        int ballsLeft = Mathf.Max(0, totalBalls - legalBalls);
                        State.winnerName = State.battingPlayer;
                        State.isTie = false;
                        State.resultText = $"{State.battingPlayer} won by {wicketsLeft} wicket{(wicketsLeft == 1 ? "" : "s")} ({ballsLeft} ball{(ballsLeft == 1 ? "" : "s")} left)";
                        State.phase = (int)eLocalPhase.MatchOver;
                    }
                    else if (runs == State.target - 1)
                    {
                        State.isTie = true;
                        State.winnerName = "";
                        State.resultText = $"Match tied at {runs}! Ready for a 1-over Super Over (2 wickets)?";
                        State.phase = (int)eLocalPhase.SuperOverBreak;
                    }
                    else
                    {
                        int margin = (State.target - 1) - runs;
                        State.winnerName = State.bowlingPlayer;
                        State.isTie = false;
                        State.resultText = $"{State.bowlingPlayer} won by {margin} run{(margin == 1 ? "" : "s")}";
                        State.phase = (int)eLocalPhase.MatchOver;
                    }
                    return true;

                case 3: // Super Over Innings 1
                    State.superOver1 = summary;
                    State.inningsNumber = 4;
                    State.target = runs + 1;
                    SwapRoles();
                    State.phase = (int)eLocalPhase.InningsBreak;
                    State.resultText = $"Super Over: {summary.battingPlayer} made {summary.ScoreText}. {State.battingPlayer} needs {State.target} off 6 balls!";
                    return true;

                default: // Super Over Innings 2
                    State.superOver2 = summary;
                    if (chasedDown)
                    {
                        int wicketsLeft = Mathf.Max(1, State.maxWickets - wickets);
                        State.winnerName = State.battingPlayer;
                        State.isTie = false;
                        State.resultText = $"{State.battingPlayer} won the Super Over by {wicketsLeft} wicket{(wicketsLeft == 1 ? "" : "s")}!";
                    }
                    else if (runs == State.target - 1)
                    {
                        State.winnerName = "";
                        State.isTie = true;
                        State.resultText = $"Super Over tied at {runs}! Honours even.";
                    }
                    else
                    {
                        int margin = (State.target - 1) - runs;
                        State.winnerName = State.bowlingPlayer;
                        State.isTie = false;
                        State.resultText = $"{State.bowlingPlayer} won the Super Over by {margin} run{(margin == 1 ? "" : "s")}!";
                    }
                    State.phase = (int)eLocalPhase.MatchOver;
                    return true;
            }
        }

        /// Both went for the same target: getting there beats not, then fewer balls, then (neither
        /// there) more runs. Level on that, a Super Over is offered.
        private void DecideLastOver()
        {
            LocalInningsSummary a = State.innings1, b = State.innings2;
            bool aHome = a.runs >= Config.lastOverTarget, bHome = b.runs >= Config.lastOverTarget;
            int aBalls = a.overs * 6 + a.balls, bBalls = b.overs * 6 + b.balls;
            int better = aHome != bHome ? (aHome ? 1 : -1)
                       : aHome ? bBalls.CompareTo(aBalls) : a.runs.CompareTo(b.runs);
            if (better == 0)
            {
                State.isTie = true;
                State.winnerName = "";
                State.resultText = "Nothing between them! Ready for a 1-over Super Over (2 wickets)?";
                State.phase = (int)eLocalPhase.SuperOverBreak;
                return;
            }
            LocalInningsSummary won = better > 0 ? a : b, lost = better > 0 ? b : a;
            State.isTie = false;
            State.winnerName = won.battingPlayer;
            State.resultText = $"{won.battingPlayer} won: {LastOverText(won)}; {lost.battingPlayer} {LastOverText(lost)}";
            State.phase = (int)eLocalPhase.MatchOver;
        }

        /// "got there in 5 balls", "made 8 of 12".
        private string LastOverText(LocalInningsSummary s)
        {
            int balls = s.overs * 6 + s.balls;
            return s.runs >= Config.lastOverTarget ? $"got there in {balls} ball{(balls == 1 ? "" : "s")}"
                                                   : $"made {s.runs} of {Config.lastOverTarget}";
        }

        public void StartSuperOver()
        {
            State.inningsNumber = 3;
            State.target = 0;
            State.totalOvers = 1;
            State.maxWickets = 2;
            State.isTie = false;
            // Team that batted second bats first in the Super Over (standard ICC rule).
            // At the end of Innings 2, battingPlayer is already the team that batted second.
            BeginInnings();
        }

        public void DeclineSuperOver()
        {
            State.isTie = true;
            State.winnerName = "";
            State.resultText = Config.IsLastOver ? "Match tied." : $"Match tied at {State.innings1.runs} apiece.";
            State.phase = (int)eLocalPhase.MatchOver;
        }

        private void SwapRoles()
        {
            string prevBatter = State.battingPlayer;
            State.battingPlayer = State.bowlingPlayer;
            State.bowlingPlayer = prevBatter;
            State.vrReadyForInnings = false;
            State.webReadyForInnings = false;
        }
    }
}
