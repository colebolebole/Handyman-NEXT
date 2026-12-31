using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Handyman;
using UnityEngine;

// Looks for holes in every kind of duct joint, then photographs ducts on each machine when run with -Graphics.
public class DuctsLab:IModApi {
    const BindingFlags Any=BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Static|BindingFlags.Instance;
    float next;bool ready;string dir;int step;
    public void InitMod(Mod m){
        if(GamePrefs.GetString(EnumGamePrefs.GameName)!="HandymanAlphaLab")return;
        dir=m.Path;
        ModEvents.GameStartDone.RegisterHandler(Start);
        ModEvents.GameUpdate.RegisterHandler(Update);
    }
    static void Check(bool ok,string msg){if(!ok)throw new Exception(msg);Debug.Log("[lab] ok "+msg);}
    void Start(ref ModEvents.SGameStartDoneData d){next=Time.realtimeSinceStartup+2;ready=true;}
    void Update(ref ModEvents.SGameUpdateData d){
        if(!ready || Time.realtimeSinceStartup<next)return;
        try{
            if(step==0){
                Bends();Machines();
                if(SystemInfo.graphicsDeviceType!=UnityEngine.Rendering.GraphicsDeviceType.Null){Scene();step=1;next=Time.realtimeSinceStartup+1;return;}
            }else Photos();
            Debug.Log("[lab] PASS");
        }catch(Exception e){Debug.Log("[lab] FAIL "+e);}
        ready=false;
        Application.Quit();
    }
    static Vector3 Way(int w){return new Vector3(DuctRoute.Ways[w,0],DuctRoute.Ways[w,1],DuctRoute.Ways[w,2]);}
    static bool Hit(Mesh m,Vector3 o,Vector3 d,float far){
        var v=m.vertices;var t=m.triangles;
        for(int i=0;i<t.Length;i+=3){
            Vector3 a=v[t[i]],e=v[t[i+1]]-a,f=v[t[i+2]]-a,p=Vector3.Cross(d,f);
            float det=Vector3.Dot(e,p);
            if(Mathf.Abs(det)<1e-9f)continue;
            var s=o-a;float u=Vector3.Dot(s,p)/det;
            if(u<-1e-4f || u>1.0001f)continue;
            var q=Vector3.Cross(s,e);float w=Vector3.Dot(d,q)/det;
            if(w<-1e-4f || u+w>1.0001f)continue;
            float at=Vector3.Dot(f,q)/det;
            if(at>0 && at<far)return true;
        }
        return false;
    }
    // Walks along the middle of the duct. Metal must close it in on all four sides, every centimetre.
    static int Holes(List<Vector3> way,Vector3 grille){
        var mesh=DuctMesh.Make(way,grille);int holes=0;
        for(int i=0;i+1<way.Count;i++){
            var d=(way[i+1]-way[i]).normalized;float length=(way[i+1]-way[i]).magnitude;
            var side=Mathf.Abs(d.y)>.5f?Vector3.right:Vector3.up;var across=Vector3.Cross(d,side);
            for(float t=.045f;t<length;t+=.01f)foreach(var s in new[]{side,-side,across,-across})
                if(!Hit(mesh.Mesh,way[i]+d*t+side*.003f+across*.002f-mesh.At,s,.35f))holes++;
        }
        UnityEngine.Object.Destroy(mesh.Mesh);
        return holes;
    }
    static void Bends(){
        int kinds=0;
        for(int a=0;a<6;a++)for(int b=0;b<6;b++){
            if(a==b || a==(b^1))continue;
            var way=new List<Vector3>{Vector3.zero,Way(a)*2,Way(a)*2+Way(b)*2};
            int holes=Holes(way,way[2]+Way(b));
            if(holes>0)throw new Exception("a duct going "+Way(a)+" then "+Way(b)+" has "+holes+" holes");
            kinds++;
        }
        Check(kinds==24,"all "+kinds+" bends are closed");
    }
    static void Machines(){
        // Every way out of every machine, onward in every direction.
        int runs=0;
        foreach(char unit in "fhav")for(int a=0;a<6;a++)for(int b=0;b<6;b++){
            if(b==(a^1) || a==1 && unit!='v')continue;
            int top=unit=='f' || unit=='h'?1:0;
            var from=new Cell(0,10+top,0);var corner=from;for(int i=0;i<3;i++)corner=corner.Step(a);
            var end=corner;for(int i=0;i<3;i++)end=end.Step(b);
            var way=DuctMesh.Leave(unit,DuctRoute.Corners(DuctRoute.Cells(new List<Cell>{from,corner,end})));
            var grille=DuctView.Mid(end)-Vector3.up*DuctView.Lift+(b<2?Vector3.forward:Way(b));
            // The drop to the grille is drawn by the mesh itself, so stop short of it.
            var walk=way.ToList();walk[walk.Count-1]=way[way.Count-1]-(way[way.Count-1]-way[way.Count-2]).normalized*.5f;
            var mesh=DuctMesh.Make(way,grille);int holes=0;
            for(int i=0;i+1<walk.Count;i++){
                var d=(walk[i+1]-walk[i]).normalized;float length=(walk[i+1]-walk[i]).magnitude;
                var side=Mathf.Abs(d.y)>.5f?Vector3.right:Vector3.up;var across=Vector3.Cross(d,side);
                for(float t=.045f;t<length;t+=.02f)foreach(var s in new[]{side,-side,across,-across})
                    if(!Hit(mesh.Mesh,walk[i]+d*t+side*.003f+across*.002f-mesh.At,s,.35f))holes++;
            }
            UnityEngine.Object.Destroy(mesh.Mesh);
            if(holes>0)throw new Exception("unit "+unit+" leaving "+Way(a)+" then "+Way(b)+" has "+holes+" holes: "+String.Join(" ",way.Select(v=>v.ToString("F2")).ToArray()));
            if(a==0 && unit!='v'){
                float lid=mesh.At.y-10,want=unit=='f'?1.88f:unit=='h'?1.69f:.90f;
                if(Mathf.Abs(lid-want)>.011f)throw new Exception("the duct starts at "+lid+" on "+unit);
            }
            runs++;
        }
        Check(runs>80,runs+" ways out of a machine are closed and start on it");
    }
    static readonly string[] units={"hmFurnace","hmHeatPump","hmAirConditioner"};
    Vector3[] look;
    void Scene(){
        typeof(GridModels).GetField("ForceVisuals",Any).SetValue(null,true);
        QualitySettings.globalTextureMipmapLimit=0;QualitySettings.shadowDistance=60;QualitySettings.shadowResolution=ShadowResolution.VeryHigh;
        ((System.Collections.IDictionary)typeof(GridModels).GetField("cache",Any).GetValue(null)).Clear();
        var lines=new List<string>();look=new Vector3[3];
        for(int i=0;i<3;i++){
            int x=i*40,y=300;string unit=units[i];
            Put(unit,new Vector3(x+.5f,y+.5f,.5f),0);
            // A wall with a vent on its near side, and a second vent fed from the first.
            Box(new Vector3(x+3.5f,y+1.5f,-2.5f),new Vector3(7,3,1));Box(new Vector3(x+2.5f,y-.05f,0),new Vector3(14,.1f,14));
            Put("hmVent",new Vector3(x+2.5f,y+2.5f,-1.5f),0);Put("hmVent",new Vector3(x+5.5f,y+2.5f,-1.5f),0);
            string path=i==2?x+","+y+",0;"+x+","+y+",-1;"+x+","+(y+3)+",-1;"+x+","+(y+3)+",-3;"+(x+2)+","+(y+3)+",-3;"+(x+2)+","+(y+2)+",-3":x+","+(y+1)+",0;"+x+","+(y+4)+",0;"+(x+2)+","+(y+4)+",0;"+(x+2)+","+(y+4)+",-3;"+(x+2)+","+(y+2)+",-3";
            lines.Add("D"+"fha"[i]+":"+path+"|"+(x+2)+","+(y+2)+",-3");
            look[i]=new Vector3(x+2.5f,y+2,-1);
        }
        // The vent hangs on the near side of the wall, one block in front of the duct's last cell.
        DuctView.Set(String.Join("\n",lines.Select(l=>l.Substring(0,l.LastIndexOf(','))+",-2").ToArray()));
        Check(DuctView.Shown==3,"three ducts are drawn");
        // Something for the metal to reflect.
        var sky=new Cubemap(16,TextureFormat.RGBA32,true);
        for(int f=0;f<6;f++)for(int j=0;j<16;j++)for(int k=0;k<16;k++)sky.SetPixel((CubemapFace)f,k,j,f==3?new Color(.34f,.31f,.27f):f==2?new Color(.50f,.60f,.72f):Color.Lerp(new Color(.70f,.73f,.76f),new Color(.42f,.39f,.34f),j/15f));
        sky.Apply(true);RenderSettings.defaultReflectionMode=UnityEngine.Rendering.DefaultReflectionMode.Custom;RenderSettings.customReflection=sky;
        var sun=new GameObject("sun").AddComponent<Light>();
        sun.type=LightType.Directional;sun.intensity=1.2f;sun.shadows=LightShadows.Soft;sun.transform.rotation=Quaternion.Euler(42,212,0);sun.cullingMask=1<<31;
        RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;RenderSettings.ambientLight=new Color(.40f,.42f,.46f);
    }
    static void Put(string block,Vector3 at,float turn){
        var go=UnityEngine.Object.Instantiate(((BlockShapeModelEntity)Block.GetBlockValue(block).Block.shape).getPrefab());
        go.position=at;go.rotation=Quaternion.Euler(0,turn,0);
        foreach(var t in go.GetComponentsInChildren<Transform>(true))t.gameObject.layer=31;
    }
    static void Box(Vector3 at,Vector3 size){
        var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.transform.position=at;go.transform.localScale=size;go.layer=31;
        go.GetComponent<Renderer>().material=new Material(Shader.Find("Standard")){color=new Color(.36f,.33f,.29f)};
    }
    void Photos(){
        var live=(DuctView)typeof(DuctView).GetField("live",Any).GetValue(null);
        foreach(var r in live.GetComponentsInChildren<MeshRenderer>()){
            if(r.sharedMaterial==null)throw new Exception("a duct has no material");
            r.gameObject.layer=31;
        }
        Debug.Log("[lab] ok every duct has its material");
        for(int i=0;i<3;i++){
            Shot(units[i],look[i],new Vector3(-.75f,.4f,1),9.5f);
            Shot(units[i]+"_joint",new Vector3(i*40+.5f,300+(i==2?.6f:2.2f),i==2?-.6f:.5f),i==2?new Vector3(-1,.45f,.1f):new Vector3(-.7f,.35f,1),3.4f);
        }
    }
    void Shot(string name,Vector3 at,Vector3 way,float far){
        var cam=new GameObject("cam").AddComponent<Camera>();
        cam.cullingMask=1<<31;cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.44f,.49f,.54f);cam.fieldOfView=45;cam.nearClipPlane=.02f;cam.allowHDR=false;
        cam.transform.position=at+way.normalized*far;cam.transform.LookAt(at);
        var rt=new RenderTexture(900,700,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB){antiAliasing=4};
        cam.targetTexture=rt;cam.Render();RenderTexture.active=rt;
        var tex=new Texture2D(900,700,TextureFormat.RGB24,false);
        tex.ReadPixels(new Rect(0,0,900,700),0,0);tex.Apply();
        File.WriteAllBytes(Path.Combine(dir,name+".png"),ImageConversion.EncodeToPNG(tex));
        cam.gameObject.SetActive(false);
    }
}
