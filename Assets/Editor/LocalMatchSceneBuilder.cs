using System.Linq;
using System.IO;
using CricketVR.LocalMatch;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Builds Assets/Scenes/LocalBowlerWeb.unity (the Unity WebGL laptop companion scene)
/// reusing the real CricketVR stadium, lighting, pitch, actor visuals, and BroadcastCamera
/// mount, plus the full bowling/fielding/setup Canvas UI. Also provides a WebGL export command.
/// </summary>
public static class LocalMatchSceneBuilder
{
    public const string ScenePath = "Assets/Scenes/LocalBowlerWeb.unity";

    private static readonly Color BgDark = new Color(0.06f, 0.09f, 0.14f, 0.92f);
    private static readonly Color BgCard = new Color(0.10f, 0.14f, 0.21f, 0.95f);
    private static readonly Color BgBtn = new Color(0.16f, 0.21f, 0.30f, 1f);
    private static readonly Color AccentBlue = new Color(0.14f, 0.55f, 0.92f, 1f);
    private static readonly Color AccentGreen = new Color(0.13f, 0.68f, 0.37f, 1f);
    private static readonly Color AccentAmber = new Color(0.85f, 0.50f, 0.08f, 1f);
    private static readonly Color PitchGreen = new Color(0.56f, 0.50f, 0.36f, 1f);
    private static readonly Color GrassGreen = new Color(0.14f, 0.42f, 0.20f, 1f);

    /// The bowler in a headset of his own (HeadsetBowler): the same stage and screens, seen from a platform
    /// behind the bowler's arm.
    public const string HeadsetScenePath = "Assets/Scenes/" + HeadsetBowler.SceneName + ".unity";
    private static readonly Vector3 Stand = new Vector3(BallDelivery.BowlerStumpsX - 8f, 2.5f, 0f);
    /// The screens: this far in front of him and this wide (m), their middle this high above his feet.
    private const float ScreenAway = 2.4f, ScreenWide = 3.2f, ScreenHigh = 1.4f;

    [MenuItem("Tools/CricketVR/Build Local Match Web Scene")]
    public static void BuildScene() => Build(false);

    [MenuItem("Tools/CricketVR/Build Local Match Headset Bowler Scene")]
    public static void BuildHeadsetScene() => Build(true);

    private static void Build(bool headset)
    {
        // Clone the real CricketVR scene so Stadium, Grass/Floor, Skybox, Fog, Lights, Clouds,
        // PostProcessVolume, Crowd, Umpire, Pitch Lines, SightScreen, and all player rigs are
        // 100% identical to what the in-game Replay Broadcast Camera films.
        Scene scene = EditorSceneManager.OpenScene("Assets/Scenes/CricketVR.unity", OpenSceneMode.Single);

        Main main = Object.FindFirstObjectByType<Main>(FindObjectsInactive.Include);
        CameraReplay replayCamComp = Object.FindFirstObjectByType<CameraReplay>(FindObjectsInactive.Include);
        AnimatedBowler bowlerComp = Object.FindFirstObjectByType<AnimatedBowler>(FindObjectsInactive.Include);

        // Capture exact world BroadcastCamera mount from CricketVR's CameraReplay camera.
        Vector3 camPos = new Vector3(-62.15f, 9.93f, 0f);
        Quaternion camRot = new Quaternion(0.05203338f, 0.7051897f, -0.05203338f, 0.7051897f);
        float camFar = 260f;
        if (replayCamComp != null)
        {
            camPos = replayCamComp.transform.position;
            camRot = replayCamComp.transform.rotation;
            Camera rc = replayCamComp.GetComponent<Camera>();
            if (rc != null) camFar = Mathf.Max(250f, rc.farClipPlane);
        }

        // Collect VISIBLE live actor rigs before stripping gameplay scripts:
        // Bowler & Keeper render via their FielderLook sibling copies (Ch28 Mixamo rigs);
        // Fielders are the 9 ACTIVE AnimatedFielders (sorted AFielder_01..09 to match Quest slot order).
        Transform bowlerTr = null;
        if (bowlerComp != null)
        {
            FielderLook bfl = bowlerComp.GetComponentInChildren<FielderLook>(true);
            bowlerTr = bfl != null && bfl.Look != null ? bfl.Look : bowlerComp.transform;
        }
        Transform keeperRawTr = main != null && main.theKeeper != null ? main.theKeeper.transform : null;
        Transform keeperTr = keeperRawTr;
        if (keeperRawTr != null)
        {
            FielderLook kfl = keeperRawTr.GetComponentInChildren<FielderLook>(true);
            if (kfl != null && kfl.Look != null)
                keeperTr = kfl.Look;
        }
        Transform ballTr = main != null && main.theBall != null ? main.theBall.transform : null;
        Transform batTr = main != null && main.theBat != null ? main.theBat.transform : null;

        var fielderList = new System.Collections.Generic.List<Transform>();
        var inactiveDuplicates = new System.Collections.Generic.List<GameObject>();
        foreach (AnimatedFielder f in Object.FindObjectsByType<AnimatedFielder>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (f == null || f.IsBowler) continue;
            if (f.gameObject.activeInHierarchy)
                fielderList.Add(f.transform);
            else
                inactiveDuplicates.Add(f.gameObject);
        }
        fielderList.Sort((a, b) => string.CompareOrdinal(a.name, b.name));

        // Collect both ends' stump/bail Rigidbodies before stripping physics, batting end first
        // (the order the headset sends them in: LocalMatchVRBridge).
        var stumpList = new System.Collections.Generic.List<Transform>();
        Stumps[] ends = Object.FindObjectsByType<Stumps>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        System.Array.Sort(ends, (a, b) => b.transform.position.x.CompareTo(a.transform.position.x));
        foreach (Stumps st in ends)
        {
            foreach (Rigidbody rb in st.GetComponentsInChildren<Rigidbody>(true))
                if (stumpList.Count < LocalTelemetryFrame.MaxStumps)
                    stumpList.Add(rb.transform);
        }

        // Unpack Main (and any prefab containing our actors) so we can safely strip VR/gameplay objects.
        if (main != null && PrefabUtility.IsAnyPrefabInstanceRoot(main.gameObject))
            PrefabUtility.UnpackPrefabInstance(main.gameObject, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);

        // Build Batter Helmet stand-in from Keeper's real helmet mesh (identical orientation/offset to ReplayActors).
        Transform batterHeadTr = CreateBatterHelmetFromKeeper(keeperRawTr);

        // Reparent Keeper's helmet/gloves/pads from hidden Body onto the visible Body (fielder look) bones
        // so kit moves cleanly with the keeper when he crouches or dives.
        if (keeperRawTr != null && keeperTr != null && keeperTr != keeperRawTr)
            MoveKeeperKitToLook(keeperRawTr, keeperTr);

        // Remove inactive duplicate fielders so only the 9 live visible fielders exist.
        foreach (GameObject dup in inactiveDuplicates)
            if (dup != null) Object.DestroyImmediate(dup);

        // Remove VR-only / gameplay-only root objects & big-screen replay screen.
        string[] removeRoots =
        {
            "Controllers", "UIHelpers", "UI", "ShotReplay", "Systems", "Fader",
            "Partner", "Batting Side", "ClubGround", "EventSystem", "Canvas"
        };
        foreach (GameObject rootGo in scene.GetRootGameObjects())
        {
            foreach (string bad in removeRoots)
            {
                if (rootGo.name == bad || rootGo.name.StartsWith(bad + " "))
                {
                    Object.DestroyImmediate(rootGo);
                    break;
                }
            }
        }

        // The batter's own view of the ground, for the bowler's headset to see it the same way.
        Camera eye = System.Array.Find(Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None), c => c.CompareTag("MainCamera"));
        string eyeLens = headset && eye != null ? EditorJsonUtility.ToJson(eye) : null;
        var eyeData = headset && eye != null ? eye.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>() : null;
        string eyeUrp = eyeData != null ? EditorJsonUtility.ToJson(eyeData) : null;

        // Disable/remove every existing Camera, AudioListener, Canvas, and Replay screen inside the cloned scene.
        foreach (ReviewTrack t in Object.FindObjectsByType<ReviewTrack>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            Object.DestroyImmediate(t.gameObject);   // the laptop's own, below
        foreach (Camera c in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            Object.DestroyImmediate(c.gameObject);
        foreach (Canvas cv in Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            // Keep the stadium's physical scoreboard canvas if under Stadium/Main? No, strip world-space VR menus/HUDs.
            if (cv.GetComponentInParent<HUD>(true) == null)
                Object.DestroyImmediate(cv.gameObject);
        }

        // Strip all gameplay MonoBehaviours, Rigidbodies, and Colliders so the WebGL scene is a pure visual replica
        // (keeping Transform, Renderer, SkinnedMeshRenderer, MeshFilter, Light, Volume, ReflectionProbe, Animator).
        foreach (GameObject rootGo in scene.GetRootGameObjects())
        {
            if (PrefabUtility.IsAnyPrefabInstanceRoot(rootGo))
                PrefabUtility.UnpackPrefabInstance(rootGo, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);

            foreach (MonoBehaviour mb in rootGo.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (mb == null) continue;
                string typeName = mb.GetType().FullName ?? "";
                // Keep URP Volume / Light data / TMP / Unity rendering components; remove game logic & XR scripts.
                if (typeName.StartsWith("UnityEngine.Rendering.") ||
                    typeName.StartsWith("TMPro.") ||
                    typeName.StartsWith("UnityEngine.UI."))
                    continue;
                Object.DestroyImmediate(mb);
            }
            foreach (Rigidbody rb in rootGo.GetComponentsInChildren<Rigidbody>(true))
                Object.DestroyImmediate(rb);
            foreach (Collider col in rootGo.GetComponentsInChildren<Collider>(true))
                Object.DestroyImmediate(col);
            foreach (AudioSource src in rootGo.GetComponentsInChildren<AudioSource>(true))
                Object.DestroyImmediate(src);
        }

        // Ensure kept actors are active and visible (ball & bat included).
        if (ballTr != null) ballTr.gameObject.SetActive(true);
        if (batTr != null) batTr.gameObject.SetActive(true);
        if (bowlerTr != null) bowlerTr.gameObject.SetActive(true);
        if (keeperTr != null) keeperTr.gameObject.SetActive(true);

        // Create the clean BroadcastCamera at the EXACT CameraReplay world position & rotation.
        Camera cam = headset ? MakeRig(eyeLens, eyeUrp) : MakeBroadcastCamera(camPos, camRot, camFar);

        // Wire WebLiveStage to the real cloned CricketVR actors & BroadcastCamera.
        var stageGo = new GameObject("WebLiveStage");
        WebLiveStage stage = stageGo.AddComponent<WebLiveStage>();
        var stageSo = new SerializedObject(stage);
        stageSo.FindProperty("broadcastLens").objectReferenceValue = headset ? null : cam;
        stageSo.FindProperty("inHeadset").boolValue = headset;
        stageSo.FindProperty("ballVisual").objectReferenceValue = ballTr;
        stageSo.FindProperty("idle").objectReferenceValue = fielderList.Select(f => f.GetComponentInChildren<Animator>(true)).Where(a => a != null).Select(a => a.runtimeAnimatorController).FirstOrDefault(c => c != null);
        DressFielders(fielderList.Append(bowlerTr).Append(keeperTr));
        stageSo.FindProperty("batVisual").objectReferenceValue = batTr;
        stageSo.FindProperty("batterHeadVisual").objectReferenceValue = batterHeadTr;
        stageSo.FindProperty("bowlerVisual").objectReferenceValue = bowlerTr;
        stageSo.FindProperty("keeperVisual").objectReferenceValue = keeperTr;

        SerializedProperty fProp = stageSo.FindProperty("fielderVisuals");
        int fCount = Mathf.Min(fielderList.Count, 9);
        fProp.arraySize = fCount;
        for (int i = 0; i < fCount; i++)
            fProp.GetArrayElementAtIndex(i).objectReferenceValue = fielderList[i];

        SerializedProperty sProp = stageSo.FindProperty("stumpVisuals");
        sProp.arraySize = stumpList.Count;
        for (int i = 0; i < stumpList.Count; i++)
            sProp.GetArrayElementAtIndex(i).objectReferenceValue = stumpList[i];
        stageSo.FindProperty("track").objectReferenceValue = ReviewScreenBuilder.Track(null, true);
        stageSo.ApplyModifiedProperties();

        // ---- EventSystem & Responsive 1920x1080 Web UI Canvas --------------------------------------
        if (headset)
            CricketVRSceneBuilder.SetUpPointer();
        else
        {
            var esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<InputSystemUIInputModule>();
        }

        var canvasGo = new GameObject("WebUICanvas");
        Canvas canvas = canvasGo.AddComponent<Canvas>();
        CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
        canvasGo.AddComponent<GraphicRaycaster>();
        if (headset)
        {
            // The same screens, hung in the air in front of him: he looks between them at the pitch.
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = cam;
            scaler.dynamicPixelsPerUnit = 2f;
            canvasGo.AddComponent<UnityEngine.InputSystem.UI.TrackedDeviceRaycaster>();
            var rect = (RectTransform)canvasGo.transform;
            rect.sizeDelta = new Vector2(1920f, 1080f);
            rect.SetPositionAndRotation(Stand + new Vector3(ScreenAway, ScreenHigh, 0f), Quaternion.LookRotation(Vector3.right, Vector3.up));
            rect.localScale = Vector3.one * (ScreenWide / 1920f);
        }
        else
        {
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
        }

        WebMatchApp app = canvasGo.AddComponent<WebMatchApp>();
        HeadsetBowler bowlerHere = headset ? canvasGo.AddComponent<HeadsetBowler>() : null;
        BuildWebUI(canvasGo.transform, app, stage, bowlerHere);
        if (headset)
            MenuSceneBuilder.EnsureFader();

        string path = headset ? HeadsetScenePath : ScenePath;
        EditorSceneManager.SaveScene(scene, path);
        AssetDatabase.Refresh();
        if (headset)
            MenuSceneBuilder.SetUpBuildList();
        Debug.Log($"[LocalMatchSceneBuilder] Built {path} cloned from CricketVR.unity (cam={camPos}, fielders={fCount}, stumps={stumpList.Count})");
    }

    private static Camera MakeBroadcastCamera(Vector3 at, Quaternion facing, float far)
    {
        var camGo = new GameObject("BroadcastCamera") { tag = "MainCamera" };
        camGo.transform.SetPositionAndRotation(at, facing);
        Camera cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 7f;
        cam.nearClipPlane = 0.3f;
        cam.farClipPlane = far;
        cam.allowMSAA = true;
        camGo.AddComponent<AudioListener>();
        return cam;
    }

    /// The fielding side in its own colours, as the batter sees it (FieldingKit does it at the start of a match there).
    private static void DressFielders(System.Collections.Generic.IEnumerable<Transform> side)
    {
        foreach (SkinnedMeshRenderer skin in side.Where(t => t != null).SelectMany(t => t.GetComponentsInChildren<SkinnedMeshRenderer>(true)))
        {
            string part = skin.name.Contains("Hoody") ? "Shirt_" : skin.name.Contains("Pants") ? "Trousers_" : null;
            Material wear = part != null ? AssetDatabase.LoadAssetAtPath<Material>($"{TeamKitBuilder.Folder}/{part}{FieldingKit.Colour}.mat") : null;
            if (wear != null)
                skin.sharedMaterials = Enumerable.Repeat(wear, skin.sharedMaterials.Length).ToArray();
        }
    }

    private static Material DeckMaterial()
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.SetColor("_BaseColor", new Color(0.13f, 0.17f, 0.24f));
        return SceneObjectAssets.SaveMaterial(m, SceneObjectAssets.GeneratedFolder + "/Bowler Deck.mat");
    }

    /// The bowler's own head, on a platform behind the arm: XRRigSetup puts him there, facing the batter.
    private static Camera MakeRig(string lens, string urp)
    {
        var spot = new GameObject("Bowler Stand").transform;
        spot.SetPositionAndRotation(Stand, Quaternion.LookRotation(Vector3.right, Vector3.up));
        GameObject deck = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Object.DestroyImmediate(deck.GetComponent<Collider>());
        deck.name = "Deck";
        deck.transform.SetParent(spot, false);
        deck.transform.localPosition = new Vector3(0f, -0.05f, 0f);
        deck.transform.localScale = new Vector3(1.8f, 0.05f, 1.8f);
        deck.GetComponent<MeshRenderer>().sharedMaterial = DeckMaterial();

        var rig = new GameObject("XRRig");
        rig.transform.SetPositionAndRotation(Stand, spot.rotation);
        var head = new GameObject("Main Camera") { tag = "MainCamera" };
        head.transform.SetParent(rig.transform, false);
        Camera cam = head.AddComponent<Camera>();
        if (lens != null) EditorJsonUtility.FromJsonOverwrite(lens, cam);
        cam.targetTexture = null;
        cam.nearClipPlane = 0.05f;
        var data = head.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
        if (urp != null) EditorJsonUtility.FromJsonOverwrite(urp, data);
        head.AddComponent<AudioListener>();
        MenuLayoutBuilder.TrackHead(cam);
        var setup = rig.AddComponent<XRRigSetup>();
        var so = new SerializedObject(setup);
        so.FindProperty("cameraTransform").objectReferenceValue = head.transform;
        so.FindProperty("standAt").objectReferenceValue = spot;
        so.ApplyModifiedPropertiesWithoutUndo();
        return cam;
    }

    /// <summary>
    /// Exact copy of ReplayActors.AddBatterHelmet() orientation and head-sphere setup so the
    /// batter's helmet faces forward toward the bowler (matching the VR headset rotation) instead
    /// of inheriting the keeper's raw local mesh orientation.
    /// </summary>
    private static Transform CreateBatterHelmetFromKeeper(Transform keeperTr)
    {
        var parent = new GameObject("BatterHeadVisual").transform;
        parent.position = new Vector3(9.3f, 1.65f, 0f);
        parent.rotation = Quaternion.LookRotation(Vector3.left, Vector3.up);

        MeshFilter source = null;
        if (keeperTr != null)
        {
            foreach (MeshFilter mf in keeperTr.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.transform.parent != null && mf.transform.parent.name == "Helmet" && mf.sharedMesh != null)
                {
                    source = mf;
                    break;
                }
            }
        }

        if (source != null && source.TryGetComponent(out MeshRenderer liveRenderer))
        {
            Transform helmet = source.transform;
            Animator animator = helmet.GetComponentInParent<Animator>();
            Vector3 facing = animator != null ? Vector3.ProjectOnPlane(animator.transform.forward, Vector3.up) : Vector3.right;
            Quaternion toFace = Quaternion.Inverse(Quaternion.LookRotation(facing.sqrMagnitude > 1e-4f ? facing : Vector3.right, Vector3.up));
            Quaternion relative = toFace * helmet.rotation;
            Vector3 centre = helmet.InverseTransformPoint(liveRenderer.bounds.center);

            var piece = new GameObject("Helmet").transform;
            piece.SetParent(parent, false);
            piece.localRotation = relative;
            piece.localScale = helmet.lossyScale;
            piece.localPosition = -(relative * Vector3.Scale(centre, helmet.lossyScale));
            piece.gameObject.AddComponent<MeshFilter>().sharedMesh = source.sharedMesh;
            var copy = piece.gameObject.AddComponent<MeshRenderer>();
            copy.sharedMaterials = liveRenderer.sharedMaterials;
            copy.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // Inner head sphere (just like ReplayActors.AddBatterHelmet) so the grille isn't hollow.
            var head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.DestroyImmediate(head.GetComponent<Collider>());
            head.name = "Head";
            head.transform.SetParent(parent, false);
            head.transform.localPosition = new Vector3(0f, -0.035f, 0.005f);
            head.transform.localScale = new Vector3(0.165f, 0.21f, 0.19f);
            var skin = head.GetComponent<MeshRenderer>();
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (lit != null)
            {
                var mat = new Material(lit) { name = "Batter Head" };
                mat.SetColor("_BaseColor", new Color(0.55f, 0.36f, 0.24f));
                skin.sharedMaterial = mat;
            }
            skin.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        else
        {
            var head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.DestroyImmediate(head.GetComponent<Collider>());
            head.transform.SetParent(parent, false);
            head.transform.localScale = Vector3.one * 0.24f;
        }
        return parent;
    }

    private static void MoveKeeperKitToLook(Transform keeperRoot, Transform lookRoot)
    {
        Animator toAnim = lookRoot.GetComponentInChildren<Animator>(true);
        if (toAnim == null || !toAnim.isHuman) return;
        foreach (MeshRenderer mr in keeperRoot.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (mr == null || mr.transform.IsChildOf(lookRoot)) continue;
            Transform kit = mr.transform.parent != null && mr.transform.parent != keeperRoot ? mr.transform.parent : mr.transform;
            string n = kit.name;
            HumanBodyBones? dstBone = n.Contains("Helmet") ? HumanBodyBones.Head
                : n.Contains("Glove_L") ? HumanBodyBones.LeftHand
                : n.Contains("Glove_R") ? HumanBodyBones.RightHand
                : n.Contains("Pad_L") ? HumanBodyBones.LeftLowerLeg
                : n.Contains("Pad_R") ? HumanBodyBones.RightLowerLeg
                : (HumanBodyBones?)null;
            if (dstBone.HasValue)
            {
                Transform target = toAnim.GetBoneTransform(dstBone.Value);
                if (target != null)
                    kit.SetParent(target, true);
            }
        }
    }

    [MenuItem("Tools/CricketVR/Build Local Match WebGL")]
    public static void BuildWebGL()
    {
        if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.WebGL, BuildTarget.WebGL))
        {
            EditorUtility.DisplayDialog(
                "WebGL Build Support Missing",
                "Install the 'WebGL Build Support' module for Unity 6000.3.24f1 in Unity Hub, then run Tools > CricketVR > Build Local Match WebGL again.",
                "OK");
            return;
        }

        if (!File.Exists(ScenePath))
            BuildScene();

        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Brotli;
        PlayerSettings.WebGL.decompressionFallback = false;
        PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
        PlayerSettings.SetManagedStrippingLevel(UnityEditor.Build.NamedBuildTarget.WebGL, ManagedStrippingLevel.High);

        string outDir = Path.GetFullPath("server/public");
        Directory.CreateDirectory(outDir);

        var opts = new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = outDir,
            target = BuildTarget.WebGL,
            options = BuildOptions.None,
        };
        var report = BuildPipeline.BuildPlayer(opts);
        Debug.Log($"[LocalMatchSceneBuilder] WebGL build result: {report.summary.result} ({report.summary.totalSize / (1024f * 1024f):0.1} MB) -> {outDir}");
    }

    // ---- UI Construction ---------------------------------------------------------------------------

    private static void BuildWebUI(Transform root, WebMatchApp app, WebLiveStage stage, HeadsetBowler headset)
    {
        bool vr = headset != null;
        var so = new SerializedObject(app);
        so.FindProperty("inHeadset").boolValue = vr;
        so.FindProperty("liveStage").objectReferenceValue = stage;
        so.FindProperty("teamSheet").objectReferenceValue = AssetDatabase.LoadAssetAtPath<TeamSheet>("Assets/Resources/Data/QuickPlayTeams.asset");

        // 1. Setup Panel (centred card)
        GameObject setup = MakePanel(root, "SetupPanel", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(1060f, 1000f), Vector2.zero, BgCard);
        VerticalLayoutGroup setupCol = AddVLayout(setup, 12f, 28);
        MakeLabel(setup.transform, "CricketVR — Local Match Setup", 34f, FontStyles.Bold, Color.white, 48f);
        MakeLabel(setup.transform, vr ? "You bowl first, in this headset. The batter enters the 4-digit code in the other one." : "Create a room on your laptop, then enter the 4-digit code in Meta Quest VR.", 18f, FontStyles.Normal, new Color(0.7f, 0.78f, 0.88f), 28f);

        Transform namesRow = MakeHRow(setup.transform, "NamesRow", 54f, 12f);
        TMP_InputField p1In = MakeInput(namesRow, "Player 1", "Player 1");
        TMP_InputField p2In = MakeInput(namesRow, "Player 2", "Player 2");

        if (vr)
        {
            // Nobody types in a headset: the family's names, by the button.
            namesRow.gameObject.SetActive(false);
            Transform who = MakeHRow(setup.transform, "Who", 54f, 12f);
            MakeIntBtn(who, "Bats first", AccentBlue, headset.OnCycleName, 0, 52f, 17f, out TextMeshProUGUI batsLbl);
            MakeIntBtn(who, "Bowls first", AccentBlue, headset.OnCycleName, 1, 52f, 17f, out TextMeshProUGUI bowlsLbl);
            var hso = new SerializedObject(headset);
            hso.FindProperty("app").objectReferenceValue = app;
            hso.FindProperty("canvas").objectReferenceValue = root.gameObject;
            hso.FindProperty("batterLabel").objectReferenceValue = batsLbl;
            hso.FindProperty("bowlerLabel").objectReferenceValue = bowlsLbl;
            hso.ApplyModifiedProperties();
        }

        // Each player's team, under his name.
        Transform teamsRow = MakeHRow(setup.transform, "Teams", 108f, 12f);
        TeamCarousel team1 = TeamCarouselBuilder.Build(teamsRow, "Team 1", 3, 108f);
        TeamCarousel team2 = TeamCarouselBuilder.Build(teamsRow, "Team 2", 3, 108f);
        so.FindProperty("team1Carousel").objectReferenceValue = team1;
        so.FindProperty("team2Carousel").objectReferenceValue = team2;

        Transform r1 = MakeHRow(setup.transform, "Row1", 52f, 10f);
        so.FindProperty("teamSetLabel").objectReferenceValue = MakeActionBtn(r1, "Teams: IPL", BgBtn, app.OnCycleTeamSet);
        TextMeshProUGUI batFirstLbl = MakeActionBtn(r1, "Bats First: Player 1", BgBtn, app.OnToggleBatFirst);
        batFirstLbl.transform.parent.gameObject.SetActive(!vr);
        TextMeshProUGUI oversLbl = MakeActionBtn(r1, "Overs: 5", BgBtn, app.OnCycleOvers);
        TextMeshProUGUI wktsLbl = MakeActionBtn(r1, "Wickets: 5", BgBtn, app.OnCycleWickets);

        Transform r2 = MakeHRow(setup.transform, "Row2", 52f, 10f);
        TextMeshProUGUI venueLbl = MakeActionBtn(r2, "Venue: Stadium", BgBtn, app.OnCycleVenue);
        TextMeshProUGUI pitchLbl = MakeActionBtn(r2, "Pitch: Balanced", BgBtn, app.OnCyclePitch);

        Transform r3 = MakeHRow(setup.transform, "Row3", 52f, 10f);
        TextMeshProUGUI crowdLbl = MakeActionBtn(r3, "Crowd: Packed", BgBtn, app.OnCycleCrowd);
        TextMeshProUGUI timeLbl = MakeActionBtn(r3, "Time: Afternoon", BgBtn, app.OnCycleTimeOfDay);
        TextMeshProUGUI weatherLbl = MakeActionBtn(r3, "Weather: Sunny", BgBtn, app.OnCycleWeather);

        Transform r4 = MakeHRow(setup.transform, "Row4", 52f, 10f);
        TextMeshProUGUI shieldLbl = MakeActionBtn(r4, "Bat Shield: Medium", BgBtn, app.OnCycleShield);
        TextMeshProUGUI timingLbl = MakeActionBtn(r4, "Bowling Timing: Medium", BgBtn, app.OnCycleTimingDiff);

        TMP_InputField relayIn = MakeInput(setup.transform, "Relay WebSocket URL (ws://... or wss://...)", LocalMatchSession.DefaultRelayUrl, 50f);
        TextMeshProUGUI setupStatus = MakeLabel(setup.transform, "Ready to create room.", 18f, FontStyles.Normal, new Color(0.75f, 0.85f, 0.95f), 28f, TextAlignmentOptions.Center);
        relayIn.gameObject.SetActive(!vr);
        MakeActionBtn(setup.transform, "CREATE ROOM", AccentGreen, app.OnCreateRoom, 64f, 24f);
        if (vr)
            MakeActionBtn(setup.transform, "Back to the menu", BgBtn, headset.OnLeave, 50f, 18f);
        else
        {
            // Or only watch (WebMatchWatch).
            Transform watchRow = MakeHRow(setup.transform, "Watch", 52f, 10f);
            so.FindProperty("watchInput").objectReferenceValue = MakeInput(watchRow, "Match code (or none, to look on this network)", "");
            MakeActionBtn(watchRow, "WATCH A MATCH", AccentBlue, app.OnWatch, 50f, 20f, 260f);
            Transform listRow = MakeHRow(setup.transform, "Matches", 48f, 10f);
            var found = new GameObject[4];
            var foundLabels = new TextMeshProUGUI[4];
            for (int i = 0; i < found.Length; i++)
            {
                found[i] = MakeIntBtn(listRow, "Match", AccentAmber, app.OnWatchListed, i, 46f, 15f, out foundLabels[i]).gameObject;
                found[i].SetActive(false);
            }
            SetArrayProp(so, "watchList", found);
            SetArrayProp(so, "watchListLabels", foundLabels);
        }

        // 2. Lobby Panel
        GameObject lobby = MakePanel(root, "LobbyPanel", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(680f, 440f), Vector2.zero, BgCard);
        AddVLayout(lobby, 18f, 32);
        MakeLabel(lobby.transform, "ROOM CODE", 22f, FontStyles.Bold, new Color(0.65f, 0.75f, 0.88f), 30f, TextAlignmentOptions.Center);
        TextMeshProUGUI lobbyCode = MakeLabel(lobby.transform, "----", 96f, FontStyles.Bold, new Color(0.22f, 0.74f, 0.97f), 110f, TextAlignmentOptions.Center);
        TextMeshProUGUI lobbyPeer = MakeLabel(lobby.transform, "Waiting for Quest VR...", 22f, FontStyles.Bold, Color.white, 34f, TextAlignmentOptions.Center);
        TextMeshProUGUI lobbySum = MakeLabel(lobby.transform, "", 18f, FontStyles.Normal, new Color(0.75f, 0.82f, 0.90f), 36f, TextAlignmentOptions.Center);
        Button lobbyStart = MakeActionBtnObj(lobby.transform, "OPEN BOWLER DASHBOARD", AccentBlue, app.OnEnterDashboardFromLobby, 60f, 22f, out _);

        // 3. Live Top Broadcast Scorebar
        GameObject topBar = MakePanel(root, "TopBar", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 68f), new Vector2(0f, -34f), BgDark);
        HorizontalLayoutGroup topH = topBar.AddComponent<HorizontalLayoutGroup>();
        topH.padding = new RectOffset(20, 20, 8, 8);
        topH.spacing = 18f;
        topH.childControlHeight = true;
        topH.childControlWidth = true;
        topH.childForceExpandHeight = true;
        topH.childForceExpandWidth = false;

        TextMeshProUGUI scoreLbl = MakeLabel(topBar.transform, "Player 1  0/0  (0.0/5 ov)", 26f, FontStyles.Bold, Color.white, 50f, TextAlignmentOptions.MidlineLeft, 440f);
        TextMeshProUGUI statusLbl = MakeLabel(topBar.transform, "Innings 1", 20f, FontStyles.Normal, new Color(0.80f, 0.88f, 0.96f), 50f, TextAlignmentOptions.MidlineLeft, 500f);
        TextMeshProUGUI roomPill = MakeLabel(topBar.transform, "ROOM ----", 20f, FontStyles.Bold, new Color(0.22f, 0.74f, 0.97f), 50f, TextAlignmentOptions.Center, 165f);
        Button aiBowlBtn = MakeActionBtnObj(topBar.transform, "AI Bowl: OFF", BgBtn, app.OnToggleAiBowling, 48f, 18f, out TextMeshProUGUI aiBowlLbl, 175f);
        GameObject radarBtn = MakeActionBtn(topBar.transform, "Field Radar", AccentBlue, app.OnToggleFieldRadar, 48f, 18f, 175f).transform.parent.gameObject;
        GameObject stopBtn = MakeActionBtn(topBar.transform, "Stop watching", BgBtn, app.OnStopWatching, 48f, 18f, 175f).transform.parent.gameObject;
        stopBtn.SetActive(false);
        so.FindProperty("stopWatchingButton").objectReferenceValue = stopBtn;
        if (vr)
            MakeActionBtn(topBar.transform, "Leave", BgBtn, headset.OnLeave, 48f, 18f, 110f);

        // 4. Right Tactical Controls Sidebar (minimized automatically during live ball!)
        GameObject sidebar = MakePanel(root, "ControlSidebar", new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(460f, -84f), new Vector2(-240f, -34f), BgCard);
        AddVLayout(sidebar, 8f, 14);

        // Bowler header + Over/Round toggle
        Transform bowlerHdr = MakeHRow(sidebar.transform, "BowlerHeader", 46f, 8f);
        TextMeshProUGUI activeBowlerLbl = MakeLabel(bowlerHdr, "Bumrah · Fast", 20f, FontStyles.Bold, Color.white, 34f, TextAlignmentOptions.MidlineLeft);
        TextMeshProUGUI roundLbl = MakeActionBtn(bowlerHdr, "Over the Wicket", BgBtn, app.OnToggleRoundTheWicket, 34f, 14f, 150f);

        // 8 bowler buttons (2 rows of 4)
        Button[] bBtns = new Button[8];
        TextMeshProUGUI[] bLbls = new TextMeshProUGUI[8];
        for (int row = 0; row < 2; row++)
        {
            Transform bRow = MakeHRow(sidebar.transform, $"BowlersRow{row}", 46f, 6f);
            for (int col = 0; col < 4; col++)
            {
                int idx = row * 4 + col;
                bBtns[idx] = MakeIntBtn(bRow, $"Bowler {idx + 1}", BgBtn, app.OnSelectBowler, idx, 44f, 13f, out bLbls[idx]);
            }
        }

        // Interactive Pitch Map
        WebPitchMap pitchMap = BuildPitchMap(sidebar.transform);

        // Pace Slider
        Transform paceRow = MakeHRow(sidebar.transform, "PaceRow", 32f, 8f);
        TextMeshProUGUI paceLbl = MakeLabel(paceRow, "Pace: 145 km/h", 16f, FontStyles.Bold, Color.white, 28f, TextAlignmentOptions.MidlineLeft, 150f);
        Slider paceSlider = BuildSlider(paceRow, app.OnPaceSliderChanged);

        // Delivery selector + 3-pip Specials Counter
        TextMeshProUGUI specialsLbl = MakeLabel(sidebar.transform, "Specials this over: ● ● ● (3/3)", 16f, FontStyles.Bold, Color.white, 24f);
        Button[] dBtns = new Button[6];
        TextMeshProUGUI[] dLbls = new TextMeshProUGUI[6];
        for (int row = 0; row < 2; row++)
        {
            Transform dRow = MakeHRow(sidebar.transform, $"DeliveriesRow{row}", 40f, 6f);
            for (int col = 0; col < 3; col++)
            {
                int slot = row * 3 + col;
                dBtns[slot] = MakeIntBtn(dRow, $"Ball {slot + 1}", BgBtn, app.OnSelectDeliverySlot, slot, 38f, 14f, out dLbls[slot]);
            }
        }

        // Timing Meter
        WebTimingMeter timingMeter = BuildTimingMeter(sidebar.transform);

        // Bowl Button + Ready Hint
        Button bowlBtn = MakeActionBtnObj(sidebar.transform, vr ? "BOWL (A)" : "BOWL (Space)", AccentGreen, app.OnBowlButtonClicked, 54f, 22f, out TextMeshProUGUI bowlBtnLbl);
        TextMeshProUGUI readyHint = MakeLabel(sidebar.transform, "Set field, pick spot, press Bowl.", 15f, FontStyles.Normal, new Color(0.8f, 0.88f, 0.96f), 32f, TextAlignmentOptions.Center);

        // 5. Collapsible Field Radar Panel (left side of screen)
        GameObject radarPanel = MakePanel(root, "FieldRadarPanel", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(460f, 636f), new Vector2(250f, -20f), BgCard);
        WebFieldRadar fieldRadar = BuildFieldRadar(radarPanel.transform, app, so);
        WebBallReport report = BuildBallReport(root);
        so.FindProperty("ballReport").objectReferenceValue = report;

        // 6. Post-Ball Result Banner (bottom-left over broadcast feed)
        GameObject resBanner = MakePanel(root, "BallResultBanner", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(560f, 76f), new Vector2(300f, 56f), BgDark);
        HorizontalLayoutGroup resH = resBanner.AddComponent<HorizontalLayoutGroup>();
        resH.padding = new RectOffset(18, 18, 10, 10);
        resH.spacing = 12f;
        resH.childControlHeight = true;
        resH.childControlWidth = true;
        resH.childForceExpandWidth = false;
        TextMeshProUGUI resText = MakeLabel(resBanner.transform, "FOUR · 142 km/h", 24f, FontStyles.Bold, Color.white, 54f, TextAlignmentOptions.MidlineLeft, 360f);
        Button replayBtn = MakeActionBtnObj(resBanner.transform, "Watch Replay", AccentAmber, app.OnWatchReplayClicked, 50f, 16f, out _, 150f);

        // 7. Innings Break / Swap Roles Overlay
        GameObject swapOverlay = MakePanel(root, "SwapOverlay", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(700f, 420f), Vector2.zero, BgCard);
        AddVLayout(swapOverlay, 16f, 30);
        TextMeshProUGUI swapHead = MakeLabel(swapOverlay.transform, "INNINGS BREAK — SWAP ROLES!", 32f, FontStyles.Bold, new Color(0.22f, 0.74f, 0.97f), 44f, TextAlignmentOptions.Center);
        TextMeshProUGUI swapBody = MakeLabel(swapOverlay.transform, "", 20f, FontStyles.Normal, Color.white, 170f, TextAlignmentOptions.Center);
        Button swapReadyBtn = MakeActionBtnObj(swapOverlay.transform, "Ready to Bowl 2nd Innings", AccentGreen, app.OnSwapReadyClicked, 56f, 20f, out TextMeshProUGUI swapReadyLbl);
        Transform soRow = MakeHRow(swapOverlay.transform, "SuperOverRow", 54f, 12f);
        Button soAccept = MakeBoolBtn(soRow, "Play Super Over (1 ov / 2 wkts)", AccentGreen, app.OnSuperOverChoice, true, 52f, 18f);
        Button soDecline = MakeBoolBtn(soRow, "Accept Tie", BgBtn, app.OnSuperOverChoice, false, 52f, 18f);

        // 8. Match Over Overlay
        GameObject overOverlay = MakePanel(root, "MatchOverOverlay", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(700f, vr ? 420f : 490f), Vector2.zero, BgCard);
        AddVLayout(overOverlay, 16f, 30);
        TextMeshProUGUI overHead = MakeLabel(overOverlay.transform, "MATCH OVER", 36f, FontStyles.Bold, new Color(0.13f, 0.77f, 0.37f), 48f, TextAlignmentOptions.Center);
        TextMeshProUGUI overBody = MakeLabel(overOverlay.transform, "", 22f, FontStyles.Normal, Color.white, 180f, TextAlignmentOptions.Center);
        Transform remRow = MakeHRow(overOverlay.transform, "RematchRow", 56f, 12f);
        MakeBoolBtn(remRow, "Play Again (Swap Sides)", AccentGreen, app.OnRematchClicked, true, 54f, 18f);
        MakeBoolBtn(remRow, "Play Again (Same Order)", AccentBlue, app.OnRematchClicked, false, 54f, 18f);

        BuildCommentary(root, app, so);
        if (!vr)
            BuildHighlights(root, overOverlay.transform, app, so);

        SetArrayProp(so, "playersOnly", new[] { aiBowlBtn.gameObject, radarBtn, remRow.gameObject });

        // Appeals and reviews, under the top bar; and where the next throw goes (WebMatchApp).
        GameObject appealBar = MakePanel(root, "AppealBar", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(640f, 130f), new Vector2(-230f, -150f), BgCard);
        AddVLayout(appealBar, 8f, 12);
        TextMeshProUGUI appealText = MakeLabel(appealBar.transform, "", 22f, FontStyles.Bold, Color.white, 44f, TextAlignmentOptions.Center);
        Button reviewBtn = MakeActionBtnObj(appealBar.transform, vr ? "REVIEW IT (B)" : "REVIEW IT (R)", AccentAmber, app.OnReviewClicked, 48f, 20f, out TextMeshProUGUI reviewLbl);
        GameObject throwBar = MakePanel(root, "ThrowBar", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(640f, 72f), new Vector2(-230f, 60f), BgCard);
        AddVLayout(throwBar, 0f, 10);
        Transform throwRow = MakeHRow(throwBar.transform, "Ends", 52f, 10f);
        MakeLabel(throwRow, "Throw to", 18f, FontStyles.Bold, Color.white, 50f, TextAlignmentOptions.Center, 100f);
        var throwBtns = new[]
        {
            MakeIntBtn(throwRow, vr ? "Keeper's end (X)" : "Keeper's end (K)", AccentBlue, app.OnThrowTo, 0, 50f, 18f, out _),
            MakeIntBtn(throwRow, vr ? "Bowler's end (Y)" : "Bowler's end (B)", AccentBlue, app.OnThrowTo, 1, 50f, 18f, out _),
        };
        GameObject howzatBar = MakePanel(root, "HowzatBar", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(360f, 84f), new Vector2(-230f, 66f), BgCard);
        AddVLayout(howzatBar, 0f, 10);
        MakeActionBtn(howzatBar.transform, vr ? "HOWZAT!  (B)" : "HOWZAT!  (H)", AccentAmber, app.OnHowzat, 64f, 26f);
        howzatBar.SetActive(false);
        so.FindProperty("howzatBar").objectReferenceValue = howzatBar;
        appealBar.SetActive(false);
        throwBar.SetActive(false);
        so.FindProperty("appealBar").objectReferenceValue = appealBar;
        so.FindProperty("appealText").objectReferenceValue = appealText;
        so.FindProperty("reviewButton").objectReferenceValue = reviewBtn;
        so.FindProperty("reviewButtonLabel").objectReferenceValue = reviewLbl;
        so.FindProperty("throwBar").objectReferenceValue = throwBar;
        SetArrayProp(so, "throwButtons", throwBtns);
        var stageUi = new SerializedObject(stage);
        stageUi.FindProperty("trackingPanel").objectReferenceValue =
            ReviewScreenBuilder.Panel(root, new Vector2(300f, 84f), 28f, new Vector2(-500f, -96f));
        stageUi.ApplyModifiedProperties();

        // Wire SerializedObject fields onto WebMatchApp
        so.FindProperty("pitchMap").objectReferenceValue = pitchMap;
        so.FindProperty("timingMeter").objectReferenceValue = timingMeter;
        so.FindProperty("fieldRadar").objectReferenceValue = fieldRadar;
        so.FindProperty("setupPanel").objectReferenceValue = setup;
        so.FindProperty("lobbyPanel").objectReferenceValue = lobby;
        so.FindProperty("topBar").objectReferenceValue = topBar;
        so.FindProperty("controlSidebar").objectReferenceValue = sidebar;
        so.FindProperty("fieldRadarPanel").objectReferenceValue = radarPanel;
        so.FindProperty("ballResultBanner").objectReferenceValue = resBanner;
        so.FindProperty("swapOverlay").objectReferenceValue = swapOverlay;
        so.FindProperty("matchOverOverlay").objectReferenceValue = overOverlay;

        so.FindProperty("player1Input").objectReferenceValue = p1In;
        so.FindProperty("player2Input").objectReferenceValue = p2In;
        so.FindProperty("relayUrlInput").objectReferenceValue = relayIn;
        so.FindProperty("batFirstLabel").objectReferenceValue = batFirstLbl;
        so.FindProperty("oversLabel").objectReferenceValue = oversLbl;
        so.FindProperty("wicketsLabel").objectReferenceValue = wktsLbl;
        so.FindProperty("venueLabel").objectReferenceValue = venueLbl;
        so.FindProperty("pitchLabel").objectReferenceValue = pitchLbl;
        so.FindProperty("crowdLabel").objectReferenceValue = crowdLbl;
        so.FindProperty("timeLabel").objectReferenceValue = timeLbl;
        so.FindProperty("weatherLabel").objectReferenceValue = weatherLbl;
        so.FindProperty("shieldLabel").objectReferenceValue = shieldLbl;
        so.FindProperty("timingDiffLabel").objectReferenceValue = timingLbl;
        so.FindProperty("setupStatusLabel").objectReferenceValue = setupStatus;

        so.FindProperty("lobbyCodeLabel").objectReferenceValue = lobbyCode;
        so.FindProperty("lobbyPeerLabel").objectReferenceValue = lobbyPeer;
        so.FindProperty("lobbySummaryLabel").objectReferenceValue = lobbySum;
        so.FindProperty("lobbyStartButton").objectReferenceValue = lobbyStart;

        so.FindProperty("scoreLabel").objectReferenceValue = scoreLbl;
        so.FindProperty("statusLineLabel").objectReferenceValue = statusLbl;
        so.FindProperty("roomPillLabel").objectReferenceValue = roomPill;
        so.FindProperty("aiBowlingButton").objectReferenceValue = aiBowlBtn;
        so.FindProperty("aiBowlingButtonLabel").objectReferenceValue = aiBowlLbl;
        so.FindProperty("resultBannerText").objectReferenceValue = resText;
        so.FindProperty("replayButton").objectReferenceValue = replayBtn;

        SetArrayProp(so, "bowlerButtons", bBtns);
        SetArrayProp(so, "bowlerButtonLabels", bLbls);
        so.FindProperty("activeBowlerLabel").objectReferenceValue = activeBowlerLbl;
        so.FindProperty("roundWicketLabel").objectReferenceValue = roundLbl;
        so.FindProperty("paceSlider").objectReferenceValue = paceSlider;
        so.FindProperty("paceLabel").objectReferenceValue = paceLbl;
        SetArrayProp(so, "deliveryButtons", dBtns);
        SetArrayProp(so, "deliveryButtonLabels", dLbls);
        so.FindProperty("specialsLeftLabel").objectReferenceValue = specialsLbl;
        so.FindProperty("bowlButton").objectReferenceValue = bowlBtn;
        so.FindProperty("bowlButtonLabel").objectReferenceValue = bowlBtnLbl;
        so.FindProperty("readyHintLabel").objectReferenceValue = readyHint;

        so.FindProperty("swapHeading").objectReferenceValue = swapHead;
        so.FindProperty("swapBody").objectReferenceValue = swapBody;
        so.FindProperty("swapReadyButton").objectReferenceValue = swapReadyBtn;
        so.FindProperty("swapReadyLabel").objectReferenceValue = swapReadyLbl;
        so.FindProperty("superOverAcceptButton").objectReferenceValue = soAccept;
        so.FindProperty("superOverDeclineButton").objectReferenceValue = soDecline;
        so.FindProperty("matchOverHeading").objectReferenceValue = overHead;
        so.FindProperty("matchOverBody").objectReferenceValue = overBody;
        so.ApplyModifiedProperties();
    }

    /// What the commentator says, along the bottom between the ball's result and the bowler's controls.
    private static void BuildCommentary(Transform root, WebMatchApp app, SerializedObject so)
    {
        GameObject bar = MakePanel(root, "CommentaryBar", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(800f, 60f), new Vector2(56f, 48f), BgDark);
        AddVLayout(bar, 0f, 8);
        TextMeshProUGUI words = MakeLabel(bar.transform, "", 21f, FontStyles.Italic, Color.white, 44f, TextAlignmentOptions.Center);
        words.raycastTarget = false;
        bar.GetComponent<Image>().raycastTarget = false;
        bar.SetActive(false);
        AudioSource voice = app.gameObject.AddComponent<AudioSource>();
        voice.playOnAwake = false;
        voice.spatialBlend = 0f;
        so.FindProperty("commentaryBar").objectReferenceValue = bar;
        so.FindProperty("commentaryText").objectReferenceValue = words;
        so.FindProperty("commentaryVoice").objectReferenceValue = voice;
    }

    /// The highlights: a row on the match-over card, and the caption over the picture while they play.
    private static void BuildHighlights(Transform root, Transform overCard, WebMatchApp app, SerializedObject so)
    {
        Transform row = MakeHRow(overCard, "HighlightsRow", 56f, 12f);
        Button play = MakeActionBtnObj(row, "Highlights", AccentAmber, app.OnPlayHighlights, 54f, 18f, out TextMeshProUGUI playLbl);
        Button save = MakeActionBtnObj(row, "Save video", BgBtn, app.OnSaveHighlights, 54f, 18f, out _);
        Button share = MakeActionBtnObj(row, "Share", BgBtn, app.OnShareHighlights, 54f, 18f, out _);

        // The whole screen takes the click that stops it; only the caption shows.
        GameObject screen = MakePanel(root, "ReelScreen", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0f));
        Button stop = screen.AddComponent<Button>();
        stop.transition = Selectable.Transition.None;
        UnityEventTools.AddPersistentListener(stop.onClick, app.OnStopHighlights);
        GameObject strip = MakePanel(screen.transform, "Caption", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(1000f, 126f), new Vector2(0f, 110f), BgDark);
        strip.GetComponent<Image>().raycastTarget = false;
        AddVLayout(strip, 2f, 12);
        TextMeshProUGUI title = MakeLabel(strip.transform, "", 42f, FontStyles.Bold, new Color(0.96f, 0.80f, 0.25f), 54f, TextAlignmentOptions.Center);
        TextMeshProUGUI caption = MakeLabel(strip.transform, "", 24f, FontStyles.Normal, Color.white, 36f, TextAlignmentOptions.Center);
        title.raycastTarget = caption.raycastTarget = false;
        screen.SetActive(false);

        so.FindProperty("highlightsRow").objectReferenceValue = row.gameObject;
        so.FindProperty("highlightsButton").objectReferenceValue = play;
        so.FindProperty("highlightsLabel").objectReferenceValue = playLbl;
        so.FindProperty("saveReelButton").objectReferenceValue = save;
        so.FindProperty("shareReelButton").objectReferenceValue = share;
        so.FindProperty("reelScreen").objectReferenceValue = screen;
        so.FindProperty("reelTitle").objectReferenceValue = title;
        so.FindProperty("reelCaption").objectReferenceValue = caption;
    }

    private static WebPitchMap BuildPitchMap(Transform parent)
    {
        var box = new GameObject("PitchMapContainer");
        box.transform.SetParent(parent, false);
        box.AddComponent<RectTransform>();
        AddVLayout(box, 4f, 4);
        var le = box.AddComponent<LayoutElement>();
        le.preferredHeight = 276f;

        TextMeshProUGUI spotLbl = MakeLabel(box.transform, "Good · Outside Off", 15f, FontStyles.Bold, new Color(0.96f, 0.80f, 0.25f), 22f, TextAlignmentOptions.Center);

        // Outfield grass surround so the pitch strip keeps authentic narrow vertical cricket proportions
        // viewed from behind the bowler looking UP toward the batsman.
        var surround = new GameObject("PitchOutfieldSurround");
        surround.transform.SetParent(box.transform, false);
        surround.AddComponent<RectTransform>();
        var surLe = surround.AddComponent<LayoutElement>();
        surLe.preferredHeight = 240f;
        surLe.flexibleWidth = 1f;
        surround.AddComponent<Image>().color = GrassGreen;

        // Top label ("BATSMAN") and bottom label ("BOWLER") on the surround
        MakeAnchoredBadge(surround.transform, "BATSMAN", new Vector2(0.5f, 1f), new Vector2(0f, -12f));
        MakeAnchoredBadge(surround.transform, "BOWLER", new Vector2(0.5f, 0f), new Vector2(0f, 12f));

        // OFF (left for RHB) and LEG (right for RHB) labels beside the pitch on the green grass
        TextMeshProUGUI leftLbl = MakeCornerLabel(surround.transform, "OFF", new Vector2(0f, 0.5f), new Vector2(46f, 0f));
        TextMeshProUGUI rightLbl = MakeCornerLabel(surround.transform, "LEG", new Vector2(1f, 0.5f), new Vector2(-46f, 0f));

        // Authentic narrow vertical pitch strip (~128px wide x 204px tall) centred inside the grass surround.
        var surface = new GameObject("PitchSurface");
        surface.transform.SetParent(surround.transform, false);
        RectTransform rt = surface.AddComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(132f, 202f);
        rt.anchoredPosition = Vector2.zero;
        surface.AddComponent<Image>().color = PitchGreen;

        // Subtle length zone shading (Yorker / Full / Good / Short)
        MakeZoneBand(surface.transform, "YorkerZone", 0.80f, 1.00f, new Color(0.95f, 0.30f, 0.25f, 0.14f));
        MakeZoneBand(surface.transform, "FullZone", 0.58f, 0.80f, new Color(0.95f, 0.65f, 0.15f, 0.12f));
        MakeZoneBand(surface.transform, "GoodZone", 0.34f, 0.58f, new Color(0.15f, 0.80f, 0.40f, 0.14f));
        MakeZoneBand(surface.transform, "ShortZone", 0.00f, 0.34f, new Color(0.25f, 0.65f, 0.95f, 0.12f));

        // Popping crease horizontal white line near top
        var crease = new GameObject("PoppingCrease");
        crease.transform.SetParent(surface.transform, false);
        RectTransform cRt = crease.AddComponent<RectTransform>();
        cRt.anchorMin = new Vector2(0f, 0.90f);
        cRt.anchorMax = new Vector2(1f, 0.915f);
        cRt.offsetMin = Vector2.zero;
        cRt.offsetMax = Vector2.zero;
        Image cImg = crease.AddComponent<Image>();
        cImg.color = new Color(1f, 1f, 1f, 0.85f);
        cImg.raycastTarget = false;

        // Centre stumps bar at the very top of the pitch
        var stumpsLine = new GameObject("StumpsStrip");
        stumpsLine.transform.SetParent(surface.transform, false);
        RectTransform slRt = stumpsLine.AddComponent<RectTransform>();
        slRt.anchorMin = new Vector2(0.43f, 0.94f);
        slRt.anchorMax = new Vector2(0.57f, 0.985f);
        slRt.offsetMin = Vector2.zero;
        slRt.offsetMax = Vector2.zero;
        Image slImg = stumpsLine.AddComponent<Image>();
        slImg.color = Color.white;
        slImg.raycastTarget = false;

        // Faint off-stump / leg-stump vertical channel guides
        MakeZoneBand(surface.transform, "StumpChannel", 0.43f, 0.57f, new Color(1f, 1f, 1f, 0.10f), vertical: true);

        RectTransform target = MakeDot(surface.transform, "TargetMarker", 18f, new Color(0.94f, 0.27f, 0.27f));
        RectTransform last = MakeDot(surface.transform, "LastBallMarker", 12f, new Color(0.22f, 0.74f, 0.97f));

        WebPitchMap map = surface.AddComponent<WebPitchMap>();
        var mso = new SerializedObject(map);
        mso.FindProperty("mapRect").objectReferenceValue = rt;
        mso.FindProperty("targetMarker").objectReferenceValue = target;
        mso.FindProperty("lastBallMarker").objectReferenceValue = last;
        mso.FindProperty("spotLabel").objectReferenceValue = spotLbl;
        mso.FindProperty("leftSideLabel").objectReferenceValue = leftLbl;
        mso.FindProperty("rightSideLabel").objectReferenceValue = rightLbl;
        mso.ApplyModifiedProperties();
        return map;
    }

    private static void MakeZoneBand(Transform parent, string name, float min, float max, Color color, bool vertical = false)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        RectTransform rt = go.AddComponent<RectTransform>();
        rt.anchorMin = vertical ? new Vector2(min, 0f) : new Vector2(0f, min);
        rt.anchorMax = vertical ? new Vector2(max, 1f) : new Vector2(1f, max);
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        Image img = go.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
    }

    private static void MakeAnchoredBadge(Transform parent, string text, Vector2 anchor, Vector2 offset)
    {
        var go = new GameObject($"Badge_{text}");
        go.transform.SetParent(parent, false);
        RectTransform rt = go.AddComponent<RectTransform>();
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.sizeDelta = new Vector2(120f, 18f);
        rt.anchoredPosition = offset;
        var tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = 11f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.color = new Color(1f, 1f, 1f, 0.75f);
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.raycastTarget = false;
    }

    private static WebTimingMeter BuildTimingMeter(Transform parent)
    {
        var box = new GameObject("TimingMeter");
        box.transform.SetParent(parent, false);
        box.AddComponent<RectTransform>();
        AddVLayout(box, 4f, 2);
        var le = box.AddComponent<LayoutElement>();
        le.preferredHeight = 58f;

        TextMeshProUGUI gradeLbl = MakeLabel(box.transform, "Click Bowl to start timing", 14f, FontStyles.Bold, Color.white, 20f, TextAlignmentOptions.Center);

        var track = new GameObject("Track");
        track.transform.SetParent(box.transform, false);
        RectTransform trackRt = track.AddComponent<RectTransform>();
        track.AddComponent<LayoutElement>().preferredHeight = 28f;
        track.AddComponent<Image>().color = new Color(0.65f, 0.16f, 0.16f); // Red outer

        var yellow = new GameObject("YellowZone");
        yellow.transform.SetParent(track.transform, false);
        RectTransform yellowRt = yellow.AddComponent<RectTransform>();
        yellow.AddComponent<Image>().color = new Color(0.85f, 0.58f, 0.08f);

        var green = new GameObject("GreenZone");
        green.transform.SetParent(track.transform, false);
        RectTransform greenRt = green.AddComponent<RectTransform>();
        green.AddComponent<Image>().color = new Color(0.13f, 0.70f, 0.36f);

        var cursor = new GameObject("Cursor");
        cursor.transform.SetParent(track.transform, false);
        RectTransform cursorRt = cursor.AddComponent<RectTransform>();
        cursorRt.anchorMin = new Vector2(0.5f, 0.5f);
        cursorRt.anchorMax = new Vector2(0.5f, 0.5f);
        cursorRt.sizeDelta = new Vector2(10f, 34f);
        Image cursorImg = cursor.AddComponent<Image>();
        cursorImg.color = Color.white;

        WebTimingMeter meter = box.AddComponent<WebTimingMeter>();
        var mso = new SerializedObject(meter);
        mso.FindProperty("barTrack").objectReferenceValue = trackRt;
        mso.FindProperty("yellowZone").objectReferenceValue = yellowRt;
        mso.FindProperty("greenZone").objectReferenceValue = greenRt;
        mso.FindProperty("cursorMarker").objectReferenceValue = cursorRt;
        mso.FindProperty("gradeLabel").objectReferenceValue = gradeLbl;
        mso.FindProperty("cursorImage").objectReferenceValue = cursorImg;
        mso.ApplyModifiedProperties();
        return meter;
    }

    private const float RadarSize = 400f, RadarLine = 2f;

    private const float ReportPicture = 176f;

    /// The last ball: the stumps from the bowler's end, to scale, with the ball on them; the words beside.
    private static WebBallReport BuildBallReport(Transform root)
    {
        GameObject panel = MakePanel(root, "BallReport", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(560f, 208f), new Vector2(300f, 206f), BgDark);
        HorizontalLayoutGroup h = panel.AddComponent<HorizontalLayoutGroup>();
        h.padding = new RectOffset(16, 16, 16, 16);
        h.spacing = 16f;
        h.childControlWidth = h.childControlHeight = true;
        h.childForceExpandWidth = h.childForceExpandHeight = false;

        var picGo = new GameObject("Stumps From The Bowler's End");
        picGo.transform.SetParent(panel.transform, false);
        RectTransform pic = picGo.AddComponent<RectTransform>();
        picGo.AddComponent<Image>().color = GrassGreen;
        LayoutElement ple = picGo.AddComponent<LayoutElement>();
        ple.preferredWidth = ple.minWidth = ReportPicture;
        ple.preferredHeight = ReportPicture;
        float perMetre = ReportPicture / WebBallReport.Across;
        void Bar(string name, float x, float y, float w, float tall, Color c)
        {
            RectTransform r = MakeDot(pic, name, 1f, c);
            r.anchorMin = r.anchorMax = new Vector2(0.5f, 0f);
            r.pivot = new Vector2(0.5f, 0f);
            r.sizeDelta = new Vector2(w * perMetre, tall * perMetre);
            r.anchoredPosition = new Vector2(x, y) * perMetre;
        }
        var wood = new Color(0.93f, 0.82f, 0.58f);
        Bar("Crease", 0f, 0f, WebBallReport.Across, 0.02f, Color.white);
        for (int i = -1; i <= 1; i++)
            Bar("Stump", i * 0.095f, 0f, 0.038f, 0.69f, wood);
        Bar("Bails", 0f, 0.69f, 0.23f, 0.022f, wood);
        TextMeshProUGUI off = MakeCornerLabel(pic, "OFF", new Vector2(0f, 1f), new Vector2(24f, -14f));
        TextMeshProUGUI leg = MakeCornerLabel(pic, "LEG", new Vector2(1f, 1f), new Vector2(-24f, -14f));
        RectTransform ball = MakeDot(pic, "Ball", 0.072f * perMetre * 1.5f, Color.red);
        ball.anchorMin = ball.anchorMax = new Vector2(0.5f, 0f);
        ball.GetComponent<Image>().sprite = UIStyle.Disc;

        var colGo = new GameObject("Words");
        colGo.transform.SetParent(panel.transform, false);
        colGo.AddComponent<RectTransform>();
        colGo.AddComponent<LayoutElement>().flexibleWidth = 1f;
        AddVLayout(colGo, 4f, 0);
        TextMeshProUGUI title = MakeLabel(colGo.transform, "GOOD BALL", 24f, FontStyles.Bold, Color.white, 32f);
        TextMeshProUGUI words = MakeLabel(colGo.transform, "", 17f, FontStyles.Normal, Color.white, 138f, TextAlignmentOptions.TopLeft);

        WebBallReport report = panel.AddComponent<WebBallReport>();
        var rso = new SerializedObject(report);
        rso.FindProperty("title").objectReferenceValue = title;
        rso.FindProperty("words").objectReferenceValue = words;
        rso.FindProperty("offSide").objectReferenceValue = off;
        rso.FindProperty("legSide").objectReferenceValue = leg;
        rso.FindProperty("picture").objectReferenceValue = pic;
        rso.FindProperty("ball").objectReferenceValue = ball;
        rso.FindProperty("ballImage").objectReferenceValue = ball.GetComponent<Image>();
        rso.ApplyModifiedProperties();
        panel.SetActive(false);
        return report;
    }

    private static WebFieldRadar BuildFieldRadar(Transform parent, WebMatchApp app, SerializedObject appSo)
    {
        AddVLayout(parent.gameObject, 8f, 14);
        MakeLabel(parent, "Field Placement (Drag 9 Fielders)", 20f, FontStyles.Bold, Color.white, 28f, TextAlignmentOptions.Center);

        Transform presetRow = MakeHRow(parent, "PresetsRow", 36f, 4f);
        string[] names = { "Std", "Attack", "Defend", "Slips", "Death" };
        for (int i = 0; i < names.Length; i++)
            MakeIntBtn(presetRow, names[i], BgBtn, app.OnFieldPreset, i, 34f, 13f, out _);

        // His own fields (SavedFields), and the button that keeps the one set now.
        Transform mineRow = MakeHRow(parent, "SavedRow", 44f, 4f);
        var mine = new Button[SavedFields.Slots];
        var mineLbls = new TextMeshProUGUI[SavedFields.Slots];
        for (int i = 0; i < mine.Length; i++)
            mine[i] = MakeIntBtn(mineRow, $"Mine {i + 1}", BgBtn, app.OnSavedField, i, 42f, 13f, out mineLbls[i]);
        TextMeshProUGUI saveLbl = MakeActionBtn(mineRow, "Save", AccentGreen, app.OnSaveField, 42f, 14f);
        SetArrayProp(appSo, "savedFieldButtons", mine);
        SetArrayProp(appSo, "savedFieldLabels", mineLbls);
        appSo.FindProperty("saveFieldLabel").objectReferenceValue = saveLbl;

        // A fixed square inside its row (the layout stretches the row, never the ground), drawn to
        // scale from above: the rope, the 30-yard circle (27.43 m from the line between the
        // stumps) and the pitch, batter's end up (LocalFieldRules.WorldToRadar).
        var holder = new GameObject("GroundHolder");
        holder.transform.SetParent(parent, false);
        holder.AddComponent<RectTransform>();
        holder.AddComponent<LayoutElement>().preferredHeight = RadarSize;
        RectTransform radarRt = GroundRadarArt.Shape(holder.transform, "GroundRadar", Vector2.one * RadarSize, Color.white, raycast: true);
        GameObject radarGo = radarRt.gameObject;
        GroundRadarArt.Shape(radarRt, "Grass", Vector2.one * (RadarSize - 2f * RadarLine), GrassGreen);

        GroundRadarArt.Markings(radarRt, RadarSize, RadarLine, GrassGreen, PitchGreen);

        RectTransform[] dots = new RectTransform[LocalFieldRules.FielderCount];
        for (int i = 0; i < dots.Length; i++)
        {
            dots[i] = MakeDot(radarRt, $"FielderDot_{i + 1}", 22f, new Color(0.22f, 0.74f, 0.97f), raycast: true);
            dots[i].GetComponent<Image>().sprite = UIStyle.Disc;
        }

        TextMeshProUGUI valLbl = MakeLabel(parent, "Legal Field", 15f, FontStyles.Bold, Color.white, 34f, TextAlignmentOptions.Center);

        WebFieldRadar radar = radarGo.AddComponent<WebFieldRadar>();
        var rso = new SerializedObject(radar);
        rso.FindProperty("radarRect").objectReferenceValue = radarRt;
        rso.FindProperty("validationLabel").objectReferenceValue = valLbl;
        SetArrayProp(rso, "fielderDots", dots);
        rso.ApplyModifiedProperties();
        return radar;
    }

    // ---- Prefab & Widget Helpers -------------------------------------------------------------------

    private static void InstantiateOptionalPrefab(string path, string name)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null) return;
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        inst.name = name;
    }

    private static void InstantiateVisualPrefab(string path, Vector3 pos, Quaternion rot, string name)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null) return;
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        inst.name = name;
        inst.transform.SetPositionAndRotation(pos, rot);
    }

    private static Transform SpawnStrippedActor(string prefabPath, string name, Vector3 pos, Transform parent)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        GameObject go;
        if (prefab != null)
        {
            go = Object.Instantiate(prefab, pos, Quaternion.identity, parent);
            go.name = name;
            // Strip VR/physics/gameplay scripts so the WebGL scene is a pure visual replica.
            foreach (MonoBehaviour mb in go.GetComponentsInChildren<MonoBehaviour>(true))
                Object.DestroyImmediate(mb);
            foreach (Collider c in go.GetComponentsInChildren<Collider>(true))
                Object.DestroyImmediate(c);
            foreach (Rigidbody rb in go.GetComponentsInChildren<Rigidbody>(true))
                Object.DestroyImmediate(rb);
        }
        else
        {
            go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
        }
        return go.transform;
    }

    private static GameObject MakePanel(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 size, Vector2 anchoredPos, Color color)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        RectTransform rt = go.AddComponent<RectTransform>();
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.sizeDelta = size;
        rt.anchoredPosition = anchoredPos;
        go.AddComponent<Image>().color = color;
        return go;
    }

    private static VerticalLayoutGroup AddVLayout(GameObject go, float spacing, int pad)
    {
        VerticalLayoutGroup v = go.AddComponent<VerticalLayoutGroup>();
        v.spacing = spacing;
        v.padding = new RectOffset(pad, pad, pad, pad);
        v.childControlWidth = true;
        v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;
        return v;
    }

    private static Transform MakeHRow(Transform parent, string name, float height, float spacing)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<RectTransform>();
        HorizontalLayoutGroup h = go.AddComponent<HorizontalLayoutGroup>();
        h.spacing = spacing;
        h.childControlWidth = true;
        h.childControlHeight = true;
        h.childForceExpandWidth = true;
        h.childForceExpandHeight = true;
        go.AddComponent<LayoutElement>().preferredHeight = height;
        return go.transform;
    }

    private static TextMeshProUGUI MakeLabel(Transform parent, string text, float size, FontStyles style, Color color, float height,
        TextAlignmentOptions align = TextAlignmentOptions.MidlineLeft, float width = -1f)
    {
        var go = new GameObject("Label");
        go.transform.SetParent(parent, false);
        go.AddComponent<RectTransform>();
        var le = go.AddComponent<LayoutElement>();
        le.preferredHeight = height;
        if (width > 0f) le.preferredWidth = width;
        var tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = size;
        tmp.fontStyle = style;
        tmp.color = color;
        tmp.alignment = align;
        tmp.textWrappingMode = TextWrappingModes.Normal;
        return tmp;
    }

    private static TextMeshProUGUI MakeCornerLabel(Transform parent, string text, Vector2 anchor, Vector2 offset)
    {
        var go = new GameObject($"Side_{text}");
        go.transform.SetParent(parent, false);
        RectTransform rt = go.AddComponent<RectTransform>();
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.sizeDelta = new Vector2(44f, 24f);
        rt.anchoredPosition = offset;
        var tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = 13f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.color = new Color(1f, 1f, 1f, 0.8f);
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.raycastTarget = false;
        return tmp;
    }

    private static RectTransform MakeDot(Transform parent, string name, float size, Color color, bool raycast = false)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        RectTransform rt = go.AddComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(size, size);
        Image img = go.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = raycast;
        return rt;
    }

    private static TextMeshProUGUI MakeActionBtn(Transform parent, string label, Color bg, UnityEngine.Events.UnityAction action,
        float height = 48f, float fontSize = 16f, float width = -1f)
    {
        MakeActionBtnObj(parent, label, bg, action, height, fontSize, out TextMeshProUGUI tmp, width);
        return tmp;
    }

    private static Button MakeActionBtnObj(Transform parent, string label, Color bg, UnityEngine.Events.UnityAction action,
        float height, float fontSize, out TextMeshProUGUI tmp, float width = -1f)
    {
        var go = new GameObject($"Btn_{label}");
        go.transform.SetParent(parent, false);
        go.AddComponent<RectTransform>();
        var le = go.AddComponent<LayoutElement>();
        le.preferredHeight = height;
        if (width > 0f) le.preferredWidth = width;
        go.AddComponent<Image>().color = bg;
        Button btn = go.AddComponent<Button>();
        if (action != null)
            UnityEventTools.AddPersistentListener(btn.onClick, action);

        var tGo = new GameObject("Text");
        tGo.transform.SetParent(go.transform, false);
        RectTransform tRt = tGo.AddComponent<RectTransform>();
        tRt.anchorMin = Vector2.zero;
        tRt.anchorMax = Vector2.one;
        tRt.offsetMin = new Vector2(6f, 2f);
        tRt.offsetMax = new Vector2(-6f, -2f);
        tmp = tGo.AddComponent<TextMeshProUGUI>();
        tmp.text = label;
        tmp.fontSize = fontSize;
        tmp.fontStyle = FontStyles.Bold;
        tmp.color = Color.white;
        tmp.alignment = TextAlignmentOptions.Center;
        return btn;
    }

    private static Button MakeIntBtn(Transform parent, string label, Color bg, UnityEngine.Events.UnityAction<int> action, int arg,
        float height, float fontSize, out TextMeshProUGUI tmp)
    {
        Button btn = MakeActionBtnObj(parent, label, bg, null, height, fontSize, out tmp);
        if (action != null)
            UnityEventTools.AddIntPersistentListener(btn.onClick, action, arg);
        return btn;
    }

    private static Button MakeBoolBtn(Transform parent, string label, Color bg, UnityEngine.Events.UnityAction<bool> action, bool arg,
        float height, float fontSize)
    {
        Button btn = MakeActionBtnObj(parent, label, bg, null, height, fontSize, out _);
        if (action != null)
            UnityEventTools.AddBoolPersistentListener(btn.onClick, action, arg);
        return btn;
    }

    private static TMP_InputField MakeInput(Transform parent, string placeholder, string initial, float height = 48f)
    {
        var go = new GameObject($"Input_{placeholder}");
        go.transform.SetParent(parent, false);
        go.AddComponent<RectTransform>();
        go.AddComponent<LayoutElement>().preferredHeight = height;
        go.AddComponent<Image>().color = new Color(0.05f, 0.08f, 0.13f, 1f);
        TMP_InputField input = go.AddComponent<TMP_InputField>();

        var area = new GameObject("TextArea");
        area.transform.SetParent(go.transform, false);
        RectTransform areaRt = area.AddComponent<RectTransform>();
        areaRt.anchorMin = Vector2.zero;
        areaRt.anchorMax = Vector2.one;
        areaRt.offsetMin = new Vector2(12f, 6f);
        areaRt.offsetMax = new Vector2(-12f, -6f);
        area.AddComponent<RectMask2D>();

        var phGo = new GameObject("Placeholder");
        phGo.transform.SetParent(area.transform, false);
        RectTransform phRt = phGo.AddComponent<RectTransform>();
        phRt.anchorMin = Vector2.zero; phRt.anchorMax = Vector2.one;
        phRt.offsetMin = Vector2.zero; phRt.offsetMax = Vector2.zero;
        var phTmp = phGo.AddComponent<TextMeshProUGUI>();
        phTmp.text = placeholder;
        phTmp.fontSize = 18f;
        phTmp.color = new Color(0.45f, 0.55f, 0.65f);
        phTmp.alignment = TextAlignmentOptions.MidlineLeft;

        var txtGo = new GameObject("Text");
        txtGo.transform.SetParent(area.transform, false);
        RectTransform txtRt = txtGo.AddComponent<RectTransform>();
        txtRt.anchorMin = Vector2.zero; txtRt.anchorMax = Vector2.one;
        txtRt.offsetMin = Vector2.zero; txtRt.offsetMax = Vector2.zero;
        var txtTmp = txtGo.AddComponent<TextMeshProUGUI>();
        txtTmp.fontSize = 18f;
        txtTmp.color = Color.white;
        txtTmp.alignment = TextAlignmentOptions.MidlineLeft;

        input.textViewport = areaRt;
        input.textComponent = txtTmp;
        input.placeholder = phTmp;
        input.text = initial;
        return input;
    }

    private static Slider BuildSlider(Transform parent, UnityEngine.Events.UnityAction<float> onChanged)
    {
        var go = new GameObject("PaceSlider");
        go.transform.SetParent(parent, false);
        RectTransform rt = go.AddComponent<RectTransform>();
        go.AddComponent<LayoutElement>().flexibleWidth = 1f;
        Slider slider = go.AddComponent<Slider>();
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.value = 0.65f;

        var bg = new GameObject("Background");
        bg.transform.SetParent(go.transform, false);
        RectTransform bgRt = bg.AddComponent<RectTransform>();
        bgRt.anchorMin = new Vector2(0f, 0.35f);
        bgRt.anchorMax = new Vector2(1f, 0.65f);
        bgRt.offsetMin = Vector2.zero; bgRt.offsetMax = Vector2.zero;
        bg.AddComponent<Image>().color = new Color(0.20f, 0.25f, 0.34f);

        var fillArea = new GameObject("FillArea");
        fillArea.transform.SetParent(go.transform, false);
        RectTransform faRt = fillArea.AddComponent<RectTransform>();
        faRt.anchorMin = new Vector2(0f, 0.35f); faRt.anchorMax = new Vector2(1f, 0.65f);
        faRt.offsetMin = Vector2.zero; faRt.offsetMax = Vector2.zero;

        var fill = new GameObject("Fill");
        fill.transform.SetParent(fillArea.transform, false);
        RectTransform fRt = fill.AddComponent<RectTransform>();
        fRt.anchorMin = Vector2.zero; fRt.anchorMax = Vector2.one;
        fRt.offsetMin = Vector2.zero; fRt.offsetMax = Vector2.zero;
        fill.AddComponent<Image>().color = AccentBlue;
        slider.fillRect = fRt;

        var handleArea = new GameObject("HandleArea");
        handleArea.transform.SetParent(go.transform, false);
        RectTransform haRt = handleArea.AddComponent<RectTransform>();
        haRt.anchorMin = Vector2.zero; haRt.anchorMax = Vector2.one;
        haRt.offsetMin = Vector2.zero; haRt.offsetMax = Vector2.zero;

        var handle = new GameObject("Handle");
        handle.transform.SetParent(handleArea.transform, false);
        RectTransform hRt = handle.AddComponent<RectTransform>();
        hRt.sizeDelta = new Vector2(18f, 26f);
        Image hImg = handle.AddComponent<Image>();
        hImg.color = Color.white;
        slider.handleRect = hRt;
        slider.targetGraphic = hImg;

        if (onChanged != null)
            UnityEventTools.AddPersistentListener(slider.onValueChanged, onChanged);
        return slider;
    }

    private static void SetArrayProp<T>(SerializedObject so, string name, T[] items) where T : Object
    {
        SerializedProperty prop = so.FindProperty(name);
        prop.arraySize = items.Length;
        for (int i = 0; i < items.Length; i++)
            prop.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
    }
}
