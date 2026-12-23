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
    AudioClip landing;
    readonly AudioClip[] boots=new AudioClip[4];
    InputAction slide,dash;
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
        source.spatialBlend=0f;
        for(int i=0;i<boots.Length;i++) {
            boots[i]=Resources.Load<AudioClip>("Boots/Boot"+(i+1));
            if(!boots[i]) Debug.LogWarning("Нет Resources/Boots/Boot"+(i+1),this);
        }
        landing=Resources.Load<AudioClip>("Boots/Land");
        var actions=InputSystem.actions;
        if(actions) {
            slide=actions.FindAction("Player/Slide");
            dash=actions.FindAction("Player/Dash");
        }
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
        if(dash!=null && dash.WasPressedThisFrame()) mutedUntil=Time.time+dashSilence;
        if(!body.isGrounded) {
            air+=dt;
            fallSpeed=Mathf.Max(fallSpeed,-delta.y/dt);
            return;
        }
        if(touchedGround && air>.14f && fallSpeed>2f && landing) {
            source.pitch=1f;
            source.PlayOneShot(landing,landingVolume*Mathf.Lerp(.48f,1f,Mathf.InverseLerp(2,12,fallSpeed)));
            nextStep=Time.time+.17f;
            distance=0;
        }
        touchedGround=true;
        air=fallSpeed=0;
        delta.y=0f;
        float meters=delta.magnitude;
        float speed=meters/dt;
        if(speed<.55f || speed>13f || Time.time<mutedUntil || (slide!=null && slide.IsPressed())) {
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
        if(boots[last]) source.PlayOneShot(boots[last],stepVolume*Mathf.Lerp(.72f,1f,run));
    }

    void OnDestroy() { if(source) Destroy(source.gameObject); }
}
