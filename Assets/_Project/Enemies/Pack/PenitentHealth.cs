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
    void Awake()
    {
        HP=maxHP;
        fallen=Resources.Load<Texture2D>("KatUI/Fallen");
        logo=Resources.Load<Texture2D>("KatUI/Logo");
    }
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
    Texture2D fallen, logo;
    GUIStyle text;
    int selected;
    static readonly Color cream = new Color(1f,.91f,.75f);
    static readonly Color brass = new Color(.93f,.66f,.34f);
    static readonly Color muted = new Color(.72f,.73f,.75f);
    float Scale => Mathf.Min(Screen.width/1280f, Screen.height/800f);
    float Left => Screen.width*.078f;
    float Top => (Screen.height-800*Scale)*.5f;
    static Rect Row(int i) => new Rect(0,416+i*68,510,58);

    void Update()
    {
        if(!ownsDeath || loading || !Application.isFocused || Time.unscaledTime-diedAt<.5f || Scale<=0) return;
        var mouse = Mouse.current;
        if(mouse!=null && (mouse.delta.ReadValue().sqrMagnitude>.01f || mouse.leftButton.wasPressedThisFrame))
        {
            Vector2 p=mouse.position.ReadValue();
            p=new Vector2((p.x-Left)/Scale,(Screen.height-p.y-Top)/Scale);
            for(int i=0;i<2;i++)
            {
                if(!Row(i).Contains(p)) continue;
                selected=i;
                if(mouse.leftButton.wasPressedThisFrame) { Load(i==1); return; }
            }
        }
        var k=Keyboard.current;
        if(k==null) return;
        if(k.rKey.wasPressedThisFrame) { Load(false); return; }
        if(k.upArrowKey.wasPressedThisFrame || k.downArrowKey.wasPressedThisFrame ||
           k.wKey.wasPressedThisFrame || k.sKey.wasPressedThisFrame) selected=1-selected;
        if(k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame) Load(selected==1);
    }

    void Load(bool menu)
    {
        if(loading) return;
        var scene=SceneManager.GetActiveScene();
        bool available=menu ? Application.CanStreamedLevelBeLoaded("MainMenu")
            : scene.buildIndex>=0 && Application.CanStreamedLevelBeLoaded(scene.buildIndex);
        if(!available)
        {
            error="Добавь сцену "+(menu?"MainMenu":scene.name)+" в Build Profiles → Scene List";
            return;
        }
        loading=true;
        Time.timeScale=1; AudioListener.pause=false; PlayerDead=false;
        if(menu) SceneManager.LoadScene("MainMenu");
        else SceneManager.LoadScene(scene.buildIndex);
    }

    static void Fill(Rect area,Color color)
    {
        GUI.color=color;
        GUI.DrawTexture(area,Texture2D.whiteTexture);
        GUI.color=Color.white;
    }

    void Label(Rect area,string caption,int size,Color color)
    {
        text.fontSize=size;
        text.normal.textColor=color;
        GUI.Label(area,caption,text);
    }

    void DrawDeath()
    {
        if(Event.current.type!=EventType.Repaint || Scale<=0) return;
        if(text==null) text=new GUIStyle(GUI.skin.label) {
            alignment=TextAnchor.MiddleLeft,fontStyle=FontStyle.Bold,wordWrap=false,padding=new RectOffset()
        };
        var matrix=GUI.matrix;
        var tint=GUI.color;
        int depth=GUI.depth;
        GUI.depth=-2000;
        float age=Time.unscaledTime-diedAt;
        float fade=Mathf.SmoothStep(0,1,Mathf.Clamp01(age/.5f));
        Rect screen=new Rect(0,0,Screen.width,Screen.height);
        Fill(screen,new Color(.024f,.014f,.026f,1));
        if(fallen)
        {
            GUI.color=new Color(1,1,1,fade);
            GUI.DrawTexture(screen,fallen,ScaleMode.ScaleAndCrop);
            GUI.color=Color.white;
        }
        if(Screen.width<Screen.height*1.45f) Fill(screen,new Color(0,0,0,.49f));
        GUI.matrix=Matrix4x4.TRS(new Vector3(Left,Top+14*Scale*(1-fade),0),Quaternion.identity,Vector3.one*Scale);
        if(logo) GUI.DrawTexture(new Rect(0,66,432,144),logo,ScaleMode.ScaleToFit);
        else Label(new Rect(0,66,480,144),"KATABASIS",58,cream);
        Fill(new Rect(0,272,42,2),brass);
        Label(new Rect(58,255,460,36),"СЕРДЦЕ ОСТАНОВЛЕНО",19,brass);
        Label(new Rect(0,290,560,82),"ВЫ ПАЛИ",62,cream);
        for(int i=0;i<2;i++)
        {
            Rect r=Row(i);
            bool active=i==selected;
            if(active)
            {
                Fill(r,new Color(.37f,.062f,.052f,.85f));
                Fill(new Rect(0,r.y,4,r.height),brass);
                Fill(new Rect(0,r.yMax-1,510,1),new Color(.92f,.62f,.32f,.6f));
                Label(new Rect(470,r.y,40,58),">",25,brass);
            }
            Label(new Rect(active?32:20,r.y,425,58),i==0?"НАЧАТЬ ЗАНОВО":"В ГЛАВНОЕ МЕНЮ",23,active?cream:muted);
        }
        Fill(new Rect(0,728,510,1),new Color(.8f,.59f,.33f,.5f));
        Label(new Rect(0,742,780,33),loading?"ЗАГРУЗКА…":error!=""?error:
            "R    ЗАНОВО       W / S    ВЫБОР       ENTER    ПРИНЯТЬ",16,error!=""?brass:muted);
        GUI.matrix=matrix;
        Fill(screen,new Color(.13f,.005f,.006f,1-fade));
        GUI.depth=depth;
        GUI.color=tint;
    }

    void OnDestroy(){if(ownsDeath && !loading){PlayerDead=false;Time.timeScale=1;AudioListener.pause=false;}}
    void OnGUI()
    {
        if(ownsDeath) { DrawDeath(); return; }
        Color old=GUI.color;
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
