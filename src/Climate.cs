using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Scripting;

namespace Handyman {
    // Finds the rooms around each vent and runs the equipment. Server only.
    static class Climate {
        const int Rest=30; // Seconds a unit waits after the supply could not carry it.
        internal sealed class Space {
            internal HashSet<Vector3i> Cells=new HashSet<Vector3i>();
            internal int Walls,Gaps;
            internal string Id,Fault;
            internal double Depth;
            internal Vector3i? Hole; // The gap nearest to the vent.
        }
        sealed class State {internal double Level,Resting,Cap=1,Good,Wait=60;internal bool Raised;internal bool Running;internal int Watts,Starved;}
        static readonly Dictionary<string,Space> spaces=new Dictionary<string,Space>(); // By vent position.
        static readonly Dictionary<ClimatePart,State> states=new Dictionary<ClimatePart,State>();
        static readonly Dictionary<ClimatePart,int> ways=new Dictionary<ClimatePart,int>();
        static readonly Dictionary<ClimatePart,double> weather=new Dictionary<ClimatePart,double>();
        internal static readonly Dictionary<int,string> Kinds=new Dictionary<int,string>();
        static float due,scan;
        static int turn;
        static bool faulty;

        internal static void Reset(){
            spaces.Clear();states.Clear();ways.Clear();weather.Clear();Kinds.Clear();faulty=false;turn=0;due=scan=0;
            foreach(var b in Block.list){
                string kind;
                if(b!=null && b.Properties.Values.TryGetValue("HmClimate",out kind))Kinds[b.blockID]=kind;
            }
            if(Kinds.Count!=ClimateMath.Kinds.Length)throw new Exception("Missing climate equipment");
            ClimateMath.Shelter=Air.Rule();felt.Clear();Drawn.Clear();
        }
        static string Key(ClimatePart p){return p.X+","+p.Y+","+p.Z;}
        internal static Vector3i At(ClimatePart p){return new Vector3i(p.X,p.Y,p.Z);}
        static State Of(ClimatePart p){State s;if(!states.TryGetValue(p,out s))states.Add(p,s=new State());return s;}

        internal static void Placed(Vector3i p,BlockValue v,PlatformUserIdentifierAbs who){
            string kind;
            if(v.ischild || HandymanMod.Book==null || !Kinds.TryGetValue(v.type,out kind))return;
            HandymanMod.Book.PlaceClimate(p.x,p.y,p.z,kind,who==null?null:who.CombinedString);
            HandymanMod.Changed=true;
        }
        internal static void Gone(Vector3i p){
            var b=HandymanMod.Book;
            if(b==null)return;
            var part=b.ClimateAt(p.x,p.y,p.z);
            if(part==null)return;
            Forget(b,part);
        }
        static void Forget(UtilityBook b,ClimatePart p){
            b.RemoveClimate(p.X,p.Y,p.Z);
            spaces.Remove(Key(p));states.Remove(p);ways.Remove(p);weather.Remove(p);
            HandymanMod.Changed=true;
        }

        // --- Rooms ---------------------------------------------------------------------------------
        static readonly Vector3i[] steps={Vector3i.up,Vector3i.down,new Vector3i(0,0,1),new Vector3i(-1,0,0),new Vector3i(0,0,-1),new Vector3i(1,0,0)};
        static readonly BlockFace[] faces={BlockFace.Top,BlockFace.Bottom,BlockFace.North,BlockFace.West,BlockFace.South,BlockFace.East};
        // Building shapes already say which sides are watertight. What holds water holds air.
        static bool Seals(World w,Vector3i p,BlockValue v,BlockFace face){
            if(v.isair)return false;
            var block=v.Block;
            var made=block as BlockCompositeTileEntity;
            if(block is BlockPoweredDoor || made!=null && made.CompositeData!=null && made.CompositeData.HasFeature<TEFeatureDoor>())
                return block.IsMovementBlocked(w,p,v,face);
            return (v.rotatedWaterFlowMask&BlockFaceFlags.FromBlockFace(face))!=0;
        }
        // Null when part of the room is not loaded, so the last known shape stays in use.
        internal static Space Explore(World w,Vector3i start){
            var s=new Space();
            if(w.GetChunkFromWorldPos(start)==null)return null;
            if(w.IsOpenSkyAbove(start.x,start.y,start.z)){s.Fault="Outdoors. Put it in a room with a roof";return s;}
            var open=new Queue<Vector3i>();
            open.Enqueue(start);s.Cells.Add(start);
            var least=start;
            while(open.Count>0){
                var p=open.Dequeue();
                if(p.y<least.y || p.y==least.y && (p.x<least.x || p.x==least.x && p.z<least.z))least=p;
                var here=w.GetBlock(p);
                for(int i=0;i<6;i++){
                    var q=p+steps[i];
                    if(s.Cells.Contains(q))continue;
                    if(q.y<1 || q.y>254){s.Walls++;continue;}
                    if(w.GetChunkFromWorldPos(q)==null)return null;
                    var there=w.GetBlock(q);
                    if(Seals(w,p,here,faces[i]) || Seals(w,q,there,BlockFaceFlags.OppositeFace(faces[i]))){s.Walls++;continue;}
                    // Air under the open sky is outside. Every face that reaches it is a gap.
                    if(w.IsOpenSkyAbove(q.x,q.y,q.z)){
                        s.Gaps++;
                        if(s.Hole==null || (q-start).ToVector3().sqrMagnitude<(s.Hole.Value-start).ToVector3().sqrMagnitude)s.Hole=q;
                        continue;
                    }
                    if(s.Cells.Count>=ClimateMath.RoomLimit){s.Fault="Too large or too open. The limit is "+ClimateMath.RoomLimit+" cubic metres";s.Cells.Clear();return s;}
                    s.Cells.Add(q);open.Enqueue(q);
                }
            }
            s.Id=HandymanMod.Key(least);
            double ground=GroundLevel(w,start);
            if(ground>0)s.Depth=s.Cells.Average(c=>Math.Max(0,ground-c.y-.5));
            return s;
        }
        // The usual height of the ground nearby. A basement is dug, so the ground right above it says little.
        static double GroundLevel(World w,Vector3i at){
            var all=new List<int>();
            for(int ring=8;ring<=14;ring+=6)for(int i=0;i<8;i++){
                double a=i*Math.PI/4;
                int h=w.GetTerrainHeight(at.x+(int)Math.Round(Math.Cos(a)*ring),at.z+(int)Math.Round(Math.Sin(a)*ring));
                if(h>0)all.Add(h);
            }
            if(all.Count<8)return 0;
            all.Sort();
            return all[all.Count/2]+1;
        }
        internal static double DepthAt(World w,Vector3i at){double g=GroundLevel(w,at);return g<=0?0:Math.Max(0,g-at.y);}
        internal static double? Norm; // Set by the lab, which forces the weather.
        static readonly Dictionary<string,double> felt=new Dictionary<string,double>(); // Game day of the last look at each biome.
        // The biome's recent average at sea level. It takes about a game day to follow the weather.
        static double Usual(BiomeDefinition biome,double now){
            var b=HandymanMod.Book;
            if(WeatherManager.forceTemperature>-100 || b==null)return now;
            string name=biome.m_sBiomeName;
            var known=b.Norms.FirstOrDefault(n=>n.Biome==name);
            if(known==null || Double.IsNaN(known.Heat) || Math.Abs(known.Heat)>300){
                b.Norms.RemoveAll(n=>n.Biome==name);
                b.Norms.Add(known=new UtilityBook.Norm{Biome=name,Heat=now});
            }
            double day=GameManager.Instance.World.worldTime/24000.0,last;
            if(!felt.TryGetValue(name,out last) || day<last){felt[name]=day;return known.Heat;}
            if(day-last>.001){
                known.Heat+=(now-known.Heat)*(1-Math.Exp(-(day-last)));
                felt[name]=day;HandymanMod.Changed=true;
            }
            return known.Heat;
        }
        // What an unheated building feels like here.
        internal static double Shell(World w,Vector3i at,double depth,double outside){
            var biome=w.GetBiome(at.x,at.z);
            double usual=Norm!=null?Norm.Value:biome==null?outside:Usual(biome,Lowland(biome))-Altitude(at);
            return ClimateMath.Natural(outside,usual,depth);
        }
        static double Shell(World w,ClimatePart p){return Shell(w,At(p),p.Depth,Outside(w,p));}
        internal static double Shell(ClimatePart p){
            var w=GameManager.Instance.World;
            return w==null?ClimateMath.Sheltered(Weather(p)):Shell(w,p);
        }
        static double Outside(World w,ClimatePart p){
            double t;
            if(w.GetBiome(p.X,p.Z)==null)return weather.TryGetValue(p,out t)?t:70;
            return weather[p]=Sky(w,At(p));
        }
        static double Sky(World w,Vector3i p){
            var biome=w.GetBiome(p.x,p.z);
            return biome==null?70:Lowland(biome)-Altitude(p);
        }
        // The same altitude rule the game applies to players.
        static double Altitude(Vector3i p){return 20*Mathf.Clamp01((p.y-130)/100f);}
        static double Lowland(BiomeDefinition biome){
            const int heat=(int)BiomeDefinition.Probabilities.ProbType.Temperature;
            if(WeatherManager.forceTemperature>-100)return WeatherManager.forceTemperature;
            var now=WeatherManager.Instance==null?null:WeatherManager.Instance.FindBiomeWeather(biome.m_Id);
            return now!=null && now.parameterFinals[heat]!=0?now.parameterFinals[heat]:biome.WeatherGetValue(BiomeDefinition.Probabilities.ProbType.Temperature);
        }
        // A room keeps its warmth when it is measured again. Rooms that join mix their air.
        internal static void Survey(World w,UtilityBook b,ClimatePart vent){
            var s=Explore(w,At(vent));
            if(s==null)return;
            spaces[Key(vent)]=s;
            if(s.Fault!=null){
                if(vent.Room!=null)HandymanMod.Changed=true;
                vent.Room=null;vent.Cells=vent.Walls=vent.Gaps=0;
                return;
            }
            // Settle every vent in this air at once, so each former room is mixed in exactly once by its own volume.
            var here=b.Climate.Where(p=>p.Is(ClimateMath.Vent) && s.Cells.Contains(At(p))).ToArray();
            var past=here.Where(p=>p.Room!=null).GroupBy(p=>p.Room).Select(g=>g.First()).ToArray();
            double size=past.Sum(p=>(double)p.Cells);
            vent.Depth=s.Depth;
            double heat=past.Length==0?Shell(w,vent):size<=0?past[0].Heat:past.Sum(p=>p.Heat*p.Cells)/size;
            foreach(var p in here){
                if(p.Room!=s.Id)HandymanMod.Changed=true;
                spaces[Key(p)]=s;
                p.Room=s.Id;p.Heat=heat;p.Cells=s.Cells.Count;p.Walls=s.Walls;p.Gaps=s.Gaps;p.Depth=s.Depth;
            }
        }
        static bool Indoors(Vector3i p){foreach(var s in spaces.Values)if(s.Cells.Contains(p))return true;return false;}
        internal static ClimatePart VentFor(UtilityBook b,Vector3 at){
            var p=Vector3i.FromVector3Rounded(new Vector3(Mathf.Floor(at.x),Mathf.Floor(at.y+1.2f),Mathf.Floor(at.z)));
            foreach(var s in spaces)if(s.Value.Cells.Contains(p)){
                var v=b.Climate.FirstOrDefault(c=>c.Room==s.Value.Id);
                if(v!=null)return v;
            }
            return null;
        }

        // --- Equipment -----------------------------------------------------------------------------
        static PowerItem Node(ClimatePart p){return PowerManager.Instance.GetPowerItemByWorldPos(At(p));}
        internal static bool Running(ClimatePart p){return Of(p).Running;}
        // Running as hard as its supply allows, which is less than it wants.
        internal static bool Limited(ClimatePart p){var s=Of(p);return s.Running && s.Cap<1 && s.Level>=s.Cap-.001;}
        internal static void Ease(ClimatePart p){states.Remove(p);}
        internal static int Watts(ClimatePart p){return Of(p).Watts;}
        internal static double Level(ClimatePart p){return Of(p).Level;}
        internal static int Way(ClimatePart thermostat){int w;return ways.TryGetValue(thermostat,out w)?w:0;}
        internal static double Weather(ClimatePart p){
            double t;
            var w=GameManager.Instance.World;
            return w!=null?Outside(w,p):weather.TryGetValue(p,out t)?t:70;
        }
        internal static string RoomFault(ClimatePart vent){Space s;return spaces.TryGetValue(Key(vent),out s)?s.Fault:vent.Room==null?"Measuring the room":null;}
        // What stops a unit, in the words a player would use.
        internal static string Snag(ClimatePart p){
            var node=Node(p);
            if(node==null || node.Parent==null)return "Needs a power wire";
            if(HandymanMod.Book!=null && HandymanMod.Book.ThermostatFor(p)==null)return "Not linked. Use the Duct Tool";
            if(!p.Is(ClimateMath.Furnace) && Indoors(At(p)))return "Move it outdoors";
            if(p.Is(ClimateMath.Furnace) && p.Fuel<=0)return "Out of gasoline";
            if(Of(p).Resting>0)return "Not enough power, trying again soon";
            return node.IsPowered?null:"No power";
        }

        internal static void Tick(){
            var b=HandymanMod.Book;
            var w=GameManager.Instance.World;
            if(faulty || b==null || w==null || b.Climate.Count==0 || PowerManager.Instance==null)return;
            try{
                if(Time.time>=scan){
                    scan=Time.time+.5f;
                    var vents=b.Climate.Where(p=>p.Is(ClimateMath.Vent)).ToArray();
                    for(int i=0;i<Math.Min(3,vents.Length);i++)Survey(w,b,vents[turn++%vents.Length]);
                }
                if(Time.time<due)return;
                float step=due==0?1:Mathf.Clamp(Time.time-due+1,1,5);
                due=Time.time+1;
                Prune(w,b);
                Step(w,b,step);
            }catch(Exception e){
                faulty=true;
                Debug.LogWarning("[Handyman] Climate control stopped until the next start. Power and billing are unaffected. "+e);
            }
        }
        static void Prune(World w,UtilityBook b){
            foreach(var p in b.Climate.ToArray()){
                if(w.GetChunkFromWorldPos(At(p))==null)continue;
                string kind;
                if(!Kinds.TryGetValue(w.GetBlock(At(p)).type,out kind) || kind!=p.Kind)Forget(b,p);
            }
        }
        internal static void Step(World w,UtilityBook b,double seconds){
            var rooms=new Dictionary<string,Room>();
            foreach(var v in b.Climate){
                if(!v.Is(ClimateMath.Vent) || v.Room==null)continue;
                if(!rooms.ContainsKey(v.Room))rooms.Add(v.Room,new Room{Id=v.Room,Heat=v.Heat,Outside=Outside(w,v),Shell=Shell(w,v),Cells=v.Cells,Walls=v.Walls,Gaps=v.Gaps});
            }
            var gain=rooms.Keys.ToDictionary(k=>k,k=>0.0);
            var homes=b.Climate.Where(p=>!p.Is(ClimateMath.Thermostat)).ToLookup(p=>b.ThermostatFor(p));
            foreach(var t in b.Climate.Where(p=>p.Is(ClimateMath.Thermostat))){
                var parts=homes[t].ToArray();
                var served=parts.Where(p=>p.Is(ClimateMath.Vent) && p.Room!=null && b.Served(p)).GroupBy(p=>p.Room).Select(g=>{
                    var r=rooms[g.Key];
                    return new Room{Id=r.Id,Heat=r.Heat,Outside=r.Outside,Shell=r.Shell,Loss=g.Average(p=>b.LossTo(p)),Cells=r.Cells,Walls=r.Walls,Gaps=r.Gaps,Vents=g.Count()};
                }).ToArray();
                var machines=parts.Where(p=>!p.Is(ClimateMath.Vent)).ToArray();
                var units=machines.Select(p=>{
                    var s=Of(p);
                    s.Resting=Math.Max(0,s.Resting-seconds);
                    var node=Node(p);
                    // A furnace needs fuel and an outdoor unit needs open air. Power is judged once it is asked for.
                    bool ready=node!=null && node.Parent!=null && s.Resting<=0 && (p.Is(ClimateMath.Furnace)?p.Fuel>0:!Indoors(At(p)));
                    return new ClimateUnit{Kind=p.Kind,Ready=ready,Cap=s.Cap};
                }).ToArray();
                int way=ClimateMath.Plan(t.Mode,t.Target,Way(t),served,units);
                ways[t]=way;
                double push=0;
                bool fire=units.Any(u=>u.Kind==ClimateMath.Furnace && u.Level>0);
                int most=units.Length==0?0:units.Max(u=>u.Watts);
                for(int i=0;i<units.Length;i++)push+=Drive(machines[i],units[i],seconds,units[i].Watts>=most,fire && units[i].Kind!=ClimateMath.Furnace);
                var share=ClimateMath.Share(push,t.Target,served);
                for(int i=0;i<served.Length;i++)gain[served[i].Id]+=share[i]*(1-served[i].Loss);
            }
            foreach(var p in homes[null])if(!p.Is(ClimateMath.Vent))Drive(p,new ClimateUnit{Kind=p.Kind,Watts=ClimateMath.Idle},seconds);
            foreach(var r in rooms.Values)ClimateMath.Drift(r,gain[r.Id],seconds);
            foreach(var v in b.Climate)if(v.Is(ClimateMath.Vent) && v.Room!=null)v.Heat=rooms[v.Room].Heat;
            if(rooms.Count>0)HandymanMod.Changed=true;
        }
        // Asks the circuit for the unit's power and returns the heat it really delivers.
        static double Drive(ClimatePart p,ClimateUnit u,double seconds,bool hungriest=true,bool backed=false){
            var s=Of(p);
            var node=Node(p);
            bool on=node!=null && node.IsPowered && u.Level>0 && node.RequiredPower>=u.Watts;
            if(node!=null && u.Level>0 && node.RequiredPower>=u.Watts && !node.IsPowered){
                // Asked for a few seconds without an answer: the hungriest unit steps back so the others can run.
                // If all of them rested and returned together, a weak supply would never heat anything.
                if(++s.Starved>=4){
                    s.Starved=0;
                    if(hungriest){
                        s.Good=0;
                        if(s.Raised)s.Wait=Math.Min(1920,s.Wait*2);
                        s.Raised=false;
                        // A burning furnace gives far more heat for each watt, so leave the supply to it.
                        if(backed){s.Resting=Math.Min(300,s.Wait);s.Wait=Math.Min(1920,s.Wait*2);u.Watts=ClimateMath.Idle;}
                        // Otherwise run more gently first. An ordinary 300 W bank can still keep a cabin comfortable.
                        else if(!p.Is(ClimateMath.Furnace) && s.Cap>.1)s.Cap=Math.Max(.1,s.Cap*.7);
                        else{s.Resting=Rest;u.Watts=ClimateMath.Idle;}
                    }
                }
            }else s.Starved=0;
            if(node!=null && node.RequiredPower!=u.Watts){
                node.RequiredPower=(ushort)u.Watts;
                node.SendHasLocalChangesToRoot();
            }
            s.Running=on;s.Level=on?u.Level:0;s.Watts=node!=null && node.IsPowered?u.Watts:0;
            if(!on)return 0;
            // Try a little more now and then, less often each time it fails.
            if(Limited(p) && (s.Good+=seconds)>=s.Wait){s.Good=0;s.Cap=Math.Min(1,s.Cap/.7);s.Raised=true;}
            if(p.Is(ClimateMath.Furnace)){
                double need=u.Level*ClimateMath.Burn*seconds,burnt=Math.Min(p.Fuel,need);
                p.Fuel-=burnt;
                return need<=0?0:u.Output*burnt/need; // The last drops give only the heat they hold.
            }
            return u.Output;
        }

        // Lamp 0 power, 1 running, 2 needs attention. A is the load, or the temperature on a thermostat.
        internal static GridReading Read(UtilityBook b,ClimatePart p){
            var r=new GridReading();
            if(p.Is(ClimateMath.Thermostat)){
                var room=ReadingFor(b,p);
                r.A=(float)Scale(room);r.B=(float)Scale(p.Target);
                int way=Way(p);
                r.Lamps=(way>0?1:0)|(way<0?2:0)|(p.Mode==3?4:0);
                return r;
            }
            var node=Node(p);
            r.A=(float)Level(p);r.C=(float)(p.Fuel/ClimateMath.Tank);r.Watts=Watts(p);
            r.Lamps=(node!=null && node.IsPowered?1:0)|(Running(p)?2:0)|(!p.Is(ClimateMath.Vent) && Snag(p)!=null?4:0);
            if(p.Is(ClimateMath.Vent)){var t=b.ThermostatFor(p);r.Lamps=t!=null && p.Room!=null && Way(t)!=0?2:0;}
            return r;
        }
        // Dials run from 30 to 110 degrees.
        internal static double Scale(double heat){return (heat-30)/80;}
        // A thermostat shows the room it hangs in, or its nearest room.
        internal static double ReadingFor(UtilityBook b,ClimatePart t){
            var here=VentFor(b,At(t).ToVector3());
            if(here!=null)return here.Heat;
            var v=b.Climate.Where(p=>p.Is(ClimateMath.Vent) && p.Room!=null && b.ThermostatFor(p)==t).OrderBy(p=>(At(p).ToVector3()-At(t).ToVector3()).sqrMagnitude).FirstOrDefault();
            return v!=null?v.Heat:Shell(t);
        }
        // Tells each player how warm the air around them is. Their own game works out what that does to them.
        internal static void Tell(EntityPlayer player,ClientInfo client){
            if(player==null)return;
            var v=HandymanMod.Book==null?null:VentFor(HandymanMod.Book,player.position);
            if(v!=null && !Fitted(HandymanMod.Book,v))v=null; // A vent on its own is only a grille.
            bool rest=v!=null && Restful(HandymanMod.Book,v);
            // What a building with no equipment would feel like right here. The player's own game knows how sheltered they are.
            var w=GameManager.Instance.World;
            var at=new Vector3i(Mathf.FloorToInt(player.position.x),Mathf.FloorToInt(player.position.y+.1f),Mathf.FloorToInt(player.position.z));
            float shell=(float)Shell(w,at,DepthAt(w,at),Sky(w,at));
            float snow=(float)Outdoors.Cover;
            if(client==null){Air.Set(v!=null,v==null?0:(float)v.Heat,rest,shell);Ground.Set(snow);}
            else client.SendPackage(NetPackageManager.GetPackage<NetPackageHmAir>().Setup(v!=null,v==null?0:(float)v.Heat,rest,shell,snow));
        }
        // Mild weather alone earns nothing. The home needs a working unit with power.
        internal static bool Restful(UtilityBook b,ClimatePart vent){
            if(!ClimateMath.Pleasant(vent.Heat))return false;
            var dials=Dials(b,vent).Where(t=>t.Mode!=3).ToArray();
            return dials.Length>0 && Machines(b,dials).Any(p=>Snag(p)==null && Node(p)!=null && Node(p).IsPowered);
        }
        static bool Fitted(UtilityBook b,ClimatePart vent){return Machines(b,Dials(b,vent)).Any();}
        // A room can have several vents, on different thermostats and even with different owners.
        static ClimatePart[] Dials(UtilityBook b,ClimatePart vent){
            return b.Climate.Where(p=>p.Is(ClimateMath.Vent) && p.Room==vent.Room && b.Served(p)).Select(p=>b.ThermostatFor(p)).Where(t=>t!=null).Distinct().ToArray();
        }
        static IEnumerable<ClimatePart> Machines(UtilityBook b,ClimatePart[] dials){
            return b.Climate.Where(p=>!p.Is(ClimateMath.Vent) && !p.Is(ClimateMath.Thermostat) && dials.Contains(b.ThermostatFor(p)));
        }

        // --- Ducts ---------------------------------------------------------------------------------
        static Cell Of(Vector3i p){return new Cell(p.x,p.y,p.z);}
        // A vent takes its air through the wall it hangs on.
        internal static Vector3i Behind(World w,ClimatePart vent){
            var v=w.GetBlock(At(vent));
            if(v.Block==null || v.Block.shape==null)return At(vent);
            var d=v.Block.shape.GetRotation(v)*Vector3.back;
            return At(vent)+new Vector3i(Mathf.RoundToInt(d.x),Mathf.RoundToInt(d.y),Mathf.RoundToInt(d.z));
        }
        // The way a unit's back faces, counted as in DuctRoute.Ways.
        static int Back(World w,ClimatePart unit){
            var d=Behind(w,unit)-At(unit);
            for(int i=0;i<6;i++)if(DuctRoute.Ways[i,0]==d.x && DuctRoute.Ways[i,1]==d.y && DuctRoute.Ways[i,2]==d.z)return i;
            return -1;
        }
        // Tells a client which machine a duct starts at, so it can draw the joint.
        static string Unit(UtilityBook b,ClimatePart vent){
            var at=DuctRoute.Read(vent.Link);
            var s=at.Count==0?null:b.ClimateAt(at[0].X,at[0].Y,at[0].Z);
            return s==null || s.Is(ClimateMath.Vent)?"":s.Is(ClimateMath.Furnace)?"f:":s.Is(ClimateMath.Pump)?"h:":"a:";
        }
        static bool Tall(string kind){return kind==ClimateMath.Pump || kind==ClimateMath.Furnace;}
        internal static string Link(UtilityBook b,string actor,ClimatePart from,ClimatePart to){
            ClimatePart source,child;
            var w=GameManager.Instance.World;
            b.Match(actor,from,to,out source,out child);
            if(child.Link==Key(source)){
                if(child.Break==0)return "Already connected.";
                child.Break=0;return "Duct repaired.";
            }
            if(child.Is(ClimateMath.Vent) && source.Is(ClimateMath.Thermostat)){b.Join(source,child,null,0,0);return "Vent linked. Now click the unit, and its duct runs by itself.";}
            if(!child.Is(ClimateMath.Vent)){
                b.Join(source,child,null,0,0);
                int ran=0,stuck=0;
                foreach(var v in b.Waiting(source)){
                    if((At(v).ToVector3()-At(child).ToVector3()).sqrMagnitude<=ClimateMath.Reach*ClimateMath.Reach && Lay(w,b,child,v)!=null)ran++;else stuck++;
                }
                return "Linked."+(ran>0?" "+ran+(ran==1?" duct":" ducts")+" run to your vents.":"")+(stuck>0?" "+stuck+" could not be reached. Clear some space or link a closer vent.":ran==0 && !b.Climate.Any(p=>p.Is(ClimateMath.Vent) && b.ThermostatFor(p)==source)?" Now click each vent.":"");
            }
            string said=Lay(w,b,source,child);
            if(said==null)throw new InvalidOperationException("No way through for a duct. Clear some space or move the vent.");
            return said+(b.Feed(child)==null?" Now link one of these vents to a unit.":b.ThermostatFor(child)==null?" Now link the unit to a thermostat.":"");
        }
        static string Lay(World w,UtilityBook b,ClimatePart source,ClimatePart child){
            var start=source.Is(ClimateMath.Vent)?Behind(w,source):At(source)+(Tall(source.Kind)?Vector3i.up:Vector3i.zero);
            var end=Behind(w,child);
            var shut=new HashSet<Vector3i>(b.Climate.SelectMany(p=>Tall(p.Kind)?new[]{At(p),At(p)+Vector3i.up}:new[]{At(p)}));
            int indoors=0;
            // Tall units blow out of the lid. An air conditioner has its fan there, so its duct leaves at the back.
            int first=source.Is(ClimateMath.Vent)?-1:Tall(source.Kind)?0:Back(w,source);
            Func<Cell,double> price=c=>Price(w,new Vector3i(c.X,c.Y,c.Z),shut);
            var path=DuctRoute.Find(Of(start),Of(end),first,price);
            if(path==null && first>=0)path=DuctRoute.Find(Of(start),Of(end),-1,price);
            if(path==null)return null;
            foreach(var c in path)if(!w.IsOpenSkyAbove(c.X,c.Y,c.Z))indoors++;
            b.Join(source,child,DuctRoute.Write(DuctRoute.Corners(path)),indoors,path.Count-indoors);
            return "Duct run, "+path.Count+" m, "+Math.Round(100*b.LossTo(child))+"% lost on the way.";
        }
        // A blast tears every duct it reaches. A duct also falls when the block it hangs from or runs through is smashed.
        internal static void Blast(Vector3 at,float radius){
            Tear(c=>(new Vector3(c.X+.5f,c.Y+.5f,c.Z+.5f)-at).sqrMagnitude<=radius*radius);
        }
        internal static void Smashed(Vector3i p){Tear(c=>c.X==p.x && c.Z==p.z && (c.Y==p.y || c.Y==p.y-1));}
        static void Tear(Func<Cell,bool> hit){
            var b=HandymanMod.Book;
            if(b==null || !Hazards.On || b.Climate.Count==0)return;
            foreach(var v in b.Break(hit)){
                b.Notify(v.Owner,"A duct broke near "+Key(v)+". Click its vent with the Duct Tool to repair it.");
                HandymanMod.Changed=true;
            }
        }
        // Along a ceiling is best. Through a wall costs more, and other machines and doors are kept clear.
        static double Price(World w,Vector3i p,HashSet<Vector3i> shut){
            if(p.y<2 || p.y>253 || shut.Contains(p) || w.GetChunkFromWorldPos(p)==null)return -1;
            var v=w.GetBlock(p);
            if(v.isair){
                if(w.IsOpenSkyAbove(p.x,p.y,p.z))return 3;
                return w.GetBlock(p+Vector3i.up).isair?2.4:1;
            }
            if(v.Block==null)return -1;
            if(v.Block.HasTileEntity || v.ischild)return 30;
            return v.Block.shape!=null && v.Block.shape.IsTerrain()?9:4;
        }
        // Ducts and control wires near a player, for their game to draw.
        internal static readonly Dictionary<int,string> Drawn=new Dictionary<int,string>();
        internal static void Show(Vector3 at,int player,ClientInfo client){
            var b=HandymanMod.Book;
            if(b==null)return;
            var list=new List<string>();
            foreach(var p in b.Climate.Where(p=>p.Link!=null && (At(p).ToVector3()-at).sqrMagnitude<110*110).OrderBy(p=>(At(p).ToVector3()-at).sqrMagnitude).Take(400).OrderBy(p=>p.X).ThenBy(p=>p.Y).ThenBy(p=>p.Z)){
                list.Add(p.Path!=null?(p.Break>0?"B"+p.Break+"/":"D")+Unit(b,p)+p.Path+"|"+HandymanMod.Key(At(p)):"W"+p.Link+"|"+HandymanMod.Key(At(p)));
            }
            foreach(var u in b.Units.Where(u=>Math.Abs(u.X-at.x)<110 && Math.Abs(u.Z-at.z)<110).Take(400)){
                string end=PlantOperations.WireEnd(b,u);
                if(end!=null)list.Add("P"+end+"|"+u.X+","+u.Y+","+u.Z);
            }
            // The resting input of a transfer switch keeps its wire in view.
            foreach(var t in b.Transfers.Where(t=>t.Parked!=null && Math.Abs(t.X-at.x)<110 && Math.Abs(t.Z-at.z)<110).Take(100))list.Add("P"+t.Parked+"|"+t.X+","+t.Y+","+t.Z);
            string text=String.Join("\n",list.ToArray()),last;
            if(Drawn.TryGetValue(player,out last)?last==text:text=="")return;
            Drawn[player]=text;
            if(client==null)DuctView.Set(text);
            else client.SendPackage(NetPackageManager.GetPackage<NetPackageHmDucts>().Setup(text));
        }
        // Where something is, the way a person would say it.
        internal static string Where(Vector3i from,Vector3i to){
            int x=to.x-from.x,y=to.y-from.y,z=to.z-from.z;
            int flat=Mathf.RoundToInt(Mathf.Sqrt(x*x+z*z));
            string way=(z*2>Math.Abs(x)?"north":-z*2>Math.Abs(x)?"south":"")+(x*2>Math.Abs(z)?"east":-x*2>Math.Abs(z)?"west":"");
            string text=flat==0?"":flat+" m "+way;
            if(y!=0)text+=(text==""?"":", ")+Math.Abs(y)+" m "+(y>0?"up":"down");
            return text==""?"right here":text;
        }
        internal static Vector3i? HoleIn(ClimatePart vent){Space s;return spaces.TryGetValue(Key(vent),out s)?s.Hole:null;}
    }

    // Client side. A roof takes less off the weather than in the stock game, and the air in a conditioned room replaces it when that is kinder.
    static class Air {
        const float Settle=30; // Seconds of comfort before it counts as rest.
        static float heat,until,since=-1,again,shell,known;
        static Block source;
        static float roof;
        static bool rests,warned;
        internal static int Swapped; // Shelter constants replaced in the stock formula. The game has two.
        internal static void Reset(){heat=until=again=known=0;since=-1;warned=false;source=null;}
        internal static bool Resting {get{return since>=0;}}
        internal static void Set(bool inside,float t,bool restful=false,float building=Single.NaN){
            if(!Single.IsNaN(building)){shell=building;known=Time.time+3.5f;}
            if(Time.time>until)since=-1; // Word stopped coming in between, so the rest was broken.
            if(inside){heat=t;until=Time.time+3.5f;}else until=0;
            if(!inside || !restful || !Rests()){since=-1;return;}
            if(since<0)since=Time.time;
            if(Time.time-since<Settle || Time.time<again)return;
            again=Time.time+5;
            var world=GameManager.Instance==null?null:GameManager.Instance.World;
            var me=world==null?null:world.GetPrimaryPlayer();
            if(me!=null && !me.IsDead())me.Buffs.AddBuff("hmComfort");
        }
        // Settings live on the thermostat block, because servers send blocks.xml to every client.
        static void Look(){
            var b=Block.GetBlockByName("hmThermostat",false);
            if(b!=null && b==source)return;
            source=b;roof=(float)ClimateMath.StockShelter;rests=false;
            if(b==null)return; // A server without this mod keeps the stock rules.
            string text;float n;
            if(b.Properties.Values.TryGetValue("HmShelter",out text) && Single.TryParse(text,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out n) && n>=0 && n<=30)roof=n;
            else if(text!=null)Debug.LogWarning("[Handyman] HmShelter must be 0 to 30. Using the stock value.");
            rests=b.Properties.Values.TryGetValue("HmComfort",out text) && text=="true";
        }
        internal static float Rule(){Look();return roof;}
        static bool Told {get{return Time.time<known;}}
        // Stands in for the stock shelter number. Zero while the server says what this building feels like.
        internal static float Roof(){return Told?0:Rule();}
        internal static float Indoors(float weather,float shelter){return Told?Mathf.Lerp(weather,shell,shelter):weather;}
        static bool Rests(){Look();return rests;}
        internal static float Feel(float stock){
            if(Time.time>until)return stock;
            return Math.Abs(heat-70)<Math.Abs(stock-70)?heat:stock;
        }
        [HarmonyPatch(typeof(PlayerEntityStats),"GetOutsideTemperature")]
        internal static class Weather {
            static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code){
                // Stock: toward 70 by 30 degrees, once for cold and once for heat. Leave it alone if the game changed.
                var list=code.ToList();
                var at=list.Where(c=>c.opcode==System.Reflection.Emit.OpCodes.Ldc_R4 && (float)c.operand==(float)ClimateMath.StockShelter).ToArray();
                if(at.Length!=2){
                    if(!list.Any(c=>c.opcode==System.Reflection.Emit.OpCodes.Call && (c.operand as System.Reflection.MethodInfo)==AccessTools.Method(typeof(Air),"Roof")))
                        Debug.LogWarning("[Handyman] The game's shelter rule has changed. Buildings keep their stock protection.");
                    return list;
                }
                foreach(var c in at){c.opcode=System.Reflection.Emit.OpCodes.Call;c.operand=AccessTools.Method(typeof(Air),"Roof");}
                Swapped=at.Length;
                return list;
            }
            static void Postfix(PlayerEntityStats __instance,ref float __result){
                var me=__instance.m_entity as EntityPlayerLocal;
                if(me!=null)__result=Indoors(__result,me.shelterPercent);
                __result=Feel(__result);
                Hint(__instance);
            }
        }
        // Once a session, explain why standing indoors is not enough any more.
        static void Hint(PlayerEntityStats s){
            var me=s.m_entity as EntityPlayerLocal;
            if(warned || me==null || me.shelterPercent<.8f || Rule()>=ClimateMath.StockShelter || Time.time<until)return;
            bool cold=me.Buffs.HasBuff("buffElementCold") || me.Buffs.HasBuff("buffElementFreezing");
            if(!cold && !me.Buffs.HasBuff("buffElementHot") && !me.Buffs.HasBuff("buffElementSweltering"))return;
            warned=true;
            GameManager.ShowTooltip(me,cold?"A roof alone does not keep the cold out. Light a fire, dress warmly or heat this room.":"A roof alone does not keep the heat out. An air conditioner or heat pump can cool this room.",false,false,0);
        }
    }
    [Preserve]
    public class NetPackageHmAir:NetPackage {
        float heat,shell,snow;
        bool inside,rest;
        public override NetPackageDirection PackageDirection {get{return NetPackageDirection.ToClient;}}
        public NetPackageHmAir Setup(bool indoors,float t,bool restful,float building,float ground){snow=ground;inside=indoors;heat=t;shell=building;rest=restful;return this;}
        public override void read(PooledBinaryReader r){inside=r.ReadBoolean();heat=r.ReadSingle();rest=r.ReadBoolean();shell=r.ReadSingle();snow=r.ReadSingle();}
        public override void write(PooledBinaryWriter w){base.write(w);w.Write(inside);w.Write(heat);w.Write(rest);w.Write(shell);w.Write(snow);}
        public override void ProcessPackage(World world,GameManager game){Air.Set(inside,heat,rest,shell);Ground.Set(snow);}
    }

    // Thermostats and vents need no wire. The outdoor units and furnace do.
    [Preserve]
    public class BlockClimatePart:Block {
        public override bool HasBlockActivationCommands(WorldBase w,BlockValue v,Vector3i p,EntityAlive who){return true;}
        public override string GetActivationText(WorldBase w,BlockValue v,Vector3i p,EntityAlive who){return Prompt.For(v,who);}
        public override BlockActivationCommand[] GetBlockActivationCommands(WorldBase w,BlockValue v,Vector3i p,EntityAlive who){return new[]{new BlockActivationCommand("open","electric_power",true,false,null)};}
        public override bool OnBlockActivated(string command,WorldBase w,Vector3i p,BlockValue v,EntityPlayerLocal player){
            if(command!="open")return base.OnBlockActivated(command,w,p,v,player);
            XUiC_Console.Open(player,"climate",Prompt.Parent(p,v));
            return true;
        }
        public override void OnBlockEntityTransformAfterActivated(WorldBase w,Vector3i p,BlockValue v,BlockEntityData e){
            base.OnBlockEntityTransformAfterActivated(w,p,v,e);
            GridMotion.Placement(p,e);
        }
        public override void OnBlockRemoved(WorldBase w,Chunk c,Vector3i p,BlockValue v){base.OnBlockRemoved(w,c,p,v);if(!v.ischild)Climate.Gone(p);}
    }
    [Preserve]
    public class BlockClimateUnit:BlockPowered {
        public override string GetActivationText(WorldBase w,BlockValue v,Vector3i p,EntityAlive who){return Prompt.For(v,who);}
        public override BlockActivationCommand[] GetBlockActivationCommands(WorldBase w,BlockValue v,Vector3i p,EntityAlive who){
            return new[]{new BlockActivationCommand("open","electric_power",true,false,null),base.GetBlockActivationCommands(w,v,p,who)[0]};
        }
        public override bool OnBlockActivated(string command,WorldBase w,Vector3i p,BlockValue v,EntityPlayerLocal player){
            if(command!="open")return base.OnBlockActivated(command,w,p,v,player);
            XUiC_Console.Open(player,"climate",Prompt.Parent(p,v));
            return true;
        }
        public override void OnBlockRemoved(WorldBase w,Chunk c,Vector3i p,BlockValue v){base.OnBlockRemoved(w,c,p,v);if(!v.ischild)Climate.Gone(p);}
    }
}
