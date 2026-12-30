using UnityEngine;
using UnityEngine.Events;
using UnityEngine.AI;

[DisallowMultipleComponent, RequireComponent(typeof(CharacterController),typeof(AudioSource))]
public sealed class Penitent : MonoBehaviour, IShotReceiver
{
    [Header("Перетащи сюда Player")]
    [SerializeField] CharacterController player;
    [SerializeField] Animation model;
    [Header("Бой")]
    [SerializeField, Min(1)] int health=120;
    [SerializeField, Min(1)] int damage=30;
    [SerializeField, Min(0)] float sight=30f;
    [SerializeField, Min(0)] float speed=7.2f;
    [SerializeField, Min(.8f)] float startRange=2.65f;
    [SerializeField, Min(.8f)] float hitRange=2.15f;
    [SerializeField] LayerMask blockers=Physics.DefaultRaycastLayers;
    [SerializeField] bool demoHealth=true;
    public UnityEvent onKilled=new UnityEvent();

    [Header("Масло и шаги")]
    [SerializeField, Range(0,2)] float impactSize=1f;
    [SerializeField, Range(0,1)] float footstepsVolume=.58f;
    PenitentImpact impact;
    readonly AudioClip[] boots=new AudioClip[4];
    int bootIndex;

    enum Mode { Idle, Chase, Attack, Hurt, Dead }
    Mode mode;
    CharacterController body;
    AudioSource voice;
    AudioClip alert, warn, strike, crash;
    AnimationClip take;
    float clock, gravity, nextStagger, nextAttack, cycle;
    [Header("Охота")]
    [SerializeField, Range(60,300)] float fieldOfView=200;
    [SerializeField, Min(1)] float memorySeconds=12;
    [SerializeField, Range(0,1)] float flankChance=.25f;
    [SerializeField, Min(0)] float flankWidth=2.7f;
    [SerializeField, Range(0,1)] float contactVolume=.95f;
    [SerializeField, Range(0,1)] float growlVolume=.48f;
    bool swung, hunting, tracking, warned, searching;
    float retryLane, forgetAt, nextVoice, nextPlan, flankUntil, nextFlank, searchStart;
    Vector3 remembered, flank, scanForward;
    int side, contactIndex, corner, pathCount;
    readonly Vector3[] corners=new Vector3[64];
    NavMeshPath path;
    AudioClip contactA, contactB;
    Vector3 locked;
    PenitentHealth victim;

    [Header("Слух")]
    [SerializeField] float gunshotHearing=45f;
    [SerializeField] float sprintHearing=16f;
    [SerializeField] float walkHearing=8f;
    [SerializeField] float crouchHearing=2.5f;
    [SerializeField] float hearingMemory=10f;
    [SerializeField] float sprintThreshold=4.5f;
    [SerializeField] bool automaticFootsteps=true;
    [SerializeField] float crouchHeight=1.3f;
    [SerializeField, Range(0,1)] float wallSoundMultiplier=.45f;
    float nextFootstep;
    readonly RaycastHit[] visionHits=new RaycastHit[32];
    public enum NoiseType { Gunshot, Sprint, Walk, Crouch }
    public static event System.Action<Vector3,NoiseType> Noise;
    public static void EmitNoise(Vector3 position, NoiseType type)
    {
        Noise?.Invoke(position,type);
    }
    static readonly System.Collections.Generic.HashSet<Penitent> squad = new();
    void OnEnable() { Noise+=HearNoise; squad.Add(this); }
    void OnDisable() { Noise-=HearNoise; squad.Remove(this); }
    void HearNoise(Vector3 position, NoiseType type)
    {
        if(mode==Mode.Dead || !body || !player || !player.enabled ||
           !player.gameObject.activeInHierarchy || (victim && !victim.Alive)) return;
        float radius=type==NoiseType.Gunshot ? gunshotHearing :
            type==NoiseType.Sprint ? sprintHearing :
            type==NoiseType.Crouch ? crouchHearing : walkHearing;
        float distance=Vector3.Distance(body.bounds.center,position);
        if(distance>radius) return;
        if(!Clear(position)) radius*=wallSoundMultiplier;
        if(distance>radius || tracking) return;
        if(!hunting) { Play(alert,.78f); nextVoice=Time.time+5f; }
        hunting=true;
        searching=false;
        remembered=position;
        forgetAt=Time.time+hearingMemory;
        flankUntil=0;
        // Do not reset the path every frame while the player is moving.
        if(mode==Mode.Idle) nextPlan=0;
    }
    void DetectFootsteps(float now)
    {
        if(!automaticFootsteps || !player.isGrounded || now<nextFootstep) return;
        float velocity=Flat(player.velocity).magnitude;
        if(velocity<.15f) return;
        bool crouching=player.height<=crouchHeight;
        bool sprinting=!crouching && velocity>=sprintThreshold;
        nextFootstep=now+(crouching?.65f:sprinting?.28f:.45f);
        HearNoise(player.bounds.center,crouching?NoiseType.Crouch:
            sprinting?NoiseType.Sprint:NoiseType.Walk);
    }

    Material[] armor;
    [SerializeField] bool applyArmor=true;
    void FinishArmor()
    {
        if(!applyArmor) return;
        var mesh=model.GetComponentInChildren<SkinnedMeshRenderer>(true);
        var shader=Shader.Find("Universal Render Pipeline/Lit");
        if(!mesh || !shader) return;
        var slots=mesh.sharedMaterials;
        armor=new Material[slots.Length];
        for(int i=0;i<slots.Length;i++) {
            if(!slots[i]) continue;
            string key=slots[i].name.Split(' ')[0];
            string hex;
            switch(key) {
                case "Ash":hex="#262635";break;
                case "Iron":hex="#53546A";break;
                case "Porcelain":hex="#E7D4AE";break;
                case "Relic":hex="#CB8743";break;
                case "Wound":hex="#921E32";break;
                case "Ink":hex="#110E18";break;
                case "Fire":hex="#FF3C09";break;
                case "Heart":hex="#FFA045";break;
                case "Blade":hex="#BDC1CE";break;
                default:continue;
            }
            ColorUtility.TryParseHtmlString(hex,out Color c);
            var material=new Material(shader);
            material.name=key;
            material.SetColor("_BaseColor",c);
            material.SetFloat("_Metallic",key=="Iron" || key=="Relic" || key=="Blade" ? .69f : .16f);
            material.SetFloat("_Smoothness",.49f);
            if(key=="Fire" || key=="Heart") {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor",c.linear*4f);
            }
            slots[i]=armor[i]=material;
        }
        mesh.sharedMaterials=slots;
    }
    void OnDestroy()
    {
        if(armor!=null) foreach(var mat in armor) if(mat) Destroy(mat);
    }

    void Reset()
    {
        var cc=GetComponent<CharacterController>();
        cc.height=1.94f;cc.center=new Vector3(0,.97f,0);cc.radius=.39f;cc.skinWidth=.04f;
        var a=GetComponent<AudioSource>();
        a.playOnAwake=false;a.spatialBlend=1;a.minDistance=3;a.maxDistance=26;
    }
    void Start()
    {
        path=new NavMeshPath();
        side=Random.value<.5f ? -1 : 1;
        contactA=Resources.Load<AudioClip>("Penitent/Contact1");
        contactB=Resources.Load<AudioClip>("Penitent/Contact2");
        body=GetComponent<CharacterController>();
        voice=GetComponent<AudioSource>();
        if(!player && Camera.main) player=Camera.main.GetComponentInParent<CharacterController>();
        if(!model) model=GetComponentInChildren<Animation>(true);
        if(model) {
            model.enabled=false;
            take=model.clip;
            foreach(AnimationState st in model)
                if(st.clip && (!take || st.clip.length>take.length)) take=st.clip;
        }
        if(!player || !take || Mathf.Abs(take.length-167f/30f)>.08f) {
            Debug.LogError("Penitent: назначь Player и проверь Rig → Legacy, клип 1–168 при 30 FPS.",this);
            enabled=false;return;
        }
        victim=player.GetComponent<PenitentHealth>();
        if(!victim) victim=player.gameObject.AddComponent<PenitentHealth>();
        for(int i=0;i<boots.Length;i++) boots[i]=Resources.Load<AudioClip>("Boots/Armor"+(i+1));
        alert=Resources.Load<AudioClip>("Penitent/Alert");
        warn=Resources.Load<AudioClip>("Penitent/Windup");
        strike=Resources.Load<AudioClip>("Penitent/Slash");
        crash=Resources.Load<AudioClip>("Penitent/Death");
        foreach(var mesh in model.GetComponentsInChildren<SkinnedMeshRenderer>()) mesh.updateWhenOffscreen=true;
        FinishArmor();
        Sample(1);
    }
    void Play(AudioClip clip,float volume=1f) { if(clip && voice) voice.PlayOneShot(clip,volume); }
    void Set(Mode value) {mode=value;clock=0;}
    void Sample(float frame) {take.SampleAnimation(model.gameObject,Mathf.Clamp((frame-1)/30f,0,take.length));}
    bool Clear(Vector3 to, bool vision=false)
    {
        Vector3 eye=body.bounds.center+Vector3.up*body.bounds.extents.y*.65f;
        Vector3 v=to-eye;
        float distance=v.magnitude;
        if(distance<.001f) return true;
        int count=Physics.RaycastNonAlloc(eye,v/distance,visionHits,distance,
            blockers,QueryTriggerInteraction.Ignore);
        // A full buffer may have omitted a wall: use all hits in that case.
        if(count==visionHits.Length) {
            foreach(var hit in Physics.RaycastAll(eye,v/distance,distance,blockers,
                QueryTriggerInteraction.Ignore))
                if(IsObstacle(hit.transform,vision)) return false;
            return true;
        }
        for(int i=0;i<count;i++)
            if(IsObstacle(visionHits[i].transform,vision)) return false;
        return true;
    }
    bool IsObstacle(Transform target,bool vision)
    {
        return target && (!vision || !target.GetComponentInParent<Penitent>()) && !target.IsChildOf(transform) &&
            (!player || !target.IsChildOf(player.transform));
    }
    static Vector3 Flat(Vector3 v) { v.y=0; return v; }

    void Turn(Vector3 dir,float dt)
    {
        if(dir.sqrMagnitude>.0001f)
            transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(dir),dt*720);
    }

    bool Plan(Vector3 goal, bool requireComplete)
    {
        pathCount=corner=0;
        if(!NavMesh.SamplePosition(transform.position,out NavMeshHit origin,1.3f,NavMesh.AllAreas)) {
            if(!warned) Debug.LogWarning("Penitent: нет NavMesh под ногами. Проверь Bake и положение врага.",this);
            warned=true;
            return false;
        }
        if(!NavMesh.SamplePosition(goal,out NavMeshHit end,2f,NavMesh.AllAreas) ||
           !NavMesh.CalculatePath(origin.position,end.position,NavMesh.AllAreas,path) ||
           path.status==NavMeshPathStatus.PathInvalid ||
           (requireComplete && path.status!=NavMeshPathStatus.PathComplete)) return false;
        pathCount=path.GetCornersNonAlloc(corners);
        return pathCount>0;
    }

    bool AllyInLane(Vector3 dir,float distance)
    {
        foreach(var ally in squad) {
            if(!ally || ally==this || ally.mode==Mode.Dead || ally.player!=player) continue;
            var gap=ally.transform.position-transform.position;
            if(Mathf.Abs(gap.y)>1.1f) continue;
            float ahead=Vector3.Dot(gap,dir);
            if(ahead>.1f && ahead<Mathf.Min(distance,3f) &&
               (Flat(gap)-dir*ahead).sqrMagnitude<.65f) return true;
        }
        return false;
    }

    bool CanSwing(Vector3 dir,float distance)
    {
        if(AllyInLane(dir,distance)) return false;
        int attacks=0;
        foreach(var ally in squad) {
            if(!ally || ally==this || ally.player!=player || ally.mode!=Mode.Attack ||
               ally.swung || (ally.transform.position-transform.position).sqrMagnitude>25f) continue;
            if(ally.clock<.24f || ++attacks>=2) return false;
        }
        return true;
    }

    void TryFlank(Vector3 dir,float dist,bool blocked)
    {
        nextFlank=Time.time+Random.Range(2.5f,4f);
        if((!blocked && Random.value>=flankChance) || flankWidth<=0) return;
        Vector3 lateral=Vector3.Cross(Vector3.up,dir);
        side=-side;
        for(int i=0;i<2;i++) {
            Vector3 candidate=remembered-dir*(blocked ? .55f : 2f)+lateral*((blocked?Mathf.Min(flankWidth,1.65f):flankWidth)*side);
            if(NavMesh.SamplePosition(candidate,out NavMeshHit hit,.95f,NavMesh.AllAreas)
               && Plan(hit.position,true)) {
                float length=0;
                for(int k=1;k<pathCount;k++) length+=Vector3.Distance(corners[k-1],corners[k]);
                if(length<dist+2f) {
                    flank=hit.position;
                    flankUntil=Time.time+Mathf.Min(1.45f,length/Mathf.Max(speed,.1f)+.12f);
                    nextPlan=Time.time+.22f;
                    return;
                }
            }
            side=-side;
        }
        nextPlan=0;
    }

    Vector3 Pursue(float dt,bool seen,Vector3 dir,float dist)
    {
        float now=Time.time;
        bool sameFloor=seen && Mathf.Abs(player.bounds.center.y-body.bounds.center.y)<1.18f;
        bool blocked=sameFloor && dist<8f && AllyInLane(dir,dist);
        if(flankUntil>0 && (!seen || (!blocked && dist<=startRange+.45f) || now>=flankUntil ||
            Flat(flank-transform.position).magnitude<.45f)) {
            flankUntil=nextPlan=0;
        }
        if(sameFloor && now>=flankUntil && dist<9f &&
           ((blocked && now>=retryLane) || (dist>4 && now>=nextFlank))) {
            retryLane=now+.65f;
            TryFlank(dir,dist,blocked);
        }
        bool flanking=now<flankUntil;
        Vector3 goal=flanking ? flank : remembered;
        if(now>=nextPlan) {
            nextPlan=now+.12f;
            Plan(goal,false);
        }
        while(corner<pathCount && Flat(corners[corner]-transform.position).magnitude<.18f) corner++;
        Vector3 step=Vector3.zero;
        if(corner<pathCount) step=Flat(corners[corner]-transform.position);
        else if(sameFloor && !flanking && (pathCount==0 || dist<startRange+.6f))
            step=dir*Mathf.Max(0,dist-1.42f);
        if(!seen && (Flat(goal-transform.position).magnitude<.48f ||
            (corner>=pathCount && pathCount>0) || pathCount==0)) {
            if(!searching) {
                searching=true;searchStart=now;scanForward=transform.forward;
                if(now>=nextVoice) {Play(alert,growlVolume*.65f);nextVoice=now+4;}
            }
            Turn(Quaternion.AngleAxis(94f*Mathf.Sin((now-searchStart)*2.65f),Vector3.up)*scanForward,dt);
            mode=Mode.Idle;
            return Vector3.zero;
        }
        searching=false;
        if(sameFloor && !flanking && dist<startRange+.6f) {
            Turn(dir,dt);
            if(dist<1.43f || (blocked && dist<2.1f)) step=Vector3.zero;
        } else Turn(step,dt);
        mode=step.sqrMagnitude>.001f ? Mode.Chase : Mode.Idle;
        float chaseSpeed = seen && !flanking && dist>5f ? speed*1.18f : speed;
        return Vector3.ClampMagnitude(step,chaseSpeed*dt);
    }

    bool AboveHead(float horizontalDistance, float allowance)
    {
        float feet = player.bounds.min.y - body.bounds.max.y;
        float reach = body.bounds.extents.x + player.bounds.extents.x + allowance;
        return feet >= -.53f && feet <= .18f && horizontalDistance <= Mathf.Min(hitRange,reach);
    }

    bool highStrike;

    void Update()
    {
        float dt=Time.deltaTime, now=Time.time;
        if(dt<=0) return;
        clock+=dt;
        if(mode==Mode.Dead) {
            Sample(122+Mathf.Min(clock*30,46));
            if(clock>4) Destroy(gameObject);
            return;
        }
        if(!player) return;
        Vector3 center=player.bounds.center;
        Vector3 delta=Flat(player.transform.position-transform.position);
        float dist=delta.magnitude;
        Vector3 dir=dist>.01f ? delta/dist : transform.forward;
        bool alive=player.enabled && player.gameObject.activeInHierarchy && (!victim || victim.Alive);
        bool seen=alive && Vector3.Distance(center,body.bounds.center)<sight*(hunting?1.3f:1f) &&
            (dist<4f || Vector3.Dot(transform.forward,dir)>=Mathf.Cos(fieldOfView*.5f*Mathf.Deg2Rad)) &&
            (Clear(center,true) || Clear(center+Vector3.up*player.bounds.extents.y*.8f,true));
        bool overhead=seen && AboveHead(dist,0f);
        if(seen) {
            if(!tracking) nextPlan=0;
            if(!hunting || (now>=nextVoice && mode==Mode.Chase && dist>3f)) {
                Play(alert,hunting?growlVolume:.78f);
                nextVoice=now+Random.Range(5f,8f);
            }
            hunting=true;searching=false;
            remembered=player.transform.position;
            forgetAt=now+memorySeconds;
        } else {
            if(tracking) nextPlan=flankUntil=0;
            if(!alive || now>=forgetAt) {
                hunting=searching=false;
                flankUntil=0;
            }
        }
        tracking=seen;
        if(alive && !seen) DetectFootsteps(now);
        Vector3 move=Vector3.zero;
        if(mode==Mode.Hurt && clock>=10f/30f) Set(Mode.Chase);
        if(mode==Mode.Attack && swung && clock>=29f/30f) Set(Mode.Chase);
        if(mode==Mode.Idle || mode==Mode.Chase) {
            if(!hunting) mode=Mode.Idle;
            else if(seen && dist<=startRange && now>=nextAttack &&
                    (overhead || (Mathf.Abs(center.y-body.bounds.center.y)<1.18f && CanSwing(dir,dist) &&
                                  Vector3.Dot(transform.forward,dir)>.93f))) {
                Set(Mode.Attack);swung=false;highStrike=false;locked=transform.forward;Play(warn,.78f);
                nextAttack=now+1.03f;
                flankUntil=nextPlan=0;
            } else move=Pursue(dt,seen,dir,dist);
        }
        if(mode==Mode.Attack) {
            // Enter the contact phase quickly before the player slides out of reach.
            // Reuse the current swing and its cooldown, including when landed on mid-attack.
            if (overhead && !swung && !highStrike)
            {
                highStrike=true;
                if (clock < .33f) Play(strike,.85f);
                clock=Mathf.Max(clock,.40f);
            }
            if(clock<.2f && seen) {Turn(dir,dt);locked=transform.forward;}
            if(!highStrike && clock>=.33f && clock-dt<.33f) Play(strike,.85f);
            float lunge=Mathf.Max(0,Mathf.Min(clock,.54f)-Mathf.Max(.33f,clock-dt));
            if (!highStrike) move=locked*Mathf.Min(7.5f*lunge,Mathf.Max(0,Flat(remembered-transform.position).magnitude-1.12f));
        }
        if(body.isGrounded && gravity<0) gravity=-2;
        gravity=Mathf.Max(-30,gravity-24*dt);
        body.Move(move+Vector3.up*gravity*dt);
        if(mode==Mode.Attack && !swung && clock>=.50f) {
            swung=true;
            Vector3 offset=Flat(player.transform.position-transform.position);
            bool frontal=Vector3.Dot(locked,offset.normalized)>.60f &&
                         Mathf.Abs(player.bounds.center.y-body.bounds.center.y)<1.18f;
            bool vertical=AboveHead(offset.magnitude,highStrike ? .23f : 0f);
            if(alive && victim && victim.Alive && offset.magnitude<=hitRange &&
               (frontal || vertical) && Clear(player.bounds.center)) {
                victim.Hit(damage);
                Play((contactIndex++&1)==0?contactA:contactB,contactVolume);
            }
        }
        switch(mode) {
            case Mode.Attack:Sample(81+clock*30);break;
            case Mode.Hurt:Sample(111+clock*30);break;
            case Mode.Chase:
                Vector3 v=body.velocity;
                v.y=0f;
                float before=cycle;
                cycle=Mathf.Repeat(cycle+dt*30f*Mathf.Min(v.magnitude/4.4f,1.8f),18f);
                if(body.isGrounded && (cycle<before || (before<9f && cycle>=9f))) {
                    Play(boots[bootIndex],footstepsVolume);
                    bootIndex=(bootIndex+1)%boots.Length;
                }
                Sample(62+cycle);
                break;
            default:Sample(1+Mathf.Repeat(clock*30,60));break;
        }
    }
    public void ReceiveShot(int amount,Vector3 point,Vector3 direction)
    {
        if(mode==Mode.Dead || !isActiveAndEnabled || !body || amount<=0) return;
        health-=amount;
        if(health>0 && !tracking && player) {
            // Investigate the direction of fire, without tracking a hidden shooter.
            Vector3 incoming=Flat(-direction).normalized;
            if(incoming.sqrMagnitude>.1f) {
                remembered=transform.position+incoming*5f;
                hunting=true;
                searching=false;
                forgetAt=Time.time+memorySeconds;
                nextPlan=flankUntil=0;
            }
        }
        if(impactSize>0f) {
            if(!impact) impact=gameObject.AddComponent<PenitentImpact>();
            impact.Queue(point,direction,health<=0,impactSize);
        }
        if(health<=0) {
            Set(Mode.Dead);body.enabled=false;voice.Stop();if(crash) {voice.clip=crash;voice.PlayDelayed(.69f);}onKilled.Invoke();
        } else if(mode!=Mode.Attack && Time.time>=nextStagger) {
            nextStagger=Time.time+2.1f;Set(Mode.Hurt);
        }
    }
    public void ReceiveShot(float amount,Vector3 point,Vector3 direction)
    {
        ReceiveShot(Mathf.RoundToInt(amount),point,direction);
    }
}
