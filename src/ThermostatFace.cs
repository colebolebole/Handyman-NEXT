using System;
using System.IO;
using UnityEngine;

namespace Handyman {
    // The thermostat's round screen: the room in big figures, what the system is doing, and the target below it.
    // The ring has a tick for every degree from 30 to 110. Ticks between the room and the target light up, and a
    // white marker stands at the target. Each placed thermostat paints its own copy, only when something changes.
    sealed class ThermostatFace {
        const int Size=512,Ticks=81,Coldest=30;
        static readonly Color32 Back=new Color32(24,24,26,255),White=new Color32(255,255,255,255);
        static readonly Color32[] Bright={new Color32(150,152,156,255),new Color32(244,104,24,255),new Color32(84,178,255,255)};
        static readonly Color32[] Dim={new Color32(66,68,72,255),new Color32(104,42,22,255),new Color32(30,68,108,255)};
        static Color32[] sheet; // Made by art/dials.py. Rows run from the bottom up, as Unity reads them.
        static readonly Color32[] canvas=new Color32[Size*Size];

        readonly MeshRenderer screen;
        Material skin;
        Texture2D picture;
        int shown=Int32.MinValue;

        internal ThermostatFace(MeshRenderer r){screen=r;}
        internal void Drop(){
            if(skin!=null)UnityEngine.Object.Destroy(skin);
            if(picture!=null)UnityEngine.Object.Destroy(picture);
            skin=null;picture=null;
        }
        internal void Show(GridReading r){
            int room=Mathf.RoundToInt(Coldest+r.A*80),target=Mathf.RoundToInt(Coldest+r.B*80);
            int state=(r.Lamps&4)!=0?3:(r.Lamps&1)!=0?1:(r.Lamps&2)!=0?2:0;
            int now=(room+500)*10000+target*10+state;
            if(now==shown || screen==null)return;
            shown=now;
            if(picture==null){
                picture=Blank();
                skin=Dress(screen.sharedMaterial,picture);
                screen.sharedMaterial=skin;
            }
            Paint(room,target,state);
            picture.SetPixels32(canvas);picture.Apply(true);
        }

        internal static Material Material(Shader shader){
            var t=Blank();
            Paint(70,70,0);
            t.SetPixels32(canvas);t.Apply(true);
            var m=new Material(shader){name="hmScreen"};
            m.SetFloat("_Tint",0);m.SetFloat("_MacroAO",1);m.SetColor("_Color",Color.white);
            m.SetTexture("_Normal",Finish.Flat(new Color(1,.5f,.5f,.5f),true));
            m.SetTexture("_RMOM",Finish.Flat(new Color(.3f,0,1,0),true));
            return Dress(m,t);
        }
        static Material Dress(Material from,Texture2D t){
            var m=new Material(from){name="hmScreen"};
            m.SetTexture("_MainTex",t);m.SetTexture("_Emissive",t);m.SetColor("_EmissionColor",Color.white*.9f);
            return m;
        }
        static Texture2D Blank(){return new Texture2D(Size,Size,TextureFormat.RGBA32,true,false){name="hmScreen",wrapMode=TextureWrapMode.Clamp,anisoLevel=8,mipMapBias=-.5f};}
        static Color32[] Sheet(){
            if(sheet!=null)return sheet;
            var t=new Texture2D(2,2,TextureFormat.RGBA32,false,true);
            if(!ImageConversion.LoadImage(t,File.ReadAllBytes(Path.Combine(GridModels.Folder,"thermostat.png"))) || t.width!=Size*2 || t.height!=Size)throw new InvalidDataException("Unreadable thermostat.png");
            sheet=t.GetPixels32();
            UnityEngine.Object.Destroy(t);
            return sheet;
        }
        static void Paint(int room,int target,int state){
            var s=Sheet();
            int tone=state==3?0:state,from=Mathf.Clamp(Mathf.Min(room,target)-Coldest,0,Ticks-1),to=Mathf.Clamp(Mathf.Max(room,target)-Coldest,0,Ticks-1);
            bool working=state==1 || state==2;
            for(int i=0,y=0;y<Size;y++)for(int x=0;x<Size;x++,i++){
                var p=s[y*Size*2+x];
                int tick=p.r-1;
                canvas[i]=p.g==0?Back:Color32.Lerp(Back,working && tick>=from && tick<=to?Bright[tone]:Dim[tone],p.g/255f);
            }
            if(state!=3)Marker(Mathf.Clamp(target-Coldest,0,Ticks-1));
            Number(room,256,206,100,150,0,98,White,state==3?.6f:1);
            int word=state==1?0:state==2?1:state==0?2:3; // HEATING, COOLING, IDLE, OFF, two to a row on the sheet.
            Stamp(word%2*250,366+word/2*60,250,56,131,292,Bright[tone],1);
            if(state!=3)Number(target,256,374,36,60,300,32,Bright[tone],1);
        }
        // Centred figures. "row" is where this size starts on the sheet, and "step" the distance between figures.
        static void Number(int value,int cx,int cy,int w,int h,int row,int step,Color32 ink,float strength){
            string t=Math.Max(0,value).ToString();
            for(int i=0;i<t.Length;i++){
                int d=t[i]-'0',sx=row==0?d%5*w:d*w,sy=row==0?d/5*h:row;
                Stamp(sx,sy,w,h,cx+(int)((i-(t.Length-1)/2f)*step)-w/2,cy-h/2,ink,strength);
            }
        }
        // Copies one piece from the right half of the sheet. All positions count from the top left.
        static void Stamp(int sx,int sy,int w,int h,int x,int y,Color32 ink,float strength){
            for(int j=0;j<h;j++)for(int i=0;i<w;i++){
                int g=sheet[(Size-1-sy-j)*Size*2+Size+sx+i].g;
                if(g==0)continue;
                int at=(Size-1-y-j)*Size+x+i;
                canvas[at]=Color32.Lerp(canvas[at],ink,g/255f*strength);
            }
        }
        static void Marker(int tick){
            float a=(-135+tick*270f/(Ticks-1))*Mathf.Deg2Rad,ux=Mathf.Sin(a),uy=Mathf.Cos(a);
            for(int y=0;y<Size;y++)for(int x=0;x<Size;x++){
                float px=x+.5f-Size/2,py=y+.5f-Size/2,along=px*ux+py*uy;
                if(along<186 || along>242)continue;
                float off=Mathf.Abs(px*uy-py*ux),c=Mathf.Clamp01(5.5f-off)*Mathf.Clamp01(along-187)*Mathf.Clamp01(241-along);
                if(c>0){int i=y*Size+x;canvas[i]=Color32.Lerp(canvas[i],White,c);}
            }
        }
    }
}
