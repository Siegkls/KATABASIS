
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

    [Header("Ручное открытие (Awakening)")]
    [SerializeField] bool manualGate = true;
    [SerializeField] Transform leverPoint;
    Transform lever, handle;
    bool manual;
    float leverTime;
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
        manual = manualGate && gameObject.scene.name == "Awakening";
        if (manual) BuildLever();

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

    void GateSound(string cue)
    {
        var clip = Resources.Load<AudioClip>("KatSignature/" + cue);
        if (!clip || !gate) return;
        AudioSource.PlayClipAtPoint(clip, gate.position, .65f);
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
        if (!manual && aliveCount == 0 && !cleared && !opening)
        {
            opening = true;
            elapsed = 0f;
            GateSound("GateOpen");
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
        if (manual && lever && handle && Time.deltaTime > 0f && !PauseMenu.IsPaused)
        {
            if (!opening && !cleared && CanUseLever() && (UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.eKey.wasPressedThisFrame))
            {
                opening = true;
                elapsed = 0f;
                GateSound("GateOpen");
            }
            if (opening || cleared)
            {
                leverTime = Mathf.MoveTowards(leverTime, 1f, Time.deltaTime * 2.5f);
                handle.localRotation = Quaternion.Euler(Mathf.Lerp(-35f, 35f, Mathf.SmoothStep(0f,1f,leverTime)),0,0);
            }
        }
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

        GateSound("GateSeal");
        onCleared.Invoke();
    }

    void BuildLever()
    {
        var root = new GameObject("Judgement • manual release");
        lever = root.transform;
        lever.SetParent(transform, true);
        var cam = Camera.main;
        Vector3 forward = gate.forward;
        if (cam && Vector3.Dot(cam.transform.position - closed, forward) < 0f) forward = -forward;
        Vector3 side = Vector3.Cross(Vector3.up, forward).normalized;
        if (side.sqrMagnitude < .1f) side = Vector3.right;
        var rend = gate.GetComponentInChildren<Renderer>();
        float halfWidth = rend ? Mathf.Clamp(Vector3.Dot(rend.bounds.extents, new Vector3(Mathf.Abs(side.x),Mathf.Abs(side.y),Mathf.Abs(side.z))), .65f, 3f) : 1.2f;
        Vector3 pos = closed + side * (halfWidth + .45f) + forward * .9f;
        if (Physics.Raycast(pos + Vector3.up * 3f, Vector3.down, out RaycastHit floor, 12f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) pos.y = floor.point.y;
        lever.SetPositionAndRotation(leverPoint ? leverPoint.position : pos, leverPoint ? leverPoint.rotation : Quaternion.LookRotation(forward));
        var prefab = Resources.Load<GameObject>("KatJudgementLever");
        if (!prefab) { Debug.LogError("KATABASIS: build lever prefab via KATABASIS menu.", this); return; }
        var model = Instantiate(prefab, lever, false);
        handle = model.transform.Find("Lever pivot");
        if (!handle) Debug.LogError("KATABASIS: missing lever pivot", this);
    }

    bool CanUseLever()
    {
        var cam = Camera.main;
        if (!cam || !lever || !handle || Cursor.lockState != CursorLockMode.Locked) return false;
        Vector3 delta = lever.position + Vector3.up - cam.transform.position;
        if (delta.magnitude > 2.5f || Vector3.Dot(cam.transform.forward, delta.normalized) < .75f) return false;
        return !Physics.Raycast(cam.transform.position, delta.normalized, delta.magnitude - .2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
    }

    void OnGUI()
    {
        if (!manual || opening || cleared || PauseMenu.IsPaused || !CanUseLever()) return;
        GUI.Label(new Rect(Screen.width*.5f-100,Screen.height*.5f+35,200,30), "[E] Open Judgement Gate");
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