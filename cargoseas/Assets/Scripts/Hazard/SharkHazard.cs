using UnityEngine;
using Unity.Netcode;
using Unity.Netcode.Components;

/// <summary>
/// Circles the boat, then charges in and bites the hull. Bites deal damage when they finish,
/// unless a player hits the shark first (stand at the rail and press E on it).
///
/// Networking: the host runs the shark's AI and its NetworkTransform moves it on everyone's screen.
/// The mode (circling/charging/biting/fleeing) and side are synced so every player gets the prompt
/// and the warning. Hitting it sends a request to the host.
/// </summary>
public class SharkHazard : Hazard, IInteractable
{
    private enum Mode : byte { Hidden, Circling, Charging, Biting, Fleeing }

    [Tooltip("The visible model + collider. Defaults to the first child.")]
    [SerializeField] private GameObject visual;

    [Header("Circling")]
    [SerializeField] private float circleRadius = 14f;
    [SerializeField] private float circleSpeed = 6f;
    [SerializeField] private Vector2 circleTimeRange = new Vector2(5f, 9f);
    [SerializeField] private float swimHeight = 0.3f;

    [Header("Attack")]
    [SerializeField] private float chargeSpeed = 12f;
    [SerializeField] private float biteDuration = 3f;   // time the player has to react
    [SerializeField] private float biteDamage = 20f;
    [SerializeField] private float sideOffset = 3.4f;   // distance from the boat's centre line while biting
    [SerializeField] private float biteHeight = 1.2f;   // raised so the player can reach it from the deck

    [Header("Fleeing")]
    [SerializeField] private float fleeTime = 4f;

    [Header("Fit to the ship")]
    [Tooltip("Size the circle and bite position from the ship's deck trigger, so it works for any ship. " +
         "Off = use Circle Radius and Side Offset as typed.")]
    [SerializeField] private bool fitToShip = true;
    [Tooltip("While biting: how far out from the hull's side.")]
    [SerializeField] private float hullClearance = 2.5f;
    [Tooltip("While circling: how far beyond the bow/stern.")]
    [SerializeField] private float circleClearance = 15f;

    [Header("Driving it off from the deck")]
    [Tooltip("From the railing, look at the shark and press this to throw something at it.")]
    [SerializeField] private KeyCode throwKey = KeyCode.E;
    [SerializeField] private float throwRange = 30f;
    [Tooltip("How far off-centre (degrees) you can aim and still hit. The shark is small and far below.")]
    [SerializeField] private float aimAssist = 6f;
    [Tooltip("How close to the ship's side (metres) a player must stand to throw.")]
    [SerializeField] private float railReach = 3f;

    public override string DisplayName => "Shark";

    // Synced so clients know when to show the prompt and the warning.
    private readonly NetworkVariable<Mode> netMode = new NetworkVariable<Mode>(Mode.Hidden);
    private readonly NetworkVariable<sbyte> netSide = new NetworkVariable<sbyte>(1);

    private Boat boat;
    private BoatHealth health;
    private NetworkTransform netTransform;
    private Mode mode; // host's working copy
    private float timer; // host only
    private float angle; // host only: degrees around the boat
    private float biteShownUntil; // local: countdown for the warning text
    private float usedSideOffset, usedCircleRadius, usedHalfBeam; // after fitting to the ship
    private bool aiming; // local: this machine's player can throw at it right now
    private float thrownAt = -10f; // local: when we last threw

    private void Awake()
    {
        netTransform = GetComponent<NetworkTransform>();
        if (visual == null && transform.childCount > 0) visual = transform.GetChild(0).gameObject;
    }

    public override void OnNetworkSpawn() => netMode.OnValueChanged += HandleModeChanged;
    public override void OnNetworkDespawn() => netMode.OnValueChanged -= HandleModeChanged;

    /// <summary>
    /// Called on clients when the host changes the mode. Used to show the warning text for a few seconds.
    /// </summary>
    /// <param name="previous"> The previous mode. </param>
    /// <param name="current"> The new mode. </param>
    private void HandleModeChanged(Mode previous, Mode current)
    {
        if (current == Mode.Biting) biteShownUntil = Time.time + biteDuration;
    }

    public override void Begin(Boat b)
    {
        boat = b;
        health = b.GetComponent<BoatHealth>();
        SetVisible(true);
        FitToShip();

        if (!IsServer) return;
        angle = Random.value * 360f;
        Vector3 start = CirclePos();
        if (netTransform != null && IsSpawned) netTransform.Teleport(start, transform.rotation, transform.localScale);
        else transform.position = start;
        EnterCircling();
    }

    public override void End()
    {
        SetVisible(false);
        if (IsServer && IsSpawned) SetMode(Mode.Hidden);
        mode = Mode.Hidden;
    }

    /// <summary>
    /// Called on the host to adjust the circle radius and bite position based on the boat's deck bounds.
    /// </summary>
    private void FitToShip()
    {
        usedSideOffset = sideOffset;
        usedCircleRadius = circleRadius;
        if (boat == null) return;

        Bounds deck = boat.LocalDeckBounds;
        float halfBeam = Mathf.Max(Mathf.Abs(deck.min.x), Mathf.Abs(deck.max.x));
        usedHalfBeam = halfBeam;
        if (!fitToShip) return;
        float halfLength = Mathf.Max(Mathf.Abs(deck.min.z), Mathf.Abs(deck.max.z));
        usedSideOffset = Mathf.Max(sideOffset, halfBeam + hullClearance);
        usedCircleRadius = Mathf.Max(circleRadius, halfLength + circleClearance);
    }


    private void SetVisible(bool on)
    {
        if (visual != null) visual.SetActive(on);
    }

    private void SetMode(Mode m)
    {
        mode = m;
        netMode.Value = m;
    }

    private void Update()
    {
        if (!IsServer || boat == null || mode == Mode.Hidden) return;
        float dt = Time.deltaTime;
        float boatSpeed = Mathf.Abs(boat.Speed);

        switch (mode)
        {
            case Mode.Circling:
                angle += circleSpeed / usedCircleRadius * Mathf.Rad2Deg * dt;
                MoveTowards(CirclePos(), circleSpeed + boatSpeed + 5f, dt);
                timer -= dt;
                if (timer <= 0f)
                {
                    float localX = boat.transform.InverseTransformPoint(transform.position).x;
                    netSide.Value = (sbyte)(localX >= 0f ? 1 : -1);
                    SetMode(Mode.Charging);
                }
                break;

            case Mode.Charging:
                MoveTowards(BitePos(), chargeSpeed + boatSpeed, dt);
                if (Vector3.Distance(transform.position, BitePos()) < 0.3f)
                {
                    SetMode(Mode.Biting);
                    timer = biteDuration;
                }
                break;

            case Mode.Biting:
                transform.position = BitePos();
                Face(boat.transform.position - transform.position);
                timer -= dt;
                if (timer <= 0f)
                {
                    EnterCircling(); // set mode first: Damage may end the run and switch us off
                    health?.Damage(biteDamage);
                }
                break;

            case Mode.Fleeing:
                Vector3 away = transform.position - boat.transform.position;
                away.y = 0f;
                if (away.sqrMagnitude < 0.01f) away = boat.transform.right;
                MoveTowards(transform.position + away.normalized * 10f, chargeSpeed + boatSpeed, dt);
                timer -= dt;
                if (timer <= 0f) EnterCircling();
                break;
        }
    }

    private void EnterCircling()
    {
        SetMode(Mode.Circling);
        timer = Random.Range(circleTimeRange.x, circleTimeRange.y);
        if (boat != null)
        {
            // Continue circling from wherever we are now, instead of snapping.
            Vector3 d = transform.position - boat.transform.position;
            angle = Mathf.Atan2(d.z, d.x) * Mathf.Rad2Deg;
        }
    }

    private Vector3 CirclePos()
    {
        Vector3 c = boat.transform.position;
        float r = angle * Mathf.Deg2Rad;
        return new Vector3(c.x + Mathf.Cos(r) * usedCircleRadius, swimHeight, c.z + Mathf.Sin(r) * usedCircleRadius);
    }

    private Vector3 BitePos()
    {
        Vector3 p = boat.transform.TransformPoint(new Vector3(netSide.Value * usedSideOffset, 0f, 0f));
        p.y = biteHeight;
        return p;
    }

    private void MoveTowards(Vector3 target, float speed, float dt)
    {
        Vector3 next = Vector3.MoveTowards(transform.position, target, speed * dt);
        Face(next - transform.position);
        transform.position = next;
    }

    private void Face(Vector3 dir)
    {
        dir.y = 0f;
        if (dir.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(dir);
    }

    private void LateUpdate()
    {
        aiming = Hittable && CanThrowAtShark();
        if (aiming && Input.GetKeyDown(throwKey) && Time.time - thrownAt > 0.5f)
        {
            thrownAt = Time.time;
            ShowThrow();
            HitServerRpc();
        }
    }

    /// <summary>
    /// Determines whether the local player can throw at the shark.
    /// </summary>
    /// <returns>True if the player can throw at the shark, false otherwise.</returns>
    private bool CanThrowAtShark()
    {
        PlayerController me = PlayerController.Local;
        if (me == null || visual == null || !visual.activeInHierarchy) return false;
        Camera cam = me.GetComponentInChildren<Camera>();
        if (cam == null) return false;

        Vector3 eye = cam.transform.position;
        Vector3 target = visual.transform.position;
        Vector3 to = target - eye;
        if(to.magnitude > throwRange) return false;
        if(Vector3.Angle(cam.transform.forward, to) > aimAssist) return false;

        // Must be at the railing on the side it's attacking (not throwing through the hull).
        if (boat == null) return true; // no ship (e.g. overboard test scene): looking at it is enough
        Vector3 local = boat.transform.InverseTransformPoint(me.transform.position);
        bool sameSide = Mathf.Sign(local.x) == Mathf.Sign(netSide.Value);
        return sameSide && Mathf.Abs(local.x) >= usedHalfBeam - railReach;
    }

    /// <summary>
    /// Called on the local player to show a visual of the rock being thrown at the shark.
    /// </summary>
    private void ShowThrow()
    {
        PlayerController me = PlayerController.Local;
        Camera cam = me != null ? me.GetComponentInChildren<Camera>() : null;
        if (cam == null || visual == null) return;
        GameObject rock = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Destroy(rock.GetComponent<Collider>());
        rock.transform.localScale = Vector3.one * 0.3f;
        rock.transform.position = cam.transform.position + cam.transform.forward * 0.6f;
        var rb = rock.AddComponent<Rigidbody>();
        rb.velocity = (visual.transform.position - rock.transform.position) * 2.2f + Vector3.up * 2f;
        Destroy(rock, 1.5f);
    }

    // --------------------------------------------------------------
    // IInteractable: hit the shark to drive it off

    private bool Hittable => netMode.Value == Mode.Biting || netMode.Value == Mode.Charging;

    public string Prompt => Hittable ? "Hit the shark!" : null;

    public void Interact(PlayerInteractor interactor)
    {
        if (Hittable) HitServerRpc();
    }

    /// <summary>
    /// Called by a client when they hit the shark. The host checks if it's still biting/charging and drives it off.
    /// </summary>
    [ServerRpc(RequireOwnership = false)]
    private void HitServerRpc()
    {
        if (mode != Mode.Charging && mode != Mode.Biting) return; // someone else already hit it
        SetMode(Mode.Fleeing);
        timer = fleeTime;
        Debug.Log("Shark driven off.");
    }

    private void OnGUI()
    {
        if (aiming)
        {
            var aimStyle = new GUIStyle(GUI.skin.label) { fontSize = 18, alignment = TextAnchor.MiddleCenter };
            GUI.Label(new Rect(Screen.width / 2f - 200, Screen.height / 2f + 20, 400, 30),
                $"[{throwKey}] Throw something at the shark!", aimStyle);
        }

        if (netMode.Value != Mode.Biting) return;
        float left = Mathf.Max(0f, biteShownUntil - Time.time);
        var style = new GUIStyle(GUI.skin.box) { fontSize = 20, alignment = TextAnchor.MiddleCenter };
        string where = netSide.Value > 0 ? "starboard (right)" : "port (left)";
        GUI.Box(new Rect(Screen.width / 2f - 200, 50, 400, 36),
            $"SHARK biting the {where} side! {left:0.0}s", style);
    }
}