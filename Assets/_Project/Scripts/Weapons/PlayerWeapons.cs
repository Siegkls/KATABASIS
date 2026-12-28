using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

[RequireComponent(typeof(Camera), typeof(AudioSource))]
public class PlayerWeapons : MonoBehaviour
{
    [Header("Дочерние объекты Main Camera")]
    [SerializeField] private GameObject _vesper, _tocsin, _vigil;
    [Header("Звук")]
    [SerializeField] private AudioClip _blast, _revolver, _rifle;
    [SerializeField] private AudioClip _open, _load, _lock, _hit;
    [Header("Доставание оружия")]
    [SerializeField] private AudioClip _vesperDraw;
    [SerializeField] private AudioClip _tocsinDraw;
    [SerializeField] private AudioClip _vigilDraw;
    [SerializeField, Range(0,1)] private float _drawVolume=.50f;
    [Header("Vesper")]
    [SerializeField] private AudioClip _vesperReload;
    [SerializeField, Range(0,1)] private float _vesperReloadVolume=.72f;
    [Tooltip("Положительные значения опускают стволы. Только Vesper.")]
    [SerializeField, Range(-4,12)] private float _vesperPitch=8f;
    [SerializeField] private AnimationClip _singleReloadClip;
    [SerializeField] private AudioClip _singleReloadSound;
    [UnityEngine.Serialization.FormerlySerializedAs("_viewOffset")]
    [SerializeField] private Vector3 _vesperOffset=new Vector3(.018f,-.05f,.035f);
    [UnityEngine.Serialization.FormerlySerializedAs("_weaponFov")]
    [SerializeField, Range(40,85)] private float _vesperFov=50f;
    [SerializeField, Range(-15,15)] private float _vesperYaw=-4f;
    [Header("Отдача — Vesper / Tocsin / Vigil")]
    [Tooltip("X = Vesper, Y = Tocsin, Z = Vigil. Подброс в градусах.")]
    [SerializeField] private Vector3 _kickDegrees = new Vector3(3.6f,2.25f,.76f);
    [SerializeField, Range(0,1)] private float _adsKickMultiplier=.56f;
    [Tooltip("Общий множитель подброса прицела. 1 = прежняя отдача.")]
    [SerializeField, Range(0f, 3f)] private float _recoilStrength=1.6f;
    [Header("Новые звуки Vigil и Tocsin")]
    [SerializeField] private bool _useImpactAudio=true;
    [Header("Vigil • выстрелы очереди")]
    [SerializeField] private AudioClip _vigilFire1;
    [SerializeField] private AudioClip _vigilFire2;
    [SerializeField] private AudioClip _vigilFire3;
    [SerializeField] private AudioClip _vigilFire4;
    private readonly AudioClip[] _vigilReports=new AudioClip[4];
    private AudioClip _newVigilReload, _newTocsinReload;
    private int _reportCount, _lastReport=-1;
    private readonly System.Random _audioRandom=new System.Random();
    private Vector2 _rise, _kick;
    // Keep rifle aim separate from the spring used by Vesper and Tocsin.
    private Vector2 _vigilPending, _vigilHeld;
    private float _lastLookElevation;
    private bool _haveLookElevation;
    private Quaternion _beforeKick, _afterKick;
    private bool _hasKick;
    [Header("Tocsin")]
    [SerializeField] private AudioClip _tocsinReload;
    [SerializeField, Range(0,1)] private float _tocsinReloadVolume=.72f;
    [SerializeField] private Vector3 _tocsinOffset=new Vector3(.05f,-.09f,.3f);
    [SerializeField,Range(40,85)] private float _tocsinFov=50f;
    [SerializeField,Range(-5,18)] private float _tocsinPitch=8f;
    [SerializeField,Range(-15,15)] private float _tocsinYaw=-3f;
    [SerializeField, Range(90,300)] private float _tocsinRpm=178f;
    private const int Chambers=8;
    private const int RevolverSlot=1;
    private Transform _drum;
    private Quaternion _drumRest;
    private int _chamber;
    private bool _queuedShot;

    [Header("Vigil")]
    [SerializeField] private AudioClip _vigilReload;
    [SerializeField, Range(0,1)] private float _vigilReloadVolume=.7f;
    private float _readyDelay;
    [SerializeField] private Vector3 _vigilOffset=new Vector3(.054f,-.06f,.026f);
    [SerializeField,Range(40,85)] private float _vigilFov=50f;
    [SerializeField,Range(-5,18)] private float _vigilPitch=8f;
    [SerializeField,Range(-15,15)] private float _vigilYaw=-3f;
    [Header("Vigil • прицеливание")]
    [SerializeField, Range(.07f,.4f)] private float _aimTime=.17f;
    [SerializeField, Range(0,30)] private float _aimZoom=16f;
    [SerializeField, Range(35,65)] private float _aimWeaponFov=48f;
    [SerializeField, Range(0,3)] private float _vigilKick=1.15f;
    [SerializeField, Range(0,1)] private float _aimKickScale=.28f;
    private Transform _eyeAds, _aheadAds, _skyAds;
    private float _aimProgress, _aim, _baseFov, _lastFov;
    private bool _changingFov;
    private Transform _rightCell;
    private Vector3 _cellPos, _cellScale;
    private Quaternion _cellRotation;
    private bool SingleReload => _index==0 && _state==State.Reload && _ammo[0]==1;
    private bool _customReload;
    [Header("Настройки")]
    [SerializeField] private LayerMask _hitMask = Physics.DefaultRaycastLayers;
    [SerializeField] private bool _autoReload = true;
    [SerializeField] private bool _showHud = true;
    [SerializeField] private Light _flash;

    private enum State { Equip, Ready, Fire, Reload, Holster }
    private State _state;
    private readonly int[] _capacity = { 2, Chambers, 24 };
    private readonly int[] _ammo = { 2, Chambers, 24 };
    private readonly int[] _damage = { 10, 70, 24 };
    private readonly float[] _interval = { .29f, 60f/178f, .105f };
    private readonly float[] _reloadTime = { 1.4f, 47f/30f, 49f/30f };
    private readonly string[] _labels = { "VESPER", "TOCSIN", "VIGIL" };
    private readonly AnimationClip[] _takes = new AnimationClip[3];
    private readonly Vector3[] _offset = new Vector3[3];
    private readonly Quaternion[] _rotation = new Quaternion[3];
    private GameObject[] _guns;
    private AudioClip[] _shots;
    private InputAction _fire, _alt, _reload, _prev, _next;
    private CharacterController _player;
    private AudioSource _audio;
    [Header("Звук боя")]
    [SerializeField] private bool _useCombatSounds = true;
    private AudioClip _singleBlast, _doubleBlast, _metalImpact;
    private readonly AudioClip[] _heavyShots = new AudioClip[2];
    private readonly AudioClip[] _burstShots = new AudioClip[4];
    private int _lastBurst = -1, _heavyIndex;
    private AudioSource _tocsinReport;
    [SerializeField, Range(0f,1f)] private float _tocsinReportVolume=.64f;
    private int _index, _wanted;
    private bool _awakeningLoadout, _awaitingPickup, _firstPickup;
    private GameObject _pickup;
    private const float PickupDuration=1.65f;

    public void BeginAwakeningPickup(Vector3 position, Quaternion rotation)
    {
        if (!_awakeningLoadout || !_awaitingPickup || _pickup || !_guns[RevolverSlot]) return;
        _pickup=new GameObject("TOCSIN • corridor pickup");
        _pickup.transform.SetPositionAndRotation(position,rotation);
        // Reuse the imported Tocsin model and its original materials.
        GameObject model=Instantiate(_guns[RevolverSlot],_pickup.transform,false);
        model.name="Tocsin world model";
        model.transform.localPosition=Vector3.zero;
        model.transform.localRotation=Quaternion.Euler(0,0,90)*_rotation[RevolverSlot];
        foreach (var behaviour in model.GetComponentsInChildren<Behaviour>(true)) behaviour.enabled=false;
        foreach (var collider in model.GetComponentsInChildren<Collider>(true)) collider.enabled=false;
        foreach (var body in model.GetComponentsInChildren<Rigidbody>(true)) { body.isKinematic=true; body.detectCollisions=false; }
        // FBX mesh objects: Bell, Crown, Eclipse, Oxblood. Arms are separate.
        foreach (var mesh in model.GetComponentsInChildren<Renderer>(true)) {
            string name=mesh.gameObject.name;
            mesh.enabled=name=="Bell" || name=="Crown" || name=="Eclipse" || name=="Oxblood";
            mesh.shadowCastingMode=ShadowCastingMode.On;
            mesh.receiveShadows=true;
            mesh.gameObject.layer=_pickup.layer;
        }
        model.SetActive(true);
        Bounds bounds=new Bounds(); bool found=false;
        foreach (var mesh in model.GetComponentsInChildren<Renderer>(true)) {
            if (!mesh.enabled) continue;
            if (!found) { bounds=mesh.bounds; found=true; } else bounds.Encapsulate(mesh.bounds);
        }
        if (found) {
            float size=Mathf.Max(bounds.size.x,bounds.size.y,bounds.size.z);
            if (size>.0001f) model.transform.localScale*=.32f/size;
            found=false;
            foreach (var mesh in model.GetComponentsInChildren<Renderer>(true)) {
                if (!mesh.enabled) continue;
                if (!found) { bounds=mesh.bounds; found=true; } else bounds.Encapsulate(mesh.bounds);
            }
            model.transform.position+=position-bounds.center;
            _pickup.transform.position+=Vector3.up*(bounds.extents.y+.015f);
        } else Debug.LogError("TOCSIN: world model meshes not found",this);
        // World pickup uses existing corridor lighting only.
    }
    // All guns remain available in TestArena. Awakening grants each slot individually.
    readonly bool[] _owned = new bool[3];
    readonly Transform[] _stands = new Transform[3];

    public void RegisterArmoryGun(bool rifle, Transform stand)
    {
        int slot=rifle ? 2 : 0;
        if (_awakeningLoadout && !_owned[slot]) _stands[slot]=stand;
    }

    int PickupInSight()
    {
        if (!_awakeningLoadout || _punching || (!_awaitingPickup && _state!=State.Ready)
            || Cursor.lockState!=CursorLockMode.Locked || PauseMenu.IsPaused || Time.timeScale<=0)
            return -1;

        int best=-1;
        float score=-1f;
        for(int i=0;i<3;i++)
        {
            if (_owned[i] || !_guns[i]) continue;
            Transform point=i==RevolverSlot ? (_pickup ? _pickup.transform : null) : _stands[i];
            if (!point) continue;
            Vector3 delta=point.position-transform.position;
            float distance=delta.magnitude;
            if (distance>2.3f || distance<.01f) continue;
            float aim=Vector3.Dot(transform.forward,delta/distance);
            if (aim<(i==RevolverSlot ? .55f : .89f) || aim<=score) continue;
            if (Physics.Raycast(transform.position,delta/distance,Mathf.Max(0,distance-.05f),
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)) continue;
            best=i;
            score=aim;
        }
        return best;
    }

    bool TickPickup()
    {
        if (!_awakeningLoadout) return false;
        var action=InputSystem.actions.FindAction("Player/Interact");
        if (!(action!=null && action.WasPressedThisFrame()) &&
            !(Keyboard.current!=null && Keyboard.current.eKey.wasPressedThisFrame)) return false;
        int slot=PickupInSight();
        if (slot<0) return false;
        if (slot==RevolverSlot) { Destroy(_pickup); _pickup=null; }
        else { Destroy(_stands[slot].gameObject); _stands[slot]=null; }
        _owned[slot]=true;
        _wanted=slot;
        _queuedShot=false;
        if (_awaitingPickup)
        {
            _awaitingPickup=false;
            _firstPickup=slot==RevolverSlot;
            _index=slot;
            _guns[slot].SetActive(true);
            Enter(State.Equip);
        }
        else Enter(State.Holster);
        Animate();
        return true;
    }

    private float _time, _walkTime, _marker, _lightTime;
    private bool _double;
    [Header("Оружие в кадре")]
    [SerializeField, Range(0,2)] private float _bobAmount=1;
    [SerializeField, Range(0,.5f)] private float _runDelay=.18f;
    [SerializeField, Range(.03f,.5f)] private float _blendIn=.16f;
    [SerializeField, Range(.03f,.5f)] private float _blendOut=.22f;
    [SerializeField, Range(.6f,2)] private float _hudScale=1;
    [Header("Текстуры по имени материала")]
    [SerializeField] private Texture2D _bronze;
    [SerializeField] private Texture2D _carbon;
    [SerializeField] private Texture2D _gunmetal;
    [SerializeField] private Texture2D _ink;
    [SerializeField] private Texture2D _oxblood;
    [SerializeField] private Texture2D _porcelain;
    [SerializeField] private Texture2D _rim;
    [Tooltip("Необязательно. Материал URP/Lit для включения шейдера в сборку.")]
    [SerializeField] private Material _litTemplate;
    private readonly System.Collections.Generic.Dictionary<string,Material> _finishes=new();
    private Transform _view;
    private Camera _cam;
    private float _moving, _running, _fastTime, _phase, _moveVel, _runVel;
    private GUIStyle _title, _digits;
    private static readonly Color Gold=new Color(1,.62f,.19f);
    private static readonly Color Ivory=new Color(1,.94f,.81f);

    private void Finish(string key,Texture2D map,float metal,float smooth)
    {
        if (!map) return;
        Shader shader=_litTemplate ? _litTemplate.shader : Shader.Find("Universal Render Pipeline/Lit");
        if (!shader) { Debug.LogWarning("Назначь Lit Template (URP/Lit).",this); return; }
        Material mat=new Material(shader);
        mat.name=key;
        mat.SetTexture("_BaseMap",map);
        mat.SetColor("_BaseColor",Color.white);
        mat.SetFloat("_Metallic",metal);
        mat.SetFloat("_Smoothness",smooth);
        _finishes.Add(key,mat);
    }

    private void SetupView()
    {
        _cam=GetComponent<Camera>();
        _cam.nearClipPlane=Mathf.Min(_cam.nearClipPlane,.08f);
        _view=new GameObject("Weapon View").transform;
        _view.SetParent(transform,false);
        Finish("Bronze",_bronze,.54f,.42f);
        Finish("Carbon",_carbon,.12f,.28f);
        Finish("Gunmetal",_gunmetal,.48f,.38f);
        Finish("Ink",_ink,.05f,.24f);
        Finish("Oxblood",_oxblood,.15f,.31f);
        Finish("Porcelain",_porcelain,.08f,.39f);
        Finish("Rim",_rim,.6f,.46f);
        foreach (GameObject gun in _guns) {
            if (!gun) continue;
            gun.transform.SetParent(_view,false);
            foreach (Renderer mesh in gun.GetComponentsInChildren<Renderer>(true)) {
                Material[] slots=mesh.sharedMaterials;
                for (int j=0;j<slots.Length;j++) {
                    if (!slots[j]) continue;
                    string key=slots[j].name.Replace(" (Instance)","").Split('.')[0].Trim();
                    if (_finishes.TryGetValue(key,out Material finish)) slots[j]=finish;
                }
                mesh.sharedMaterials=slots;
            }
        }
        if (_finishes.Count<7) Debug.LogWarning("PlayerWeapons: назначено текстур "+_finishes.Count+" из 7.",this);
    }

    private void OnDestroy()
    {
        if (_pickup) Destroy(_pickup);
        foreach (Material mat in _finishes.Values) if (mat) Destroy(mat);
    }

    private bool _lastCaptured;

    private void Awake()
    {
        _guns = new[] { _vesper, _tocsin, _vigil };
        _shots = new[] { _blast, _revolver, _rifle };
        _player = GetComponentInParent<CharacterController>();
        _audio = GetComponent<AudioSource>();
        var reportObject=new GameObject("TOCSIN Report");
        reportObject.transform.SetParent(transform,false);
        _tocsinReport=reportObject.AddComponent<AudioSource>();
        _tocsinReport.playOnAwake=false;
        _tocsinReport.spatialBlend=0f;
        _tocsinReport.bypassReverbZones=true;
        _tocsinReport.outputAudioMixerGroup=_audio.outputAudioMixerGroup;
        _tocsinReport.volume=_audio.volume;
        _tocsinReport.priority=70;
        _singleBlast=Resources.Load<AudioClip>("KatCombat/Vesper");
        _doubleBlast=Resources.Load<AudioClip>("KatCombat/VesperPair");
        _metalImpact=Resources.Load<AudioClip>("KatCombat/Gauntlet");
        for (int i=0;i<_heavyShots.Length;i++) _heavyShots[i]=Resources.Load<AudioClip>("KatCombat/Tocsin"+i);
        for (int i=0;i<_burstShots.Length;i++) _burstShots[i]=Resources.Load<AudioClip>("KatCombat/Vigil"+i);
        if (!_vesperDraw) _vesperDraw=Resources.Load<AudioClip>("WeaponAudio/VesperDraw");
        if (!_tocsinDraw) _tocsinDraw=Resources.Load<AudioClip>("WeaponAudio/TocsinDraw");
        if (!_vigilDraw) _vigilDraw=Resources.Load<AudioClip>("WeaponAudio/VigilDraw");
        if (!_vigilReload) _vigilReload=Resources.Load<AudioClip>("WeaponAudio/VigilReload");
        const string folder="WeaponAudio/Impact/";
        _newTocsinReload=Resources.Load<AudioClip>(folder+"TocsinReload");
        _newVigilReload=Resources.Load<AudioClip>(folder+"VigilReload");
        AudioClip[] manual = { _vigilFire1, _vigilFire2, _vigilFire3, _vigilFire4 };
        for (int i=0; i<manual.Length; i++) {
            AudioClip report=manual[i];
            if (!report) report=Resources.Load<AudioClip>(folder+"VigilFire"+(i+1));
            if (report && System.Array.IndexOf(_vigilReports,report)<0)
                _vigilReports[_reportCount++]=report;
        }
        if (_vigil && _useImpactAudio && _reportCount==0)
            Debug.LogWarning("Vigil: назначь Vigil Fire 1–4 в Player Weapons. Пока используется Rifle.",this);
#if UNITY_EDITOR
        else if (_vigil && _useImpactAudio)
            Debug.Log($"Vigil: вариантов выстрела {_reportCount}/4",this);
#endif
        var actions = InputSystem.actions;
        _fire = actions.FindAction("Player/Fire", true);
        _alt = actions.FindAction("Player/AltFire", true);
        _reload = actions.FindAction("Player/Reload", true);
        _prev = actions.FindAction("Player/Previous", true);
        _next = actions.FindAction("Player/Next", true);
        if (_flash) _flash.enabled = false;
        _index = -1;
        for (int i=0; i<3; i++) {
            if (!_guns[i]) continue;
            if (!Prepare(i)) { enabled=false; return; }
            if (_index < 0) _index=i;
        }
        if (_index<0) { Debug.LogError("PlayerWeapons: назначь хотя бы одну модель из Hierarchy.",this);enabled=false;return; }
        if (_vesper && (!_singleReloadClip || Mathf.Abs(_singleReloadClip.length-1.4f)>.06f || !_singleReloadSound))
            Debug.LogWarning("Vesper: назначь Single Reload Clip (1.4 с) и Single Reload Sound. Без клипа хват останется стандартным, без звука дозарядка будет тихой.",this);
        if (_vigil && !(_eyeAds && _aheadAds && _skyAds))
            Debug.LogWarning("Нет меток ADS. Проверь обновлённый Vigil.fbx и отключи Optimize Game Objects.",this);
        if (_tocsin && !_drum)
            Debug.LogWarning("Tocsin: не найден Eclipse. Проверь иерархию модели.",this);
        SetupView();
        PreparePunch();
        _awakeningLoadout=GetComponentInParent<AwakeningIntro>()!=null && _guns[RevolverSlot]!=null;
        if (_awakeningLoadout) {
            _awaitingPickup=true; _index=_wanted=RevolverSlot; return;
        }
        _wanted=_index;
        _guns[_index].SetActive(true);
        Enter(State.Equip);
        Animate();
    }

    private bool Prepare(int i)
    {
        GameObject gun = _guns[i];
        if (gun.transform.parent!=transform) {
            Debug.LogError(gun.name+" должен быть дочерним объектом Main Camera.",this);return false;
        }
        Animation legacy = gun.GetComponent<Animation>();
        if (legacy) {
            legacy.enabled=false;
            _takes[i]=legacy.clip;
            foreach (AnimationState s in legacy)
                if (s.clip && (!_takes[i] || s.clip.length>_takes[i].length)) _takes[i]=s.clip;
        }
        if (!_takes[i] || Mathf.Abs(_takes[i].length-8.3f)>.06f) {
            Debug.LogError(gun.name+": проверь Rig → Legacy, Import Animation и полный клип 8.3 с.",gun);return false;
        }
        Transform eye=null, ahead=null, sky=null;
        foreach (Transform t in gun.GetComponentsInChildren<Transform>(true)) {
            if (i==RevolverSlot && t.name=="Eclipse") {
                _drum=t;
                _drumRest=t.localRotation;
            }
            if (i==2) {
                if (t.name=="ADS_Eye") _eyeAds=t;
                if (t.name=="ADS_Ahead") _aheadAds=t;
                if (t.name=="ADS_Sky") _skyAds=t;
            }
            if (i==0 && t.name=="Cell_R") _rightCell=t;
            if (t.name=="VR_Eye") eye=t;
            if (t.name=="VR_Ahead") ahead=t;
            if (t.name=="VR_Sky") sky=t;
        }
        if (!eye || !ahead || !sky) {Debug.LogError("Нужна модель из текущей папки Models.",gun);return false;}
        Transform root=gun.transform;
        Vector3 origin=root.InverseTransformPoint(eye.position);
        Vector3 forward=root.InverseTransformPoint(ahead.position)-origin;
        Vector3 up=root.InverseTransformPoint(sky.position)-origin;
        _rotation[i]=Quaternion.Inverse(Quaternion.LookRotation(forward,up));
        root.localScale=Vector3.one/forward.magnitude;
        _offset[i]=-(_rotation[i]*origin)/forward.magnitude;
        foreach(var mesh in gun.GetComponentsInChildren<Renderer>(true)) {
            mesh.shadowCastingMode=ShadowCastingMode.Off;
            if (mesh is SkinnedMeshRenderer skin) skin.updateWhenOffscreen=true;
        }
        if (i==0 && _rightCell) {
            _takes[0].SampleAnimation(gun,0);
            _cellPos=_rightCell.localPosition;
            _cellRotation=_rightCell.localRotation;
            _cellScale=_rightCell.localScale;
        }
        gun.SetActive(false);
        return true;
    }

    private void Enter(State state)
    {
        _state=state;
        _time=0f;
        if (state==State.Equip) {
            AudioClip draw=_index==0 ? _vesperDraw : _index==RevolverSlot ? _tocsinDraw : _vigilDraw;
            Sound(draw,_drawVolume);
        }
        if (state!=State.Ready) {
            _moving=_running=_moveVel=_runVel=_fastTime=0f;
            _readyDelay=state==State.Fire ? .13f : .07f;
        }
    }
    private void Sound(AudioClip clip,float volume) {if (clip) _audio.PlayOneShot(clip,volume);}
    private void StopAim()
    {
        if (_changingFov && _cam && Mathf.Abs(_cam.fieldOfView-_lastFov)<.01f)
            _cam.fieldOfView=_baseFov;
        _changingFov=false;
        _aimProgress=_aim=0;
    }

    // Older PlayerMovement versions still call this method.
    public Vector3 ConsumeRecoil(float dt) => Vector3.zero;

    private void AddRecoil(bool dual)
    {
        float power=dual ? 1.8f : 1f;
        float angle=Mathf.Max(0f,_kickDegrees[_index])*_recoilStrength*power*(_index==2?Mathf.Lerp(1f,_adsKickMultiplier,_aim):1f);
        Vector2 impulse=new Vector2(angle,Random.Range(-.17f,.17f)*angle);
        if (_index==2) _vigilPending+=impulse;
        else _rise+=impulse;
    }

    private void RemoveKick()
    {
        if (_hasKick && transform.localRotation.Equals(_afterKick))
            transform.localRotation=_beforeKick;
        _hasKick=false;
    }

    private void Update() { RemoveKick();
        if (PauseMenu.IsPaused)
            return;
    
     }

    private void ApplyKick(float dt)
    {
        // Aim is displaced before Shoot reads transform.forward.
        float a=Mathf.Exp(-42f*dt), b=Mathf.Exp(-5f*dt);
        _kick=_kick*b+_rise*(42f/37f)*(b-a);
        _rise*=a;
        float elevation=Mathf.Asin(Mathf.Clamp(transform.forward.y,-1f,1f))*Mathf.Rad2Deg;

        // Only manual downward look near the lower limit consumes the offset.
        // This leaves room to look down after sustained fire with a clamped FPS camera.
        if (_haveLookElevation && elevation<_lastLookElevation && elevation < -45f) {
            float down=Mathf.Min(-45f,_lastLookElevation)-elevation;
            float oldRoom=Mathf.Clamp(_lastLookElevation+75f,1f,30f);
            _vigilHeld.x*=1f-Mathf.Clamp01(down/oldRoom);
        }
        _lastLookElevation=elevation;
        _haveLookElevation=true;

        // Integrate the rifle impulse once. No spring decay, even on reload or ADS exit.
        Vector2 step=_vigilPending*(1f-a);
        _vigilPending*=a;
        if (_vigilPending.sqrMagnitude<1e-10f) {
            step+=_vigilPending;
            _vigilPending=Vector2.zero;
        }
        _vigilHeld+=step;
        float room=Mathf.Max(0f,89f-elevation);
        _vigilHeld.x=Mathf.Min(_vigilHeld.x,room);

        Vector2 total=_vigilHeld+_kick;
        if (total.sqrMagnitude<.0000001f) return;
        _beforeKick=transform.localRotation;
        float up=Mathf.Min(total.x,room);
        transform.localRotation=Quaternion.AngleAxis(_vigilHeld.y,Vector3.up)*_beforeKick*Quaternion.Euler(-up,_kick.y,0f);
        _afterKick=transform.localRotation;
        _hasKick=true;
    }

    private void OnDisable()
    {
        EndPunch();
        RemoveKick();
        _rise=_kick=Vector2.zero;
        _vigilPending=_vigilHeld=Vector2.zero;
        _haveLookElevation=false;
        _queuedShot=false;
        if (_flash) _flash.enabled=false;
        StopAim();
    }

    private void UpdateAim(float dt)
    {
        if (_index!=2 || !_eyeAds || !_aheadAds || !_skyAds) { StopAim(); return; }
        bool held=(_state==State.Ready || _state==State.Fire) && _alt.IsPressed();
        float duration=held ? _aimTime : Mathf.Min(.14f,_aimTime);
        _aimProgress=Mathf.MoveTowards(_aimProgress,held ? 1f : 0f,dt/Mathf.Max(.01f,duration));
        _aim=Mathf.SmoothStep(0f,1f,_aimProgress);
        if (_aim<=0f) { StopAim(); return; }
        if (!_changingFov || Mathf.Abs(_cam.fieldOfView-_lastFov)>.01f)
            _baseFov=_cam.fieldOfView;
        _lastFov=_baseFov-Mathf.Min(_aimZoom,Mathf.Max(0f,_baseFov-30f))*_aim;
        _cam.fieldOfView=_lastFov;
        _changingFov=true;
    }

    private void VigilPose(Transform root,ref Vector3 pos,ref Quaternion rot)
    {
        if (_aim>0f) {
            // Animated markers are in the same model space as the sight.
            Vector3 eye=root.InverseTransformPoint(_eyeAds.position);
            Vector3 forward=root.InverseTransformPoint(_aheadAds.position)-eye;
            Vector3 up=root.InverseTransformPoint(_skyAds.position)-eye;
            Quaternion sight=Quaternion.Inverse(Quaternion.LookRotation(forward,up));
            Vector3 localEye=Vector3.Scale(root.localScale,eye);
            Vector3 start=pos+rot*localEye;
            rot=Quaternion.Slerp(rot,sight,_aim);
            pos=Vector3.Lerp(start,Vector3.zero,_aim)-rot*localEye;
        }
        if (_state!=State.Fire) return;
        float u=Mathf.Clamp01(_time/_interval[2]);
        float pulse=u<.2f ? Mathf.SmoothStep(0,1,u/.2f) : 1-Mathf.SmoothStep(0,1,(u-.2f)/.8f);
        float kick=pulse*_vigilKick*Mathf.Lerp(1f,_aimKickScale,_aim);
        Quaternion rise=Quaternion.AngleAxis(-kick,Vector3.right);
        Vector3 pivot=Vector3.Lerp(new Vector3(.11f,-.1f,.28f),Vector3.zero,_aim);
        pos=pivot+rise*(pos-pivot)+Vector3.back*(.009f*kick);
        rot=rise*rot;
    }

    // Apply after SampleAnimation so the FBX cannot overwrite the cylinder.
    private void AnimateDrum()
    {
        if (!_drum || _index!=RevolverSlot) return;
        if (_state==State.Reload) {
            // Preserve the baked hand tilt. Reset the index while the drum is out of frame.
            if (_time<23f/30f)
                _drum.localRotation*=Quaternion.AngleAxis(_chamber*360f/Chambers,Vector3.right);
            return;
        }
        float step=360f/Chambers;
        float angle=_chamber*step;
        if (_state==State.Fire) {
            float turn=Mathf.SmoothStep(0f,1f,Mathf.Clamp01(_time/.11f));
            float settle=Mathf.SmoothStep(0f,1f,Mathf.Clamp01((_time-.11f)/.045f));
            angle+=step*(turn-1f)+1.8f*(turn-settle);
        }
        _drum.localRotation=_drumRest*Quaternion.AngleAxis(angle,Vector3.right);
    }

    bool _usingLever;
    public bool CanPullLever => isActiveAndEnabled && !_usingLever && !_punching &&
        (_awaitingPickup || _state==State.Ready) && !PenitentHealth.PlayerDead;

    public void SetLeverUse(bool active)
    {
        _usingLever=active;
        _queuedShot=false;
        if (active)
        {
            RemoveKick();
            StopAim();
            if (_flash) _flash.enabled=false;
        }
        else LowerForLever(0f);
    }

    public void LowerForLever(float amount)
    {
        if (_view) _view.localPosition=new Vector3(.1f,-1.15f,0)*amount;
    }

    private void LateUpdate()
    {
        if (_usingLever) return;
        float dt=Time.deltaTime;
        bool captured=!PauseMenu.IsPaused && Cursor.lockState==CursorLockMode.Locked && dt>0 && Application.isFocused;
        if (!captured || !_lastCaptured) {
            if (!captured) StopAim();
            // Pause freezes aim and the recoil clock.
            ApplyKick(0f);
            _queuedShot=false;
            _lastCaptured=captured;
            if (_flash) _flash.enabled=false;
            return;
        }
        ApplyKick(dt);
        _lightTime-=dt; _marker-=dt;
        if (TickPunch(dt)) return;
        if (TickPickup() || _awaitingPickup) return;
        float old=_time; _time+=dt;
        float carry=0f;
        bool pressed=_fire.WasPressedThisFrame();
        if (_index==RevolverSlot && _state==State.Fire && pressed &&
            _ammo[RevolverSlot]>0 && _time>=_interval[RevolverSlot]-.055f)
            _queuedShot=true;
        int direction=_next.WasPressedThisFrame()?1:_prev.WasPressedThisFrame()?-1:0;
        if (direction!=0) {
            for(int j=0;j<3;j++) {
                _wanted=(_wanted+direction+3)%3;
                if (_guns[_wanted] && (!_awakeningLoadout || _owned[_wanted])) break;
            }
        }

        switch (_state) {
            case State.Equip:
                if (_time>=(_firstPickup?PickupDuration:14f/30)) { _firstPickup=false; Enter(State.Ready); }
                break;
            case State.Fire:
                if (_time>=_interval[_index]) {
                    if (_index==RevolverSlot && _queuedShot)
                        carry=Mathf.Clamp(_time-_interval[_index],0f,.033f);
                    Enter(State.Ready);
                }
                break;
            case State.Holster:
                if (_time>=.3f) {
                    _guns[_index].SetActive(false);
                    _index=_wanted; _guns[_index].SetActive(true); Enter(State.Equip);
                }
                break;
            case State.Reload:
                float length=_reloadTime[_index];
                if (_index==RevolverSlot) {
                    if (!_customReload && old<11f/30f && _time>=11f/30f) Sound(_open,.48f);
                    if (!_customReload && old<31f/30f && _time>=31f/30f) Sound(_load,.58f);
                    if (!_customReload && old<35f/30f && _time>=35f/30f) Sound(_lock,.65f);
                    if (_time>=length) _chamber=0;
                }
                else if (!_customReload && old<length*.57f && _time>=length*.57f) Sound(_load,.55f);
                if (_index!=RevolverSlot && !_customReload && old<length*.84f && _time>=length*.84f) Sound(_lock,.55f);
                if (_time>=length) { _ammo[_index]=_capacity[_index];Enter(State.Ready); }
                break;
        }
        if (_state==State.Ready) {
            bool dual=_index==0 && _alt.WasPressedThisFrame() && _ammo[0]==2;
            bool shot=(_index==2?_fire.IsPressed():pressed) || dual ||
                      (_index==RevolverSlot && _queuedShot);
            _queuedShot=false;
            if (_wanted!=_index) Enter(State.Holster);
            else if ((_ammo[_index]==0 && _autoReload) ||
                     (_ammo[_index]<_capacity[_index] && _reload.WasPressedThisFrame())) {
                Enter(State.Reload);
                AudioClip sound=_index==2 ? _vigilReload : _index==RevolverSlot ? _tocsinReload :
                    (SingleReload ? _singleReloadSound : _vesperReload);
                if (_useImpactAudio) {
                    if (_index==2 && _newVigilReload) sound=_newVigilReload;
                    if (_index==RevolverSlot && _newTocsinReload) sound=_newTocsinReload;
                }
                _customReload = (_index==0 && (SingleReload || sound!=null)) ||
                    (_index!=0 && sound!=null);
                if (_customReload) Sound(sound,_index==2 ? _vigilReloadVolume : _index==RevolverSlot ? _tocsinReloadVolume : _vesperReloadVolume);
                else if (_index!=RevolverSlot) Sound(_open,.44f);
            } else if (shot && _ammo[_index]>0) {
                Shoot(dual);
                _time=carry;
            }
        }
        if (_flash) _flash.enabled=_lightTime>0;
        Animate();
    }

    private AudioClip CombatClip(bool dual)
    {
        if (!_useCombatSounds) return null;
        if (_index==0) return dual ? _doubleBlast : _singleBlast;
        if (_index==RevolverSlot) return _heavyShots[_heavyIndex++ & 1];
        int i=_audioRandom.Next(_lastBurst<0 ? _burstShots.Length : _burstShots.Length-1);
        if (_lastBurst>=0 && i>=_lastBurst) i++;
        _lastBurst=i;
        return _burstShots[i];
    }

    private AudioClip ShotClip()
    {
        if (_index!=2 || !_useImpactAudio || _reportCount==0)
            return _shots[_index] ? _shots[_index] : _blast;
        if (_reportCount==1) return _vigilReports[0];
        int i=_audioRandom.Next(_lastReport<0 ? _reportCount : _reportCount-1);
        if (_lastReport>=0 && i>=_lastReport) i++;
        _lastReport=i;
        return _vigilReports[i];
    }

    [Header("Кулак CUSTOS")]
    [SerializeField, Min(1)] int _punchDamage = 60;
    [SerializeField, Range(.5f, 3f)] float _punchReach = 1.85f;
    const float Contact = 13f/60f, PunchDuration = 32f/60f;
    InputAction _melee;
    Transform _punchView;
    GameObject _fist;
    AnimationClip _strike;
    AudioClip _swing, _impact;
    float _punchTime;
    bool _punching;

    void PreparePunch()
    {
        _melee = InputSystem.actions.FindAction("Player/Melee");
        var prefab = Resources.Load<GameObject>("CustosPunch");
        if (!prefab) { Debug.LogWarning("Нет CustosPunch.fbx", this); return; }
        _punchView = new GameObject("Punch View").transform;
        _punchView.SetParent(transform,false);
        _fist = Instantiate(prefab, _punchView, false);
        _fist.SetActive(false);
        var anim = _fist.GetComponent<Animation>();
        if (anim)
        {
            anim.enabled = false;
            _strike = anim.clip;
            foreach (AnimationState take in anim)
                if (take.clip && (!_strike || take.clip.length > _strike.length)) _strike = take.clip;
        }
        Transform root = _fist.transform;
        var eye = root.Find("Eye");
        var front = root.Find("Forward");
        var sky = root.Find("Sky");
        if (!_strike || !eye || !front || !sky)
        {
            Debug.LogError("CustosPunch: проверь импорт Legacy и метки камеры.", this);
            _strike = null;
            return;
        }
        Vector3 axis = front.localPosition - eye.localPosition;
        root.localRotation = Quaternion.Inverse(Quaternion.LookRotation(axis,sky.localPosition-eye.localPosition));
        root.localScale = Vector3.one / axis.magnitude;
        root.localPosition = -(root.localRotation * eye.localPosition) / axis.magnitude;
        StyleGauntlet(root);
        _swing = Resources.Load<AudioClip>("CustosSwing");
        _impact = Resources.Load<AudioClip>("CustosImpact");
    }

    public void StyleGauntlet(Transform root)
    {
        // Reuse the equipped gauntlet's finishes by name, independent of material slot order.
        var palette = new System.Collections.Generic.Dictionary<string,Material>();
        foreach (var skin in _view.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            foreach (var mat in skin.sharedMaterials)
                if (mat) palette[mat.name.Split('.')[0].Replace(" (Instance)","")] = mat;
        foreach (var mesh in root.GetComponentsInChildren<Renderer>(true))
        {
            var slots = mesh.sharedMaterials;
            for (int i=0; i<slots.Length; i++)
            {
                if (!slots[i]) continue;
                string key = slots[i].name.Split('.')[0];
                if (_finishes.TryGetValue(key,out var finish) || palette.TryGetValue(key,out finish))
                    slots[i] = finish;
            }
            mesh.sharedMaterials = slots;
            mesh.shadowCastingMode = ShadowCastingMode.Off;
            if (mesh is SkinnedMeshRenderer skin) skin.updateWhenOffscreen = true;
        }
    }

    bool TickPunch(float dt)
    {
        if (!_punching)
        {
            if (!_strike || (!_awaitingPickup && _state!=State.Ready && _state!=State.Fire)) return false;
            bool pressed = _melee != null ? _melee.WasPressedThisFrame()
                : Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame;
            if (!pressed) return false;
            _punching = true;
            _punchTime = 0;
            _queuedShot = false;
            _fist.SetActive(true);
            _lightTime = 0;
            if (_flash) _flash.enabled = false;
            Sound(_swing,.57f);
        }
        float previous = _punchTime;
        _punchTime += dt;
        if (previous < Contact && _punchTime >= Contact) PunchContact();
        if (_punchTime >= PunchDuration)
        {
            EndPunch();
            if (!_awaitingPickup) { Enter(State.Ready); Animate(); }
            return true;
        }
        float u = _punchTime / PunchDuration;
        float hide = Mathf.SmoothStep(0,1,Mathf.Clamp01(u/.17f)) *
                     Mathf.SmoothStep(0,1,Mathf.Clamp01((1-u)/.24f));
        _view.localPosition = new Vector3(.16f,-.94f,0)*hide;
        if (u>.15f) StopAim();
        float depth = Mathf.Tan(27f*Mathf.Deg2Rad)/Mathf.Tan(_cam.fieldOfView*.5f*Mathf.Deg2Rad);
        _punchView.localScale = new Vector3(1,1,depth);
        _strike.SampleAnimation(_fist,u*_strike.length);
        return true;
    }

    void EndPunch()
    {
        if (!_punching) return;
        _punching = false;
        if (_fist) _fist.SetActive(false);
        if (_view) _view.localPosition = Vector3.zero;
    }

    void PunchContact()
    {
        // A small fan of sight lines makes close hits forgiving without hitting through cover.
        Vector3 origin = transform.position;
        for (int i=0; i<=8; i++)
        {
            float angle = i*Mathf.PI/4f;
            Vector3 direction = transform.forward;
            if (i>0) direction = (direction + .145f*(transform.right*Mathf.Cos(angle)
                                               + transform.up*Mathf.Sin(angle))).normalized;
            if (!Physics.Raycast(origin,direction,out var hit,_punchReach,_hitMask,QueryTriggerInteraction.Ignore))
                continue;
            var target = hit.collider.GetComponentInParent<IShotReceiver>();
            if (target == null || (_player && hit.collider.transform.IsChildOf(_player.transform))) continue;
            target.ReceiveShot(_punchDamage,hit.point,direction);
            _marker = .15f;
            Sound(_useCombatSounds && _metalImpact ? _metalImpact : (_impact ? _impact : _hit),.86f);
            return;
        }
    }

    private void Shoot(bool dual)
    {
        if (_index==RevolverSlot) {
            _interval[RevolverSlot]=60f/Mathf.Clamp(_tocsinRpm,90f,300f);
            _chamber=(_chamber+1)%Chambers;
        }
        Enter(State.Fire);_double=dual;
        _ammo[_index]-=dual?2:1;
        _lightTime=.05f;
        AudioClip report=CombatClip(dual);
        if (!report) report=ShotClip();
        if (_index==RevolverSlot && _tocsinReport && report) {
            _tocsinReport.pitch=UnityEngine.Random.Range(.96f,1.055f);
            _tocsinReport.PlayOneShot(report,_tocsinReportVolume*UnityEngine.Random.Range(.94f,1.04f));
        } else Sound(report,dual ? .92f:.64f);
        Penitent.EmitNoise(transform.position, Penitent.NoiseType.Gunshot);
        int count=_index==0?(dual?24:12):1;
        bool contact=false;
        for(int p=0;p<count;p++) {
            Vector2 spread=p==0?Vector2.zero:Random.insideUnitCircle*.07f;
            Vector3 direction=(transform.forward+transform.right*spread.x+transform.up*spread.y).normalized;
            if(!Physics.Raycast(transform.position,direction,out RaycastHit hit,150,_hitMask,QueryTriggerInteraction.Ignore)) continue;
            var target=hit.collider.GetComponentInParent<IShotReceiver>();
            if(target==null) continue;
            target.ReceiveShot(_damage[_index],hit.point,direction);
            contact=true;
        }
        AddRecoil(dual);
        if(contact) { _marker=.12f; Sound(_hit,.24f); }
    }

    private void Animate()
    {
        float frame=0,drop=0;
        switch (_state) {
            case State.Equip: frame=150+14*Mathf.SmoothStep(0,1,Mathf.Clamp01(_time/(_firstPickup ? .65f:14f/30)));break;
            case State.Holster: frame=240+Mathf.Min(9,_time*30);break;
            case State.Fire:
                frame=170+8*Mathf.Clamp01(_time/_interval[_index]);
                if (_double) drop=-.025f*Mathf.Sin(Mathf.PI*(frame-170)/8);
                break;
            case State.Reload:
                float u=Mathf.Clamp01(_time/_reloadTime[_index]);
                if (_index==0) frame=190+42*u;
                else if (_index==RevolverSlot) frame=189+47*u;
                else frame=188+49*u;
                break;
            default:
                _walkTime+=Time.deltaTime;
                frame=Mathf.Repeat(_walkTime*30,90);
                break;
        }
        float dt=Time.deltaTime;
        UpdateAim(dt);
        // VigilPose adds recoil to a fixed neutral pose throughout each shot.
        if (_index==2 && _state==State.Fire) frame=0f;
        Vector3 velocity=_player ? _player.velocity : Vector3.zero;
        velocity.y=0;
        float speed=(_player && _player.isGrounded) ? velocity.magnitude : 0;
        if (_state==State.Ready) _readyDelay=Mathf.Max(0f,_readyDelay-dt);
        bool canBob=_state==State.Ready && _readyDelay<=0f && _aim<.01f;
        _fastTime=canBob && speed>6.2f ? _fastTime+dt : 0;
        float move=Mathf.InverseLerp(.2f,5f,speed);
        float run=speed>6.2f && _fastTime>=_runDelay ? Mathf.InverseLerp(6.2f,8f,speed) : 0;
        if (!canBob) { move=0;run=0; }
        _moving=Mathf.SmoothDamp(_moving,move,ref _moveVel,move>_moving?_blendIn:_blendOut);
        _running=Mathf.SmoothDamp(_running,run,ref _runVel,run>_running?_blendIn:_blendOut);
        _phase=Mathf.Repeat(_phase+dt*Mathf.Lerp(8,12,_running),2*Mathf.PI);
        float wave=Mathf.Sin(_phase);
        float weight=_state==State.Ready ? _moving*_bobAmount*(1f-_aim) : 0f;
        Vector3 bob=new Vector3(.009f*wave,-.005f*Mathf.Cos(2*_phase)-.012f*_running,0)*weight;
        Quaternion tilt=Quaternion.Euler(2*_running,-3*_running,.75f*wave-3*_running);
        tilt=Quaternion.SlerpUnclamped(Quaternion.identity,tilt,weight);
        // Perspective compensation in camera space. World camera and hitscan stay unchanged.
        float fov=_index==0?_vesperFov:_index==1?_tocsinFov:_vigilFov;
        fov=Mathf.Lerp(fov,_aimWeaponFov,_aim);
        float depth=Mathf.Tan(fov*Mathf.Deg2Rad*.5f)/Mathf.Tan(_cam.fieldOfView*Mathf.Deg2Rad*.5f);
        _view.localScale=new Vector3(1,1,depth);
        GameObject gun=_guns[_index];
        if (SingleReload && _singleReloadClip && Mathf.Abs(_singleReloadClip.length-1.4f)<.06f)
            _singleReloadClip.SampleAnimation(gun,Mathf.Clamp01(_time/_reloadTime[0])*_singleReloadClip.length);
        else
            _takes[_index].SampleAnimation(gun,frame*_takes[_index].length/249f);
        AnimateDrum();
        // Right shell stays seated relative to the hinged barrels, including in fallback mode.
        if (SingleReload && _rightCell) {
            _rightCell.localPosition=_cellPos;
            _rightCell.localRotation=_cellRotation;
            _rightCell.localScale=_cellScale;
        }
        Vector3 offset=_index==0?_vesperOffset:_index==1?_tocsinOffset:_vigilOffset;
        float pitch=_index==0?_vesperPitch:_index==1?_tocsinPitch:_vigilPitch;
        float yaw=_index==0?_vesperYaw:_index==1?_tocsinYaw:_vigilYaw;
        if (_index==0 && _state==State.Reload) {
            float edge=Mathf.Min(_time,_reloadTime[0]-_time);
            pitch*=1f-Mathf.SmoothStep(0f,1f,Mathf.Clamp01(edge/.2f));
        }
        Vector3 pivot=new Vector3(.11f,-.10f,.28f);
        Quaternion viewAngle=Quaternion.Euler(pitch,-yaw,0);
        Vector3 origin=pivot+viewAngle*(_offset[_index]-pivot);
        Quaternion rot=tilt*viewAngle*_rotation[_index];
        Vector3 pos=tilt*origin+offset+bob;
        if (_index==2) VigilPose(gun.transform,ref pos,ref rot);
        if (_firstPickup && _state==State.Equip) {
            float rise=1-Mathf.SmoothStep(0,1,Mathf.Clamp01(_time/.62f));
            float inspect=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.38f,.85f,_time))*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.02f,PickupDuration,_time)));
            pos+=new Vector3(-.06f*inspect,-.28f*rise+.045f*inspect,-.06f*inspect);
            rot=Quaternion.Euler(24*rise-12*inspect, -20*inspect, 32*inspect)*rot;
        }
        gun.transform.SetLocalPositionAndRotation(pos+Vector3.down*drop,rot);
    }

    private static void Box(float x,float y,float w,float h,Color color)
    {
        GUI.color=color;
        GUI.DrawTexture(new Rect(x,y,w,h),Texture2D.whiteTexture);
    }

    private void OnGUI()
    {
        if (_usingLever) return;
        if (Event.current.type==EventType.Repaint)
        {
            int slot=PickupInSight();
            if (slot>=0)
            {
                var hint=new GUIStyle(GUI.skin.box) { alignment=TextAnchor.MiddleCenter, fontSize=17 };
                hint.normal.textColor=Ivory;
                GUI.Box(new Rect(Screen.width*.5f-112,Screen.height*.62f,224,36),"[E]  Взять "+_labels[slot],hint);
            }
        }
        if (_awaitingPickup) return;
        if (!_showHud || _index<0 || Event.current.type!=EventType.Repaint) return;
        if (_title==null) {
            _title=new GUIStyle(GUI.skin.label) { alignment=TextAnchor.MiddleLeft,fontStyle=FontStyle.Bold };
            _digits=new GUIStyle(_title) { alignment=TextAnchor.MiddleRight };
        }
        float k=Mathf.Clamp(Screen.height/850f,.8f,1.8f)*_hudScale;
        float x=Screen.width*.5f,y=Screen.height*.5f;
        Color old=GUI.color;
        Color reticle=_marker>0?Gold:Ivory;
        if (_marker<=0) reticle.a=1f-_aim;
        for(int s=-1;s<=1;s+=2) {
            Box(x+(8*s-3)*k,y-k,6*k,2*k,reticle);
            Box(x-k,y+(8*s-3)*k,2*k,6*k,reticle);
        }
        x=Screen.width-248*k;y=Screen.height-100*k;
        Box(x,y,218*k,70*k,new Color(.035f,.04f,.065f,.87f));
        Box(x,y,3*k,70*k,Gold);
        _title.fontSize=Mathf.RoundToInt(17*k);
        _digits.fontSize=Mathf.RoundToInt(32*k);
        _title.normal.textColor=Gold;_digits.normal.textColor=Ivory;
        GUI.color=Color.white;
        GUI.Label(new Rect(x+15*k,y+4*k,99*k,43*k),_state==State.Reload?"RELOAD":_labels[_index],_title);
        GUI.Label(new Rect(x+110*k,y+3*k,94*k,44*k),_ammo[_index].ToString("00"),_digits);
        int n=_capacity[_index];
        float step=190*k/n;
        for(int j=0;j<n;j++)
            Box(x+15*k+j*step,y+51*k,step-2*k,6*k,j<_ammo[_index]?Gold:new Color(.32f,.3f,.29f));
        if (_state==State.Reload)
            Box(x+15*k,y+61*k,188*k*Mathf.Clamp01(_time/_reloadTime[_index]),2*k,Ivory);
        GUI.color=old;
    }
}