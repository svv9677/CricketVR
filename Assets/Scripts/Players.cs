/// The two sides' players as the scorebook knows them (HUD keeps the lists).
public class Batsman
{
    public string Name;
    public int Runs;
    public int Balls;   // faced (HUDStats)
    /// The player himself, in a career match (HUD.ApplyCareerRoster): his balls are bowled to him
    /// for real; everyone else's are simulated (HUD.ScoreSimulatedBall). False in every other match.
    public bool IsHuman;
    /// A career batter's batting rating (0-100), for the simulation of his balls. Read only by the
    /// career's simulation, never by the physics.
    public float Rating = 40f;

    public Batsman(string name, int runs=0)
    {
        Name = name;
        Runs = runs;
    }
}

public class Bowler
{
    public string Name;
    /// The rest of the game's view of him (keeper position, action, field plans): his kind's
    /// BowlerRepertoire.BaseType.
    public eSwingType Type;
    /// Fast, medium, off-spin, leg-spin or mystery: what he can bowl (BowlerRepertoire).
    public eBowlerKind Kind;
    public int Balls, Conceded, Wickets;   // HUDStats
    /// His bowling action, drawn when the side is picked and kept all match: one of the captured
    /// full-length actions for his Kind and the arm he bowls that ball with where there are any (each
    /// clip's sidecar kind and for_arm: 23 clips since 2026-12-20, e.g. a mystery spinner always
    /// Muralitharan, a left-arm leg-spinner always Kuldeep, a right-arm one Kuldeep, Rashid or Chahal), otherwise Steyn's or a clip for a quick, Bumrah's or
    /// one for a medium-pacer, Lyon's for a spinner (MocapDelivery.TryChoose).
    public int ActionRoll;
    /// The arm he really bowls with (a player of TeamBook's); null: by his place in the attack (BowlerArm).
    public bool? LeftArm;
    /// Not a regular bowler: the captain turns to him seldom.
    public bool PartTime;

    public Bowler(string name, eSwingType typ = eSwingType.None)
    {
        Name = name;
        Type = typ;
        ActionRoll = UnityEngine.Random.Range(0, int.MaxValue);
        Kind = typ == eSwingType.Pace ? eBowlerKind.Fast : typ == eSwingType.LegSpin ? eBowlerKind.LegSpin
             : typ == eSwingType.OffSpin ? eBowlerKind.OffSpin : eBowlerKind.Medium;
    }

    public Bowler(string name, eBowlerKind kind) : this(name, BowlerRepertoire.BaseType(kind))
    {
        Kind = kind;
    }
}
