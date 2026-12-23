using UnityEngine;
using UnityEngine.Events;
using UnityEngine.AI;

[DisallowMultipleComponent]
public sealed class HallEncounter : MonoBehaviour
{
    [SerializeField] CharacterController player;
    [SerializeField] Penitent enemyPrefab;
    [SerializeField, Min(.1f)] float liftSeconds = 1.65f;
    [SerializeField] UnityEvent onCleared = new UnityEvent();

    readonly Transform[] spawns = new Transform[3];
    Transform gate, threshold, center;
    Vector3 closed, opened, forward;
    int remaining;
    bool started;
    float elapsed;

    Transform Marker(string key)
    {
        foreach (var t in GetComponentsInChildren<Transform>(true))
            if (t.name == key) return t;
        Debug.LogError("HallEncounter: не найден " + key + ". Проверь Preserve Hierarchy и корень FBX.", this);
        enabled = false;
        return null;
    }

    void Start()
    {
        if (!player || !enemyPrefab || enemyPrefab.gameObject.scene.IsValid() ||
            !enemyPrefab.gameObject.activeSelf || !enemyPrefab.enabled)
        {
            Debug.LogError("HallEncounter: назначь Player из Hierarchy и активный префаб Penitent из Project.", this);
            enabled = false;
            return;
        }
        if (!Camera.main || Camera.main.GetComponentInParent<CharacterController>() != player)
        {
            Debug.LogError("HallEncounter: Penitent ищет игрока по тегу MainCamera. Проверь камеру внутри Player.", this);
            enabled = false;
            return;
        }
        gate = Marker("JudgementGate");
        threshold = Marker("Threshold");
        center = Marker("Center");
        var lift = Marker("Lift");
        spawns[0] = Marker("Front");
        spawns[1] = Marker("Right");
        spawns[2] = Marker("Rear");
        if (!enabled) return;
        closed = gate.position;
        opened = lift.position;
        forward = Vector3.ProjectOnPlane(center.position - threshold.position, Vector3.up).normalized;
        if (!gate.GetComponent<Collider>())
            Debug.LogWarning("HallEncounter: у ворот нет коллайдера. Включи Generate Colliders.", this);
    }

    void Update()
    {
        if (!player || Time.deltaTime <= 0f) return;
        if (!started)
        {
            Vector3 offset = player.transform.position - threshold.position;
            float depth = Vector3.Dot(offset, forward);
            if (depth < -1.6f || depth > 26f || Mathf.Abs(offset.y)>5f ||
                Mathf.Abs(Vector3.Dot(offset,Vector3.Cross(Vector3.up,forward))) > 12f) return;
            started = true;
            remaining = spawns.Length;
            foreach (var point in spawns)
            {
                if (!NavMesh.SamplePosition(point.position, out NavMeshHit hit, .75f, NavMesh.AllAreas))
                    Debug.LogWarning("Нет NavMesh у " + point.name + ". Проверь Bake.", this);
                Vector3 look = Vector3.ProjectOnPlane(player.transform.position - point.position, Vector3.up);
                var enemy = Instantiate(enemyPrefab, point.position,
                    Quaternion.LookRotation(look.sqrMagnitude > .01f ? look : -forward));
                enemy.onKilled.AddListener(OnKill);
            }
            return;
        }
        if (remaining > 0) return;
        elapsed += Time.deltaTime;
        float t = Mathf.SmoothStep(0f,1f,elapsed / Mathf.Max(.1f,liftSeconds));
        gate.position = Vector3.Lerp(closed,opened,t);
        if (t >= 1f)
        {
            enabled = false;
            onCleared.Invoke();
        }
    }

    void OnKill()
    {
        remaining = Mathf.Max(0,remaining-1);
    }
}
