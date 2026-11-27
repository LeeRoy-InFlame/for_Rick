using UnityEngine;

// Иконки потребностей над головой. Показывают, чего персонаж ХОЧЕТ,
// даже если пойти некуда — тогда иконка тускнеет.
public class NeedIcons : MonoBehaviour
{
    [SerializeField] private Transform foodIcon;
    [SerializeField] private Transform sleepIcon;
    [SerializeField] private float height = 1.15f;
    [SerializeField] private float spacing = 0.32f;
    [SerializeField] private float bobAmplitude = 0.05f;
    [SerializeField] private float bobSpeed = 2.5f;
    [SerializeField] private float fadeSpeed = 8f;
    [SerializeField, Range(0.05f, 1f)] private float blockedDim = 0.35f;

    private GameCharacter character;
    private CharacterNeeds needs;
    private GameClock clock;
    private Canteen canteen;
    private Shelter shelter;
    private Camera cam;

    private Renderer foodRenderer, sleepRenderer;
    private Vector3 foodBaseScale, sleepBaseScale;
    private Color foodBaseColor, sleepBaseColor;
    private float foodWeight, sleepWeight, phase;

    private void Awake()
    {
        character = GetComponent<GameCharacter>();
        if (character == null) character = GetComponentInParent<GameCharacter>();
        Transform root = character != null ? character.transform : transform;

        needs = root.GetComponent<CharacterNeeds>();
        if (clock == null) clock = FindFirstObjectByType<GameClock>();
        if (canteen == null) canteen = FindFirstObjectByType<Canteen>();
        if (shelter == null) shelter = FindFirstObjectByType<Shelter>();
        cam = Camera.main;

        if (foodIcon == null) foodIcon = FindChild(root, "Icon_Food");
        if (sleepIcon == null) sleepIcon = FindChild(root, "Icon_Sleep");

        foodRenderer = Cache(foodIcon, out foodBaseScale, out foodBaseColor);
        sleepRenderer = Cache(sleepIcon, out sleepBaseScale, out sleepBaseColor);

        if (foodIcon != null) foodIcon.gameObject.SetActive(false);
        if (sleepIcon != null) sleepIcon.gameObject.SetActive(false);
    }

    private static Renderer Cache(Transform t, out Vector3 scale, out Color color)
    {
        scale = Vector3.one; color = Color.white;
        if (t == null) return null;
        scale = t.localScale;
        Renderer r = t.GetComponent<Renderer>();
        if (r != null) color = r.material.color;
        return r;
    }

    private static Transform FindChild(Transform root, string prefix)
    {
        foreach (Transform child in root)
        {
            if (child.name.StartsWith(prefix)) return child;
            Transform deeper = FindChild(child, prefix);
            if (deeper != null) return deeper;
        }
        return null;
    }

    private void Update()
    {
        if (character == null || character.Brain == null) return;

        float mult = clock != null ? clock.SpeedMultiplier : 1f;
        phase += Time.deltaTime * mult * bobSpeed;

        CharacterBrain b = character.Brain;
        bool awake = !character.Motor.IsBodyDown && !character.Stats.IsUnconscious;

        bool wantsFood = needs != null && needs.IsStarving &&
                         b.State != CharacterState.Eating && b.State != CharacterState.GoingToEat;
        bool wantsSleep = character.Stats.Stamina <= character.Stats.CriticalStamina &&
                          b.State != CharacterState.Sleeping && b.State != CharacterState.GoingToSleep;

        bool foodAvailable = canteen != null && canteen.HasFood && canteen.HasFreeSeat;
        bool bedAvailable = shelter != null && shelter.HasFreeBed;

        foodWeight = Mathf.MoveTowards(foodWeight, awake && wantsFood ? 1f : 0f, Time.unscaledDeltaTime * fadeSpeed);
        sleepWeight = Mathf.MoveTowards(sleepWeight, awake && wantsSleep ? 1f : 0f, Time.unscaledDeltaTime * fadeSpeed);

        bool both = foodWeight > 0.02f && sleepWeight > 0.02f;
        float bob = Mathf.Sin(phase) * bobAmplitude;
        Vector3 anchor = transform.position + Vector3.up * height;
        Vector3 right = cam != null ? cam.transform.right : Vector3.right;

        Apply(foodIcon, foodRenderer, foodBaseScale, foodBaseColor, foodWeight,
              anchor + right * (both ? -spacing * 0.5f : 0f) + Vector3.up * bob, foodAvailable);

        Apply(sleepIcon, sleepRenderer, sleepBaseScale, sleepBaseColor, sleepWeight,
              anchor + right * (both ? spacing * 0.5f : 0f) + Vector3.up * bob, bedAvailable);
    }

    private void Apply(Transform icon, Renderer r, Vector3 baseScale, Color baseColor,
                       float weight, Vector3 worldPos, bool available)
    {
        if (icon == null) return;
        bool visible = weight > 0.02f;
        if (icon.gameObject.activeSelf != visible) icon.gameObject.SetActive(visible);
        if (!visible) return;

        icon.position = worldPos;
        icon.localScale = baseScale * weight;

        if (cam != null)
            icon.rotation = Quaternion.LookRotation(icon.position - cam.transform.position);

        if (r != null)
            r.material.color = baseColor * (available ? 1f : blockedDim);
    }
}