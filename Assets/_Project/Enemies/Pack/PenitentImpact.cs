using UnityEngine;
using UnityEngine.Rendering;

// Fixed size, one dynamic mesh per recently hit enemy. World-space droplets.
[DefaultExecutionOrder(900)]
public sealed class PenitentImpact : MonoBehaviour
{
    const int Max=160;
    struct Drop { public Vector3 pos, vel; public float age, life, width; public bool spark; }
    readonly Drop[] drops=new Drop[Max];
    readonly Vector3[] vertices=new Vector3[Max*6];
    readonly Color[] colors=new Color[Max*6];
    readonly int[] indices=new int[Max*24];
    readonly System.Random random=new System.Random();
    Mesh mesh;
    Material material;
    MeshRenderer output;
    int count, hits;
    Vector3 point, incoming;
    bool fatal;
    float size;
    float Rand(float a,float b) => Mathf.Lerp(a,b,(float)random.NextDouble());

    public void Queue(Vector3 hit,Vector3 direction,bool kill,float scale)
    {
        if(scale<=0) return;
        hits++;
        point+=(hit-point)/hits;
        incoming+=direction;
        fatal|=kill;
        size=scale;
    }

    bool Init()
    {
        var shader=Resources.Load<Shader>("Boots/PenitentSpray");
        if(!shader || !shader.isSupported) {
            Debug.LogWarning("Penitent: проверь Resources/Boots/PenitentSpray.shader и URP.",this);
            enabled=false;return false;
        }
        var go=new GameObject("Oil and sparks");
        go.transform.SetParent(transform,false);
        go.layer=gameObject.layer;
        mesh=new Mesh {name="Penitent impact"};
        mesh.MarkDynamic();
        go.AddComponent<MeshFilter>().sharedMesh=mesh;
        output=go.AddComponent<MeshRenderer>();
        output.shadowCastingMode=ShadowCastingMode.Off;
        output.receiveShadows=false;
        material=new Material(shader);
        output.sharedMaterial=material;
        for(int i=0;i<Max;i++)
            for(int j=0;j<4;j++) {
                int k=i*24+j*6, b=i*6;
                indices[k]=b;indices[k+1]=b+2+j;indices[k+2]=b+2+(j+1)%4;
                indices[k+3]=b+1;indices[k+4]=indices[k+2];indices[k+5]=indices[k+1];
            }
        return true;
    }

    void Emit()
    {
        Vector3 normal=-incoming.normalized;
        if(normal.sqrMagnitude<.1f) normal=transform.forward;
        int n=(fatal?42:19)+Mathf.Min(12,hits-1);
        for(int i=0;i<n;i++) {
            bool spark=i%3==0;
            Vector3 scatter=new Vector3(Rand(-1,1),Rand(-1,1),Rand(-1,1));
            Vector3 v=(normal*.44f+scatter.normalized+Vector3.up*.29f).normalized;
            if(Vector3.Dot(v,normal)<0) v=Vector3.Reflect(v,normal);
            drops[count++]=new Drop {
                pos=point+normal*.052f+scatter*.035f, spark=spark,
                vel=v*(spark?Rand(3.2f,7.2f):Rand(1.3f,4f))*(fatal?1.22f:1f),
                life=spark?Rand(.09f,.23f):Rand(.19f,.44f),
                width=size*(spark?Rand(.007f,.016f):Rand(.016f,.046f))
            };
            if(count==Max) break;
        }
        hits=0;point=incoming=Vector3.zero;fatal=false;
    }

    void LateUpdate()
    {
        float dt=Time.deltaTime;
        if(dt<=0 || (count==0 && hits==0)) return;
        if(!mesh && !Init()) return;
        for(int i=count-1;i>=0;i--) {
            Drop d=drops[i];d.age+=dt;
            d.vel.y-=13f*dt;d.pos+=d.vel*dt;
            if(d.age>=d.life || d.pos.y<transform.position.y-.03f) drops[i]=drops[--count];
            else drops[i]=d;
        }
        if(hits>0 && count<Max) Emit();
        output.enabled=count>0;
        if(count==0) return;
        Matrix4x4 toLocal=transform.worldToLocalMatrix;
        for(int i=0;i<count;i++) {
            Drop d=drops[i];int k=i*6;
            float t=d.age/d.life;
            float r=d.width*(1-t*t);
            Vector3 axis=d.vel.normalized;
            Vector3 u=Vector3.Cross(axis, Mathf.Abs(axis.y)>.96f?Vector3.right:Vector3.up).normalized;
            Vector3 v=Vector3.Cross(axis,u);
            float len=r*(d.spark?9:2.2f);
            vertices[k]=toLocal.MultiplyPoint3x4(d.pos+axis*len*.46f);
            vertices[k+1]=toLocal.MultiplyPoint3x4(d.pos-axis*len);
            vertices[k+2]=toLocal.MultiplyPoint3x4(d.pos+u*r);
            vertices[k+3]=toLocal.MultiplyPoint3x4(d.pos+v*r);
            vertices[k+4]=toLocal.MultiplyPoint3x4(d.pos-u*r);
            vertices[k+5]=toLocal.MultiplyPoint3x4(d.pos-v*r);
            Color c=d.spark?Color.Lerp(new Color(6,2.4f,.42f),new Color(1,.11f,.008f),t):
                new Color(.26f,.003f,.009f)*(1-.55f*t);
            colors[k]=c*(d.spark?1.6f:2.1f);
            colors[k+1]=c*.14f;
            colors[k+2]=colors[k+3]=c;
            colors[k+4]=colors[k+5]=c*.45f;
        }
        mesh.Clear();
        mesh.SetVertices(vertices,0,count*6);
        mesh.SetColors(colors,0,count*6);
        mesh.SetTriangles(indices,0,count*24,0,true);
    }
    void OnDestroy() {if(mesh) Destroy(mesh);if(material) Destroy(material);}
}
