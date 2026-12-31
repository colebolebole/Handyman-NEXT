using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace Handyman {
    // What a machine's instruments show. The server sends it to players standing nearby.
    public struct GridReading {
        public float A,B,C; // Main needle, battery and fuel, each 0 to 1.
        public int Watts,Lamps;
        public float Kwh;
    }

    // Moves needles, lamps, the meter disc and running engines on clients. Reads only, never touches power.
    public sealed class GridMotion:MonoBehaviour {
        const float Near=28,Throw=62;
        internal static readonly Dictionary<Vector3i,GridReading> Latest=new Dictionary<Vector3i,GridReading>();
        internal static bool Lab; // Runs without a player camera.

        sealed class Hand {
            internal Transform t;
            internal string key;
            internal float from,to,angle,speed;
        }
        internal Vector3i At;
        internal bool Placed;
        public bool OnDemand; // The server says when this one runs. Public, so Unity copies it to clones.
        // An engine that is switched on but standing by for the plant makes no noise, smoke or movement.
        internal bool Working;
        float busy=-9;
        ParticleSystem[] smoke;
        Transform[] fans,flames;
        bool lit=true;
        List<Hand> hands;
        Transform[] lamps;
        Renderer[] lenses;
        Transform fine,active,engine,fan,crank,cap,disc;
        Vector3 engineRest;
        Transform[] switches; // Breaker handles, in wiring order.
        float[] thrown;
        int shown=-1;
        ThermostatFace face;
        bool near=true;
        float look,revs,turn,crankFor;

        void OnDestroy(){if(face!=null)face.Drop();}
        void Awake(){
            var body=transform.Find("Body");
            fine=body.Find("Fine");active=transform.Find("Activated");
            engine=body.Find("Move_Engine");fan=body.Find("Move_Fan");crank=body.Find("Move_Crank");cap=body.Find("Move_Cap");
            disc=fine==null?null:fine.Find("Move_Disc");
            var blades=new List<Transform>();
            foreach(Transform t in body)if(t.name.StartsWith("Move_Fan",StringComparison.Ordinal) && t!=fan)blades.Add(t);
            fans=blades.ToArray();
            if(engine!=null)engineRest=engine.localPosition;
            smoke=engine!=null && active!=null?active.GetComponentsInChildren<ParticleSystem>(true):new ParticleSystem[0];
            var handles=new List<Transform>();
            for(Transform t;(t=body.Find("Move_Switch"+handles.Count))!=null;)handles.Add(t);
            switches=handles.ToArray();thrown=new float[switches.Length];
            var screen=fine==null?null:fine.Find("Screen");
            if(screen!=null)face=new ThermostatFace(screen.GetComponentInChildren<MeshRenderer>(true));
            hands=new List<Hand>();
            var found=new List<Transform>();
            var tongues=new List<Transform>();
            if(fine!=null)foreach(Transform t in fine){
                if(t.name.StartsWith("Move_Flame",StringComparison.Ordinal)){tongues.Add(t);continue;}
                if(t.name.StartsWith("Lit_",StringComparison.Ordinal))found.Add(t);
                if(!t.name.StartsWith("Move_",StringComparison.Ordinal) || t==disc)continue;
                string key=t.name.Substring(5);
                // Sweeps match the printed scales in art/dials.py.
                bool quadrant=key=="Battery" || key=="Fuel",dark=key=="Output" || key=="Rpm" || key=="Tank";
                float half=dark?125:120;
                var hand=new Hand{t=t,key=key,from=quadrant?-90:-half,to=quadrant?0:half};
                hand.angle=key.StartsWith("Register",StringComparison.Ordinal)?0:hand.from;
                hands.Add(hand);
            }
            flames=tongues.ToArray();
            found.Sort((a,b)=>Int32.Parse(a.name.Substring(4)).CompareTo(Int32.Parse(b.name.Substring(4))));
            lamps=found.ToArray();
            lenses=new Renderer[lamps.Length];
            for(int i=0;i<lamps.Length;i++)lenses[i]=lamps[i].GetComponentInChildren<Renderer>(true);
        }
        void OnEnable(){shown=-1;look=0;revs=0;}
        void Update(){
            if(Time.time>=look){
                look=Time.time+.5f;
                var cam=Lab?null:Camera.main;
                near=cam==null?Lab:(cam.transform.position-transform.position).sqrMagnitude<Near*Near;
                if(fine!=null && fine.gameObject.activeSelf!=near)fine.gameObject.SetActive(near);
            }
            Demand();
            Poll();
            if(near)Step(Mathf.Min(Time.deltaTime,.05f));
        }
        // Follows the server at any distance, so a unit that stops out of sight also falls silent.
        void Demand(){
            if(!OnDemand || active==null)return;
            GridReading r;
            bool want=Placed && Latest.TryGetValue(At,out r) && (r.Lamps&2)!=0;
            if(active.gameObject.activeSelf!=want)active.gameObject.SetActive(want);
        }
        void Poll(){
            bool on=active!=null && active.gameObject.activeSelf;
            if(on && engine!=null && Placed){
                GridReading r;
                if(Latest.TryGetValue(At,out r) && r.Watts>0)busy=Time.time;
                on=Time.time-busy<3; // Rides over the odd update without load.
            }
            if(on==Working && looked)return;
            Working=on;looked=true;
            foreach(var s in smoke){if(on)s.Play(true);else s.Stop(true);}
        }
        bool looked;
        internal void Step(float dt){
            GridReading r;
            bool heard=Latest.TryGetValue(At,out r) && Placed;
            if(!heard)r=new GridReading();
            if(face!=null && heard)face.Show(r);
            if(Lab){Demand();Poll();}
            bool running=Working;
            if(fans.Length>0)Spin(running,r.A,dt);
            if(flames.Length>0)Burn(running,r.A,dt);
            if(engine!=null)Engine(running,dt);
            for(int i=0;i<switches.Length;i++){
                float want=(r.Lamps>>(16+i)&1)*(switches.Length==1?76:Throw); // One big lever swings further than a breaker.
                if(thrown[i]==want)continue;
                thrown[i]=Mathf.MoveTowards(thrown[i],want,dt*(switches.Length==1?420:600));
                switches[i].localEulerAngles=new Vector3(thrown[i],0,0);
            }
            foreach(var h in hands)Move(h,r,running,dt);
            if(disc!=null && r.Watts>0){
                turn=(turn+Mathf.Min(r.Watts*.18f,540)*dt)%360; // 500 W turns the disc once in four seconds.
                disc.localEulerAngles=new Vector3(0,turn,0);
            }
            if(shown==r.Lamps)return;
            shown=r.Lamps;
            for(int i=0;i<lenses.Length;i++){
                var m=lenses[i].sharedMaterial;
                if(m==null)continue;
                string key=m.name.Substring(2);
                bool lit=key.EndsWith("On",StringComparison.Ordinal),want=(shown>>i&1)!=0;
                if(lit!=want)lenses[i].sharedMaterial=GridModels.materials[want?key+"On":key.Substring(0,key.Length-2)];
            }
        }
        // Fans follow the load and coast down when the unit rests. The axis is the last letter but one of the name.
        void Spin(bool running,float load,float dt){
            revs=Mathf.MoveTowards(revs,running?.45f+.55f*load:0,dt*(running?.35f:.16f));
            if(revs<=0)return;
            for(int i=0;i<fans.Length;i++){
                float at=(turn+i*47)%360;
                fans[i].localEulerAngles=fans[i].name[8]=='Y'?new Vector3(0,at,0):new Vector3(0,0,at);
            }
            turn=(turn+(fans.Length>1?620:980)*revs*dt)%360;
        }
        // The burner lights a few seconds into the start sound. Each tongue then leans and stretches on its own.
        void Burn(bool running,float load,float dt){
            crankFor=running?crankFor+dt:0;
            bool want=running && crankFor>3.2f;
            if(want!=lit){lit=want;foreach(var f in flames)f.gameObject.SetActive(want);}
            if(!want)return;
            float t=Time.time;
            for(int i=0;i<flames.Length;i++){
                float n=Mathf.PerlinNoise(t*5.5f,i*3.7f),m=Mathf.PerlinNoise(t*9f+40,i*2.3f);
                flames[i].localScale=new Vector3(.86f+.3f*m,(.62f+.38f*load)*(.72f+.6f*n),1);
                flames[i].localEulerAngles=new Vector3(0,0,(m-.5f)*16);
            }
        }
        void Engine(bool running,float dt){
            // The starter turns the engine slowly before it fires, in time with the sound.
            crankFor=running && revs<=.12f?crankFor+dt:running?crankFor:0;
            revs=Mathf.MoveTowards(revs,!running?0:crankFor<1.3f?.1f:1,dt*(running?.55f:.3f));
            float t=Time.time;
            // The block shudders hardest as it passes through low revs, then settles.
            float shake=revs<=0?0:revs*.6f+Mathf.Clamp01(1-Mathf.Abs(revs-.3f)*4)*2.2f;
            engine.localPosition=engineRest+new Vector3(Mathf.Sin(t*71)*.0006f,Mathf.Sin(t*97)*.0012f,Mathf.Sin(t*83)*.0008f)*shake;
            engine.localEulerAngles=new Vector3(Mathf.Sin(t*89)*.16f*shake,0,0);
            turn=(turn+1250*revs*dt)%360;
            fan.localEulerAngles=new Vector3(turn,0,0);
            crank.localEulerAngles=new Vector3(turn*.6f,0,0);
            // Exhaust pressure holds the rain cap open and makes it chatter.
            if(cap!=null)cap.localEulerAngles=new Vector3(revs*(34+7*Mathf.Sin(t*31)*Mathf.Sin(t*7.3f)),0,0);
        }
        void Move(Hand h,GridReading r,bool running,float dt){
            float goal;
            if(h.key.StartsWith("Register",StringComparison.Ordinal)){
                int i=h.key[8]-'0';
                double v=r.Kwh/Math.Pow(10,3-i);
                goal=(float)((v/10-Math.Floor(v/10))*360)*(i%2==0?-1:1);
                h.t.localEulerAngles=new Vector3(0,0,goal);
                return;
            }
            float value=h.key=="Battery" || h.key=="Set"?r.B:h.key=="Fuel" || h.key=="Tank"?r.C:h.key=="Rpm"?revs*(.5f-.018f*r.A+.003f*Mathf.Sin(Time.time*13)):r.A;
            goal=Mathf.LerpUnclamped(h.from,h.to,Mathf.Clamp(value,-.01f,1.035f));
            // A sprung movement: quick, slightly overshooting, then still.
            h.speed+=((goal-h.angle)*55-h.speed*8.5f)*dt;
            h.angle+=h.speed*dt;
            h.t.localEulerAngles=new Vector3(0,0,h.angle);
        }

        internal static void Placement(Vector3i pos,BlockEntityData data){
            var m=data==null || data.transform==null?null:data.transform.GetComponent<GridMotion>();
            if(m!=null){m.At=pos;m.Placed=true;}
        }
        [HarmonyPatch(typeof(BlockPowerSource),"OnBlockEntityTransformAfterActivated")]
        internal static class SourcePlaced {static void Postfix(Vector3i __1,BlockEntityData __3){Placement(__1,__3);}}
        [HarmonyPatch(typeof(BlockPowered),"OnBlockEntityTransformAfterActivated")]
        internal static class MeterPlaced {static void Postfix(Vector3i __1,BlockEntityData __3){Placement(__1,__3);}}
    }
}
