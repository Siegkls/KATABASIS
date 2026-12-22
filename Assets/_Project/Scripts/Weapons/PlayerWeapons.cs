using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Serialization;

[RequireComponent(typeof(Camera), typeof(AudioSource))]
public class PlayerWeapons : MonoBehaviour
{
    [Header("Дочерние объекты Main Camera")]
    [SerializeField] private GameObject _vesper, _tocsin, _vigil;
    [Header("Звук")]
    [SerializeField] private AudioClip _blast, _revolver, _rifle;
    [SerializeField] private AudioClip _open, _load, _lock, _hit;
    [Header("Vesper")]
    [SerializeField] private AudioClip _vesperReload;
    [SerializeField, Range(0,1)] private float _vesperReloadVolume=.72f;
    [SerializeField] private AnimationClip _singleReloadClip;
    [SerializeField] private AudioClip _singleReloadSound;
    [FormerlySerializedAs("_viewOffset")]
    [SerializeField] private Vector3 _vesperOffset=new Vector3(.018f,-.067f,0);
    [FormerlySerializedAs("_weaponFov")]
    [SerializeField,Range(40,85)] private float _vesperFov=60f;
    [SerializeField,Range(-5,18)] private float _vesperPitch=8f;
    [SerializeField,Range(-15,15)] private float _vesperYaw=0f;
    [Header("Tocsin")]
    [SerializeField] private Vector3 _tocsinOffset=new Vector3(.05f,-.060f,.035f);
    [SerializeField,Range(40,85)] private float _tocsinFov=62f;
    [SerializeField,Range(-5,18)] private float _tocsinPitch=13f;
    [SerializeField,Range(-15,15)] private float _tocsinYaw=4.4f;
    [Header("Vigil")]
    [SerializeField] private Vector3 _vigilOffset=new Vector3(.054f,-.082f,.026f);
    [SerializeField,Range(40,85)] private float _vigilFov=56f;
    [SerializeField,Range(-5,18)] private float _vigilPitch=9f;
    [SerializeField,Range(-15,15)] private float _vigilYaw=.15f;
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
    private readonly int[] _capacity = { 2, 6, 24 };
    private readonly int[] _ammo = { 2, 6, 24 };
    private readonly int[] _damage = { 10, 70, 24 };
    private readonly float[] _interval = { .29f, .38f, .105f };
    private readonly float[] _reloadTime = { 1.4f, 1.12f, 1.3f };
    private readonly string[] _labels = { "VESPER", "TOCSIN", "VIGIL" };
    private readonly AnimationClip[] _takes = new AnimationClip[3];
    private readonly Vector3[] _offset = new Vector3[3];
    private readonly Quaternion[] _rotation = new Quaternion[3];
    private GameObject[] _guns;
    private AudioClip[] _shots;
    private InputAction _fire, _alt, _reload, _prev, _next;
    private CharacterController _player;
    private AudioSource _audio;
    private int _index, _wanted;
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
        _cam.nearClipPlane=Mathf.Min(_cam.nearClipPlane,.03f);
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
        foreach (Material mat in _finishes.Values) if (mat) Destroy(mat);
    }

    private bool _lastCaptured;

    private void Awake()
    {
        _guns = new[] { _vesper, _tocsin, _vigil };
        _shots = new[] { _blast, _revolver, _rifle };
        _player = GetComponentInParent<CharacterController>();
        _audio = GetComponent<AudioSource>();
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
        SetupView();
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

    private void Enter(State state) { _state=state; _time=0; }
    private void Sound(AudioClip clip,float volume) {if (clip) _audio.PlayOneShot(clip,volume);}
    private void OnDisable() { if (_flash) _flash.enabled=false; }

    private void LateUpdate()
    {
        float dt=Time.deltaTime;
        bool captured=Cursor.lockState==CursorLockMode.Locked && dt>0 && Application.isFocused;
        if (!captured || !_lastCaptured) {
            _lastCaptured=captured;
            if (_flash) _flash.enabled=false;
            return;
        }
        _lightTime-=dt; _marker-=dt;
        float old=_time; _time+=dt;
        int direction=_next.WasPressedThisFrame()?1:_prev.WasPressedThisFrame()?-1:0;
        if (direction!=0) {
            for(int j=0;j<3;j++) {
                _wanted=(_wanted+direction+3)%3;
                if (_guns[_wanted]) break;
            }
        }

        switch (_state) {
            case State.Equip:
                if (_time>=14f/30) Enter(State.Ready);
                break;
            case State.Fire:
                if (_time>=_interval[_index]) Enter(State.Ready);
                break;
            case State.Holster:
                if (_time>=.3f) {
                    _guns[_index].SetActive(false);
                    _index=_wanted; _guns[_index].SetActive(true); Enter(State.Equip);
                }
                break;
            case State.Reload:
                float length=_reloadTime[_index];
                if (!_customReload && old<length*.57f && _time>=length*.57f) Sound(_load,.55f);
                if (!_customReload && old<length*.84f && _time>=length*.84f) Sound(_lock,.55f);
                if (_time>=length) { _ammo[_index]=_capacity[_index];Enter(State.Ready); }
                break;
        }
        if (_state==State.Ready) {
            bool dual=_index==0 && _alt.WasPressedThisFrame() && _ammo[0]==2;
            bool shot=(_index==2?_fire.IsPressed():_fire.WasPressedThisFrame()) || dual;
            if (_wanted!=_index) Enter(State.Holster);
            else if ((_ammo[_index]==0 && _autoReload) ||
                     (_ammo[_index]<_capacity[_index] && _reload.WasPressedThisFrame())) {
                Enter(State.Reload);
                AudioClip sound=SingleReload ? _singleReloadSound : _vesperReload;
                _customReload = _index==0 && (SingleReload || sound!=null);
                if (_customReload) Sound(sound,_vesperReloadVolume);
                else Sound(_open,.44f);
            } else if (shot && _ammo[_index]>0) Shoot(dual);
        }
        if (_flash) _flash.enabled=_lightTime>0;
        Animate();
    }

    private void Shoot(bool dual)
    {
        Enter(State.Fire);_double=dual;
        _ammo[_index]-=dual?2:1;
        _lightTime=.05f;
        Sound(_shots[_index] ? _shots[_index] : _blast,dual ? .92f:.64f);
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
        if(contact) { _marker=.12f; Sound(_hit,.24f); }
    }

    private void Animate()
    {
        float frame=0,drop=0;
        switch (_state) {
            case State.Equip: frame=150+Mathf.Min(14,_time*30);break;
            case State.Holster: frame=240+Mathf.Min(9,_time*30);break;
            case State.Fire:
                frame=170+8*Mathf.Clamp01(_time/_interval[_index]);
                if (_double) drop=-.025f*Mathf.Sin(Mathf.PI*(frame-170)/8);
                break;
            case State.Reload:
                float u=Mathf.Clamp01(_time/_reloadTime[_index]);
                if (_index==0) frame=190+42*u;
                else drop=.42f*Mathf.Sin(u*Mathf.PI);
                break;
            default:
                _walkTime+=Time.deltaTime;
                frame=Mathf.Repeat(_walkTime*30,90);
                break;
        }
        float dt=Time.deltaTime;
        Vector3 velocity=_player ? _player.velocity : Vector3.zero;
        velocity.y=0;
        float speed=(_player && _player.isGrounded) ? velocity.magnitude : 0;
        _fastTime=speed>6.2f ? _fastTime+dt : 0;
        float move=Mathf.InverseLerp(.2f,5f,speed);
        float run=speed>6.2f && _fastTime>=_runDelay ? Mathf.InverseLerp(6.2f,8f,speed) : 0;
        if (_state!=State.Ready) { move=0;run=0; }
        _moving=Mathf.SmoothDamp(_moving,move,ref _moveVel,move>_moving?_blendIn:_blendOut);
        _running=Mathf.SmoothDamp(_running,run,ref _runVel,run>_running?_blendIn:_blendOut);
        _phase=Mathf.Repeat(_phase+dt*Mathf.Lerp(8,12,_running),2*Mathf.PI);
        float wave=Mathf.Sin(_phase);
        float weight=_moving*_bobAmount;
        Vector3 bob=new Vector3(.009f*wave,-.005f*Mathf.Cos(2*_phase)-.012f*_running,0)*weight;
        Quaternion tilt=Quaternion.Euler(2*_running,-3*_running,.75f*wave-3*_running);
        tilt=Quaternion.SlerpUnclamped(Quaternion.identity,tilt,weight);
        // Perspective compensation in camera space. World camera and hitscan stay unchanged.
        float fov=_index==0?_vesperFov:_index==1?_tocsinFov:_vigilFov;
        float depth=Mathf.Tan(fov*Mathf.Deg2Rad*.5f)/Mathf.Tan(_cam.fieldOfView*Mathf.Deg2Rad*.5f);
        _view.localScale=new Vector3(1,1,depth);
        GameObject gun=_guns[_index];
        if (SingleReload && _singleReloadClip && Mathf.Abs(_singleReloadClip.length-1.4f)<.06f)
            _singleReloadClip.SampleAnimation(gun,Mathf.Clamp01(_time/_reloadTime[0])*_singleReloadClip.length);
        else
            _takes[_index].SampleAnimation(gun,frame*_takes[_index].length/249f);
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
        gun.transform.localRotation=tilt*viewAngle*_rotation[_index];
        gun.transform.localPosition=tilt*origin+offset+bob+Vector3.down*drop;
    }

    private static void Box(float x,float y,float w,float h,Color color)
    {
        GUI.color=color;
        GUI.DrawTexture(new Rect(x,y,w,h),Texture2D.whiteTexture);
    }

    private void OnGUI()
    {
        if (!_showHud || _index<0 || Event.current.type!=EventType.Repaint) return;
        if (_title==null) {
            _title=new GUIStyle(GUI.skin.label) { alignment=TextAnchor.MiddleLeft,fontStyle=FontStyle.Bold };
            _digits=new GUIStyle(_title) { alignment=TextAnchor.MiddleRight };
        }
        float k=Mathf.Clamp(Screen.height/850f,.8f,1.8f)*_hudScale;
        float x=Screen.width*.5f,y=Screen.height*.5f;
        Color old=GUI.color;
        Color reticle=_marker>0?Gold:Ivory;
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