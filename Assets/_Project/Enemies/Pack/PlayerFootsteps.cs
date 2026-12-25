using UnityEngine;
using UnityEngine.InputSystem;

[DisallowMultipleComponent, RequireComponent(typeof(CharacterController))]
public sealed class PlayerFootsteps : MonoBehaviour
{
    [SerializeField, Range(0,1)] float stepVolume=.34f;
    [SerializeField, Range(0,1)] float landingVolume=.48f;
    [SerializeField, Min(.4f)] float stepDistance=1.75f;
    [SerializeField, Min(0)] float dashSilence=.22f;
    CharacterController body;
    AudioSource source;
    AudioSource tail;
    AudioClip landing;
    readonly AudioClip[] boots=new AudioClip[4];
    PlayerSlide slide;
    PlayerDash dash;
    float air, distance, nextStep, mutedUntil, fallSpeed;
    int last=-1;
    bool touchedGround;
    Vector3 previous;

    void Awake()
    {
        body=GetComponent<CharacterController>();
        var child=new GameObject("Footsteps");
        child.transform.SetParent(transform,false);
        source=child.AddComponent<AudioSource>();
        source.playOnAwake=false;
        source.spatialBlend=.65f;
        source.minDistance=.7f;
        source.maxDistance=8f;
        source.dopplerLevel=0f;
        source.rolloffMode=AudioRolloffMode.Logarithmic;
        source.reverbZoneMix=.85f;
        child.transform.localPosition=body.center-Vector3.up*(body.height*.5f-.12f);
        var reflection=new GameObject("Footstep room tail");
        reflection.transform.SetParent(child.transform,false);
        tail=reflection.AddComponent<AudioSource>();
        tail.playOnAwake=false;
        tail.spatialBlend=1f;
        tail.dopplerLevel=0f;
        tail.minDistance=1f;
        tail.maxDistance=12f;
        var low=reflection.AddComponent<AudioLowPassFilter>();
        low.cutoffFrequency=1300f;
        var echo=reflection.AddComponent<AudioEchoFilter>();
        echo.delay=85f;
        echo.decayRatio=.25f;
        echo.dryMix=0f;
        echo.wetMix=.65f;
        for(int i=0;i<boots.Length;i++) {
            boots[i]=Resources.Load<AudioClip>("Boots/Boot"+(i+1));
            if(!boots[i]) Debug.LogWarning("Нет Resources/Boots/Boot"+(i+1),this);
        }
        landing=Resources.Load<AudioClip>("Boots/Land");
        slide=GetComponent<PlayerSlide>();
        dash=GetComponent<PlayerDash>();
    }

    void OnEnable()
    {
        previous=transform.position;
        air=distance=fallSpeed=0;
        touchedGround=false;
    }

    void LateUpdate()
    {
        Vector3 delta=transform.position-previous;
        previous=transform.position;
        float dt=Time.deltaTime;
        if(dt<=0 || !body.enabled) return;
        if(dash!=null && dash.IsDashing) mutedUntil=Time.time+dashSilence;
        if(!body.isGrounded) {
            air+=dt;
            fallSpeed=Mathf.Max(fallSpeed,-delta.y/dt);
            return;
        }
        if(touchedGround && air>.14f && fallSpeed>2f && landing) {
            source.pitch=1f;
            float gain=landingVolume*Mathf.Lerp(.32f,.85f,Mathf.InverseLerp(2,12,fallSpeed));
            source.PlayOneShot(landing,gain);
            tail.pitch=1f;
            tail.PlayOneShot(landing,gain*.18f);
            nextStep=Time.time+.17f;
            distance=0;
        }
        touchedGround=true;
        air=fallSpeed=0;
        delta.y=0f;
        float meters=delta.magnitude;
        float speed=meters/dt;
        if(speed<.55f || speed>13f || Time.time<mutedUntil || (slide!=null && slide.IsSliding)) {
            distance=stepDistance*.46f;
            return;
        }
        distance+=meters;
        float run=Mathf.InverseLerp(4,10,speed);
        float stride=stepDistance*Mathf.Lerp(.93f,1.27f,run);
        if(distance<stride || Time.time<nextStep) return;
        distance=Mathf.Min(distance-stride,stride*.25f);
        nextStep=Time.time+.2f;
        last=(last+Random.Range(1,boots.Length))%boots.Length;
        source.pitch=Random.Range(.95f,1.045f);
        if(boots[last]) {
            float gain=stepVolume*Mathf.Lerp(.55f,.88f,run)*(slide && slide.IsCrouching ? .55f : 1f)*Random.Range(.86f,1.05f);
            source.PlayOneShot(boots[last],gain);
            tail.pitch=source.pitch;
            tail.PlayOneShot(boots[last],gain*.16f);
        }
    }

    void OnDestroy() { if(source) Destroy(source.gameObject); }
}
