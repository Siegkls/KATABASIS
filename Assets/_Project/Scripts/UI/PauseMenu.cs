using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

[DisallowMultipleComponent]
public class PauseMenu : MonoBehaviour
{
    [Header("Игрок")]
    [SerializeField] private PlayerLook playerLook;
    [Header("Настройки по умолчанию")]
    [SerializeField] private float defaultVolume = 1f;
    [SerializeField] private float defaultSensitivity = 0.04f;
    [SerializeField, Range(55,105)] private float defaultFov = 80;
    [Header("Сцены")]
    [SerializeField] private string menuScene = "MainMenu";
    [SerializeField] private string gameScene = "Awakening";
    public static bool IsPaused { get; private set; }

    enum Page { Home, Settings, Confirm }
    Page page;
    bool main, loading, ownsPause, priorAudioPause;
    float previousTimeScale = 1f;
    float volume, music, sensitivity, fov;
    AwakeningIntro soundtrack;
    Camera eyes;
    Texture2D logo, art;
    GUIStyle text;
    int selected, dragging = -1;
    string warning = "", pending = "";
    static readonly string[] titleRows = {"НАЧАТЬ ИГРУ", "НАСТРОЙКИ", "ВЫЙТИ ИЗ ИГРЫ"};
    static readonly string[] pauseRows = {"ПРОДОЛЖИТЬ", "НАСТРОЙКИ", "НАЧАТЬ ЗАНОВО", "В ГЛАВНОЕ МЕНЮ", "ВЫЙТИ ИЗ ИГРЫ"};
    static readonly string[] prefs = {"ОБЩАЯ ГРОМКОСТЬ", "МУЗЫКА", "ЧУВСТВИТЕЛЬНОСТЬ", "УГОЛ ОБЗОРА", "СБРОСИТЬ НАСТРОЙКИ", "НАЗАД"};
    static readonly string[] confirm = {"ОТМЕНА", "ПОДТВЕРДИТЬ"};
    string[] Rows => page == Page.Settings ? prefs : page == Page.Confirm ? confirm : main ? titleRows : pauseRows;
    static readonly Color cream = new Color(1f,.91f,.75f);
    static readonly Color brass = new Color(.93f,.66f,.34f);
    static readonly Color muted = new Color(.72f,.73f,.75f);
    float Scale => Mathf.Min(Screen.width/1280f, Screen.height/800f);
    float Left => Screen.width * .078f;
    float Top => (Screen.height - 800*Scale)*.5f;
    float StartY => page==Page.Confirm ? 436 : page==Page.Settings ? 272 : main ? 365 : 305;
    Rect Row(int i) => new Rect(0,StartY+i*(page==Page.Settings ? 72 : 68),510,page==Page.Settings && i<4 ? 68 : 58);

    void Awake()
    {
        main = gameObject.scene.name == menuScene;
        logo = Resources.Load<Texture2D>("KatUI/Logo");
        if(main) art = Resources.Load<Texture2D>("KatUI/Backdrop");
        if(!logo || (main && !art)) Debug.LogWarning("Проверь папку Resources/KatUI",this);
    }

    void Start()
    {
        if(!main && !playerLook) playerLook = FindFirstObjectByType<PlayerLook>();
        if(!main) eyes = Camera.main;
        if(!main) soundtrack = FindFirstObjectByType<AwakeningIntro>(FindObjectsInactive.Include);
        music = Mathf.Clamp01(PlayerPrefs.GetFloat("KatMusicVolume",.5f));
        volume = Mathf.Clamp01(PlayerPrefs.GetFloat("MasterVolume",defaultVolume));
        sensitivity = Mathf.Clamp(PlayerPrefs.GetFloat("MouseSensitivity",playerLook ? playerLook.Sensitivity : defaultSensitivity),.005f,.2f);
        fov = Mathf.Clamp(PlayerPrefs.GetFloat("KatVerticalFOV",eyes ? eyes.fieldOfView : defaultFov),55,105);
        ApplySettings();
        if(main) { Time.timeScale = 1; ShowCursor(true); }
    }

    static void ShowCursor(bool visible)
    {
        Cursor.lockState = visible ? CursorLockMode.None : CursorLockMode.Locked;
        Cursor.visible = visible;
    }

    public void Pause()
    {
        if(main || IsPaused || loading || PenitentHealth.PlayerDead) return;
        previousTimeScale = Time.timeScale;
        priorAudioPause = AudioListener.pause;
        IsPaused = ownsPause = true;
        Time.timeScale = 0;
        AudioListener.pause = true;
        Open(Page.Home);
        ShowCursor(true);
    }

    void Restore()
    {
        if(!ownsPause) return;
        Time.timeScale = previousTimeScale;
        AudioListener.pause = priorAudioPause;
        IsPaused = ownsPause = false;
    }

    public void Resume()
    {
        if(!ownsPause || loading) return;
        SaveSettings();
        Restore();
        ShowCursor(false);
    }

    void ApplySettings()
    {
        AudioListener.volume = volume;
        if(soundtrack) soundtrack.SetMusicVolume(music);
        if(playerLook) playerLook.SetSensitivity(sensitivity);
        if(eyes) eyes.fieldOfView = fov;
    }

    void SaveSettings()
    {
        PlayerPrefs.SetFloat("MasterVolume",volume);
        PlayerPrefs.SetFloat("KatMusicVolume",music);
        PlayerPrefs.SetFloat("MouseSensitivity",sensitivity);
        PlayerPrefs.SetFloat("KatVerticalFOV",fov);
        PlayerPrefs.Save();
    }

    void Open(Page next)
    {
        if(page == Page.Settings) SaveSettings();
        page = next;
        selected = 0;
        dragging = -1;
        warning = "";
    }

    void ChangeScene(string name)
    {
        if(!Application.CanStreamedLevelBeLoaded(name))
        {
            Open(Page.Home);
            warning = "Добавь сцену " + name + " в Build Profiles → Scene List";
            Debug.LogError(warning,this);
            return;
        }
        SaveSettings();
        loading = true;
        Restore();
        Time.timeScale = 1;
        ShowCursor(name == menuScene);
        SceneManager.LoadScene(name);
    }

    void Activate(int i)
    {
        if(page == Page.Settings)
        {
            if(i==4) { volume=defaultVolume; music=.5f; sensitivity=defaultSensitivity; fov=defaultFov; ApplySettings(); SaveSettings(); }
            if(i==5) Open(Page.Home);
            return;
        }
        if(page == Page.Confirm)
        {
            if(i==0) { Open(Page.Home); return; }
            if(pending=="quit")
            {
                SaveSettings();
                Restore();
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
            }
            else ChangeScene(pending);
            return;
        }
        if(i==0) { if(main) ChangeScene(gameScene); else Resume(); return; }
        if(i==1) { Open(Page.Settings); return; }
        pending = main || i==4 ? "quit" : i==2 ? gameObject.scene.name : menuScene;
        Open(Page.Confirm);
    }

    float Value(int i) => i==0 ? volume : i==1 ? music : i==2 ? Mathf.InverseLerp(.005f,.2f,sensitivity) : Mathf.InverseLerp(55,105,fov);
    void Adjust(int i,float v)
    {
        v=Mathf.Clamp01(v);
        if(i==0) volume=v;
        if(i==1) music=v;
        if(i==2) sensitivity=Mathf.Lerp(.005f,.2f,v);
        if(i==3) fov=Mathf.Round(Mathf.Lerp(55,105,v));
        ApplySettings();
    }

    void Update()
    {
        if(loading || !Application.isFocused || PenitentHealth.PlayerDead) return;
        var k=Keyboard.current;
        if(k!=null && k.escapeKey.wasPressedThisFrame)
        {
            if(!main && !ownsPause) Pause();
            else if(page!=Page.Home) Open(Page.Home);
            else if(!main) Resume();
            else Activate(2);
            return;
        }
        if(!main && !ownsPause) return;
        int n=Rows.Length;
        var m=Mouse.current;
        if(m!=null && Scale>0)
        {
            var p=m.position.ReadValue();
            p=new Vector2((p.x-Left)/Scale,(Screen.height-p.y-Top)/Scale);
            bool click=m.leftButton.wasPressedThisFrame;
            if(!m.leftButton.isPressed) dragging=-1;
            if(dragging>=0) { Adjust(dragging,(p.x-20)/470); return; }
            if(click || m.delta.ReadValue().sqrMagnitude>.01f)
            {
                for(int i=0;i<n;i++)
                {
                    if(!Row(i).Contains(p)) continue;
                    selected=i;
                    if(!click) break;
                    if(page==Page.Settings && i<4) { dragging=i; Adjust(i,(p.x-20)/470); }
                    else Activate(i);
                    return;
                }
            }
        }
        if(k==null) return;
        if(k.upArrowKey.wasPressedThisFrame || k.wKey.wasPressedThisFrame) selected=(selected+n-1)%n;
        if(k.downArrowKey.wasPressedThisFrame || k.sKey.wasPressedThisFrame) selected=(selected+1)%n;
        if(page==Page.Settings && selected<4)
        {
            int dir=(k.rightArrowKey.wasPressedThisFrame?1:0)-(k.leftArrowKey.wasPressedThisFrame?1:0);
            if(dir!=0) Adjust(selected,Value(selected)+dir*(selected<2 ? .05f : selected==2 ? .0051282f : .02f));
        }
        if(k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame) Activate(selected);
    }

    static void Fill(Rect area,Color color)
    {
        GUI.color=color;
        GUI.DrawTexture(area,Texture2D.whiteTexture);
        GUI.color=Color.white;
    }

    void Label(Rect area,string caption,int size,Color color,bool right=false)
    {
        text.fontSize=size;
        text.alignment=right?TextAnchor.MiddleRight:TextAnchor.MiddleLeft;
        text.normal.textColor=color;
        GUI.Label(area,caption,text);
    }

    void OnGUI()
    {
        if((!main && !ownsPause) || Event.current.type!=EventType.Repaint || Scale<=0) return;
        if(text==null) text=new GUIStyle(GUI.skin.label){fontStyle=FontStyle.Bold,wordWrap=false,padding=new RectOffset()};
        var old=GUI.matrix; var tint=GUI.color; int depth=GUI.depth;
        GUI.depth=-1100; GUI.color=Color.white;
        Rect screen=new Rect(0,0,Screen.width,Screen.height);
        if(main && art) GUI.DrawTexture(screen,art,ScaleMode.ScaleAndCrop);
        else Fill(screen,new Color(.014f,.02f,.045f,main?1:.76f));
        if(page!=Page.Home || Screen.width<Screen.height*1.4f) Fill(screen,new Color(0,0,0,.37f));
        GUI.matrix=Matrix4x4.TRS(new Vector3(Left,Top,0),Quaternion.identity,Vector3.one*Scale);
        float w=page==Page.Home && main?570:420;
        Rect brand=new Rect(0,52,w,w/3);
        if(logo) GUI.DrawTexture(brand,logo,ScaleMode.ScaleToFit);
        else Label(brand,"KATABASIS",58,cream);
        string heading=page==Page.Settings?"НАСТРОЙКИ":page==Page.Confirm?"ПОДТВЕРЖДЕНИЕ":main?"I    /    ПРОБУЖДЕНИЕ":"ПАУЗА";
        float y=page==Page.Home && main?261:211;
        Fill(new Rect(0,y+17,42,2),brass);
        Label(new Rect(58,y,460,36),heading,19,brass);
        if(page==Page.Confirm)
        {
            string q=pending=="quit"?"Выйти из игры?":pending==menuScene?"Вернуться в главное меню?":"Начать уровень заново?";
            Label(new Rect(0,307,615,46),q,30,cream);
            if(!main) Label(new Rect(0,358,630,35),"Прогресс на этом уровне будет потерян.",19,muted);
        }
        var rows=Rows;
        for(int i=0;i<rows.Length;i++)
        {
            Rect r=Row(i);
            bool active=i==selected;
            if(page==Page.Settings && i<4)
            {
                string number=i<2?Mathf.RoundToInt(Value(i)*100)+"%":i==2?sensitivity.ToString("F3"):Mathf.RoundToInt(fov)+"°";
                Label(new Rect(20,r.y,470,34),rows[i],19,active?cream:muted);
                Label(new Rect(20,r.y,470,34),number,20,brass,true);
                float width=470*Value(i);
                Fill(new Rect(20,r.y+50,470,4),new Color(.25f,.22f,.2f));
                Fill(new Rect(20,r.y+50,width,4),brass);
                Fill(new Rect(16+width,r.y+42,8,20),active?cream:brass);
                continue;
            }
            if(active)
            {
                Fill(r,new Color(.37f,.062f,.052f,.85f));
                Fill(new Rect(0,r.y,4,r.height),brass);
                Fill(new Rect(0,r.yMax-1,510,1),new Color(.92f,.62f,.32f,.6f));
                Label(new Rect(451,r.y,40,58),">",25,brass,true);
            }
            Label(new Rect(active?32:20,r.y,425,58),rows[i],23,active?cream:muted);
        }
        Fill(new Rect(0,728,510,1),new Color(.8f,.59f,.33f,.5f));
        string hint=page==Page.Home?(main?"W / S    ВЫБОР       ENTER    ПРИНЯТЬ":"ESC    ПРОДОЛЖИТЬ"):page==Page.Settings?"← / →    ИЗМЕНИТЬ       ESC    НАЗАД":"ESC    ОТМЕНА";
        Label(new Rect(0,742,720,33),loading?"ЗАГРУЗКА…":warning!=""?warning:hint,16,warning!=""?brass:muted);
        GUI.matrix=old; GUI.color=tint; GUI.depth=depth;
    }

    void OnDisable()
    {
        if(ownsPause) Resume();
    }
}
