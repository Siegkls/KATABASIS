using UnityEngine;
using UnityEngine.Events;

// Temporary TestArena health. Replace or connect onDowned when the main HUD is ready.
public sealed class PenitentHealth : MonoBehaviour
{
    [SerializeField,Min(1)] int maxHP=100;
    [SerializeField] bool showHUD=true;
    public UnityEvent onDowned=new UnityEvent();
    public int HP {get; private set;}
    public bool Alive => HP>0;
    float hurtUntil,resetAt;
    void Awake(){ HP=maxHP; }
    public void Hit(int amount)
    {
        if(!Alive || amount<=0) return;
        HP=Mathf.Max(0,HP-amount);
        hurtUntil=Time.time+.24f;
        if(!Alive) {resetAt=Time.time+2f;onDowned.Invoke();}
    }
    void Update(){if(!Alive && Time.time>=resetAt) HP=maxHP;}
    void OnGUI()
    {
        if(!showHUD) return;
        Color old=GUI.color;
        if(Time.time<hurtUntil) {
            GUI.color=new Color(.9f,.04f,0,.68f*(hurtUntil-Time.time));
            GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),Texture2D.whiteTexture);
        }
        GUI.color=new Color(.04f,.04f,.06f,.88f);
        GUI.DrawTexture(new Rect(22,Screen.height-64,184,39),Texture2D.whiteTexture);
        GUI.color=new Color(1,.32f,.11f);
        GUI.DrawTexture(new Rect(30,Screen.height-37,168f*HP/maxHP,5),Texture2D.whiteTexture);
        GUI.color=Color.white;
        GUI.Label(new Rect(30,Screen.height-60,174,25),Alive ? "HP   "+HP+" / "+maxHP : "DOWN   /   RESET");
        GUI.color=old;
    }
}
