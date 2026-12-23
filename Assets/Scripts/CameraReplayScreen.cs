using UnityEngine;

/// <summary>
/// The replay screen itself (CameraReplay): its material, and where it stands - in front of the
/// player while he has asked for it, and drawn nowhere otherwise (it has no place in the stadium).
/// </summary>
public partial class CameraReplay
{
    [Tooltip("The replay screen (the renderer using targetMat). Found by material if left empty.")]
    [SerializeField]
    private Transform screen;
    [Tooltip("How far in front of the player's head the screen comes, in metres.")]
    [SerializeField]
    private float frontDistance = 3.5f;
    [Tooltip("How far below eye level, in metres; negative is above. -0.4 clears the between-balls dock, which hid the score bar.")]
    [SerializeField]
    private float frontDrop = -0.4f;
    [Tooltip("Screen width in front, in metres. 2.9 m at 3.5 m fills ~45 degrees.")]
    [SerializeField]
    private float frontWidth = 2.9f;

    private bool frameCaptured;
    private Vector3 homePosition;
    private Quaternion homeRotation;
    private Vector3 homeScale;
    private Quaternion screenFrame;     // local frame: +Z = the face the player sees, +Y = up
    private float homeWidth;
    private Main mainForScreen;
    private Material runtimeMaterial;

    private void InitScreen()
    {
        if (screen == null && targetMat != null)
        {
            foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                if (r.sharedMaterial == targetMat) { screen = r.transform; break; }
        }
        if (screen != null)
        {
            homePosition = screen.position;
            homeRotation = screen.rotation;
            homeScale = screen.localScale;
            var renderer = screen.GetComponent<Renderer>();
            if (renderer != null)
                renderer.enabled = false;
            // A statically batched mesh is baked in place: moving its transform moves nothing.
            if (renderer != null && renderer.isPartOfStaticBatch)
                Debug.LogWarning("[CameraReplay] The replay screen is statically batched and cannot move - run Tools > CricketVR > Build Shot Replay.", screen);
        }
        mainForScreen = Main.Instance != null ? Main.Instance : FindFirstObjectByType<Main>();
        if (mainForScreen != null)
            mainForScreen.onGameStateChanged += UpdateScreenVisibility;
    }

    private void ReleaseScreen()
    {
        if (mainForScreen != null)
            mainForScreen.onGameStateChanged -= UpdateScreenVisibility;
        if (runtimeMaterial != null)
            Destroy(runtimeMaterial);
    }

    /// Play on a copy of the screen material. Writing into targetMat itself wrote into the
    /// ReplayDisplay.mat asset, so every play session left it changed in git.
    private void UseRuntimeMaterial()
    {
        if (targetMat == null)
            return;
        Material asset = targetMat;
        runtimeMaterial = new Material(asset) { name = asset.name + " (runtime)" };
        foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            if (r.sharedMaterial == asset)
                r.sharedMaterial = runtimeMaterial;
        }
        targetMat = runtimeMaterial;
    }

    /// While a ball is live - being bowled, or struck and still in play - a screen 3.5 m in front
    /// of the player would hide it.
    private static bool LiveBall(eGameState state)
    {
        switch (state)
        {
            case eGameState.InGame_SelectDelivery:
            case eGameState.InGame_SelectDeliveryLoop:
            case eGameState.InGame_DeliverBall:
            case eGameState.InGame_DeliverBallLoop:
            case eGameState.InGame_BallHit:
            case eGameState.InGame_BallHitLoop:
                return true;
            default:
                return false;
        }
    }

    private void UpdateScreenVisibility()
    {
        if (screenRenderer == null)
            return;
        bool live = mainForScreen != null && LiveBall(mainForScreen.gameState);
        screenRenderer.enabled = displaying && screenLit && (reviewing || (wanted && !live));
    }

    /// Put there at once, where the player is when he asks: no flight in from anywhere, and not
    /// head-locked, which is uncomfortable in a headset.
    private void PlaceScreen()
    {
        if (screen == null || !FrontPose(out Vector3 position, out Quaternion rotation, out Vector3 scale))
            return;
        screen.SetPositionAndRotation(position, rotation);
        screen.localScale = scale;
    }

    /// 3.5 m ahead of the head along its level gaze, a little below the eyes, turned to face the
    /// player the same way round it faces them at home, and scaled to `frontWidth`.
    private bool FrontPose(out Vector3 position, out Quaternion rotation, out Vector3 scale)
    {
        position = homePosition;
        rotation = homeRotation;
        scale = homeScale;
        Camera eye = Camera.main;
        if (eye == null || eye == myCamera)
            return false;
        Transform head = eye.transform;
        if (!frameCaptured)
            CaptureScreenFrame(head.position);

        // Straight ahead of the player's fixed spot (MenuLayout), not wherever they are looking.
        // Out at the running view there is no such spot: in front of where he is looking.
        Vector3 eyePoint, forward;
        if (reviewing && RunView.Away)
            GazePose(out eyePoint, out forward);
        else if (!MenuLayout.TryGetEye(out eyePoint, out forward))
        {
            eyePoint = head.position;
            forward = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            if (forward.sqrMagnitude < 1e-4f)
                forward = Vector3.ProjectOnPlane(head.up, Vector3.up);   // looking straight down/up
            forward = forward.sqrMagnitude > 1e-6f ? forward.normalized : Vector3.forward;
        }

        position = eyePoint + forward * frontDistance + Vector3.down * frontDrop;
        Vector3 toViewer = eyePoint - position;
        rotation = Quaternion.LookRotation(toViewer, Vector3.up) * Quaternion.Inverse(screenFrame);
        scale = homeScale * (homeWidth > 1e-4f ? frontWidth / homeWidth : 1f);
        return true;
    }

    /// Work out, from the mesh and its home pose, which local axis is the face the player sees
    /// (the thinnest axis of a plane/quad, signed toward the player), which is up, and how wide
    /// the screen is - so it keeps its orientation and aspect whatever mesh the scene uses.
    private void CaptureScreenFrame(Vector3 viewer)
    {
        var filter = screen.GetComponent<MeshFilter>();
        Vector3 size = filter != null && filter.sharedMesh != null ? filter.sharedMesh.bounds.size : new Vector3(1f, 1f, 0f);
        int normal = size.x <= size.y && size.x <= size.z ? 0 : size.y <= size.z ? 1 : 2;

        Vector3 frontLocal = Vector3.zero;
        frontLocal[normal] = 1f;
        if (Vector3.Dot(homeRotation * frontLocal, viewer - homePosition) < 0f)
            frontLocal[normal] = -1f;

        Vector3 upRaw = Quaternion.Inverse(homeRotation) * Vector3.up;
        upRaw[normal] = 0f;
        int up = normal == 0 ? (Mathf.Abs(upRaw.y) >= Mathf.Abs(upRaw.z) ? 1 : 2)
               : normal == 1 ? (Mathf.Abs(upRaw.x) >= Mathf.Abs(upRaw.z) ? 0 : 2)
               : (Mathf.Abs(upRaw.x) >= Mathf.Abs(upRaw.y) ? 0 : 1);
        Vector3 upLocal = Vector3.zero;
        upLocal[up] = upRaw[up] >= 0f ? 1f : -1f;

        int across = 3 - normal - up;
        homeWidth = Mathf.Abs(size[across] * screen.lossyScale[across]);
        screenFrame = Quaternion.LookRotation(frontLocal, upLocal);
        frameCaptured = true;
    }
}
