using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Editor tools for the cargo greybox:
///   Cargo Seas > Create Container Prefab     the networked 20 ft container (registered with Netcode, set on the CargoManager)
///   Cargo Seas > Build Greybox Dock Crane    a crane where the selected object is (put it on a dock, in an island scene)
///   Cargo Seas > Create Cargo Yard           where a contract's containers appear (in an island scene)
/// </summary>
public static class CargoBuilder
{
    private const string PrefabPath = "Assets/Prefabs/CargoContainer.prefab";
    private const float L = 6.06f, W = 2.44f, H = 2.59f;

    [MenuItem("Cargo Seas/Create Container Prefab")]
    private static void CreateContainerPrefab()
    {
        var root = new GameObject("CargoContainer");
        root.AddComponent<NetworkObject>();
        var container = root.AddComponent<CargoContainer>(); // adds Rigidbody + BoxCollider

        var box = root.GetComponent<BoxCollider>();
        box.size = new Vector3(W, H, L);
        var rb = root.GetComponent<Rigidbody>();
        rb.mass = 2000f;
        rb.isKinematic = true;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

        GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cube);
        body.name = "Body";
        Object.DestroyImmediate(body.GetComponent<Collider>());
        body.transform.SetParent(root.transform, false);
        body.transform.localScale = new Vector3(W, H, L);
        body.GetComponent<Renderer>().sharedMaterial = GetMaterial("Greybox_Container", new Color(0.85f, 0.35f, 0.12f));

        // Doors end, so you can tell which way it faces
        GameObject doors = GameObject.CreatePrimitive(PrimitiveType.Cube);
        doors.name = "Doors";
        Object.DestroyImmediate(doors.GetComponent<Collider>());
        doors.transform.SetParent(root.transform, false);
        doors.transform.localPosition = new Vector3(0f, 0f, -L * 0.5f - 0.01f);
        doors.transform.localScale = new Vector3(W * 0.9f, H * 0.9f, 0.02f);
        doors.GetComponent<Renderer>().sharedMaterial = GetMaterial("Greybox_ContainerDoors", new Color(0.3f, 0.3f, 0.32f));

        var so = new SerializedObject(container);
        so.FindProperty("body").objectReferenceValue = body.GetComponent<Renderer>();
        so.ApplyModifiedPropertiesWithoutUndo();

        if (!AssetDatabase.IsValidFolder("Assets/Prefabs")) AssetDatabase.CreateFolder("Assets", "Prefabs");
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);

        RegisterNetworkPrefab(prefab);

        CargoManager manager = Object.FindObjectOfType<CargoManager>(true);
        if (manager != null)
        {
            var mso = new SerializedObject(manager);
            mso.FindProperty("containerPrefab").objectReferenceValue = prefab.GetComponent<CargoContainer>();
            mso.ApplyModifiedProperties();
            EditorSceneManager.MarkSceneDirty(manager.gameObject.scene);
            Debug.Log("Container prefab set on the CargoManager.", manager);
        }
        else
        {
            Debug.LogWarning("No CargoManager in the open scenes. Add one to the RunManager object in Core, then set its Container Prefab.");
        }

        Selection.activeObject = prefab;
        Debug.Log($"Created {PrefabPath}.", prefab);
    }

    private static void RegisterNetworkPrefab(GameObject prefab)
    {
        string[] guids = AssetDatabase.FindAssets("t:NetworkPrefabsList");
        if (guids.Length == 0)
        {
            Debug.LogWarning("No NetworkPrefabsList asset found. Add the container prefab to the NetworkManager's prefab list by hand.");
            return;
        }
        foreach (string guid in guids)
        {
            var list = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(AssetDatabase.GUIDToAssetPath(guid));
            if (list == null) continue;
            bool already = false;
            foreach (NetworkPrefab p in list.PrefabList) if (p.Prefab == prefab) already = true;
            if (already) continue;
            list.Add(new NetworkPrefab { Prefab = prefab });
            EditorUtility.SetDirty(list);
            Debug.Log($"Registered the container in {list.name}.", list);
        }
        AssetDatabase.SaveAssets();
    }

    /// <summary> Builds the crane (called by DockCraneWizard: Cargo Seas > Build Greybox Dock Crane). </summary>
    internal static void BuildCrane(float towerHeight, float minReach, float maxReach)
    {
        Material steel = GetMaterial("Greybox_CraneSteel", new Color(0.95f, 0.75f, 0.1f));
        Material dark = GetMaterial("Greybox_CraneDark", new Color(0.2f, 0.2f, 0.22f));

        var root = new GameObject("DockCrane");
        PlaceAtSelection(root);
        root.AddComponent<NetworkObject>();
        var crane = root.AddComponent<DockCrane>();

        // Fixed parts (with colliders)
        Box("Base", root.transform, new Vector3(0f, 0.5f, 0f), new Vector3(4f, 1f, 4f), dark, true);
        Box("Tower", root.transform, new Vector3(0f, towerHeight * 0.5f, 0f), new Vector3(1.5f, towerHeight, 1.5f), steel, true);

        // Console + where the operator stands
        GameObject console = Box("Console", root.transform, new Vector3(2.6f, 1.6f, 0f), new Vector3(0.6f, 1.2f, 1f), dark, true);
        console.AddComponent<CraneConsole>();
        Transform op = new GameObject("OperatorPoint").transform;
        op.SetParent(root.transform, false);
        op.localPosition = new Vector3(3.6f, 1f, 0f);
        op.localRotation = Quaternion.Euler(0f, -90f, 0f); // facing the console and tower

        // Swinging parts (no colliders: they'd shove players and cargo around)
        Transform pivot = new GameObject("SlewPivot").transform;
        pivot.SetParent(root.transform, false);
        pivot.localPosition = new Vector3(0f, towerHeight, 0f);

        float back = 7f, front = maxReach + 2f;
        Box("Boom", pivot, new Vector3(0f, 0.6f, (front - back) * 0.5f), new Vector3(1.2f, 1.2f, front + back), steel, false);
        Box("Counterweight", pivot, new Vector3(0f, -0.4f, -back + 1.5f), new Vector3(3f, 2f, 2.5f), dark, false);

        Transform trolley = Box("Trolley", pivot, new Vector3(0f, -0.3f, 12f), new Vector3(1.8f, 0.6f, 1.8f), dark, false).transform;

        Transform hook = new GameObject("Hook").transform;
        hook.SetParent(pivot, false);
        hook.localPosition = new Vector3(0f, -12f, 12f);
        Box("Block", hook, new Vector3(0f, 0.3f, 0f), new Vector3(1f, 0.6f, 1f), dark, false);
        // Spreader the size of a container's roof, so the operator can line it up with a slot
        Box("Spreader", hook, new Vector3(0f, -0.1f, 0f), new Vector3(W, 0.2f, L), steel, false);

        Transform cable = Box("Cable", root.transform, Vector3.up * towerHeight * 0.5f, new Vector3(0.08f, 1f, 0.08f), dark, false).transform;

        var so = new SerializedObject(crane);
        so.FindProperty("slewPivot").objectReferenceValue = pivot;
        so.FindProperty("trolley").objectReferenceValue = trolley;
        so.FindProperty("hook").objectReferenceValue = hook;
        so.FindProperty("cable").objectReferenceValue = cable;
        so.FindProperty("operatorPoint").objectReferenceValue = op;
        so.FindProperty("minReach").floatValue = minReach;
        so.FindProperty("maxReach").floatValue = maxReach;
        so.FindProperty("maxHookHeight").floatValue = towerHeight - 3f;
        so.ApplyModifiedPropertiesWithoutUndo();

        if (root.scene.name == "Core")
            Debug.LogWarning("The crane went into Core. It belongs in an island scene: select an object in Island_Start (or make it the active scene) and build again.", root);

        Undo.RegisterCreatedObjectUndo(root, "Build Greybox Dock Crane");
        EditorSceneManager.MarkSceneDirty(root.scene);
        Selection.activeGameObject = root;
        Debug.Log($"Dock crane built in {root.scene.name}. The green circles (select it) show its reach.", root);
    }

    [MenuItem("Cargo Seas/Create Cargo Yard")]
    private static void CreateCargoYard()
    {
        var go = new GameObject("CargoYard");
        PlaceAtSelection(go);
        var yard = go.AddComponent<CargoYard>();

        // Default the id to this island's dock, if there is one in the same scene.
        foreach (DockZone dock in Object.FindObjectsOfType<DockZone>(true))
        {
            if (dock.gameObject.scene != go.scene) continue;
            var so = new SerializedObject(yard);
            so.FindProperty("id").stringValue = dock.Id;
            so.ApplyModifiedPropertiesWithoutUndo();
            break;
        }

        Undo.RegisterCreatedObjectUndo(go, "Create Cargo Yard");
        EditorSceneManager.MarkSceneDirty(go.scene);
        Selection.activeGameObject = go;
        Debug.Log($"Cargo yard '{yard.Id}' created in {go.scene.name}. Move it to open ground the crane can reach.", go);
    }

    /// <summary> Puts a new object where the selected object is, in its scene; otherwise at the scene view's centre. </summary>
    private static void PlaceAtSelection(GameObject go)
    {
        Transform sel = Selection.activeTransform;
        if (sel != null)
        {
            SceneManager.MoveGameObjectToScene(go, sel.gameObject.scene);
            go.transform.SetPositionAndRotation(sel.position, Quaternion.Euler(0f, sel.eulerAngles.y, 0f));
        }
        else if (SceneView.lastActiveSceneView != null)
        {
            go.transform.position = SceneView.lastActiveSceneView.pivot;
        }
    }

    private static GameObject Box(string name, Transform parent, Vector3 pos, Vector3 size, Material mat, bool collider)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = size;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
        return go;
    }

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
}
