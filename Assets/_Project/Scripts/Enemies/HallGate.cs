
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

[DisallowMultipleComponent]
public sealed class HallGate : MonoBehaviour
{
    [Header("Противники")]
    [SerializeField] Penitent[] enemies = new Penitent[5];

    [Header("Возрождение")]
    [SerializeField, Min(.1f)] float respawnSeconds = 10f;

    [Header("Ворота")]
    [SerializeField, Min(.1f)] float liftSeconds = 1.65f;
    [SerializeField] UnityEvent onCleared = new UnityEvent();

    sealed class EnemySlot
    {
        public Penitent current;
        public Penitent template;
        public Transform parent;
        public Vector3 position;
        public Quaternion rotation;
        public UnityAction callback;
        public bool alive;
    }

    readonly List<EnemySlot> slots = new List<EnemySlot>();

    Transform gate;
    Transform templateRoot;

    Vector3 closed, opened;

    float elapsed;
    bool opening;
    bool cleared;

    int aliveCount;

    void Awake()
    {
        Transform lift = null;

        foreach (var t in GetComponentsInChildren<Transform>(true))
        {
            if (t.name == "JudgementGate")
                gate = t;

            if (t.name == "Lift")
                lift = t;
        }

        if (!gate || !lift)
        {
            Debug.LogError(
                "HallGate: не найдены JudgementGate и Lift.",
                this
            );

            enabled = false;
            return;
        }

        closed = gate.position;
        opened = lift.position;

        if (enemies == null || enemies.Length == 0)
        {
            Debug.LogError("HallGate: заполни Enemies.", this);
            enabled = false;
            return;
        }

        var unique = new HashSet<Penitent>();

        foreach (var enemy in enemies)
        {
            if (!enemy ||
                !enemy.gameObject.scene.IsValid() ||
                !unique.Add(enemy))
            {
                Debug.LogError(
                    "HallGate: проверь список Enemies.",
                    this
                );

                enabled = false;
                return;
            }
        }

        // Неактивное хранилище оригинальных копий врагов.
        GameObject storage = new GameObject("Enemy Templates");

        storage.SetActive(false);
        storage.transform.SetParent(transform, false);

        templateRoot = storage.transform;

        foreach (var enemy in enemies)
        {
            EnemySlot slot = new EnemySlot();

            slot.current = enemy;
            slot.parent = enemy.transform.parent;
            slot.position = enemy.transform.position;
            slot.rotation = enemy.transform.rotation;
            slot.alive = true;

            // Сохраняем копию врага до получения урона.
            slot.template = Instantiate(
                enemy,
                templateRoot
            );

            slot.template.gameObject.SetActive(false);

            slots.Add(slot);

            RegisterEnemy(slot);

            aliveCount++;
        }

        Debug.Log(
            "HallGate: врагов в зале — " + aliveCount,
            this
        );
    }

    void RegisterEnemy(EnemySlot slot)
    {
        slot.callback = () => CountDeath(slot);

        slot.current.onKilled.AddListener(
            slot.callback
        );
    }

    void CountDeath(EnemySlot slot)
    {
        if (!slot.alive)
            return;

        slot.alive = false;

        if (slot.current)
        {
            slot.current.onKilled.RemoveListener(
                slot.callback
            );
        }

        aliveCount--;

        Debug.Log(
            "HallGate: осталось врагов — " + aliveCount,
            this
        );

        // Открываем ворота только один раз.
        if (aliveCount == 0 && !cleared && !opening)
        {
            opening = true;
            elapsed = 0f;
        }

        // Запускаем индивидуальный таймер возрождения.
        StartCoroutine(RespawnEnemy(slot));
    }

    IEnumerator RespawnEnemy(EnemySlot slot)
    {
        yield return new WaitForSeconds(respawnSeconds);

        if (!slot.template)
            yield break;

        // Удаляем старое тело, если оно ещё существует.
        if (slot.current)
            Destroy(slot.current.gameObject);

        // Создаём нового противника с исходным здоровьем.
        Penitent enemy = Instantiate(
            slot.template,
            slot.position,
            slot.rotation,
            slot.parent
        );

        enemy.gameObject.name =
            slot.template.gameObject.name.Replace("(Clone)", "");

        slot.current = enemy;
        slot.alive = true;

        RegisterEnemy(slot);

        aliveCount++;

        enemy.gameObject.SetActive(true);

        Debug.Log(
            "HallGate: враг возродился. Живых — " + aliveCount,
            this
        );
    }

    void Update()
    {
        if (!opening)
            return;

        elapsed += Time.deltaTime;

        float t = Mathf.Clamp01(
            elapsed / Mathf.Max(.1f, liftSeconds)
        );

        gate.position = Vector3.Lerp(
            closed,
            opened,
            Mathf.SmoothStep(0f, 1f, t)
        );

        if (t < 1f)
            return;

        opening = false;
        cleared = true;

        onCleared.Invoke();
    }

    void OnDestroy()
    {
        StopAllCoroutines();

        foreach (var slot in slots)
        {
            if (slot.current && slot.callback != null)
            {
                slot.current.onKilled.RemoveListener(
                    slot.callback
                );
            }
        }

        if (templateRoot)
            Destroy(templateRoot.gameObject);
    }
}