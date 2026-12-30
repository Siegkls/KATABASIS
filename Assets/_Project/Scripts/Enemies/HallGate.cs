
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

    AudioClip latchSound;
    Transform rightHand;
    AnimationClip gripClip;
    PlayerWeapons operatorWeapons;
    Camera eyes;
    Vector3 originalPosition;
    Quaternion originalRotation;
    float originalFov;
    readonly List<Behaviour> frozen = new List<Behaviour>();

    void PrepareHand(PlayerWeapons weapons)
    {
        latchSound = Resources.Load<AudioClip>("KatCombat/Switch");
        operatorWeapons = weapons;
        var prefab = Resources.Load<GameObject>("CustosLeverRight");
        if (!prefab) { Debug.LogWarning("Нет CustosLeverRight.fbx",this); return; }
        rightHand = Anchor(installation,"Right hand grip",Vector3.zero);
        rightHand.gameObject.SetActive(false);
        var rig = Instantiate(prefab,rightHand,false);
        var anim = rig.GetComponent<Animation>();
        if (anim)
        {
            anim.enabled = false;
            gripClip = anim.clip;
            foreach (AnimationState take in anim)
                if (take.clip && (!gripClip || take.clip.length>gripClip.length)) gripClip=take.clip;
        }
        var root=rig.transform;
        var origin=root.Find("Eye");
        var forward=root.Find("Forward");
        var sky=root.Find("Sky");
        if (!gripClip || !origin || !forward || !sky)
        {
            Debug.LogWarning("CustosLeverRight: проверь импорт Legacy и метки.",this);
            gripClip=null;
            return;
        }
        Vector3 axis=forward.localPosition-origin.localPosition;
        root.localRotation=Quaternion.Inverse(Quaternion.LookRotation(axis,sky.localPosition-origin.localPosition));
        root.localScale=Vector3.one*(2f/axis.magnitude);
        root.localPosition=-(root.localRotation*origin.localPosition)*root.localScale.x;
        weapons.StyleGauntlet(root);
    }

    void Freeze(Behaviour component)
    {
        if (!component || !component.enabled) return;
        frozen.Add(component);
        component.enabled=false;
    }

    bool BeginPull()
    {
        leverTime=0;
        if (!gripClip || !operatorWeapons) return true; // Keep the exit usable if an asset is missing.
        if (!operatorWeapons.CanPullLever) return false;
        eyes=operatorWeapons.GetComponent<Camera>();
        if (!eyes) return true;
        operatorWeapons.SetLeverUse(true);
        originalPosition=eyes.transform.localPosition;
        originalRotation=eyes.transform.localRotation;
        originalFov=eyes.fieldOfView;
        Freeze(eyes.GetComponentInParent<PlayerMovement>());
        Freeze(eyes.GetComponentInParent<PlayerSlide>());
        Freeze(eyes.GetComponentInParent<PlayerLook>());
        return true;
    }

    static float Ease(float from,float to,float t)
    {
        return Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(from,to,t));
    }

    void PosePull(float t)
    {
        float focus=Ease(0,.27f,t)*(1-Ease(1.21f,1.49f,t));
        operatorWeapons.LowerForLever(Ease(0,.19f,t)*(1-Ease(1.28f,1.49f,t)));
        Vector3 grip=handle.TransformPoint(Vector3.up*.34f);
        float y=lever.InverseTransformPoint(grip).y;
        Vector3 close=lever.TransformPoint(new Vector3(-.14f,y*.48f,-.94f));
        var parent=eyes.transform.parent;
        Vector3 start=parent ? parent.TransformPoint(originalPosition) : originalPosition;
        Quaternion startRot=parent ? parent.rotation*originalRotation : originalRotation;
        eyes.transform.SetPositionAndRotation(Vector3.Lerp(start,close,focus),
            Quaternion.Slerp(startRot,lever.rotation*Quaternion.Euler(0,10,0),focus));
        eyes.fieldOfView=Mathf.Lerp(originalFov,64f,focus);

        // The socket follows the grip centre, but the wrist does not inherit the 140° rotation.
        float reach=Ease(.19f,.43f,t)*(1-Ease(1.13f,1.36f,t));
        float curl=Ease(.43f,.55f,t)*(1-Ease(1.01f,1.13f,t));
        rightHand.gameObject.SetActive(reach>0f);
        if (reach<=0) return;
        Vector3 away=lever.rotation*new Vector3(.39f,-.38f,-.55f);
        Vector3 arc=lever.up*(.20f*Mathf.Sin(reach*Mathf.PI));
        rightHand.SetPositionAndRotation(grip+away*(1-reach)+arc,
            lever.rotation*Quaternion.Euler(-14f-24f*y,0,0));
        gripClip.SampleAnimation(rightHand.GetChild(0).gameObject,curl*gripClip.length);
    }

    void ReleaseControl()
    {
        if (rightHand) rightHand.gameObject.SetActive(false);
        if (eyes)
        {
            eyes.transform.SetLocalPositionAndRotation(originalPosition,originalRotation);
            eyes.fieldOfView=originalFov;
            if (operatorWeapons) operatorWeapons.SetLeverUse(false);
            eyes=null;
        }
        if (!PenitentHealth.PlayerDead)
            foreach (var b in frozen) if (b) b.enabled=true;
        frozen.Clear();
    }

    void OnDisable()
    {
        if (!pulling) return;
        ReleaseControl();
        pulling=false;
        if (handle) handle.localRotation=Quaternion.Euler(-20,0,0);
        if (indicator) indicator.sharedMaterial=amber;
    }

    [Header("Переход у витража")]
    [SerializeField] string nextScene = "MainMenu";
    int zone;
    float titleAt;
    bool atExit, departing;
    string title;
    bool EndsDemo => string.IsNullOrWhiteSpace(nextScene) || nextScene=="MainMenu";

    void UpdateRoute()
    {
        atExit=false;
        if(!installation || departing || PenitentHealth.PlayerDead || pulling) return;
        var cam=Camera.main;
        if(!cam) return;
        Vector3 p=installation.InverseTransformPoint(cam.transform.position);
        int current=p.z>=6.6f ? 3 : p.z>=.75f ? 2 : p.z>=-25.5f ? 1 : 0;
        if(current>zone) {
            zone=current;
            title=zone==1 ? "I    ЗАЛ ПОКАЯНИЯ" : zone==2 ? "II    ОРУЖЕЙНАЯ" : "III    ЛИТЕЙНАЯ";
            titleAt=Time.time;
        }
        atExit=p.z>35.55f && p.z<38.1f && Mathf.Abs(p.x)<2.06f &&
            p.y<4.2f && Vector3.Dot(cam.transform.forward,installation.forward)>.48f;
        if(!atExit) return;
        var key=UnityEngine.InputSystem.Keyboard.current;
        if(key==null || !key.eKey.wasPressedThisFrame) return;
        string destination=EndsDemo ? "MainMenu" : nextScene.Trim();
        if(!Application.CanStreamedLevelBeLoaded(destination)) {
            Debug.LogWarning("Добавь сцену в Build Profiles: "+destination,this);
            return;
        }
        departing=true;
        Time.timeScale=1f;
        if(EndsDemo) {
            Cursor.lockState=CursorLockMode.None;
            Cursor.visible=true;
        }
        UnityEngine.SceneManagement.SceneManager.LoadScene(destination);
    }

    void DrawRoute()
    {
        if(!installation || departing || PauseMenu.IsPaused || PenitentHealth.PlayerDead) return;
        if(atExit) {
            GUI.Box(new Rect(Screen.width*.5f-121,Screen.height*.5f+38,242,32),
                EndsDemo ? "[E]  Завершить демо" : "[E]  Следующий уровень");
            return;
        }
        float age=Time.time-titleAt;
        if(zone==0 || age>2.3f) return;
        float alpha=Mathf.Clamp01(Mathf.Min(age*5,(2.3f-age)*2));
        var old=GUI.color;
        var font=new GUIStyle(GUI.skin.label) { alignment=TextAnchor.MiddleCenter,
            fontStyle=FontStyle.Bold,fontSize=Mathf.Clamp(Screen.height/38,16,34) };
        font.normal.textColor=Color.white;
        var rect=new Rect(0,Screen.height*.14f,Screen.width,52);
        GUI.color=new Color(0,0,0,alpha);
        GUI.Label(rect,title,font);
        rect.y-=2;
        GUI.color=new Color(1f,.79f,.46f,alpha);
        GUI.Label(rect,title,font);
        GUI.color=old;
    }

    void Update()
    {
        if (pulling && PenitentHealth.PlayerDead) { ReleaseControl(); pulling=false; return; }
        if (Time.deltaTime <= 0f || PauseMenu.IsPaused) return;

        UpdateRoute();
        if (departing) return;
        if (manual && handle && !opening && !cleared)
        {
            if (!pulling)
            {
                var keyboard = UnityEngine.InputSystem.Keyboard.current;
                if (keyboard == null || !keyboard.eKey.wasPressedThisFrame || !CanUseLever())
                    return;
                if (!BeginPull()) return;
                pulling = true;
            }

            float latchAt = eyes ? .918f : .368f;
            if (latchSound && leverTime < latchAt && leverTime + Time.deltaTime >= latchAt)
                AudioSource.PlayClipAtPoint(latchSound,handle.position,.48f);
            leverTime += Time.deltaTime;
            float travel = Mathf.Clamp01((leverTime - (eyes ? .55f : 0f)) / .46f);
            // Both stops are in front of the plate. The grip swings out toward the player.
            float angle = travel < .8f
                ? Mathf.SmoothStep(-20f, -166f, travel / .8f)
                : Mathf.SmoothStep(-166f, -160f, (travel - .8f) / .2f);
            handle.localRotation = Quaternion.Euler(angle, 0, 0);
            if (eyes) PosePull(leverTime);
            if (travel < 1f) return;
            indicator.sharedMaterial = activeLight;
            if (eyes && leverTime < 1.49f) return;
            ReleaseControl();

            pulling = false;
            opening = true;
            elapsed = 0f;
            GateSound("GateOpen");
            return;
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

    readonly List<Material> finishes = new List<Material>();
    Material iron, brass, red, amber, activeLight;
    Renderer indicator;
    Transform installation;
    bool pulling;

    Material Finish(Shader shader, Color color, float metal, float glow = 0f)
    {
        var mat = new Material(shader) { color = color };
        mat.SetFloat("_Metallic", metal);
        mat.SetFloat("_Smoothness", .37f);
        if (glow > 0f)
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", color.linear * glow);
        }
        finishes.Add(mat);
        return mat;
    }

    static Transform Anchor(Transform parent, string label, Vector3 position)
    {
        Transform node = new GameObject(label).transform;
        node.SetParent(parent, false);
        node.localPosition = position;
        return node;
    }

    static Renderer Part(Transform parent, string label, Vector3 position, Vector3 size,
                         Material mat, bool solid = false, bool round = false)
    {
        var obj = GameObject.CreatePrimitive(round ? PrimitiveType.Cylinder : PrimitiveType.Cube);
        obj.name = label;
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = position;
        obj.transform.localScale = size;
        if (round) obj.transform.localRotation = Quaternion.Euler(0, 0, 90);
        var mesh = obj.GetComponent<Renderer>();
        mesh.sharedMaterial = mat;
        if (!solid)
        {
            Collider c = obj.GetComponent<Collider>();
            c.enabled = false;
            Destroy(c);
        }
        return mesh;
    }

    void BuildLever()
    {
        // Use the hall markers. FBX local axes and the camera direction can both vary.
        Transform center = null;
        foreach (var t in GetComponentsInChildren<Transform>(true))
            if (t.name == "Center") { center = t; break; }
        Vector3 axis = center ? Vector3.ProjectOnPlane(closed - center.position, Vector3.up) : Vector3.zero;
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (axis.sqrMagnitude < .01f || !shader)
        {
            Debug.LogWarning("HallGate: нет Center или URP/Lit. Включено открытие после боя.", this);
            manual = false;
            return;
        }

        installation = new GameObject("Judgement mechanism").transform;
        installation.SetPositionAndRotation(closed, Quaternion.LookRotation(axis));
        installation.SetParent(transform, true);
        iron = Finish(shader, new Color(.19f,.21f,.27f), .45f);
        brass = Finish(shader, new Color(.84f,.55f,.26f), .55f);
        red = Finish(shader, new Color(.81f,.09f,.055f), .23f, .32f);
        amber = Finish(shader, new Color(1f,.58f,.1f), .1f, 4f);
        activeLight = Finish(shader, new Color(.26f,.91f,1f), .1f, 3f);

        lever = Anchor(installation, "Wall switch", new Vector3(3.79f, 2f, -.12f));
        if (leverPoint) lever.SetPositionAndRotation(leverPoint.position, leverPoint.rotation);
        Part(lever,"Spacer",new Vector3(0,0,.095f),new Vector3(.56f,1.04f,.10f),iron);
        Part(lever,"Frame",Vector3.zero,new Vector3(.66f,1.14f,.14f),brass);
        Part(lever,"Face",new Vector3(0,0,-.08f),new Vector3(.59f,1.07f,.06f),iron);
        indicator = Part(lever,"Contact",new Vector3(0,.465f,-.12f),new Vector3(.32f,.048f,.025f),amber);
        for (int i = -1; i <= 1; i += 2)
        {
            Part(lever,"Rail",new Vector3(i*.164f,0,-.122f),new Vector3(.04f,.78f,.035f),brass);
            for (int j = -1; j <= 1; j += 2)
                Part(lever,"Stud",new Vector3(i*.249f,j*.48f,-.12f),Vector3.one*.047f,brass);
            Part(lever,"Down",new Vector3(i*.052f,-.445f,-.12f),new Vector3(.144f,.035f,.023f),amber)
                .transform.localRotation = Quaternion.Euler(0,0,i*35f);
        }
        handle = Anchor(lever,"Lever pivot",new Vector3(0,0,-.19f));
        Part(handle,"Axle",Vector3.zero,new Vector3(.145f,.24f,.145f),brass,false,true);
        for (int i = -1; i <= 1; i += 2)
        {
            Part(handle,"Fork",new Vector3(i*.164f,.17f,0),new Vector3(.054f,.34f,.064f),brass);
            Part(handle,"Cap",new Vector3(i*.247f,.34f,0),new Vector3(.129f,.024f,.129f),brass,false,true);
        }
        Part(handle,"Grip",new Vector3(0,.34f,0),new Vector3(.06f,.225f,.06f),red,false,true);
        handle.localRotation = Quaternion.Euler(-20f,0,0);
    }

    // Metres from the gate along the hall axis. Keep the fine FBX trim out of shadow atlases.
    void LightFoundry()
    {
        Color molten = new Color(1f, .31f, .085f);
        Color moon = new Color(.41f, .69f, 1f);
        FoundryLight("Threshold", new Vector3(0, 4, 8), moon, 9f, 12f);
        FoundryLight("Pour", new Vector3(0, 3, 19.2f), molten, 8f, 16f);
        FoundryLight("Crucible", new Vector3(0, 3, 24.8f), molten, 8f, 16f);
        FoundryLight("Rose", new Vector3(0, 5, 33), new Color(1f,.59f,.27f), 10f, 16f);
        for (int side = -1; side <= 1; side += 2)
        {
            FoundryLight("Gallery", new Vector3(side*10, 7, 16), moon, 12f, 32f);
            FoundryLight("Gallery", new Vector3(side*10, 7, 28), moon, 12f, 32f);
        }
    }

    void FoundryLight(string label, Vector3 position, Color tint, float radius, float intensity)
    {
        Light lamp = Anchor(installation, label, position).gameObject.AddComponent<Light>();
        lamp.type = LightType.Point;
        lamp.shadows = LightShadows.None;
        lamp.color = tint;
        lamp.range = radius;
        lamp.intensity = intensity;
    }

    void Start()
    {
        if (!installation) return;
        LightFoundry();
        Transform bench = Anchor(installation,"Armory",new Vector3(0,0,3.55f));
        Part(bench,"Plinth",new Vector3(0,.43f,0),new Vector3(2.94f,.86f,.78f),iron,true);
        Part(bench,"Rim",new Vector3(0,.87f,0),new Vector3(3.18f,.08f,.96f),brass,true);
        Part(bench,"Bed",new Vector3(0,.93f,0),new Vector3(3.13f,.04f,.91f),iron,true);
        for (int i = -1; i <= 1; i += 2)
        {
            Part(bench,"Inlay",new Vector3(i*.78f,.73f,-.4f),new Vector3(1.22f,.032f,.025f),amber);
            Part(bench,"Trim",new Vector3(i*1.38f,.43f,-.4f),new Vector3(.07f,.86f,.035f),brass);
        }
        var lamp = Anchor(bench,"Armory light",new Vector3(0,2.4f,-.55f)).gameObject.AddComponent<Light>();
        lamp.type = LightType.Point;
        lamp.shadows = LightShadows.None;
        lamp.range = 4f;
        lamp.intensity = 5f;
        lamp.color = new Color(1f,.84f,.65f);

        // PlayerWeapons.Awake has already applied the player's materials, even during the intro.
        var weapons = FindFirstObjectByType<PlayerWeapons>(FindObjectsInactive.Include);
        if (!weapons) { Debug.LogWarning("HallGate: нет PlayerWeapons для витрины.",this); return; }
        PrepareHand(weapons);
        var parts = weapons.GetComponentsInChildren<MeshFilter>(true);
        Display(weapons, bench, parts, "Stock", "Vesper", -.78f, 1.18f);
        Display(weapons, bench, parts, "Gothic stock", "Vigil", .78f, 1.32f);
    }

    void Display(PlayerWeapons weapons, Transform bench, MeshFilter[] parts, string stock, string label, float x, float length)
    {
        // In both FBXs the stock's parent contains just the gun. CUSTOS is a sibling rig.
        foreach (var part in parts)
        {
            if (part.name != stock || !part.transform.parent) continue;
            Transform model = Instantiate(part.transform.parent, bench, false);
            model.name = label + " • display";
            model.localPosition = Vector3.zero;
            model.localScale = Vector3.one;
            // Lay the long local X axis across the table, with the narrow side vertical.
            Bounds bounds = new Bounds();
            bool first = true;
            foreach (var f in model.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!f.sharedMesh) continue;
                f.gameObject.layer = bench.gameObject.layer;
                var renderer = f.GetComponent<MeshRenderer>();
                if (!renderer) continue;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                renderer.receiveShadows = true;
                var b = f.sharedMesh.bounds;
                var matrix = model.worldToLocalMatrix * f.transform.localToWorldMatrix;
                for (int k = 0; k < 8; k++)
                {
                    Vector3 p = matrix.MultiplyPoint3x4(new Vector3(
                        (k&1)==0 ? b.min.x : b.max.x, (k&2)==0 ? b.min.y : b.max.y,
                        (k&4)==0 ? b.min.z : b.max.z));
                    if (first) { bounds = new Bounds(p,Vector3.zero); first = false; }
                    else bounds.Encapsulate(p);
                }
            }
            if (first || bounds.size.x < .001f) { Destroy(model.gameObject); break; }
            float scale = length / bounds.size.x;
            bool flat = bounds.size.y < bounds.size.z;
            float height = flat ? bounds.extents.y : bounds.extents.z;
            model.localRotation = Quaternion.Euler(0,x < 0 ? 8f : 172f,flat ? 0f : 90f);
            model.localScale = Vector3.one * scale;
            model.localPosition = new Vector3(x,.952f + height * scale,0)
                - model.localRotation * (bounds.center * scale);
            // The FBX pivot is not at the centre of the object. Aim at the actual tabletop position.
            var stand = Anchor(bench,label+" pickup",new Vector3(x,1.06f,0));
            model.SetParent(stand,true);
            model.gameObject.SetActive(true);
            weapons.RegisterArmoryGun(label=="Vigil",stand);
            return;
        }
        Debug.LogWarning("HallGate: не найден приклад " + label, this);
    }

    bool CanUseLever()
    {
        var cam = Camera.main;
        if (operatorWeapons && !operatorWeapons.CanPullLever) return false;
        if (!cam || !handle || Cursor.lockState != CursorLockMode.Locked) return false;
        Vector3 delta = handle.position - cam.transform.position;
        if (delta.magnitude > 2.5f || Vector3.Dot(cam.transform.forward, delta.normalized) < .82f) return false;
        return !Physics.Raycast(cam.transform.position, delta.normalized, delta.magnitude - .08f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
    }

    void OnGUI()
    {
        DrawRoute();
        if (!manual || opening || pulling || cleared || PauseMenu.IsPaused || !CanUseLever()) return;
        var style = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.MiddleCenter, fontSize = 17 };
        GUI.Box(new Rect(Screen.width*.5f-112,Screen.height*.5f+35,224,36), "[E]  Потянуть рычаг", style);
    }

    void OnDestroy()
    {
        StopAllCoroutines();
        if (installation) Destroy(installation.gameObject);
        foreach (var mat in finishes) if (mat) Destroy(mat);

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
