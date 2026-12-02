using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]
public sealed class EnemyMovement : MonoBehaviour
{
    [SerializeField] private Transform player;

    private NavMeshAgent agent;

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
    }

    private void Start()
    {
        // The arena registers its baked NavMesh in OnEnable before Start runs.
        agent.enabled = true;
        if (!agent.isOnNavMesh)
        {
            Debug.LogError("Enemy spawn is outside the baked NavMesh.", this);
        }
    }

    private void Update()
    {
        if (player != null && agent.isOnNavMesh)
        {
            agent.SetDestination(player.position);
        }
    }

    public void StopChasing()
    {
        if (agent.isOnNavMesh)
        {
            agent.isStopped = true;
        }

        enabled = false;
    }
}
