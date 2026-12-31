using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Scripting;

namespace Handyman {
    // Draws ductwork on clients: galvanized sections with collars at every joint, and the thin control wires
    // while a duct tool is in hand. Nothing here has a collider or touches the world.
    public sealed class DuctView:MonoBehaviour {
        internal const float Wide=.21f,High=.15f,Section=1.2f,Lift=.28f; // Half sizes. Lift hangs ducts under the ceiling.
        static DuctView live;
        static string wanted="";
        static float tool; // Time until which a duct tool counts as held.
        static Vector3i? picked;
        static readonly HashSet<string> wired=new HashSet<string>(); // Machines with a plant cable, by position.
        internal static bool Wired(Vector3i p){return wired.Contains(HandymanMod.Key(p));}
        internal static int Cables {get{return live==null?0:live.cables.Count;}}
        internal static int Shown {get{return live==null?0:live.made.Count;}}
        readonly Dictionary<string,GameObject> made=new Dictionary<string,GameObject>();
        readonly List<GameObject> wires=new List<GameObject>();
        readonly Dictionary<string,IWireNode> cables=new Dictionary<string,IWireNode>();
        readonly List<MeshRenderer> bare=new List<MeshRenderer>(); // Ducts drawn before the first model brought its material.
        readonly HashSet<string> rough=new HashSet<string>(); // Cables drawn before both machines had loaded.
        LineRenderer aim;
        bool shown;
        float retry;

        internal static void Clear(){wired.Clear();wanted="";picked=null;tool=0;if(live!=null){Destroy(live.gameObject);live=null;}}
        internal static void Set(string text){
            wanted=text??"";
            wired.Clear();
            foreach(var l in wanted.Split('\n'))if(l.StartsWith("P",StringComparison.Ordinal))wired.Add(l.Substring(l.IndexOf('|')+1));
            if(GameManager.IsDedicatedServer && !GridModels.ForceVisuals)return;
            if(live==null){
                var go=new GameObject("HandymanDucts");
                live=go.AddComponent<DuctView>();
            }
            try{live.Build();}catch(Exception e){Debug.LogWarning("[Handyman] Ducts could not be drawn. "+e);}
        }
        internal static bool Any(Func<string,bool> test){return wanted.Split(new[]{'\n'},StringSplitOptions.RemoveEmptyEntries).Any(test);}
        // The tool reports in while it is held.
        internal static void Holding(Vector3i? from){tool=Time.time+.3f;picked=from;if(live==null)Set(wanted);}
        internal static Vector3 Mid(Cell c){return new Vector3(c.X+.5f,c.Y+.5f+Lift,c.Z+.5f);}
        static Vector3 Mid(Vector3i c){return new Vector3(c.x+.5f,c.y+.5f,c.z+.5f);}
        static Vector3i At(string key){var c=DuctRoute.Read(key);return c.Count==0?Vector3i.zero:new Vector3i(c[0].X,c[0].Y,c[0].Z);}

        void Build(){
            var lines=wanted.Split(new[]{'\n'},StringSplitOptions.RemoveEmptyEntries);
            var keep=new HashSet<string>(lines.Where(l=>l[0]=='D' || l[0]=='B'));
            foreach(var k in made.Keys.Where(k=>!keep.Contains(k)).ToArray()){Drop(made[k]);made.Remove(k);}
            foreach(var k in keep){
                if(made.ContainsKey(k))continue;
                int cut=k.IndexOf('|');
                int slash=k.IndexOf('/'),torn=0;
                if(k[0]=='B')Int32.TryParse(k.Substring(1,slash-1),out torn);
                string route=k.Substring(k[0]=='B'?slash+1:1,cut-(k[0]=='B'?slash+1:1));
                char unit=route.Length>1 && route[1]==':'?route[0]:'v'; // The machine it starts at. A vent when nothing is said.
                var corners=DuctRoute.Read(unit=='v'?route:route.Substring(2));
                if(corners.Count==0)continue;
                var go=new GameObject("Duct");
                go.transform.SetParent(transform,false);
                var grille=Mid(At(k.Substring(cut+1)));
                if(torn==0)Piece(go,DuctMesh.Leave(unit,corners),grille,0);
                else{
                    // The broken metre is gone and both ends sag.
                    var cells=DuctRoute.Cells(corners);
                    var head=cells.Take(torn-1).ToList();var tail=cells.Skip(torn).ToList();
                    if(head.Count>1)Piece(go,DuctMesh.Leave(unit,DuctRoute.Corners(head)),Mid(head[head.Count-1]),-1);
                    if(tail.Count>1)Piece(go,DuctRoute.Corners(tail).Select(Mid).ToList(),grille,1);
                }
                made.Add(k,go);
            }
            foreach(var w in wires)Drop(w);
            wires.Clear();
            Cable(lines.Where(l=>l[0]=='P').ToArray());
            foreach(var l in lines.Where(l=>l[0]=='W')){
                int cut=l.IndexOf('|');
                var line=Thread(new Color(.95f,.62f,.12f));
                var a=Mid(At(l.Substring(1,cut-1)));var b=Mid(At(l.Substring(cut+1)));
                line.positionCount=9;
                for(int i=0;i<9;i++){float t=i/8f;line.SetPosition(i,Vector3.Lerp(a,b,t)-Vector3.up*(.35f*4*t*(1-t)));}
                line.gameObject.SetActive(shown);
                wires.Add(line.gameObject);
            }
        }
        // One stretch of duct. A torn end hangs down a little, pivoting on its far end.
        void Piece(GameObject parent,List<Vector3> way,Vector3 end,int torn){
            var mesh=DuctMesh.Make(way,end);
            var go=new GameObject("Piece");
            go.transform.SetParent(parent.transform,false);
            go.transform.localPosition=mesh.At;
            go.AddComponent<MeshFilter>().sharedMesh=mesh.Mesh;
            var skin=go.AddComponent<MeshRenderer>();
            skin.sharedMaterial=GridModels.Duct();
            if(skin.sharedMaterial==null)bare.Add(skin);
            if(torn==0)return;
            Vector3 fixedEnd=torn<0?way[0]:end,loose=torn<0?end:way[0],along=loose-fixedEnd;
            var level=new Vector3(along.x,0,along.z);
            if(level.magnitude<1.5f)return;
            var tilt=Quaternion.AngleAxis(Mathf.Min(6,Mathf.Rad2Deg*.25f/level.magnitude),Vector3.Cross(Vector3.up,level.normalized));
            go.transform.localRotation=tilt;
            go.transform.localPosition=fixedEnd+tilt*(mesh.At-fixedEnd);
        }
        // Cables between plant machines hang in view all the time, like the lines on poles.
        void Cable(string[] list){
            var keep=new HashSet<string>(list);
            foreach(var k in cables.Keys.Where(k=>!keep.Contains(k) || rough.Contains(k)).ToArray()){Return(cables[k]);cables.Remove(k);}
            rough.Clear();
            if(WireManager.Instance==null)return;
            foreach(var k in keep){
                if(cables.ContainsKey(k))continue;
                int cut=k.IndexOf('|');
                bool a,b;
                Vector3 from=Clamp(At(k.Substring(1,cut-1)),out a),to=Clamp(At(k.Substring(cut+1)),out b);
                if(!a || !b)rough.Add(k);
                var node=WireManager.Instance.GetWireNodeFromPool();
                node.SetStartPosition(from);node.SetStartPositionOffset(Vector3.zero);
                node.SetEndPosition(to);node.SetEndPositionOffset(Vector3.zero);
                node.SetWireDip(Lines.Sag((to-from).magnitude));node.SetWireRadius(.02f);
                node.BuildMesh();node.SetWireCanHide(false);node.SetVisible(true);node.TogglePulse(false);
                var wire=node as FastWireNode;
                if(wire!=null && wire.meshCollider!=null)wire.meshCollider.enabled=false;
                cables.Add(k,node);
            }
        }
        // Where the wire tool would attach to this machine.
        static Vector3 Clamp(Vector3i p,out bool known){
            var w=GameManager.Instance.World;
            var t=w==null?null:w.GetTileEntity(p) as TileEntityPowered;
            known=t!=null && t.BlockTransform!=null; // The attachment point comes with the model. Until then the cable is drawn again.
            return Mid(p)+(known?t.GetWireOffset():Vector3.zero);
        }
        static void Return(IWireNode n){if(n!=null && n.GetGameObject()!=null && WireManager.HasInstance)WireManager.Instance.ReturnToPool(n);}
        void OnDestroy(){foreach(var n in cables.Values)Return(n);cables.Clear();}
        static void Drop(GameObject g){
            if(g==null)return;
            foreach(var f in g.GetComponentsInChildren<MeshFilter>())if(f.sharedMesh!=null)Destroy(f.sharedMesh);
            Destroy(g);
        }
        LineRenderer Thread(Color c){
            var go=new GameObject("Control");
            go.transform.SetParent(transform,false);
            var l=go.AddComponent<LineRenderer>();
            l.useWorldSpace=false;l.startWidth=l.endWidth=.025f;l.sharedMaterial=GridModels.Thread();
            l.startColor=l.endColor=c;l.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            return l;
        }
        void LateUpdate(){
            // The game moves its origin on long trips. Everything here is placed in world coordinates.
            if(transform.position!=-Origin.position)transform.position=-Origin.position;
            if(rough.Count>0 && Time.time>=retry){retry=Time.time+2;Cable(wanted.Split(new[]{'\n'},StringSplitOptions.RemoveEmptyEntries).Where(l=>l[0]=='P').ToArray());}
            if(bare.Count>0 && GridModels.Duct()!=null){foreach(var r in bare)if(r!=null)r.sharedMaterial=GridModels.Duct();bare.Clear();}
            bool held=Time.time<tool;
            if(held!=shown){shown=held;foreach(var w in wires)if(w!=null)w.SetActive(held);}
            bool pulling=held && picked!=null;
            if(aim==null){if(!pulling)return;aim=Thread(Color.white);aim.positionCount=2;}
            if(aim.gameObject.activeSelf!=pulling)aim.gameObject.SetActive(pulling);
            if(!pulling)return;
            var me=GameManager.Instance.World==null?null:GameManager.Instance.World.GetPrimaryPlayer();
            if(me==null)return;
            var from=Mid(picked.Value);
            var hit=me.HitInfo;
            var to=hit!=null && hit.bHitValid && hit.hit.distanceSq<36?hit.hit.pos:me.position+Vector3.up*1.3f+me.GetForwardVector()*.8f;
            bool near=(to-from).sqrMagnitude<=ClimateMath.Reach*ClimateMath.Reach;
            aim.startColor=aim.endColor=near?new Color(.45f,.85f,.42f):new Color(.9f,.25f,.2f);
            aim.SetPosition(0,from);aim.SetPosition(1,to);
        }
    }

    // One duct as a single mesh. Straight runs are cut into sections, bends are square boxes.
    sealed class DuctMesh {
        internal Mesh Mesh;
        internal Vector3 At;
        readonly List<Vector3> pos=new List<Vector3>(),nor=new List<Vector3>();
        readonly List<Vector2> uv=new List<Vector2>();
        readonly List<int> tri=new List<int>();
        // The texture holds one panel, and a strip for collars along the bottom.
        const float Strip=.14f;

        internal static DuctMesh Make(List<Vector3> way,Vector3 vent){
            var m=new DuctMesh{At=way[0]};
            var p=way.Select(v=>v-way[0]).ToList();
            // The last stretch comes down behind the vent and stops at the face of the wall, behind the louvres.
            var end=p[p.Count-1];var grille=vent-way[0];
            if(Mathf.Abs(end.y-grille.y)>.05f)p.Add(end=new Vector3(end.x,grille.y,end.z));
            p.Add(grille);
            Tidy(p);
            for(int i=0;i+1<p.Count;i++){
                var d=(p[i+1]-p[i]).normalized;
                float a=i==0?0:Reach(d,p[i]-p[i-1]),b=i+2==p.Count?.5f:Reach(d,p[i+2]-p[i+1]);
                m.Run(p[i]+d*a,p[i+1]-d*b,d);
                if(i+2<p.Count)m.Bend(p[i+1],d,(p[i+2]-p[i+1]).normalized);
            }
            m.Mesh=new Mesh{name="hmDuct"};
            if(m.pos.Count>65535)m.Mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
            m.Mesh.SetVertices(m.pos);m.Mesh.SetNormals(m.nor);m.Mesh.SetUVs(0,m.uv);m.Mesh.SetTriangles(m.tri,0);
            m.Mesh.RecalculateTangents();m.Mesh.RecalculateBounds();
            return m;
        }
        // Drops repeated points, and points in the middle of a rise or fall. A duct never doubles back on itself.
        static void Tidy(List<Vector3> p){
            for(int i=p.Count-1;i>0;i--)if((p[i]-p[i-1]).sqrMagnitude<.0004f)p.RemoveAt(i);
            for(int i=p.Count-2;i>0;i--)if(Upright(p[i]-p[i-1]) && Upright(p[i+1]-p[i]))p.RemoveAt(i);
            for(int i=p.Count-1;i>0;i--)if((p[i]-p[i-1]).sqrMagnitude<.0004f)p.RemoveAt(i);
        }
        static bool Upright(Vector3 v){return Mathf.Abs(v.x)+Mathf.Abs(v.z)<.01f;}
        // Where the duct meets its machine. The lid of a tall unit, or a side opening low on the cabinet.
        // Heights are those of the models, measured from the ground.
        const float Low=.32f;
        internal static List<Vector3> Leave(char unit,List<Cell> corners){
            var way=corners.Select(DuctView.Mid).ToList();
            if(unit=='v' || way.Count<2)return way;
            bool tall=unit!='a';
            float floor=corners[0].Y-(tall?1:0);
            var d=(way[1]-way[0]).normalized;
            if(Mathf.Abs(d.y)>.5f){
                if(d.y>0)way[0]=new Vector3(way[0].x,floor+(unit=='f'?1.88f:unit=='h'?1.69f:.90f),way[0].z);
                return way;
            }
            // Out through the side, up in the next cubic metre, and on at the height of every other duct.
            float low=corners[0].Y+Low;
            var next=new Vector3(way[0].x+d.x,way[0].y,way[0].z+d.z);
            way[0]=new Vector3(way[0].x,low,way[0].z)+d*(tall?.12f:.36f);
            way.Insert(1,new Vector3(next.x,low,next.z));
            if((way[2]-next).sqrMagnitude>.01f)way.Insert(2,next);
            return way;
        }
        // Half the size of a duct along each axis. Nothing along the way it runs.
        static Vector3 Half(Vector3 d){
            Vector3 r,u;Frame(d,out r,out u);
            var h=r*DuctView.Wide+u*DuctView.High;
            return new Vector3(Mathf.Abs(h.x),Mathf.Abs(h.y),Mathf.Abs(h.z));
        }
        // A bend is a box big enough for both ducts that meet in it.
        internal static Vector3 Elbow(Vector3 a,Vector3 b){return Vector3.Max(Half(a),Half(b));}
        // How far that box reaches along this run, so the run starts exactly on its face.
        internal static float Reach(Vector3 along,Vector3 other){
            var e=Elbow(along,other.normalized);
            return Mathf.Abs(along.x)*e.x+Mathf.Abs(along.y)*e.y+Mathf.Abs(along.z)*e.z;
        }
        // Width lies flat on level runs. Upright runs keep their wide side facing north and south.
        static void Frame(Vector3 d,out Vector3 right,out Vector3 up){
            if(Mathf.Abs(d.y)>.5f){right=Vector3.right;up=Vector3.forward;return;}
            up=Vector3.up;right=Vector3.Cross(up,d);
        }
        void Run(Vector3 a,Vector3 b,Vector3 d){
            float length=Vector3.Dot(b-a,d);
            if(length<.02f)return;
            Vector3 r,u;Frame(d,out r,out u);
            int n=Mathf.Max(1,Mathf.RoundToInt(length/DuctView.Section));
            for(int i=0;i<n;i++){
                Tube(a+d*(length*i/n),a+d*(length*(i+1)/n),r*DuctView.Wide,u*DuctView.High,false);
                if(i>0)Collar(a+d*(length*i/n),d,r,u);
            }
            Collar(a+d*.02f,d,r,u);Collar(b-d*.02f,d,r,u);
        }
        void Collar(Vector3 c,Vector3 d,Vector3 r,Vector3 u){
            const float o=.022f,half=.018f;
            Vector3 a=c-d*half,b=c+d*half,w=r*(DuctView.Wide+o),h=u*(DuctView.High+o);
            Tube(a,b,w,h,true);
            Cap(a,-d,w,h);Cap(b,d,w,h);
        }
        void Tube(Vector3 a,Vector3 b,Vector3 w,Vector3 h,bool strip){
            Side(a+w,b+w,h,w);Last(strip);Side(a-w,b-w,-h,-w);Last(strip);
            Side(a+h,b+h,-w,h);Last(strip);Side(a-h,b-h,w,-h);Last(strip);
        }
        // A flat side from a to b, reaching "half" either way across, facing "face".
        void Side(Vector3 a,Vector3 b,Vector3 half,Vector3 face){Quad(a-half,a+half,b+half,b-half,face.normalized);}
        void Cap(Vector3 c,Vector3 face,Vector3 w,Vector3 h){Quad(c-w-h,c+w-h,c+w+h,c-w+h,face);Last(true);}
        void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 n){
            int i=pos.Count;
            pos.Add(a);pos.Add(b);pos.Add(c);pos.Add(d);
            for(int k=0;k<4;k++)nor.Add(n);
            uv.Add(new Vector2(0,Strip));uv.Add(new Vector2(0,1));uv.Add(new Vector2(1,1));uv.Add(new Vector2(1,Strip));
            // Unity shows the side its corners run clockwise around.
            bool turn=Vector3.Dot(Vector3.Cross(b-a,c-a),n)<0;
            tri.Add(i);tri.Add(turn?i+2:i+1);tri.Add(turn?i+1:i+2);tri.Add(i);tri.Add(turn?i+3:i+2);tri.Add(turn?i+2:i+3);
        }
        void Last(bool strip){if(strip)for(int k=uv.Count-4;k<uv.Count;k++)uv[k]=new Vector2(uv[k].x,(uv[k].y-Strip)/(1-Strip)*Strip*.9f+.005f);}
        // A closed box, because the two ducts do not always fill the sides they meet.
        void Bend(Vector3 c,Vector3 into,Vector3 away){
            var e=Elbow(into,away);
            Vector3 x=Vector3.right*e.x,w=Vector3.up*e.y,h=Vector3.forward*e.z;
            foreach(var f in new[]{new[]{x,w,h},new[]{w,h,x},new[]{h,x,w}})foreach(int s in new[]{1,-1}){
                var n=f[0].normalized*s;
                var m=c+f[0]*s;
                Quad(m-f[1]-f[2],m+f[1]-f[2],m+f[1]+f[2],m-f[1]+f[2],n);
            }
        }
    }

    // Action1 picks and links, Action0 cuts, like the game's own wire tool.
    [Preserve]
    public class ItemActionHmDuct:ItemAction {
        bool cut;
        static Vector3i? picked;
        static Vector3i asked;
        static float waiting; // One question at a time, so a late answer never moves the wrong pick.
        public override void ReadFrom(DynamicProperties p){base.ReadFrom(p);string t;cut=p.Values.TryGetValue("Cut",out t) && t=="true";}
        static string Kind(World w,ref Vector3i at){
            var v=w.GetBlock(at);
            if(v.isair || v.Block==null)return null;
            at=Prompt.Parent(at,v);
            string kind;
            return w.GetBlock(at).Block.Properties.Values.TryGetValue("HmClimate",out kind)?kind:null;
        }
        static bool Torn(Vector3i vent){string end="|"+HandymanMod.Key(vent);return DuctView.Any(l=>l[0]=='B' && l.EndsWith(end,StringComparison.Ordinal));}
        static void Say(EntityPlayerLocal me,string text){GameManager.ShowTooltip(me,text,false,false,0);}
        public override void ExecuteAction(ItemActionData data,bool released){
            var me=data.invData.holdingEntity as EntityPlayerLocal;
            if(!released || me==null || Time.time-data.lastUseTime<.3f)return;
            data.lastUseTime=Time.time;
            var hit=me.HitInfo;
            var at=hit==null?Vector3i.zero:hit.hit.blockPos;
            string kind=hit!=null && hit.bHitValid && hit.hit.distanceSq<36?Kind(GameManager.Instance.World,ref at):null;
            if(kind==null){
                if(picked!=null){picked=null;Say(me,"Let go.");}
                else Say(me,cut?"Aim at climate equipment to remove its links.":"Click the unit, the thermostat and each vent, in any order.");
                return;
            }
            if(cut){picked=null;XUiC_Console.Send("duct",at,"cut");return;}
            bool vent=kind==ClimateMath.Vent;
            if(picked==null || picked.Value==at){
                picked=at;
                if(vent && Torn(at)){XUiC_Console.Send("duct",at,"fix");return;}
                Say(me,(kind==ClimateMath.Thermostat?"Thermostat":vent?"Vent":"Unit")+" picked. Now click what it connects to.");
                return;
            }
            if(Time.time<waiting)return;
            waiting=Time.time+2;
            asked=at;
            XUiC_Console.Send("duct",at,"link:"+HandymanMod.Key(picked.Value));
        }
        // The server's answer.
        internal static void Answer(Dictionary<string,string> d){
            var me=GameManager.Instance.World==null?null:GameManager.Instance.World.GetPrimaryPlayer();
            string said,ok;
            bool linking=waiting>0;
            waiting=0;
            if(me==null || !d.TryGetValue("said",out said))return;
            if(d.TryGetValue("ok",out ok) && ok=="true" && picked!=null && linking)picked=asked;
            if(said!="")Say(me,said);
        }
        public override void OnHoldingUpdate(ItemActionData data){if(!cut && data.invData.holdingEntity is EntityPlayerLocal)DuctView.Holding(picked);}
        public override void StopHolding(ItemActionData data){base.StopHolding(data);if(data.invData.holdingEntity is EntityPlayerLocal)picked=null;}
        public override bool IsActionRunning(ItemActionData data){return false;}
        public override ItemActionData CreateModifierData(ItemInventoryData inv,int index){return new ItemActionData(inv,index);}
    }
}
