using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

// Place on Player. Only the heart is a required scene reference.
[DisallowMultipleComponent, DefaultExecutionOrder(700)]
public sealed class AwakeningIntro : MonoBehaviour
{
    [Header("Камера пробуждения")]
    [SerializeField] Transform heart;
    [SerializeField] Light heartLight;
    [SerializeField] Transform bridge;
    [SerializeField] Camera eyes;
    [SerializeField, Range(1.7f,4f)] float reach=2.6f;
    [SerializeField, Range(0,1)] float volume=.8f;
    [SerializeField] UnityEvent onAwakened=new UnityEvent();

    [Header("Музыка уровня")]
    [SerializeField] AudioClip levelMusic;
    [SerializeField, Range(0,1)] float musicVolume=.23f;

    [Header("Первое оружие")]
    [SerializeField] Transform pistolPickupPoint;
    [SerializeField] float pickupDistancePastBridge=2.5f;

    [Header("Запись в сердце")]
    [SerializeField] string firstLine="Папа, ты просил меня записать это на случай, если снова забудешь.";
    [SerializeField] string secondLine="Свидетель, за которым тебя послали… это я.";
    enum Phase { Wake, Walk, Install, Done }
    Phase phase;
    Transform eye, view;
    Vector3 rest, heartPos, heartSize, socketStart, socketSize;
    Quaternion restRot, heartRot;
    float brightness, time, total, pulse, nextBeat, ending, blocked;
    bool started, latched, canTake, viewActive;
    Collider[] heartColliders;
    bool[] collisionWasOn;
    GameObject seal;
    AudioSource mechanism, beat, levelMusicSource;
    AudioClip wake, click, thump;
    readonly List<Behaviour> controls=new List<Behaviour>();
    readonly List<Behaviour> hidden=new List<Behaviour>();
    GUIStyle caption;
    InputAction interact;

    void Freeze(Behaviour component,List<Behaviour> list)
    {
        if(component && component.enabled) { list.Add(component); component.enabled=false; }
    }
    void MoveLock()
    {
        Freeze(GetComponent<PlayerMovement>(),controls);
        Freeze(GetComponent<PlayerLook>(),controls);
        Freeze(GetComponent<PlayerDash>(),controls);
        Freeze(GetComponent<PlayerSlide>(),controls);
        foreach(var m in GetComponents<MonoBehaviour>())
            if(m && m.GetType().Name=="PlayerFootsteps") Freeze(m,controls);
    }
    static void Release(List<Behaviour> list)
    {
        foreach(var c in list) if(c) c.enabled=true;
        list.Clear();
    }
    AudioSource Source()
    {
        var a=gameObject.AddComponent<AudioSource>();
        a.playOnAwake=false; a.spatialBlend=0; a.volume=volume;
        return a;
    }
    void Start()
    {
        if(!eyes) eyes=GetComponentInChildren<Camera>();
        if(!heart || !eyes || !eyes.transform.IsChildOf(transform) || !GetComponent<PlayerLook>()) {
            Debug.LogError("AwakeningIntro: повесь на Player и назначь Heart и камеру игрока.",this);
            enabled=false;return;
        }
        eye=eyes.transform; rest=eye.localPosition; restRot=eye.localRotation;
        heartPos=heart.position; heartSize=heart.localScale; heartRot=heart.rotation;
        if(heartLight) brightness=heartLight.intensity;
        heartColliders=heart.GetComponentsInChildren<Collider>(true);
        collisionWasOn=new bool[heartColliders.Length];
        for(int i=0;i<heartColliders.Length;i++){
            collisionWasOn[i]=heartColliders[i].enabled;
            heartColliders[i].enabled=false;
        }
        var actions=InputSystem.actions;
        if(actions!=null) interact=actions.FindAction("Player/Interact");
        wake=Resources.Load<AudioClip>("KatWake/Wake");
        click=Resources.Load<AudioClip>("KatWake/Lock");
        thump=Resources.Load<AudioClip>("KatWake/Pulse");
        mechanism=Source(); beat=Source();
        StartLevelMusic();
        if(wake) mechanism.PlayOneShot(wake);
        MoveLock();
        Freeze(eye.GetComponent<PlayerWeapons>(),hidden);
        view=eye.Find("Weapon View");
        if(view) { viewActive=view.gameObject.activeSelf; view.gameObject.SetActive(false); }
        var audioOnGun=eye.GetComponent<AudioSource>();
        if(audioOnGun && eye.GetComponent<PlayerWeapons>()) audioOnGun.Stop();
        foreach(var enemy in FindObjectsByType<Penitent>(FindObjectsSortMode.None))
            Freeze(enemy,hidden);
        foreach(var m in GetComponents<MonoBehaviour>())
            if(m && m.GetType().Name=="PenitentHealth") Freeze(m,hidden);
        Vector3 facing=heartPos-transform.position;facing.y=0;
        if(facing.sqrMagnitude>.04f) transform.rotation=Quaternion.LookRotation(facing);
        if(bridge) {
            Vector3 dir=bridge.position-bridge.root.position; dir.y=0;
            if(dir.sqrMagnitude>.1f) {
                seal=new GameObject("Intro • проход до активации");
                seal.transform.SetPositionAndRotation(bridge.position+Vector3.up*2f+dir.normalized*.48f,Quaternion.LookRotation(dir));
                seal.AddComponent<BoxCollider>().size=new Vector3(3.1f,4,.2f);
            }
        }
        nextBeat=3.45f;
        started=true;
    }

    // 50% keeps the level designer's mix. Only the music source is affected.
    public void SetMusicVolume(float value)
    {
        if(levelMusicSource) levelMusicSource.volume=Mathf.Clamp01(musicVolume*2f*Mathf.Clamp01(value));
    }

    void StartLevelMusic()
    {
        var clip=levelMusic ? levelMusic : Resources.Load<AudioClip>("KatMusic/Awakening");
        if(!clip) { Debug.LogWarning("Awakening music: add Resources/KatMusic/Awakening.mp3",this); return; }
        var music=new GameObject("Awakening Level Music");
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(music,gameObject.scene);
        var source=music.AddComponent<AudioSource>();
        source.playOnAwake=false; source.spatialBlend=0f; source.loop=true;
        source.priority=80; source.bypassReverbZones=true;
        source.clip=clip; levelMusicSource=source;
        SetMusicVolume(PlayerPrefs.GetFloat("KatMusicVolume",.5f));
    }

    static float S(float x,float a,float b) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,x));
    static float Bump(float v,float width) => Mathf.Exp(-v*v/(width*width));

    void Update()
    {
        if(!started || Time.timeScale<=0) return;
        float dt=Time.deltaTime;
        time+=dt;total+=dt;
        if(phase==Phase.Done) {
            ending+=dt;
            if(ending>4.5f) enabled=false;
            return;
        }
        var k=Keyboard.current;
        if(Application.isFocused && k!=null && k.enterKey.wasPressedThisFrame) { Finish();return; }
        if(!heart || !eye) { Finish();return; }
        if(total>=nextBeat) {
            pulse=total;
            nextBeat=total+(latched?1.22f:1.55f);
            if(thump) beat.PlayOneShot(thump,latched?1f:.72f);
        }
        float t=total-pulse;
        float p=pulse==0?0:Bump(t-.055f,.085f)+.62f*Bump(t-.27f,.074f);
        if(phase!=Phase.Install) {
            heart.position=heartPos+Vector3.up*(Mathf.Sin(total*1.65f)*.048f);
            heart.localScale=heartSize*(1+.056f*p);
            if(heartLight) heartLight.intensity=brightness*(.74f+.74f*p);
        }
        if(phase==Phase.Wake && time>=9.6f) {
            eye.localPosition=rest;eye.localRotation=restRot;
            phase=Phase.Walk;time=0;Release(controls);
            if(levelMusicSource) levelMusicSource.Play();
        }
        if(phase==Phase.Walk) {
            var diff=heart.position-eye.position;
            canTake=diff.magnitude<=reach && Vector3.Dot(eye.forward,diff.normalized)>.78f;
            if(seal && Vector3.Distance(transform.position,bridge.position)<2.2f) blocked=1.5f;
            else blocked-=dt;
            bool use=(interact!=null && interact.WasPressedThisFrame()) || (k!=null && k.eKey.wasPressedThisFrame);
            if(Application.isFocused && canTake && use) {
                var body=GetComponent<CharacterController>();
                if(body && !body.isGrounded) return;
                rest=eye.localPosition;restRot=eye.localRotation;
                socketStart=heart.position;socketSize=heart.localScale;
                MoveLock();time=0;phase=Phase.Install;
                if(levelMusicSource) levelMusicSource.Pause();
            }
        }
        if(phase==Phase.Install && !latched && time>=1.56f) {
            latched=true;
            heart.gameObject.SetActive(false);
            if(heartLight) heartLight.intensity=0;
            if(click) mechanism.PlayOneShot(click);
            nextBeat=total+.42f;
        }
        if(phase==Phase.Install && time>=9.4f) Finish();
    }

    void LateUpdate()
    {
        if(!started || !eye || Time.timeScale<=0) return;
        if(phase==Phase.Wake) {
            float rise=S(time,2.1f,5.25f);
            float look=S(time,4.7f,6.6f)-S(time,7.85f,9.55f);
            float shake=.75f*Bump(time-2.15f,.27f)*Mathf.Sin(time*45);
            eye.localPosition=rest+Vector3.down*(1-rise)*.88f+Vector3.forward*.09f*look;
            eye.localRotation=restRot*Quaternion.Euler(32*(1-rise)-6*look+shake, -11*(1-rise)+3*look,-13*(1-rise)+2*look);
        }
        if(phase==Phase.Install) {
            float lean=S(time,.52f,1.52f)-S(time,2.15f,3.8f);
            float kick=6*Bump(time-1.6f,.09f);
            eye.localRotation=restRot*Quaternion.Euler(29*lean-kick,0,-3*lean);
            eye.localPosition=rest+Vector3.down*.11f*lean;
            if(latched || !heart) return;
            float pull=S(time,.06f,1.05f), sink=S(time,1.04f,1.56f);
            Vector3 focus=eye.TransformPoint(new Vector3(0,.01f-.41f*sink,.79f-.54f*sink));
            heart.position=Vector3.Lerp(socketStart,focus,pull)+Vector3.up*(.1f*Mathf.Sin(pull*Mathf.PI));
            heart.rotation=heartRot*Quaternion.Euler(-22*sink,13*Mathf.Sin(pull*Mathf.PI),-8*pull);
            heart.localScale=socketSize*Mathf.Lerp(1,.31f,pull);
            if(heartLight) heartLight.intensity=brightness*(1-sink);
        }
    }

    void Finish()
    {
        if(phase==Phase.Done) return;
        if(phase==Phase.Walk && eye) { rest=eye.localPosition;restRot=eye.localRotation; }
        phase=Phase.Done;
        if(levelMusicSource) { levelMusicSource.UnPause(); if(!levelMusicSource.isPlaying) levelMusicSource.Play(); }
        if(!latched && click) { mechanism.Stop();mechanism.PlayOneShot(click); }
        if(heart) heart.gameObject.SetActive(false);
        if(heartLight) heartLight.intensity=0;
        Restore();
        var weapons=eye ? eye.GetComponent<PlayerWeapons>() : null;
        if (weapons) {
            Vector3 direction=bridge ? bridge.position-heartPos : transform.forward;
            direction.y=0;
            if(direction.sqrMagnitude<.01f) direction=transform.forward;
            direction.Normalize();
            Vector3 point=pistolPickupPoint ? pistolPickupPoint.position : (bridge ? bridge.position : transform.position)+direction*pickupDistancePastBridge;
            if (!pistolPickupPoint && Physics.Raycast(point+Vector3.up*3f,Vector3.down,out RaycastHit floor,8f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                point=floor.point;
            weapons.BeginAwakeningPickup(point,pistolPickupPoint ? pistolPickupPoint.rotation : Quaternion.LookRotation(direction));
        }
        onAwakened.Invoke();
    }
    void Restore()
    {
        if(eye) {eye.localPosition=rest;eye.localRotation=restRot;}
        if(seal) {seal.SetActive(false);Destroy(seal);}
        if(view) view.gameObject.SetActive(viewActive);
        Release(controls);Release(hidden);
    }
    void CleanupAudio()
    {
        if(mechanism) Destroy(mechanism);
        if(beat) Destroy(beat);
    }
    void OnDisable()
    {
        if(!started) return;
        if(phase!=Phase.Done) {
            Restore();
            if(heart) {
                heart.SetPositionAndRotation(heartPos,heartRot);heart.localScale=heartSize;
                heart.gameObject.SetActive(true);
            }
            if(heartLight) heartLight.intensity=brightness;
            for(int i=0;i<heartColliders.Length;i++) if(heartColliders[i]) heartColliders[i].enabled=collisionWasOn[i];
        }
        CleanupAudio();started=false;
    }

    void Band(float y,float height, Color c)
    {
        GUI.color=c;
        GUI.DrawTexture(new Rect(0,y,Screen.width,height),Texture2D.whiteTexture);
    }
    void Line(string message,float y,int size,Color color,float alpha)
    {
        if(alpha<=0) return;
        caption.fontSize=Mathf.RoundToInt(size*Mathf.Min(Screen.width/1280f,Screen.height/720f));
        Rect r=new Rect(Screen.width*.06f,y*Screen.height,Screen.width*.88f,Screen.height*.09f);
        GUI.color=new Color(0,0,0,alpha);
        GUI.Label(new Rect(r.x+1,r.y+2,r.width,r.height),message,caption);
        color.a=alpha;GUI.color=color;GUI.Label(r,message,caption);
    }
    void OnGUI()
    {
        if(!started || Time.timeScale<=0 || Event.current.type!=EventType.Repaint) return;
        if(caption==null) {
            caption=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,wordWrap=true,fontStyle=FontStyle.Bold};
            caption.normal.textColor=Color.white;
        }
        int depth=GUI.depth;var tint=GUI.color;GUI.depth=-850;
        float h=Screen.height;
        Color gold=new Color(1,.68f,.32f),ivory=new Color(1,.94f,.84f);
        if(phase==Phase.Wake) {
            float shut=1-.86f*S(time,1.46f,2.56f)+.86f*S(time,2.66f,2.86f)-S(time,2.94f,4.12f);
            float bar=h*(.5f*shut+.052f*(1-shut)*(1-S(time,8.8f,9.55f)));
            Band(0,bar+1,Color.black);Band(h-bar-1,bar+1,Color.black);
            Line("К У С Т О С    /    0 8",.44f,27,gold,S(time,.13f,.61f)-S(time,1.32f,1.87f));
            float a=S(time,4,4.5f)-S(time,8.5f,9.26f);
            Line("ПРИКАЗ   08    /    ЛИТЕЙНАЯ",.71f,18,gold,a);
            Line("Найти и уничтожить последнего свидетеля.",.775f,27,ivory,a);
        }
        if(phase==Phase.Walk)
            Line(canTake?"[ E ]    ПРИНЯТЬ СЕРДЦЕ":blocked>0?"ПРОХОД ЗАКРЫТ   /   НУЖНО СЕРДЦЕ":"Подойди к алтарю и посмотри на сердце",.81f,23,canTake?gold:ivory,1);
        if(phase==Phase.Install) {
            float fade=S(time,1.36f,1.56f)-S(time,2.1f,3.24f);
            Band(0,h,new Color(0,0,0,fade));
            Band(0,h,new Color(1,.23f,.025f,.64f*Bump(time-1.565f,.064f)));
            float a=S(time,2.18f,2.58f)-S(time,8.81f,9.28f);
            Band(.676f*h,h*.21f,new Color(.015f,.01f,.019f,.74f*a));
            Line("ЛИЧНАЯ ЗАПИСЬ    /    ДОЧЬ",.68f,17,gold,a);
            Line(firstLine,.76f,24,ivory,S(time,2.5f,2.9f)-S(time,5.86f,6.18f));
            Line(secondLine,.76f,26,ivory,S(time,6.18f,6.46f)-S(time,8.81f,9.28f));
        }
        if(phase!=Phase.Done) Line("ENTER    /    ПРОПУСТИТЬ",.904f,15,ivory,.64f);
        else Line("I    /    ПРОБУЖДЕНИЕ       •       Доберись до Литейной",.18f,24,gold,S(ending,.2f,.8f)-S(ending,3.5f,4.35f));
        GUI.color=tint;GUI.depth=depth;
    }
}
