using UnityEngine;

/// <summary>
/// A batter who goes off between balls (Law 25.4). Hurt: no wicket falls, and he goes to the end of the order,
/// so he is the last man in again. Out: a wicket, but not the bowler's.
/// </summary>
public partial class HUD
{
    public const string RetiredHurt = "retired hurt", RetiredOut = "retired out";

    /// Somebody has retired and the next man is in.
    public static event System.Action Retired;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ClearRetired() => Retired = null;

    /// How many wickets end this innings: a Local Match may be played with fewer.
    private static int WicketsInHand(int wickets)
    {
        var machine = CricketVR.LocalMatch.LocalMatchSession.Active ? CricketVR.LocalMatch.LocalMatchSession.Machine : null;
        return (machine != null ? Mathf.Min(10, machine.State.maxWickets) : 10) - wickets;
    }

    /// Somebody is left to come in - and, for a wicket, it is not the last one.
    public bool CanRetire(bool hurt) => Batsmen != null && Wickets < 9 && !InningsOver && (hurt || WicketsInHand(Wickets) > 1);

    public bool Retire(bool hurt)
    {
        if (!RetireInBook(hurt))
            return false;
        Debug.Log($"[HUD] {LastDismissal}; {CurrentBatsman.Name} in, {Runs}/{Wickets}");
        UpdateUI();
        Retired?.Invoke();
        return true;
    }

    /// The scorebook's part of it.
    public bool RetireInBook(bool hurt)
    {
        if (!CanRetire(hurt))
            return false;
        Batsman gone = CurrentBatsman;
        LastDismissal = $"{gone.Name} {(hurt ? RetiredHurt : RetiredOut)}  {gone.Runs} ({gone.Balls})";
        pendingOut = gone;
        if (hurt)
        {
            Batsmen.Remove(gone);
            Batsmen.Add(gone);
            CurrentBatsman = Batsmen[NextBatsmanIndex - 1];   // everyone after him has moved up one
        }
        else
            IncrementWickets();
        return true;
    }
}
