using UnityEngine;

/// <summary>
/// The batting side's team-mates, watching from the boundary in front of the pavilion (2026-11-08:
/// "have them actually be in the dugout or something and watching, and they can also clap from that
/// distance"). Five of them stand between the rope and the pavilion - at the club ground in front of
/// its pavilion; at the stadium they sit in its dugout (Dugout, SeatedPose) - facing the middle, in the
/// side's kit, one padded up and in his helmet as the next man in. TeamTalk has them clap and call
/// out a good shot; each claps with his own hands (PlayerClap) and calls in his own voice.
///
/// They are the prefab Prefabs/Scene/Batting Side, placed in CricketVR (BattingSideBuilder) at the
/// same spots for the stadium and the club ground, so nothing is moved for the venue. Each
/// has his own skin tint and a pre-made kit material for every colour; this only picks the side's
/// colour. Not in the nets. No colliders: a ball over the rope goes past them.
/// (Until 2026-11-15 they were built in code as the match scene loaded.)
/// </summary>
public class BattingSide : MonoBehaviour
{
    /// Between the rope (56.64) and the pavilion's front (~62.5) or the stand's wall (62.6).
    public const float Radius = 60.2f;
    /// On the pavilion's bearing (ClubGroundLayout.Pavilion, (-60, 30)): 23 degrees off the
    /// batter's line, clear of the sightscreen.
    public static readonly Vector2 Toward = new Vector2(-60f, 30f);
    /// How many, and how far apart along the boundary (m).
    public const int Count = 5;
    public const float Spacing = 1.6f;
    public const string ObjectName = "Batting Side";

    [SerializeField] private Transform[] members = new Transform[0];
    [SerializeField] private PlayerClap[] hands = new PlayerClap[0];
    [SerializeField] private HumanoidReach[] reaches = new HumanoidReach[0];
    [SerializeField] private Animator[] animators = new Animator[0];
    [SerializeField] private PartnerKit[] kits = new PartnerKit[0];

    public static BattingSide Instance { get; private set; }
    public System.Collections.Generic.IReadOnlyList<Transform> Members => members;
    public System.Collections.Generic.IReadOnlyList<PlayerClap> Hands => hands;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Instance = null;

    private void Awake() => Instance = this;

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    private void Start()
    {
        // The stadium has a dugout: they sit in it. (Hidden with the stadium at the club ground,
        // where they stand in front of the pavilion.)
        if (GameObject.Find(Dugout.ObjectName) != null)
            SitInDugout();
        int kit = KitIndex();
        string side = MatchSides.Now(out SquadTeam batting, out _) ? batting.id : "";
        for (int i = 0; i < members.Length; i++)
        {
            // Not all breathing in step.
            animators[i].Update(Random.Range(0f, 2f));
            if (!TeamKits.DressBatter(kits[i]))
                kits[i].Apply(kit);
            SkinTones.Wear(members[i], side + "/team-mate " + i);
            reaches[i].look = true;
            reaches[i].lookTarget = new Vector3(BallDelivery.BatsmanStumpsX, 1.4f, 0f);
        }
    }

    private void SitInDugout()
    {
        for (int i = 0; i < members.Length; i++)
        {
            members[i].SetPositionAndRotation(Dugout.Seat(i, members.Length), Quaternion.LookRotation(-Dugout.Out, Vector3.up));
            members[i].gameObject.AddComponent<SeatedPose>().Sit(Dugout.SeatHeight);
        }
    }

    /// The side's kit: a career's own colours, whites for a quick-play Test, else royal blue
    /// (the team's own colours, when it is a real one, go on in its place: TeamKits).
    private static int KitIndex()
    {
        if (CareerMatchSession.Active)
            return PartnerBatter.KitIndex();
        return TestLook.Applies ? PartnerKit.Whites : 0;
    }

    /// Where team-mate `i` (0-based) stands: along the boundary either side of the pavilion's bearing.
    public static Vector3 Position(int i)
    {
        float bearing = Mathf.Atan2(Toward.y, Toward.x);
        float a = bearing + (i - (Count - 1) * 0.5f) * Spacing / Radius;
        return new Vector3(Mathf.Cos(a) * Radius, 0f, Mathf.Sin(a) * Radius);
    }
}
