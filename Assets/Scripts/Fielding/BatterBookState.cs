using System.Collections.Generic;

/// <summary>BatterBook into and out of a saved match (SavedField).</summary>
public partial class BatterBook
{
    [System.Serializable]
    public class RecordState
    {
        /// balls, runs, false shots, wickets: LineZones x Bands each, then the totals.
        public List<float> cells = new List<float>(), wheel = new List<float>(), boundaries = new List<float>();
    }

    [System.Serializable]
    public class State
    {
        public RecordState pace = new RecordState(), spin = new RecordState();
        public List<int> recent = new List<int>();
        public int ballsSinceWicket, dotsInARow;
    }

    public State Save()
    {
        var s = new State { ballsSinceWicket = BallsSinceWicket, dotsInARow = DotsInARow, pace = Save(pace), spin = Save(spin) };
        s.recent.AddRange(recent);
        return s;
    }

    public void Load(State s)
    {
        if (s == null)
            return;
        Load(s.pace, pace);
        Load(s.spin, spin);
        BallsSinceWicket = s.ballsSinceWicket;
        DotsInARow = s.dotsInARow;
        recent.Clear();
        foreach (int r in s.recent)
            recent.Enqueue(r);
    }

    private static float[][,] Grids(Record r) => new[] { r.balls, r.runs, r.falseShots, r.wickets };

    private static RecordState Save(Record r)
    {
        var s = new RecordState();
        foreach (float[,] grid in Grids(r))
            foreach (float v in grid)
                s.cells.Add(v);
        s.cells.AddRange(new[] { r.totalBalls, r.totalRuns, r.totalFalse, r.totalWickets });
        s.wheel.AddRange(r.wheel);
        s.boundaries.AddRange(r.wheelBoundaries);
        return s;
    }

    private static void Load(RecordState s, Record r)
    {
        const int Cells = LineZones * Bands;
        if (s == null || s.cells.Count != Cells * 4 + 4 || s.wheel.Count != Sectors || s.boundaries.Count != Sectors)
            return;
        float[][,] grids = Grids(r);
        for (int g = 0; g < grids.Length; g++)
            for (int z = 0; z < LineZones; z++)
                for (int b = 0; b < Bands; b++)
                    grids[g][z, b] = s.cells[g * Cells + z * Bands + b];
        r.totalBalls = s.cells[Cells * 4];
        r.totalRuns = s.cells[Cells * 4 + 1];
        r.totalFalse = s.cells[Cells * 4 + 2];
        r.totalWickets = s.cells[Cells * 4 + 3];
        for (int i = 0; i < Sectors; i++)
        {
            r.wheel[i] = s.wheel[i];
            r.wheelBoundaries[i] = s.boundaries[i];
        }
    }
}
