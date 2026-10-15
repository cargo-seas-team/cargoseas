using UnityEngine;

/// <summary>
/// Circles the boat, then charges in and bites the hull. Bites deal damage when they finish,
/// unless the player hits the shark first (stand at the rail and press E on it).
/// Put on a root object "Shark" with a visible child that has a collider.
/// </summary>
public class SharkHazard : Hazard, IInteractable
{
    private enum Mode { Circling, Charging, Biting, Fleeing }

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

    public override string DisplayName => "Shark";

    private Boat boat;
    private BoatHealth health;
    private Mode mode;
    private float timer;
    private float angle; // degrees around the boat
    private float side;  // -1 = port, +1 = starboard

    public override void Begin(Boat b)
    {
        boat = b;
        health = b.GetComponent<BoatHealth>();
        angle = Random.value * 360f;
        transform.position = CirclePos();
        gameObject.SetActive(true);
        EnterCircling();
    }

    public override void End()
    {
        gameObject.SetActive(false);
    }

    private void Update()
    {
        if (boat == null) return;
        float dt = Time.deltaTime;
        float boatSpeed = Mathf.Abs(boat.Speed);

        switch (mode)
        {
            case Mode.Circling:
                angle += circleSpeed / circleRadius * Mathf.Rad2Deg * dt;
                MoveTowards(CirclePos(), circleSpeed + boatSpeed + 5f, dt);
                timer -= dt;
                if (timer <= 0f)
                {
                    float localX = boat.transform.InverseTransformPoint(transform.position).x;
                    side = localX >= 0f ? 1f : -1f;
                    mode = Mode.Charging;
                }
                break;

            case Mode.Charging:
                MoveTowards(BitePos(), chargeSpeed + boatSpeed, dt);
                if (Vector3.Distance(transform.position, BitePos()) < 0.3f)
                {
                    mode = Mode.Biting;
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
        mode = Mode.Circling;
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
        return new Vector3(c.x + Mathf.Cos(r) * circleRadius, swimHeight, c.z + Mathf.Sin(r) * circleRadius);
    }

    private Vector3 BitePos()
    {
        Vector3 p = boat.transform.TransformPoint(new Vector3(side * sideOffset, 0f, 0f));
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

    // --------------------------------------------------------------
    // IInteractable: hit the shark to drive it off

    private bool Hittable => mode == Mode.Charging || mode == Mode.Biting;

    public string Prompt => Hittable ? "Hit the shark!" : null;

    public void Interact(PlayerInteractor interactor)
    {
        if (!Hittable) return;
        mode = Mode.Fleeing;
        timer = fleeTime;
        Debug.Log("Shark driven off.");
    }

    private void OnGUI()
    {
        if (mode != Mode.Biting) return;
        var style = new GUIStyle(GUI.skin.box) { fontSize = 20, alignment = TextAnchor.MiddleCenter };
        string where = side > 0f ? "starboard (right)" : "port (left)";
        GUI.Box(new Rect(Screen.width / 2f - 200, 50, 400, 36),
            $"SHARK biting the {where} side! {timer:0.0}s", style);
    }
}