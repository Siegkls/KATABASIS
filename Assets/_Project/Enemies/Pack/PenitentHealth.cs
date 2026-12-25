using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public sealed class PenitentHealth : MonoBehaviour
{
    [SerializeField,Min(1)] int maxHP=100;
    [SerializeField] bool showHUD=true;
    public UnityEvent onDowned=new UnityEvent();
    public int HP {get; private set;}
    public bool Alive => HP>0;
    public static bool PlayerDead {get; private set;}
    float hurtUntil, diedAt;
    bool ownsDeath, loading;
    string error="";
    void Awake(){ HP=maxHP; }
    public void Hit(int amount)
    {
        if(!Alive || amount<=0 || PlayerDead) return;
        HP=Mathf.Max(0,HP-amount);
        hurtUntil=Time.time+.24f;
        if(!Alive) {
            ownsDeath=PlayerDead=true;
            diedAt=Time.unscaledTime;
            foreach(var b in GetComponentsInChildren<MonoBehaviour>(true))
                if(b is PlayerMovement || b is PlayerLook || b is PlayerDash || b is PlayerSlide || b is PlayerWeapons) b.enabled=false;
            Time.timeScale=0;
            AudioListener.pause=true;
            Cursor.lockState=CursorLockMode.None;
            Cursor.visible=true;
            onDowned.Invoke();
        }
    }
    void Update(){
        if(!ownsDeath || loading || Time.unscaledTime-diedAt<.5f) return;
        var k=Keyboard.current;
        if(k!=null && (k.rKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame)) Restart();
    }
    void Restart(){
        if(loading) return;
        var scene=SceneManager.GetActiveScene();
        if(scene.buildIndex<0 || !Application.CanStreamedLevelBeLoaded(scene.buildIndex)) {
            error="Add this scene to Build Profiles / Scene List."; return;
        }
        loading=true;
        Time.timeScale=1; AudioListener.pause=false; PlayerDead=false;
        SceneManager.LoadScene(scene.buildIndex);
    }
    void OnDestroy(){if(ownsDeath && !loading){PlayerDead=false;Time.timeScale=1;AudioListener.pause=false;}}
    void OnGUI()
    {
        Color old=GUI.color;
        if(ownsDeath){
            int depth=GUI.depth; GUI.depth=-2000;
            GUI.color=new Color(.025f,.012f,.018f,.96f);
            GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),Texture2D.whiteTexture);
            GUI.color=Color.white;
            float w=Mathf.Min(Screen.width-24,560), x=(Screen.width-w)*.5f, y=Screen.height*.36f;
            var title=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,fontSize=Mathf.Clamp(Screen.height/15,24,64),fontStyle=FontStyle.Bold};
            title.normal.textColor=new Color(.92f,.63f,.38f);
            GUI.Label(new Rect(x,y,w,85),"KATABASIS",title);
            var label=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,fontSize=22};
            GUI.Label(new Rect(x,y+85,w,45),"YOU HAVE FALLEN",label);
            if(Time.unscaledTime-diedAt>=.5f && GUI.Button(new Rect(x,y+145,w,52),"RESTART  [R / ENTER]")) Restart();
            GUI.Label(new Rect(x,y+205,w,45),error,label);
            GUI.depth=depth; GUI.color=old; return;
        }
        if(!showHUD) return;
        if(Time.time<hurtUntil) {
            GUI.color=new Color(.9f,.04f,0,.68f*(hurtUntil-Time.time));
            GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),Texture2D.whiteTexture);
        }
        GUI.color=new Color(.04f,.04f,.06f,.88f);
        GUI.DrawTexture(new Rect(22,Screen.height-64,184,39),Texture2D.whiteTexture);
        GUI.color=new Color(1,.32f,.11f);
        GUI.DrawTexture(new Rect(30,Screen.height-37,168f*HP/maxHP,5),Texture2D.whiteTexture);
        GUI.color=Color.white;
        GUI.Label(new Rect(30,Screen.height-60,174,25),"HP   "+HP+" / "+maxHP);
        GUI.color=old;
    }
}
