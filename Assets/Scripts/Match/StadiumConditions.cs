using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// The conditions picked in Customise, put on the ground when the match scene loads.
///
/// The pitch (also read by the ball and the bowling, through PitchConditions):
///   Flat   the hard, true strip the game was tuned on (e 0.65, grip 0.88);
///   Green  a tinge of grass: bounces more and comes on quicker (e 0.70, grip 0.90), seam
///          movement x1.7 for the quicks, a little less turn;
///   Dusty  dry and worn: keeps lower and slows up (e 0.58, grip 0.82), turn x1.5 for the
///          spinners, less seam.
/// The restitution is PhysX's (the pitch collider's material, averaged with the ball's 0.5) and
/// BallFlight's prediction of it, set together so the fielders and the aim stay right.
///
/// The light is never touched: the scene's own sun, sky and Rao's clouds. The crowd: Packed as
/// is; Half the upper tier empty and the noise down; Empty no one, and only a murmur.
///
/// The ground: the stadium, or the club ground (ClubGroundVenue: the club's prefab in place of the
/// stadium, its own spectators and ambience, its glows on the pylons at night). MatchVenue says
/// which for the rest of the match.
///
/// Nothing is made here: the pitch's physics and surfaces are assets (PitchSurfaces), the lights
/// are objects in the scene (StadiumLights), and the club ground is placed in the scene switched off
/// (ClubGroundVenue). This only picks which of them is on. (Until 2026-11-15 it made them in code.)
/// </summary>
public static class StadiumConditions
{
    private const string MatchScene = "CricketVR";

    public struct Pitch
    {
        public float restitution, grip, seamScale, turnScale;
        public Color tint;
    }

    public static Pitch For(ePitch p)
    {
        switch (p)
        {
            case ePitch.Green: return new Pitch { restitution = 0.70f, grip = 0.90f, seamScale = 1.7f, turnScale = 0.75f, tint = new Color(0.84f, 1f, 0.72f) };
            case ePitch.Dusty: return new Pitch { restitution = 0.58f, grip = 0.82f, seamScale = 0.7f, turnScale = 1.5f, tint = new Color(1f, 0.9f, 0.74f) };
            default: return new Pitch { restitution = BallFlight.FlatPitchRestitution, grip = BallFlight.FlatPitchGrip, seamScale = 1f, turnScale = 1f, tint = Color.white };
        }
    }

    /// The pitch in play: the match's in the match scene, as worn as it is (BeforeBall); the flat one
    /// anywhere else.
    public static Pitch Current { get; private set; } = For(ePitch.Flat);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        SceneManager.sceneLoaded -= OnLoaded;
        SceneManager.sceneLoaded += OnLoaded;
        Apply(SceneManager.GetActiveScene());
    }

    private static void OnLoaded(Scene scene, LoadSceneMode mode) => Apply(scene);

    private static void Apply(Scene scene)
    {
        bool match = scene.name == MatchScene;
        Current = For(match ? MatchSetup.Pitch : ePitch.Flat);
        BallFlight.SetPitch(Current.restitution, Current.grip);
        Swing = 1f;
        Wear = 0f;
        surfacesNow = null;
        playing = match;
        if (!match)
        {
            MatchVenue.Set(eVenue.Stadium);
            return;
        }
        ApplyPitch();
        // The ground: the career plan's (or, replaying a record, the record's: ReplayTheatre), else the
        // Quick Match setting. The club ground falls back to the stadium, as it is, when its prefab is
        // not there (ClubGroundVenue logs it).
        eVenue planVenue = ReplayTheatre.Active ? ReplayTheatre.Venue
                         : CareerMatchSession.Plan != null ? CareerMatchSession.Plan.venue : eVenue.Stadium;
        MatchVenue.Set(VenueRules.Resolve(CareerMatchSession.Active || ReplayTheatre.Active, planVenue, MatchSetup.Venue));
        ClubGround club = MatchVenue.IsClub ? ClubGroundVenue.Dress(scene, MatchSetup.Crowd) : null;
        if (club == null) { MatchVenue.Set(eVenue.Stadium); ApplyCrowd(MatchSetup.Crowd); }
        StadiumLighting.Apply(MatchSetup.TimeOfDay, club != null);
        if (club != null) club.SetNight(MatchSetup.TimeOfDay == eTimeOfDay.Night);
        WeatherLook look = Object.FindFirstObjectByType<WeatherLook>(FindObjectsInactive.Include);
        if (look != null)
            look.Apply(MatchSetup.Weather, MatchSetup.TimeOfDay);
        else if (MatchSetup.Weather != eWeather.Sunny)
            Debug.LogWarning("[StadiumConditions] No WeatherLook in the scene (run CricketVR > Scene Objects > Build Weather): the weather is only in the ball.");
        BeforeBall();
    }

    /// How much more the ball swings in this weather.
    public static float Swing { get; private set; } = 1f;
    /// How worn the strip is (PitchWear: 0 new, 1 a Test's last day).
    public static float Wear { get; private set; }

    private static bool playing;
    private static PitchSurfaces surfacesNow;

    /// The strip for the next ball: as worn as the balls bowled on it have made it, in this weather, and a
    /// little higher or lower than the last ball once it is worn. The bounce goes to PhysX and to
    /// BallFlight's prediction of it together, before the delivery is aimed (Main.StartNextBall).
    public static void BeforeBall()
    {
        if (!playing || ReplayTheatre.Active)
            return;
        eWeather weather = MatchSetup.Weather;
        Pitch fresh = For(MatchSetup.Pitch);
        Wear = PitchWear.Wear(MatchFlow.BallsOnPitch, MatchSetup.Pitch, weather);
        Pitch now = PitchWear.Worn(fresh, Wear, weather);
        now.restitution = Mathf.Max(PitchWear.LeastRestitution, now.restitution + PitchWear.Uneven(Wear, Random.Range(-1f, 1f)));
        Current = now;
        Swing = PitchWear.For(weather).swing;
        BallFlight.SetPitch(now.restitution, now.grip);
        if (surfacesNow == null)
            surfacesNow = Object.FindFirstObjectByType<PitchSurfaces>();
        if (surfacesNow != null)
            surfacesNow.Wear(now.restitution, now.tint, fresh.tint);
    }

    /// The pitch's ready-made physics and surface for the match's kind of pitch (PitchSurfaces,
    /// placed under the scene's Systems by Build Pitch Surfaces).
    private static void ApplyPitch()
    {
        PitchSurfaces surfaces = Object.FindFirstObjectByType<PitchSurfaces>();
        if (surfaces == null)
        {
            Debug.LogWarning("[StadiumConditions] No PitchSurfaces in the scene (run CricketVR > Scene Objects > Build Pitch Surfaces): the pitch is left as saved.");
            return;
        }
        surfaces.Apply(MatchSetup.Pitch);
    }

    private static void ApplyCrowd(eCrowd crowd)
    {
        if (crowd == eCrowd.Packed)
            return;
        GameObject stands = GameObject.Find("Crowd");
        if (stands == null)
            return;
        foreach (Renderer r in stands.GetComponentsInChildren<Renderer>(true))
            if (crowd == eCrowd.Empty || r.name.Contains("Upper"))
                r.enabled = false;
        if (stands.TryGetComponent(out CrowdController noise))
        {
            float level = crowd == eCrowd.Empty ? 0f : 0.55f;   // an empty stadium is silent
            noise.ambienceVolume *= level;
            noise.cheerVolume *= level;
        }
    }
}
