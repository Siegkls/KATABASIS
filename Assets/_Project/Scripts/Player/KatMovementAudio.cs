using UnityEngine;

[DisallowMultipleComponent]
public sealed class KatMovementAudio : MonoBehaviour
{
    AudioSource events, scrape, ambience;
    AudioClip dash, jump;
    bool wasDash;
    float slideTarget;
    AudioSource Make(bool loop, int priority)
    {
        var a=gameObject.AddComponent<AudioSource>();
        a.playOnAwake=false; a.loop=loop; a.spatialBlend=0;
        a.priority=priority; a.volume=loop?0f:1f;
        return a;
    }
    void Awake()
    {
        events=Make(false,100); scrape=Make(true,150); ambience=Make(true,200);
        dash=Resources.Load<AudioClip>("KatAudio/Dash");
        jump=Resources.Load<AudioClip>("KatAudio/Jump");
        scrape.clip=Resources.Load<AudioClip>("KatAudio/SlideLoop");
        ambience.clip=Resources.Load<AudioClip>("KatAudio/Underworld");
    }
    public void Dash(bool active)
    {
        if(active && !wasDash && dash) events.PlayOneShot(dash,.46f);
        wasDash=active;
    }
    public void Jump() { if(jump) events.PlayOneShot(jump,.27f); }
    public void Slide(bool active,float speed)
    {
        slideTarget=active?Mathf.Lerp(.13f,.42f,Mathf.InverseLerp(3,24,speed)):0f;
        scrape.pitch=Mathf.Lerp(.8f,1.18f,Mathf.InverseLerp(3,24,speed));
    }
    void LateUpdate()
    {
        float dt=Time.unscaledDeltaTime;
        bool paused=Time.timeScale<=0f;
        if(paused) { events.Pause(); scrape.Pause(); ambience.Pause(); return; }
        events.UnPause(); scrape.UnPause(); ambience.UnPause();
        Fade(scrape,slideTarget,dt,12f);
        Fade(ambience,.18f,dt,1.4f);
    }
    static void Fade(AudioSource a,float target,float dt,float rate)
    {
        if(!a.clip) return;
        if(target>0 && !a.isPlaying) a.Play();
        a.volume=Mathf.Lerp(a.volume,target,1f-Mathf.Exp(-rate*dt));
        if(target==0 && a.volume<.002f && a.isPlaying) a.Stop();
    }
    void OnDisable()
    {
        wasDash=false; slideTarget=0;
        if(events) events.Stop(); if(scrape) scrape.Stop(); if(ambience) ambience.Stop();
    }
    void OnDestroy()
    {
        if(events) Destroy(events); if(scrape) Destroy(scrape); if(ambience) Destroy(ambience);
    }
}
