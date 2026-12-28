using UnityEngine;

[DisallowMultipleComponent]
public sealed class KatMovementAudio : MonoBehaviour
{
    AudioSource events, scrape, ambience, wall, metal;
    float metalTarget;
    bool wasSlide;
    float wallTime;
    AudioClip dash, jump;
    bool wasDash;
    bool pausedLast;
    AudioLowPassFilter slideFilter, ambienceFilter;
    float slideTarget;
    AudioSource Make(bool loop, int priority)
    {
        var child=new GameObject("Movement Audio " + priority);
        child.transform.SetParent(transform,false);
        var a=child.AddComponent<AudioSource>();
        a.playOnAwake=false; a.loop=loop; a.spatialBlend=0;
        a.priority=priority; a.volume=loop?0f:1f;
        return a;
    }
    void Awake()
    {
        events=Make(false,100); scrape=Make(true,150); ambience=Make(true,200);
        wall=Make(false,110);
        metal=Make(true,145);
        metal.clip=Resources.Load<AudioClip>("KatAudio/SlideLoop");
        metal.gameObject.AddComponent<AudioHighPassFilter>().cutoffFrequency=1900f;
        metal.gameObject.AddComponent<AudioLowPassFilter>().cutoffFrequency=5800f;
        metal.bypassReverbZones=true;
        wall.spatialBlend=.25f;
        wall.dopplerLevel=0f;
        wall.clip=Resources.Load<AudioClip>("KatCombat/WallKick");
        if (!wall.clip) wall.clip=Resources.Load<AudioClip>("KatAudio/SlideLoop");
        wall.gameObject.AddComponent<AudioLowPassFilter>().cutoffFrequency=2200f;
        events.gameObject.AddComponent<AudioLowPassFilter>().cutoffFrequency=1600f;
        dash=Resources.Load<AudioClip>("KatAudio/Dash");
        jump=Resources.Load<AudioClip>("KatAudio/Jump");
        scrape.clip=Resources.Load<AudioClip>("KatAudio/SlideLoop");
        ambience.clip=Resources.Load<AudioClip>("KatAudio/Underworld");
        // Filters are applied to dedicated child sources, never to weapon audio.
        slideFilter=scrape.gameObject.AddComponent<AudioLowPassFilter>();
        slideFilter.cutoffFrequency=1800f;
        ambienceFilter=ambience.gameObject.AddComponent<AudioLowPassFilter>();
        ambienceFilter.cutoffFrequency=950f;
    }
    public void Dash(bool active)
    {
        if(active && !wasDash && dash) { events.pitch=.83f; events.PlayOneShot(dash,.16f); }
        wasDash=active;
    }
    public void Jump() { if(jump) { events.pitch=Random.Range(.87f,.95f); events.PlayOneShot(jump,.14f); } }
    public void WallJump() {
        if(!wall.clip) return;
        wall.pitch=Random.Range(1.12f,1.24f);
        wall.volume=.27f;
        wall.time=0f;
        wall.Play();
        wallTime=.16f;
    }
    public void Slide(bool active,float speed)
    {
        if(active && !wasSlide && metal.clip) { metal.time=0f; }
        wasSlide=active;
        metalTarget=active?Mathf.Lerp(.018f,.065f,Mathf.InverseLerp(3,24,speed)):0f;
        metal.pitch=Mathf.Lerp(1.12f,1.42f,Mathf.InverseLerp(3,24,speed));
        slideTarget=active?Mathf.Lerp(.035f,.12f,Mathf.InverseLerp(3,24,speed)):0f;
        scrape.pitch=Mathf.Lerp(.92f,1.06f,Mathf.InverseLerp(3,24,speed));
    }
    void LateUpdate()
    {
        float dt=Time.unscaledDeltaTime;
        bool paused=Time.timeScale<=0f;
        if(paused) { if(!pausedLast) { events.Pause(); scrape.Pause(); ambience.Pause(); wall.Pause(); metal.Pause(); } pausedLast=true; return; }
        if(pausedLast) { events.UnPause(); scrape.UnPause(); ambience.UnPause(); wall.UnPause(); metal.UnPause(); pausedLast=false; }
        wallTime=Mathf.Max(0f,wallTime-dt);
        if(wall.isPlaying && wallTime<=0f) Fade(wall,0f,dt,22f);
        Fade(scrape,slideTarget,dt,12f);
        Fade(metal,metalTarget,dt,18f);
        Fade(ambience,.045f,dt,.7f);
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
        wasDash=false; slideTarget=0; wallTime=0;
        if(wall) wall.Stop();
        metalTarget=0f; wasSlide=false;
        if(metal) metal.Stop();
        if(events) events.Stop(); if(scrape) scrape.Stop(); if(ambience) ambience.Stop();
    }
    void OnDestroy()
    {
        if(wall) Destroy(wall.gameObject);
        if(metal) Destroy(metal.gameObject);
        if(events) Destroy(events.gameObject); if(scrape) Destroy(scrape.gameObject); if(ambience) Destroy(ambience.gameObject);
    }
}
