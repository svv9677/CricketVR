using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The field as it was left, inside a MatchSnapshot: the captain's plan and how he had set it,
/// where every fielder stands (his own setting or one set by hand in a local match - positions are
/// positions), and what he knows about the batter (BatterBook).
/// </summary>
[System.Serializable]
public class SavedField
{
    /// A field was saved; false in a save from before this was kept (the captain sets his own).
    public bool saved;
    /// BowlingPlan.name, or empty.
    public string plan = "";
    public string label = "";
    public int aggression, setFor, setForHand, boundariesInARow;
    /// The fielders' marks.
    public List<Vector3> fielders = new List<Vector3>();
    /// The captain's own places and their names ("Point"), for the scorecard's "c Point".
    public List<Vector3> places = new List<Vector3>();
    public List<string> names = new List<string>();
    public BatterBook.State book = new BatterBook.State();
}
