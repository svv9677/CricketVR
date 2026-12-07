using UnityEngine;

/// <summary>
/// Nothing white behind the white ball (2026-12-07: "no white ad banners"): in a limited-overs
/// match the stadium's white hoardings (and its pale roof and tiers) wear dark versions of their
/// own materials. A Test keeps the ground as saved - its ball is red (TestLook). On the Stadium
/// root; the pairs are made by CricketVR > Scene Objects > Build Boards Look. A material swap only:
/// no extra objects or draws.
/// </summary>
public class BoardsLook : MonoBehaviour
{
    [System.Serializable]
    public struct Swap
    {
        public Renderer renderer;
        public Material dark;
    }

    [SerializeField] private Swap[] swaps = new Swap[0];

    private void Awake()
    {
        if (TestLook.Applies)
            return;
        foreach (Swap s in swaps)
            if (s.renderer != null && s.dark != null)
                s.renderer.sharedMaterial = s.dark;
    }
}
