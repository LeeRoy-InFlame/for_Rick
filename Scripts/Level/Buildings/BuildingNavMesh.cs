using UnityEngine;
using UnityEngine.AI;
using Unity.AI.Navigation;

// Навигация постройки: своя дека + мост к земле.
// Порядок строгий: сначала печём деку, потом пересоздаём линк.
[RequireComponent(typeof(PlaceableBuilding))]
public class BuildingNavMesh : MonoBehaviour
{
    [Header("Что строим")]
    [Tooltip("NavMeshSurface на ребёнке Deck. Печётся при постановке здания.")]
    [SerializeField] private NavMeshSurface deckSurface;

    [Tooltip("NavMeshLink лестницы. Концы выставятся сами из Ladder.")]
    [SerializeField] private NavMeshLink link;
    [SerializeField] private Ladder ladder;

    [SerializeField] private bool buildOnStart = true;

    [Header("Отладка")]
    [SerializeField] private bool dbgDeckBuilt;
    [SerializeField] private Vector3 dbgLinkStart;
    [SerializeField] private Vector3 dbgLinkEnd;

    private void Start()
    {
        if (buildOnStart) Rebuild();
    }

    [ContextMenu("Пересобрать навигацию")]
    public void Rebuild()
    {
        if (deckSurface != null)
        {
            deckSurface.BuildNavMesh();
            dbgDeckBuilt = deckSurface.navMeshData != null;
            if (!dbgDeckBuilt)
                Debug.LogWarning($"{name}: дека не запеклась. Проверь Layer Mask, Collect Objects и коллайдер на DeckFloor.", this);
        }

        ConfigureLink();
    }

    private void ConfigureLink()
    {
        if (link == null) return;

        if (ladder != null && ladder.BottomStand != null && ladder.TopStand != null)
        {
            link.startPoint = link.transform.InverseTransformPoint(ladder.BottomStand.position);
            link.endPoint = link.transform.InverseTransformPoint(ladder.TopStand.position);
        }

        dbgLinkStart = link.transform.TransformPoint(link.startPoint);
        dbgLinkEnd = link.transform.TransformPoint(link.endPoint);

        // Пересоздание: линк должен цепляться к УЖЕ построенной деке.
        link.enabled = false;
        link.enabled = true;
    }

    private void OnDrawGizmosSelected()
    {
        if (link == null) return;
        Vector3 a = link.transform.TransformPoint(link.startPoint);
        Vector3 b = link.transform.TransformPoint(link.endPoint);
        Gizmos.color = Color.cyan;
        Gizmos.DrawLine(a, b);
        Gizmos.DrawSphere(a, 0.12f);
        Gizmos.DrawSphere(b, 0.12f);
    }
}