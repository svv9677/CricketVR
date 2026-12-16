using UnityEngine;

/// <summary>
/// The sound of the contact, so the player can hear what they hit without looking: three sounds
/// for the ball, and one for the bat knocking the ground.
///
///   * middled - crisp and resounding: a bright crack, then the bat's own ring (~600 Hz) for
///     about half a second;
///   * good    - dense and flat: a broadband thump with no ring, gone in ~100 ms;
///   * edge    - sharp and quick: a bright tick, ~50 ms. Every mishit uses it (thick and thin
///     edges, the toe, the back, the shoulder and the handle).
///   * ground  - the bat touching down on the pitch: a dull, short knock of wood on hard turf, no
///     ring and nothing bright, so it is never mistaken for a hit (BatPose.CheckGroundTap).
///
/// Each kind has four takes (middledTakes etc., from every clean strike in the recordings, lightly
/// processed); one is picked at random so the same shot is never the identical sample twice.
/// Built from two real cricket recordings (CC0, Assets/Sounds/Bat/SOURCES.md): the crack from a
/// nets session, the wood's body and ring from a willow bat with a real ball. Loudness,
/// brightness and the toe's or edge's dullness follow ImpactCurves: proportional to the closing
/// speed along the contact normal - how hard ball and bat actually met - not the exit speed.
/// Two voices, one for the ball and one for the ground, so a tap never changes the pitch or tone
/// of a hit still ringing: the Impact Voice and Tap Voice children of the bat, freed from it as
/// the game starts and moved to each contact (so the partner's hit at the far end does not swing
/// about with the player's bat). No objects made per hit.
/// </summary>
public class BatSounds : MonoBehaviour
{
    [Tooltip("The Impact Voice child (AudioSource + AudioLowPassFilter), moved to each contact.")]
    [SerializeField] private AudioSource voice;
    [Tooltip("The Tap Voice child (the same), for the bat knocking the ground.")]
    [SerializeField] private AudioSource tapVoice;

    [SerializeField] private AudioClip middled;
    [SerializeField] private AudioClip good;
    [SerializeField] private AudioClip edge;
    [SerializeField] private AudioClip ground;

    [Tooltip("Takes of each kind (Tools/bat_sounds/build_variants.py): one is picked at random, never the same twice running, so two drives in a row are not the identical sample. Empty: the single clip above.")]
    [SerializeField] private AudioClip[] middledTakes;
    [SerializeField] private AudioClip[] goodTakes;
    [SerializeField] private AudioClip[] edgeTakes;
    private int lastMiddled = -1, lastGood = -1, lastEdge = -1;

    private AudioSource source, tapSource;
    private AudioLowPassFilter tone, tapTone;

    private void Awake()
    {
        source = voice;
        tapSource = tapVoice;
        tone = source != null ? source.GetComponent<AudioLowPassFilter>() : null;
        tapTone = tapSource != null ? tapSource.GetComponent<AudioLowPassFilter>() : null;
        if (tone == null || tapTone == null)
        {
            Debug.LogError("BatSounds has no voices - run CricketVR > Scene Objects > Place Bat Audio And Marks.", this);
            enabled = false;
            return;
        }
        Prepare(source);
        Prepare(tapSource);
    }

    private void OnDestroy()
    {
        if (source != null)
            Destroy(source.gameObject);
        if (tapSource != null)
            Destroy(tapSource.gameObject);
    }

    private void Prepare(AudioSource s)
    {
        GameAudio.Route(s, GameAudio.Channel.Bat);
        SoundRange.Apply(s, SoundRange.BatWithin);
        s.transform.SetParent(null, true);
    }

    /// Played from where the ball met the bat.
    public void Play(BatContact.ContactKind kind, float impactSpeed, Vector3 contactPoint, float quality = 1f)
    {
        AudioClip clip = ClipFor(kind, out float volume);
        if (clip == null || source == null || tone == null)
            return;
        source.transform.position = contactPoint;
        // The same sound each time apart from a hair of pitch, so it is the same shot you hear.
        source.pitch = Random.Range(0.98f, 1.02f);
        tone.cutoffFrequency = ImpactCurves.HitCorner(impactSpeed, kind, quality);
        source.PlayOneShot(clip, volume * ImpactCurves.HitVolume(impactSpeed));
    }

    /// The bat knocking the ground at `point`, coming down at `speed` m/s, the hand `depth` metres
    /// into it.
    public void PlayGround(Vector3 point, float speed, float depth)
    {
        if (ground == null || tapSource == null || tapTone == null)
            return;
        tapSource.transform.position = point;
        tapSource.pitch = Random.Range(0.95f, 1.05f);
        tapTone.cutoffFrequency = ImpactCurves.TapCorner(speed);
        tapSource.PlayOneShot(ground, ImpactCurves.TapVolume(speed, depth));
    }

    private AudioClip ClipFor(BatContact.ContactKind kind, out float volume)
    {
        volume = 1f;
        switch (kind)
        {
            case BatContact.ContactKind.Middled: return Pick(middledTakes, ref lastMiddled, middled);
            case BatContact.ContactKind.Good: return Pick(goodTakes, ref lastGood, good);
            case BatContact.ContactKind.ThinEdge: volume = 0.7f; return Pick(edgeTakes, ref lastEdge, edge);   // a snick is lighter than a thick edge
            case BatContact.ContactKind.ThickEdge: return Pick(edgeTakes, ref lastEdge, edge);
            default: return Pick(goodTakes, ref lastGood, good);       // toe, back, shoulder, handle: a thud (low-passed)
        }
    }

    /// A random take, not the one played last time; `single` when there are no takes.
    private static AudioClip Pick(AudioClip[] takes, ref int last, AudioClip single)
    {
        if (takes == null || takes.Length == 0)
            return single;
        int i = Random.Range(0, takes.Length);
        if (takes.Length > 1 && i == last)
            i = (i + 1 + Random.Range(0, takes.Length - 1)) % takes.Length;
        last = i;
        return takes[i] != null ? takes[i] : single;
    }
}
