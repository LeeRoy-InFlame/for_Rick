using UnityEngine;

// Реквизит в руках: коробка с едой и лейка для полива.
// По умолчанию всё спрятано, появляется только когда есть что нести/чем работать.
public class CarryProp : MonoBehaviour
{
    [SerializeField] private GameObject boxRoot;
    [SerializeField] private GameObject toolRoot;
    [SerializeField] private float emptyThreshold = 0.05f;
    [SerializeField] private bool onlyWhileTransporting = false;
    [SerializeField] private float minScale = 0.55f;
    public bool IsBoxVisible => boxRoot != null && boxRoot.activeSelf;

    private GameCharacter character;
    private WorkPoint workPoint;
    private Vector3 baseScale = Vector3.one;
    private float shownScale;

    private void Awake()
    {
        character = GetComponent<GameCharacter>();
        if (character == null) character = GetComponentInParent<GameCharacter>();
        Transform root = character != null ? character.transform : transform;

        if (boxRoot == null) boxRoot = FindChild(root, "CarryBox");
        if (toolRoot == null) toolRoot = FindChild(root, "WateringCan");

        if (boxRoot != null)
        {
            baseScale = boxRoot.transform.localScale;
            boxRoot.SetActive(false);
        }
        if (toolRoot != null) toolRoot.SetActive(false);

        if (boxRoot == null && toolRoot == null)
        {
            Debug.LogWarning($"{name}: CarryProp не нашёл ни CarryBox, ни WateringCan.", this);
            enabled = false;
            return;
        }
        workPoint = FindFirstObjectByType<WorkPoint>();
    }

    private static GameObject FindChild(Transform root, string prefix)
    {
        foreach (Transform child in root)
        {
            if (child.name.StartsWith(prefix)) return child.gameObject;
            GameObject deeper = FindChild(child, prefix);
            if (deeper != null) return deeper;
        }
        return null;
    }

    private void Update()
    {
        if (character == null || character.Brain == null) return;
        CharacterBrain b = character.Brain;

        bool bodyUsable = !character.Motor.IsBodyDown && !character.Stats.IsUnconscious && !character.Motor.IsClimbing;

        bool watering = (b.State == CharacterState.GoingToGarden || b.State == CharacterState.GardenWorking)
                        && b.CurrentGardenTask == GardenTask.Water;
        bool toolShow = watering && bodyUsable;
        if (toolRoot != null && toolShow != toolRoot.activeSelf) toolRoot.SetActive(toolShow);

        if (boxRoot == null) return;

        bool handsFree =
            b.State == CharacterState.Idle || b.State == CharacterState.Moving ||
            b.State == CharacterState.Working || b.State == CharacterState.GoingToWork ||
            b.State == CharacterState.Hauling || b.State == CharacterState.ReturningToWork ||
            b.State == CharacterState.GoingToGarden || b.State == CharacterState.GardenWorking;

        bool allowed = onlyWhileTransporting ? b.State == CharacterState.Hauling : handsFree;
        bool show = !toolShow && allowed && b.CarriedFood > emptyThreshold && bodyUsable;

        if (show != boxRoot.activeSelf) boxRoot.SetActive(show);
        if (!show) { shownScale = 0f; return; }

        float capacity = workPoint != null ? workPoint.CarryCapacity : 5f;
        float fill = Mathf.Clamp01(b.CarriedFood / Mathf.Max(0.01f, capacity));
        float target = Mathf.Lerp(minScale, 1f, fill);
        shownScale = shownScale <= 0f ? target : Mathf.Lerp(shownScale, target, Time.unscaledDeltaTime * 8f);
        boxRoot.transform.localScale = baseScale * shownScale;
    }

    [ContextMenu("Спрятать реквизит сейчас")]
    private void HidePropsNow()
    {
        Transform root = character != null ? character.transform : transform;
        if (boxRoot == null) boxRoot = FindChild(root, "CarryBox");
        if (toolRoot == null) toolRoot = FindChild(root, "WateringCan");
        if (boxRoot != null) boxRoot.SetActive(false);
        if (toolRoot != null) toolRoot.SetActive(false);
    }
}