using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Cargo Seas > Build Greybox Ship. Builds a full-size placeholder cargo ship from cubes under the Boat,
/// following the same rules as the artist doc, so the real model can replace it later without code changes:
///   - pivot at the waterline, centre of the hull; bow toward +Z
///   - markers named helm, spawn_1..4, slot_1..N (slot = centre of a 20 ft container)
///   - a DeckTrigger covering everything players stand on
/// Everything goes under a child called "Greybox". Running it again rebuilds that child. Undo works.
/// </summary>
public class GreyboxShipBuilder : ScriptableWizard
{
    [Header("Target")]
    public Boat boat;

    [Header("Hull (metres)")]
    public float length = 106f;
    public float beam = 21f;
    [Tooltip("Height of the main deck above the waterline.")]
    public float freeboard = 8f;
    [Tooltip("Depth of the hull below the waterline.")]
    public float draft = 6f;

    [Header("Superstructure (at the stern)")]
    public float superLength = 14f;
    public float superWidth = 13f;
    public float superHeight = 12f;
    [Tooltip("Raised deck in front of the superstructure where the helm stands.")]
    public float helmDeckHeight = 3f;
    public float helmDeckDepth = 6f;
    [Tooltip("Ramp up to the helm deck. Keep under 45 (CharacterController slope limit).")]
    [Range(5f, 40f)] public float rampAngle = 20f;
    public float rampWidth = 3f;

    [Header("Cargo")]
    [Tooltip("Container slots across the ship.")]
    public int containerRows = 3;
    [Tooltip("Container slots along the ship.")]
    public int containerBays = 4;

    [Header("Gangway (starboard side, shown only in port)")]
    public bool gangway = true;
    [Tooltip("Height of the dock top above the waterline, where the gangway lands.")]
    public float dockHeight = 2f;
    [Tooltip("Where along the ship the gangway is (0 = middle, + toward the bow).")]
    public float gangwayZ = 0f;
    public float gangwayWidth = 3f;
    [Tooltip("Keep under 45 (CharacterController slope limit).")]
    [Range(10f, 40f)] public float gangwayAngle = 30f;

    [Header("Other")]
    public float railHeight = 1.1f;
    [Tooltip("Remove trigger colliders on the Boat root (the old deck trigger). The Boat would use one of those instead of Greybox/DeckTrigger.")]
    public bool removeOldDeckTrigger = true;
    [Tooltip("Also set Boat's collision/wave/turning numbers for this size.")]
    public bool retuneBoat = true;

    // 20 ft container, from the artist doc
    private const float ContainerL = 6.06f, ContainerW = 2.44f, ContainerH = 2.59f;

    /// <summary>
    /// Opens the Greybox Ship Builder wizard in the Unity Editor.
    /// </summary>
    [MenuItem("Cargo Seas/Build Greybox Ship")]
    private static void Open()
    {
        var wizard = DisplayWizard<GreyboxShipBuilder>("Build Greybox Ship", "Build");
        wizard.boat = Selection.activeGameObject != null
            ? Selection.activeGameObject.GetComponentInParent<Boat>()
            : null;
        if (wizard.boat == null) wizard.boat = FindObjectOfType<Boat>();
    }

    /// <summary>
    /// Updates the wizard's error string and validity based on whether a Boat is selected.
    /// </summary>
    private void OnWizardUpdate()
    {
        errorString = boat == null ? "Pick the Boat (open the Core scene first)." : "";
        isValid = boat != null;
        helpString = "Builds under Boat > Greybox. Running it again replaces that child.";
    }

    /// <summary>
    /// Builds the greybox ship under the specified Boat. 
    /// It creates a hierarchy of GameObjects representing the hull, superstructure, rails, container slots, and other features of the ship. 
    /// It also sets up materials, markers, and a DeckTrigger for player interaction. 
    /// If retuneBoat is true, it adjusts the Boat's parameters to match the greybox ship size.
    /// </summary>
    private void OnWizardCreate()
    {
        Transform root = boat.transform;

        Transform old = root.Find("Greybox");
        if (old != null) Undo.DestroyObjectImmediate(old.gameObject);

        var ship = new GameObject("Greybox");
        ship.layer = root.gameObject.layer;
        ship.transform.SetParent(root, false);
        ship.transform.SetSiblingIndex(0); // so its DeckTrigger is found before triggers on other children

        Material hullMat = GetMaterial("Greybox_Hull", new Color(0.32f, 0.34f, 0.38f));
        Material deckMat = GetMaterial("Greybox_Deck", new Color(0.62f, 0.62f, 0.6f));
        Material superMat = GetMaterial("Greybox_Superstructure", new Color(0.85f, 0.85f, 0.82f));
        Material railMat = GetMaterial("Greybox_Rail", new Color(0.9f, 0.55f, 0.1f));
        Material slotMat = GetMaterial("Greybox_Slot", new Color(0.95f, 0.85f, 0.2f));

        float halfL = length * 0.5f;
        float halfB = beam * 0.5f;
        float hullH = freeboard + draft;
        float hullY = (freeboard - draft) * 0.5f;
        float bowStart = halfL - halfB; // where the pointed bow begins

        // Hull: a long box plus a square turned 45 degrees for a pointed bow. Its top is the main deck.
        Transform hull = Group("Hull", ship.transform);
        Box("Hull_Main", hull, new Vector3(0f, hullY, (bowStart - halfL) * 0.5f),
            new Vector3(beam, hullH, bowStart + halfL), hullMat);
        float bowSide = beam / Mathf.Sqrt(2f);
        Box("Hull_Bow", hull, new Vector3(0f, hullY, bowStart),
            new Vector3(bowSide, hullH, bowSide), hullMat, Quaternion.Euler(0f, 45f, 0f));
        // Thin lighter layer on top so the walkable deck reads clearly
        Box("Deck_Main", hull, new Vector3(0f, freeboard + 0.01f, (bowStart - halfL) * 0.5f),
            new Vector3(beam - 0.02f, 0.02f, bowStart + halfL), deckMat, collider: false);

        // Railings (keep people aboard in normal sailing)
        Transform rails = Group("Rails", ship.transform);
        float railY = freeboard + railHeight * 0.5f;
        if (gangway)
        {
            // Starboard rail in two pieces, with a gap where the gangway meets the deck
            float gapBack = gangwayZ - gangwayWidth * 0.5f - 0.5f;
            float gapFront = gangwayZ + gangwayWidth * 0.5f + 0.5f;
            Box("Rail_Starboard_Aft", rails, new Vector3(halfB - 0.1f, railY, (-halfL + gapBack) * 0.5f),
                new Vector3(0.2f, railHeight, gapBack + halfL), railMat);
            Box("Rail_Starboard_Fore", rails, new Vector3(halfB - 0.1f, railY, (gapFront + bowStart) * 0.5f),
                new Vector3(0.2f, railHeight, bowStart - gapFront), railMat);
        }
        else
        {
            Box("Rail_Starboard", rails, new Vector3(halfB - 0.1f, railY, (bowStart - halfL) * 0.5f),
                new Vector3(0.2f, railHeight, bowStart + halfL), railMat);
        }
        Box("Rail_Port", rails, new Vector3(-halfB + 0.1f, railY, (bowStart - halfL) * 0.5f),
            new Vector3(0.2f, railHeight, bowStart + halfL), railMat);
        Box("Rail_Stern", rails, new Vector3(0f, railY, -halfL + 0.1f),
            new Vector3(beam, railHeight, 0.2f), railMat);
        Box("Rail_Bow_Starboard", rails, new Vector3(halfB * 0.5f, railY, bowStart + halfB * 0.5f),
            new Vector3(0.2f, railHeight, bowSide), railMat, Quaternion.Euler(0f, -45f, 0f));
        Box("Rail_Bow_Port", rails, new Vector3(-halfB * 0.5f, railY, bowStart + halfB * 0.5f),
            new Vector3(0.2f, railHeight, bowSide), railMat, Quaternion.Euler(0f, 45f, 0f));

        // Superstructure at the stern, helm deck in front of it, ramp up to the helm deck
        Transform super_ = Group("Superstructure", ship.transform);
        float superBack = -halfL + 2f; // 2 m walkway behind it
        float superFront = superBack + superLength;
        Box("Superstructure", super_, new Vector3(0f, freeboard + superHeight * 0.5f, (superBack + superFront) * 0.5f),
            new Vector3(superWidth, superHeight, superLength), superMat);

        float helmFront = superFront + helmDeckDepth;
        Box("HelmDeck", super_, new Vector3(0f, freeboard + helmDeckHeight * 0.5f, (superFront + helmFront) * 0.5f),
            new Vector3(superWidth, helmDeckHeight, helmDeckDepth), deckMat);

        float rad = rampAngle * Mathf.Deg2Rad;
        float rampLen = helmDeckHeight / Mathf.Sin(rad);
        float rampRun = helmDeckHeight / Mathf.Tan(rad);
        // Low end on the main deck toward the bow, high end at the helm deck's front edge.
        Box("Ramp", super_, new Vector3(0f, freeboard + helmDeckHeight * 0.5f - 0.15f, helmFront + rampRun * 0.5f),
            new Vector3(rampWidth, 0.3f, rampLen), deckMat, Quaternion.Euler(rampAngle, 0f, 0f));

        // Helm console + the helm marker just behind it (where the driver stands, facing the bow)
        float helmTop = freeboard + helmDeckHeight;
        GameObject console = Box("HelmConsole", super_, new Vector3(0f, helmTop + 0.6f, helmFront - 1f),
            new Vector3(1.2f, 1.2f, 0.6f), railMat);
        Transform helmMarker = Marker("helm", ship.transform, new Vector3(0f, helmTop, helmFront - 2f));

        // The console is the helm: interact with it to steer. Rebuilding recreates it, so it's wired here.
        BoatHelm helm = console.AddComponent<BoatHelm>();
        SetRef(helm, "boat", boat);
        SetRef(helm, "seatPoint", helmMarker);

        // Player spawns on the main deck, just in front of the ramp
        float spawnZ = helmFront + rampRun + 3f;
        var spawns = new Transform[4];
        for (int i = 0; i < 4; i++)
        {
            float x = (i - 1.5f) * 2.5f;
            spawns[i] = Marker($"spawn_{i + 1}", ship.transform, new Vector3(x, freeboard + 1f, spawnZ));
        }

        // Gangway: from the deck edge down to the dock, sticking out of the starboard side
        if (gangway)
        {
            float rise = freeboard - dockHeight;
            float gRad = gangwayAngle * Mathf.Deg2Rad;
            float gLen = rise / Mathf.Sin(gRad);
            float gRun = rise / Mathf.Tan(gRad);
            Transform gangwayRoot = Group("Gangway", ship.transform);
            Transform ramp = Group("Ramp", gangwayRoot);
            // Long axis along +X (outward); tilted so the outer end is low.
            Quaternion tilt = Quaternion.Euler(0f, 0f, -gangwayAngle);
            float midY = (freeboard + dockHeight) * 0.5f;
            Box("Walkway", ramp, new Vector3(halfB + gRun * 0.5f, midY - 0.15f, gangwayZ),
                new Vector3(gLen, 0.3f, gangwayWidth), deckMat, tilt);
            Box("Handrail_Aft", ramp, new Vector3(halfB + gRun * 0.5f, midY + 0.55f, gangwayZ - gangwayWidth * 0.5f),
                new Vector3(gLen, 0.1f, 0.1f), railMat, tilt);
            Box("Handrail_Fore", ramp, new Vector3(halfB + gRun * 0.5f, midY + 0.55f, gangwayZ + gangwayWidth * 0.5f),
                new Vector3(gLen, 0.1f, 0.1f), railMat, tilt);
            Gangway g = gangwayRoot.gameObject.AddComponent<Gangway>();
            SetRef(g, "ramp", ramp.gameObject);
        }

        // Container slots: marker at the centre of where a container sits, plus a painted outline
        Transform slots = Group("ContainerSlots", ship.transform);
        float rowPitch = ContainerW + 0.6f;
        float bayPitch = ContainerL + 1.5f;
        float firstBayZ = spawnZ + 6f;
        int n = 0;
        for (int bay = 0; bay < containerBays; bay++)
        {
            for (int row = 0; row < containerRows; row++)
            {
                n++;
                float x = (row - (containerRows - 1) * 0.5f) * rowPitch;
                float z = firstBayZ + bay * bayPitch;
                Transform slot = Marker($"slot_{n}", slots, new Vector3(x, freeboard + ContainerH * 0.5f, z));
                Box("Outline", slot, new Vector3(0f, -ContainerH * 0.5f + 0.02f, 0f),
                    new Vector3(ContainerW, 0.02f, ContainerL), slotMat, collider: false);
            }
        }
        float lastSlotFront = firstBayZ + (containerBays - 1) * bayPitch + ContainerL * 0.5f;
        if (lastSlotFront > bowStart)
            Debug.LogWarning($"Greybox: container slots reach z={lastSlotFront:0.0}, into the pointed bow (starts at z={bowStart:0.0}). Use fewer bays.");

        // Deck trigger: everything a player can stand on, so the Boat carries them
        var trigger = new GameObject("DeckTrigger");
        trigger.layer = ship.layer;
        trigger.transform.SetParent(ship.transform, false);
        var box = trigger.AddComponent<BoxCollider>();
        box.isTrigger = true;
        float trigBottom = freeboard - 1f;
        float trigTop = freeboard + superHeight + 4f;
        box.center = new Vector3(0f, (trigBottom + trigTop) * 0.5f, 0f);
        box.size = new Vector3(beam + 1f, trigTop - trigBottom, length + 1f);

        Undo.RegisterCreatedObjectUndo(ship, "Build Greybox Ship");

        if (removeOldDeckTrigger) RemoveRootTriggers();
        if (retuneBoat) RetuneBoat();
        WireSceneReferences(helm, spawns);
        WarnAboutSetup(box, helm);

        EditorSceneManager.MarkSceneDirty(boat.gameObject.scene);
        Selection.activeGameObject = ship;
        Debug.Log($"Greybox ship built: {length} x {beam} m, deck {freeboard} m above the waterline, {n} container slots.", ship);
    }

    /// <summary>
    /// Retunes the Boat's parameters for the greybox ship size. 
    /// This adjusts the bow length, probe height, sample length, sample half-width, turn rate, idle turn rate, 
    /// and acceleration to values appropriate for the dimensions of the greybox ship. 
    /// It uses SerializedObject to modify the Boat's serialized fields and records the changes for undo functionality.
    /// </summary>
    private void RetuneBoat()
    {
        var so = new SerializedObject(boat);
        Undo.RecordObject(boat, "Retune Boat for greybox ship");
        Set(so, "bowLength", length * 0.5f + 1f); // probe from pivot to just past the bow tip
        Set(so, "probeHeight", 2f); // just above the waterline: hits docks and island shores
        Set(so, "sampleLength", length * 0.42f);
        Set(so, "sampleHalfWidth", beam * 0.43f);
        Set(so, "turnRate", 4f);
        Set(so, "idleTurnRate", 1f);
        Set(so, "acceleration", 0.6f);
        so.ApplyModifiedProperties();
    }

    /// <summary>
    /// Sets a float field on the SerializedObject if it exists, otherwise logs a warning. 
    /// This is used to retune the Boat's parameters for the greybox ship.
    /// </summary>
    /// <param name="so"> The SerializedObject representing the Boat. </param>
    /// <param name="field"> The name of the float field to set. </param>
    /// <param name="value"> The value to assign to the field. </param>
    private static void Set(SerializedObject so, string field, float value)
    {
        SerializedProperty p = so.FindProperty(field);
        if (p != null) p.floatValue = value;
        else Debug.LogWarning($"Greybox: Boat has no field '{field}' to retune.");
    }

    /// <summary>
    /// Warns the user if there are other trigger colliders on the Boat that could interfere with the DeckTrigger created by this script.
    /// </summary>
    /// <param name="ours"> The BoxCollider that was just created for the DeckTrigger. </param>
    /// <summary>
    /// Removes trigger colliders on the Boat root itself (the old deck trigger). Undo brings them back.
    /// </summary>
    private void RemoveRootTriggers()
    {
        foreach (Collider c in boat.GetComponents<Collider>())
        {
            if (!c.isTrigger) continue;
            Debug.Log($"Greybox: removed the old deck trigger ({c.GetType().Name}) from the Boat root.", boat);
            Undo.DestroyObjectImmediate(c);
        }
    }

    /// <summary>
    /// Points the VoyageDirector and RunReset at the new helm and deck spawns, so a rebuild never leaves them broken.
    /// </summary>
    private static void WireSceneReferences(BoatHelm helm, Transform[] spawns)
    {
        VoyageDirector director = FindObjectOfType<VoyageDirector>(true);
        if (director != null)
        {
            SetRef(director, "helm", helm);
            SetRefArray(director, "deckSpawns", spawns);
        }
        RunReset reset = FindObjectOfType<RunReset>(true);
        if (reset != null)
        {
            SetRef(reset, "helm", helm);
            SetRef(reset, "deckRespawn", spawns[0]);
        }
    }

    /// <summary>
    /// Sets an object reference field on the target object using SerializedObject.
    /// </summary>
    /// <param name="target"> The target object whose field is to be set. </param>
    /// <param name="field"> The name of the field to set. </param>
    /// <param name="value"> The object reference value to assign to the field. </param>
    private static void SetRef(Object target, string field, Object value)
    {
        var so = new SerializedObject(target);
        SerializedProperty p = so.FindProperty(field);
        if (p == null) { Debug.LogWarning($"Greybox: {target.GetType().Name} has no field '{field}'."); return; }
        p.objectReferenceValue = value;
        so.ApplyModifiedProperties();
    }

    /// <summary>
    /// Sets an array of object references on the target object using SerializedObject.
    /// </summary>
    /// <param name="target"> The target object whose array field is to be set. </param>
    /// <param name="field"> The name of the array field to set. </param>
    /// <param name="values"> The array of object references to assign to the field. </param>
    private static void SetRefArray(Object target, string field, Object[] values)
    {
        var so = new SerializedObject(target);
        SerializedProperty p = so.FindProperty(field);
        if (p == null || !p.isArray) { Debug.LogWarning($"Greybox: {target.GetType().Name} has no array '{field}'."); return; }
        p.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        so.ApplyModifiedProperties();
    }

    /// <summary>
    /// Warns the user if there are other BoatHelm components or trigger colliders on the Boat that could interfere with the newly created helm and DeckTrigger.
    /// </summary>
    /// <param name="ours"> The BoxCollider that was just created for the DeckTrigger. </param>
    /// <param name="ourHelm"> The BoatHelm component that was just created for the helm console. </param>
    private void WarnAboutSetup(BoxCollider ours, BoatHelm ourHelm)
    {
        // A second helm (e.g. the old placeholder) would also take players and send input.
        foreach (BoatHelm h in boat.GetComponentsInChildren<BoatHelm>(true))
            if (h != ourHelm)
                Debug.LogWarning($"Greybox: there's another BoatHelm on '{h.name}'. Delete the old helm object.", h);

        // Boat uses the FIRST trigger it finds (root first, then children), so an old deck trigger would win.
        var others = new List<string>();
        foreach (Collider c in boat.GetComponentsInChildren<Collider>(true))
            if (c.isTrigger && c != ours) others.Add(c.name);
        if (others.Count > 0)
            Debug.LogWarning("Greybox: the Boat has other trigger colliders (" + string.Join(", ", others) +
                             "). Remove or disable the old deck trigger, or the Boat will use it instead of Greybox/DeckTrigger.", boat);

        if (Mathf.Abs(boat.transform.position.y) > 0.5f)
            Debug.LogWarning($"Greybox: the Boat is at Y={boat.transform.position.y:0.##}. The greybox pivot is the waterline, so set the Boat's Y to 0.", boat);
    }

    /// <summary>
    /// Gets or creates a material with the specified name and color.
    /// </summary>
    /// <param name="name"> The name of the material. </param>
    /// <param name="color"> The color of the material. </param>
    /// <returns> The retrieved or newly created Material. </returns>
    private static Material GetMaterial(string name, Color color)
    {
        const string folder = "Assets/Greybox";
        if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets", "Greybox");
        string path = $"{folder}/{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null) return mat;
        mat = new Material(Shader.Find("Standard")) { color = color };
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }

    /// <summary>
    /// Creates a new empty GameObject with the specified name and sets its parent to the provided Transform.
    /// </summary>
    /// <param name="name"> The name of the new GameObject. </param>
    /// <param name="parent"> The parent Transform under which the new GameObject will be created. </param>
    /// <returns> The Transform of the newly created GameObject. </returns>
    private static Transform Group(string name, Transform parent)
    {
        var go = new GameObject(name);
        go.layer = parent.gameObject.layer;
        go.transform.SetParent(parent, false);
        return go.transform;
    }

    /// <summary>
    /// Creates a marker GameObject with the given name and local position under the parent. 
    /// The marker is a simple empty GameObject used to indicate positions of interest (like spawn points or container slots) on the ship.
    /// </summary>
    /// <param name="name"> The name of the marker GameObject. </param>
    /// <param name="parent"> The parent transform under which the marker will be created. </param>
    /// <param name="localPos"> The local position of the marker relative to the parent. </param>
    /// <returns> The Transform of the created marker GameObject. </returns>
    private static Transform Marker(string name, Transform parent, Vector3 localPos)
    {
        Transform t = Group(name, parent);
        t.localPosition = localPos;
        return t; // faces +Z (the bow), like the ship
    }

    /// <summary>
    /// Creates a cube with the given size, material and local position/rotation under the parent. 
    /// The cube's scale is set to the size, so the Boat root can stay at 1.
    /// </summary>
    /// <param name="name"> The name of the cube GameObject. </param>
    /// <param name="parent"> The parent transform under which the cube will be created. </param>
    /// <param name="center"> The local position of the cube's center relative to the parent. </param>
    /// <param name="size"> The size of the cube in local space. This will be used to set the cube's scale. </param>
    /// <param name="mat"> The material to apply to the cube's renderer. </param>
    /// <param name="rotation"> Optional local rotation of the cube. If not provided, the cube will have no rotation (Quaternion.identity). </param>
    /// <param name="collider"> If true, the cube will have a collider; if false, the collider will be removed. </param>
    /// <returns> The created cube GameObject. </returns>
    private static GameObject Box(string name, Transform parent, Vector3 center, Vector3 size, Material mat,
        Quaternion? rotation = null, bool collider = true)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.layer = parent.gameObject.layer;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = center;
        go.transform.localRotation = rotation ?? Quaternion.identity;
        go.transform.localScale = size; // scale on these children is fine; the Boat root itself stays at 1
        go.GetComponent<Renderer>().sharedMaterial = mat;
        if (!collider) DestroyImmediate(go.GetComponent<Collider>());
        return go;
    }
}