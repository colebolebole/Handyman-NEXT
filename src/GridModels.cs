using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using HarmonyLib;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Handyman {
    // Loads original models straight from GLB, so no Unity project or asset bundle is needed.
    // A block opts in with Model "hm:NAME". HmBase names the stock prefab that supplies behavior:
    // sounds, wire anchor, light controller and the Activated child that shows a running machine.
    public static class GridModels {
        internal static string Folder;
        internal static bool ForceVisuals; // Set by the lab. Servers otherwise need only the collider.
        static readonly Dictionary<string,Transform> cache=new Dictionary<string,Transform>();
        internal static readonly Dictionary<string,Material> materials=new Dictionary<string,Material>();
        static Transform shelf;

        [HarmonyPatch(typeof(BlockShapeModelEntity),"getPrefab")]
        static class Load {
            static bool Prefix(BlockShapeModelEntity __instance,ref Transform __result){
                string path=__instance.modelNameWithPath;
                if(path==null || !path.StartsWith("hm:",StringComparison.Ordinal))return true;
                __result=Get(path.Substring(3),__instance.block.Properties);
                return false;
            }
        }
        // The pool destroys every material made at runtime along with a discarded block. Ours are shared by all
        // machines of a kind, so the next one placed would turn purple. Take them off before the game looks.
        [HarmonyPatch(typeof(GameObjectPool),"DestroyObject")]
        internal static class Keep {
            static readonly Material[] none=new Material[0];
            static void Prefix(GameObject __0){
                if(__0==null)return;
                foreach(var r in __0.GetComponentsInChildren<Renderer>(true)){
                    foreach(var m in r.sharedMaterials){
                        if(m==null || !m.name.StartsWith("hm",StringComparison.Ordinal) && !Frost.Made(m))continue;
                        r.sharedMaterials=none;
                        break;
                    }
                }
            }
        }
        static float[] Numbers(DynamicProperties p,string key,int count){
            string text;
            if(!p.Values.TryGetValue(key,out text))return null;
            var n=text.Split(',').Select(s=>Single.Parse(s,CultureInfo.InvariantCulture)).ToArray();
            if(n.Length!=count)throw new InvalidDataException(key+" needs "+count+" numbers.");
            return n;
        }
        static Transform Get(string name,DynamicProperties props){
            Transform t;
            if(cache.TryGetValue(name,out t) && t!=null)return t;
            var stock=DataLoader.LoadAsset<Transform>(props.Values["HmBase"]);
            try{t=Compose(name,props,stock);}
            catch(Exception e){
                // A missing or damaged model file falls back to the stock look.
                Debug.LogError("[Handyman] Model "+name+" unavailable, using stock visual. "+e);
                t=stock;
            }
            cache[name]=t;
            return t;
        }
        static Transform Compose(string name,DynamicProperties props,Transform stock){
            var parts=Glb.Read(Path.Combine(Folder,name+".glb"));
            if(shelf==null){
                // Children of an inactive parent stay dormant but clone as active objects.
                var go=new GameObject("HandymanModels");
                go.SetActive(false);
                UnityEngine.Object.DontDestroyOnLoad(go);
                shelf=go.transform;
            }
            var root=UnityEngine.Object.Instantiate(stock,shelf,false);
            root.name="hm:"+name;
            foreach(var c in root.GetComponentsInChildren<Collider>(true))UnityEngine.Object.DestroyImmediate(c);
            foreach(var c in root.GetComponentsInChildren<LODGroup>(true))UnityEngine.Object.DestroyImmediate(c);
            foreach(var c in root.GetComponentsInChildren<EntityMeshCache>(true))UnityEngine.Object.DestroyImmediate(c);
            foreach(var c in root.GetComponentsInChildren<MeshRenderer>(true)){
                var filter=c.GetComponent<MeshFilter>();
                UnityEngine.Object.DestroyImmediate(c);
                if(filter!=null)UnityEngine.Object.DestroyImmediate(filter);
            }
            var o=Numbers(props,"HmOffset",3)??new[]{0f,-.5f,0f};
            var offset=new Vector3(o[0],o[1],o[2]);

            var bounds=new Bounds();
            bool any=false;
            foreach(var p in parts)foreach(var u in p.vertices){
                var v=u+p.pivot;
                if(!any){bounds=new Bounds(v,Vector3.zero);any=true;}else bounds.Encapsulate(v);
            }
            if(!any)throw new InvalidDataException("Empty model.");
            var box=root.gameObject.AddComponent<BoxCollider>();
            var custom=Numbers(props,"HmCollider",6);
            box.center=custom==null?bounds.center+offset:new Vector3(custom[0],custom[1],custom[2]);
            box.size=custom==null?bounds.size:new Vector3(custom[3],custom[4],custom[5]);

            var wire=Numbers(props,"HmWire",3);
            var anchor=root.Find("WireOffset");
            if(wire!=null && anchor!=null)anchor.localPosition=new Vector3(wire[0],wire[1],wire[2]);
            var glow=Numbers(props,"HmLight",8);
            var lamp=root.Find("MainLight");
            if(glow!=null && lamp!=null){
                lamp.localPosition=new Vector3(glow[0],glow[1],glow[2]);
                var light=lamp.GetComponent<Light>();
                if(light!=null){light.type=LightType.Point;light.range=glow[3];light.intensity=glow[4];light.color=new Color(glow[5],glow[6],glow[7]);}
            }
            // Climate units run on demand, not whenever they have power, so their gauge reading switches this child.
            if(props.Values.ContainsKey("HmClimate") && root.Find("Activated")==null){
                var on=new GameObject("Activated");
                on.transform.SetParent(root,false);on.SetActive(false);
            }
            Sounds.Attach(root,props);
            if(GameManager.IsDedicatedServer && !ForceVisuals)return root;

            var look=surface=stock.GetComponentsInChildren<Renderer>(true).SelectMany(r=>r.sharedMaterials).First(x=>x!=null && x.HasProperty("_RMOM"));
            var body=Child(root,"Body",offset);
            var renderers=new List<Renderer>();
            var lit=new List<Transform>();
            // Needles, lamps and glass are only worth drawing up close. GridMotion hides them at a distance.
            var fine=Child(body,"Fine",Vector3.zero);
            foreach(var g in parts.Where(p=>Loose(p.node)).GroupBy(p=>p.node+"/"+p.material.name)){
                var first=g.First();
                bool heavy=first.material.name=="Baked"; // Engine and fan stay visible as far as the machine does.
                var pivot=Child(heavy?body:fine,first.node,first.pivot);
                var t=Child(pivot,first.material.name,Vector3.zero);
                t.gameObject.AddComponent<MeshFilter>().sharedMesh=Build(name+g.Key,g);
                var r=t.gameObject.AddComponent<MeshRenderer>();
                r.sharedMaterial=Surface(name,first.material,look);
                if(heavy)renderers.Add(r);
                else r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            if(fine.childCount>0 || body.Find("Move_Fan")!=null || props.Values.ContainsKey("HmClimate"))root.gameObject.AddComponent<GridMotion>().OnDemand=props.Values.ContainsKey("HmClimate");
            // One mesh per material keeps a detailed machine to a handful of draw calls.
            foreach(var g in parts.Where(p=>!Loose(p.node)).GroupBy(p=>(p.node.StartsWith("On_",StringComparison.Ordinal)?"On_":"")+p.material.name)){
                bool running=g.Key.StartsWith("On_",StringComparison.Ordinal);
                var active=root.Find("Activated");
                var holder=running && active!=null?Child(active,"Indicators",root.InverseTransformPoint(active.position)*-1+offset):body;
                var t=Child(holder,g.Key,Vector3.zero);
                t.gameObject.AddComponent<MeshFilter>().sharedMesh=Build(name+g.Key,g);
                var r=t.gameObject.AddComponent<MeshRenderer>();
                r.sharedMaterial=Surface(name,g.First().material,look);
                if(!running)renderers.Add(r);
                if(g.First().material.name=="Lamp")lit.Add(t);
            }
            var lod=root.gameObject.AddComponent<LODGroup>();
            lod.SetLODs(new[]{new LOD(.015f,renderers.ToArray())});
            lod.RecalculateBounds();
            var controller=lamp==null?null:lamp.GetComponent<LightLOD>();
            if(controller!=null){
                controller.RefIlluminatedMaterials=lit.ToArray();
                // Big lamps stay lit from farther away, as stock street lamps do.
                if(glow!=null)controller.MaxDistance=Math.Max(controller.MaxDistance,glow[3]*5);
            }
            return root;
        }
        static Material surface; // The game's own shader, taken from the first model that loads.
        internal static Material Duct(){
            Material m;
            if(materials.TryGetValue("Duct",out m) && m!=null)return m;
            if(surface==null)return null;
            m=new Material(surface.shader){name="hmDuct"};
            m.SetFloat("_Tint",0);m.SetFloat("_MacroAO",1);m.SetColor("_Color",Color.white);m.SetColor("_EmissionColor",Color.black);
            Finish.Apply(m,Path.Combine(Folder,"duct"));
            return materials["Duct"]=m;
        }
        internal static Material Thread(){
            Material m;
            if(materials.TryGetValue("Thread",out m) && m!=null)return m;
            m=new Material(Shader.Find("Sprites/Default")??Shader.Find("Legacy Shaders/Particles/Alpha Blended")??surface.shader){name="hmThread"};
            return materials["Thread"]=m;
        }
        static bool Loose(string node){
            return node=="Glass" || node=="Screen" || node.StartsWith("Move_",StringComparison.Ordinal) || node.StartsWith("Lit_",StringComparison.Ordinal);
        }
        static Transform Child(Transform parent,string name,Vector3 at){
            var t=parent.Find(name);
            if(t!=null)return t;
            t=new GameObject(name).transform;
            t.SetParent(parent,false);
            t.localPosition=at;
            t.gameObject.layer=0;
            return t;
        }
        static Mesh Build(string name,IEnumerable<GlbPart> parts){
            var pos=new List<Vector3>();var nor=new List<Vector3>();var uv=new List<Vector2>();var tri=new List<int>();
            foreach(var p in parts){
                int first=pos.Count;
                // Loose parts keep their own pivot and hang on a transform placed there.
                pos.AddRange(p.vertices);nor.AddRange(p.normals);
                uv.AddRange(p.uv??new Vector2[p.vertices.Length]);
                tri.AddRange(p.triangles.Select(i=>i+first));
            }
            var mesh=new Mesh{name=name};
            if(pos.Count>65535)mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(pos);mesh.SetNormals(nor);mesh.SetUVs(0,uv);mesh.SetTriangles(tri,0);
            mesh.RecalculateTangents();mesh.RecalculateBounds();
            return mesh;
        }
        static Material Surface(string model,GlbMaterial m,Material stock){
            Material made;
            string key=m.name=="Baked"?model:m.name;
            if(materials.TryGetValue(key,out made) && made!=null)return made;
            if(key=="Glass"){
                var glass=Shader.Find("Game/Glass Thick")??Shader.Find("Legacy Shaders/Transparent/Diffuse");
                made=new Material(glass){name="hmGlass"};
                made.SetColor("_Color",new Color(.9f,.96f,1,.03f));
                materials[key]=made;
                return made;
            }
            if(key=="Screen")return materials[key]=ThermostatFace.Material(stock.shader); // Until a placed thermostat paints its own.
            if(key=="Flame"){
                // Burning gas adds light to whatever is behind it.
                foreach(var name in new[]{"Legacy Shaders/Particles/Additive","Particles/Additive","Mobile/Particles/Additive","Legacy Shaders/Particles/Additive (Soft)","Particles/Standard Unlit","Legacy Shaders/Transparent/Diffuse"}){
                    var glow=Shader.Find(name);
                    if(glow==null)continue;
                    made=new Material(glow){name="hmFlame",mainTexture=Finish.Print(Path.Combine(Folder,"flame.jpg")),renderQueue=3000};
                    if(made.HasProperty("_TintColor"))made.SetColor("_TintColor",new Color(.5f,.5f,.5f,.5f));
                    materials[key]=made;
                    return made;
                }
            }
            made=new Material(stock.shader){name="hm"+key};
            made.SetFloat("_Tint",0);made.SetFloat("_MacroAO",1);
            made.SetColor("_Color",Color.white);made.SetColor("_EmissionColor",Color.black);
            if(m.name=="Baked")Finish.Apply(made,Path.Combine(Folder,model));
            else if(m.name=="Dial" || m.name=="DialT"){
                made.SetTexture("_MainTex",Finish.Print(Path.Combine(Folder,m.name=="Dial"?"dials.jpg":"climate.jpg")));
                made.SetTexture("_Normal",Finish.Flat(new Color(1,.5f,.5f,.5f),true));
                made.SetTexture("_RMOM",Finish.Flat(new Color(m.roughness,0,1,0),true));
            }else{
                var c=m.color.gamma;
                made.SetTexture("_MainTex",Finish.Flat(new Color(c.r,c.g,c.b,1),false));
                made.SetTexture("_Normal",Finish.Flat(new Color(1,.5f,.5f,.5f),true));
                made.SetTexture("_RMOM",Finish.Flat(new Color(m.roughness,m.metallic,1,0),true));
                made.SetTexture("_Emissive",Finish.Flat(Color.white,false));
                // The light controller drives lamps. Indicators are visible only while a machine runs.
                if(m.name.StartsWith("Lit",StringComparison.Ordinal)){
                    // Lenses come in pairs. The lit twin shares every texture.
                    var on=new Material(made){name=made.name+"On"};
                    on.SetTexture("_MainTex",Finish.Flat((m.color*2.2f).gamma,false));
                    on.SetColor("_EmissionColor",m.emission*.9f);
                    materials[key+"On"]=on;
                }else if(m.name!="Lamp")made.SetColor("_EmissionColor",m.emission*.85f);
            }
            materials[key]=made;
            return made;
        }
    }

    sealed class GlbMaterial {
        internal string name;
        internal Color color,emission; // Linear, as stored in the file.
        internal float metallic,roughness;
    }
    sealed class GlbPart {
        internal string node;
        internal Vector3 pivot;
        internal GlbMaterial material;
        internal Vector3[] vertices,normals;
        internal Vector2[] uv;
        internal int[] triangles;
    }
    // Reads the plain subset that Sculta writes: float positions and normals, indexed triangles, node transforms.
    static class Glb {
        internal static List<GlbPart> Read(string path){
            var data=File.ReadAllBytes(path);
            if(data.Length<20 || BitConverter.ToUInt32(data,0)!=0x46546C67 || BitConverter.ToUInt32(data,4)!=2)throw new InvalidDataException("Not a GLB 2 file.");
            int size=BitConverter.ToInt32(data,12);
            var j=JObject.Parse(System.Text.Encoding.UTF8.GetString(data,20,size));
            int bin=20+size+8;
            var parts=new List<GlbPart>();
            var nodes=(JArray)j["nodes"];
            foreach(var n in (JArray)j["scenes"][(int?)j["scene"]??0]["nodes"])Walk(j,nodes,(int)n,Matrix4x4.identity,data,bin,parts);
            return parts;
        }
        static float[] Floats(JToken t,params float[] otherwise){return t==null?otherwise:t.Select(x=>(float)x).ToArray();}
        static void Walk(JObject j,JArray nodes,int index,Matrix4x4 parent,byte[] data,int bin,List<GlbPart> parts){
            var n=nodes[index];
            Matrix4x4 local;
            if(n["matrix"]!=null){
                var f=Floats(n["matrix"]);
                local=new Matrix4x4();
                for(int i=0;i<16;i++)local[i]=f[i];
            }else{
                var t=Floats(n["translation"],0,0,0);var r=Floats(n["rotation"],0,0,0,1);var s=Floats(n["scale"],1,1,1);
                local=Matrix4x4.TRS(new Vector3(t[0],t[1],t[2]),new Quaternion(r[0],r[1],r[2],r[3]),new Vector3(s[0],s[1],s[2]));
            }
            var world=parent*local;
            if(n["mesh"]!=null)foreach(var p in j["meshes"][(int)n["mesh"]]["primitives"]){
                var m=j["materials"][(int)p["material"]];
                var pbr=m["pbrMetallicRoughness"];
                var c=Floats(pbr==null?null:pbr["baseColorFactor"],1,1,1,1);
                var e=Floats(m["emissiveFactor"],0,0,0);
                var part=new GlbPart{node=(string)n["name"]??"",
                    material=new GlbMaterial{name=(string)m["name"],color=new Color(c[0],c[1],c[2]),emission=new Color(e[0],e[1],e[2]),
                        metallic=(float?)pbr["metallicFactor"]??1,roughness=(float?)pbr["roughnessFactor"]??1},
                    vertices=Vectors(j,(int)p["attributes"]["POSITION"],data,bin),normals=Vectors(j,(int)p["attributes"]["NORMAL"],data,bin),
                    triangles=Indices(j,(int)p["indices"],data,bin)};
                var turn=world.inverse.transpose;
                if(p["attributes"]["TEXCOORD_0"]!=null)part.uv=Pairs(j,(int)p["attributes"]["TEXCOORD_0"],data,bin);
                bool flipped=world.determinant<0;
                for(int i=0;i<part.vertices.Length;i++){
                    var v=world.MultiplyPoint3x4(part.vertices[i]);
                    var q=turn.MultiplyVector(part.normals[i]).normalized;
                    // glTF is right-handed. Unity is left-handed.
                    part.vertices[i]=new Vector3(-v.x,v.y,v.z);
                    part.normals[i]=new Vector3(-q.x,q.y,q.z);
                }
                if(!flipped)for(int i=0;i<part.triangles.Length;i+=3){int k=part.triangles[i+1];part.triangles[i+1]=part.triangles[i+2];part.triangles[i+2]=k;}
                if(part.node.StartsWith("Move_",StringComparison.Ordinal)){
                    var at=world.GetColumn(3);
                    part.pivot=new Vector3(-at.x,at.y,at.z);
                    for(int i=0;i<part.vertices.Length;i++)part.vertices[i]-=part.pivot;
                }
                parts.Add(part);
            }
            if(n["children"]!=null)foreach(var c in n["children"])Walk(j,nodes,(int)c,world,data,bin,parts);
        }
        static int Start(JObject j,JToken a,int bin,out int stride,int packed){
            var view=j["bufferViews"][(int)a["bufferView"]];
            stride=(int?)view["byteStride"]??packed;
            return bin+((int?)view["byteOffset"]??0)+((int?)a["byteOffset"]??0);
        }
        static Vector3[] Vectors(JObject j,int accessor,byte[] data,int bin){
            var a=j["accessors"][accessor];
            if((int)a["componentType"]!=5126)throw new InvalidDataException("Float vectors expected.");
            int stride,at=Start(j,a,bin,out stride,12);
            var r=new Vector3[(int)a["count"]];
            for(int i=0;i<r.Length;i++,at+=stride)r[i]=new Vector3(BitConverter.ToSingle(data,at),BitConverter.ToSingle(data,at+4),BitConverter.ToSingle(data,at+8));
            return r;
        }
        static Vector2[] Pairs(JObject j,int accessor,byte[] data,int bin){
            var a=j["accessors"][accessor];
            int stride,at=Start(j,a,bin,out stride,8);
            var r=new Vector2[(int)a["count"]];
            for(int i=0;i<r.Length;i++,at+=stride)r[i]=new Vector2(BitConverter.ToSingle(data,at),BitConverter.ToSingle(data,at+4));
            return r;
        }
        static int[] Indices(JObject j,int accessor,byte[] data,int bin){
            var a=j["accessors"][accessor];
            int type=(int)a["componentType"],width=type==5125?4:type==5123?2:1;
            int stride,at=Start(j,a,bin,out stride,width);
            var r=new int[(int)a["count"]];
            for(int i=0;i<r.Length;i++,at+=width)r[i]=width==4?BitConverter.ToInt32(data,at):width==2?BitConverter.ToUInt16(data,at):data[at];
            return r;
        }
    }

    // Maps baked by art/bake.py, shown with the game's own prop shader so lighting, wetness and
    // reflections match stock equipment.
    static class Finish {
        static Texture2D Read(string path,bool linear){
            var t=new Texture2D(2,2,TextureFormat.RGBA32,true,linear){name="hm"+Path.GetFileNameWithoutExtension(path),wrapMode=TextureWrapMode.Clamp,anisoLevel=6};
            if(!ImageConversion.LoadImage(t,File.ReadAllBytes(path)))throw new InvalidDataException("Unreadable "+path);
            return t;
        }
        static Texture2D Done(Texture2D t){
            t.Compress(true);
            t.Apply(false,true); // Drop the CPU copy.
            return t;
        }
        internal static void Apply(Material made,string stem){
            var source=Read(stem+"_normal.jpg",true);
            var n=source.GetPixels32();
            for(int i=0;i<n.Length;i++)n[i]=new Color32(255,n[i].g,n[i].g,n[i].r); // Packed as the game stores normals.
            // A decoded JPEG has no alpha channel, and the game keeps half of the normal there.
            var normal=new Texture2D(source.width,source.height,TextureFormat.RGBA32,true,true){name=source.name,wrapMode=TextureWrapMode.Clamp,anisoLevel=6};
            normal.SetPixels32(n);normal.Apply(true);
            UnityEngine.Object.Destroy(source);
            made.SetTexture("_MainTex",Done(Read(stem+"_albedo.jpg",false)));
            made.SetTexture("_Normal",Done(normal));
            made.SetTexture("_RMOM",Done(Read(stem+"_surface.jpg",true)));
        }
        internal static Texture2D Print(string path){var t=Done(Read(path,false));t.mipMapBias=-.8f;t.anisoLevel=8;return t;} // Keeps small print readable.
        internal static Texture2D Flat(Color c,bool linear){
            var t=new Texture2D(4,4,TextureFormat.RGBA32,false,linear);
            t.SetPixels(Enumerable.Repeat(c,16).ToArray());
            t.Apply(false,true);
            return t;
        }
    }
}
