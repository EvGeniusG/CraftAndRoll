using System;
using System.Collections.Generic;
using static System.Math;

namespace CraftAndRoll
{
    readonly struct Point
    {
        public readonly float x,y;
        public Point(float x,float y) { this.x=x; this.y=y; }
        public float Length => MathF.Sqrt(x*x+y*y);
        public static Point operator -(Point a,Point b) => new Point(a.x-b.x,a.y-b.y);
        public static Point operator +(Point a,Point b) => new Point(a.x+b.x,a.y+b.y);
        public static Point operator *(Point a,float k) => new Point(a.x*k,a.y*k);
    }

    readonly struct Box
    {
        public readonly float x,y,w,h;
        public Box(float x,float y,float w,float h) { this.x=x; this.y=y; this.w=w; this.h=h; }
        public float Right=>x+w;
        public float Bottom=>y+h;
        public float MidX=>x+w/2;
        public float MidY=>y+h/2;
        public Point Center=>new Point(MidX,MidY);
        public bool Contains(Point p,float margin=0) => p.x>=x-margin && p.x<=Right+margin && p.y>=y-margin && p.y<=Bottom+margin;
        public Box Move(float dx,float dy)=>new Box(x+dx,y+dy,w,h);
        public Box Pad(float d)=>new Box(x-d,y-d,w+2*d,h+2*d);
        public Box Inset(float side,float top=0)=>new Box(x+side,y+top,w-side*2,h-top*2);
        public static Box At(float x,float y,float w,float h)=>new Box(x-w/2,y-h/2,w,h);
        public static Box At(Point p,float w,float h)=>At(p.x,p.y,w,h);
        public Box Part(int i,int n,float gap=8)
        {
            float width=(w-(n-1)*gap)/n;
            return new Box(x+(width+gap)*i,y,width,h);
        }
    }

    enum Cmd
    {
        None,Back,Close,Menu,Levels,Chapter,Level,Plans,Plan,UsePlan,Lesson,Teach,TeachBack,TeachExit,
        Lab,Problem,UseLab,RestoreBadge,LabRecord,Room,Help,Settings,Option,Pilot,Style,Wear,
        Sandbox,Slot,Projects,ResetProject,Stock,Category,Buy,ConfirmStock,Track,Route,PieceOfTrack,
        Lane,AddTile,RemoveTile,Tile,ChooseTile,ShiftTile,Transfer,Source,Import,
        Shop,Offer,ConfirmOffer,Reward,Privacy,Restore,AdNext,
        Tray,Page,Drawer,Section,Pick,Mount,Clear,Layer,Mirror,Undo,Redo,Reset,Empty,ConfirmReset,
        Inspect,Mounted,Slice,Pin,PinStep,Details,ToggleDrive,ToggleSteer,Rotate,Stage,Probe,Edit,Move,
        Copy,Twin,Remove,ConfirmRemove,Swap,Refit,Before,Apply,Scale,Balance,Home,Tip,
        Start,Preview,Map,Scan,JumpPreview,View,Pause,Resume,Steer,Power,Descend,Stick,Target,RoomMap,
        Retry,Respawn,ToBench,Next,Result,Debrief,Replay,Seek,Play,Speed,Event,Locate
    }

    readonly struct Hit
    {
        public readonly Box box;
        public readonly Cmd cmd;
        public readonly int n;
        public readonly bool scroll;
        public Hit(Box box,Cmd cmd,int n,bool scroll) { this.box=box; this.cmd=cmd; this.n=n; this.scroll=scroll; }
    }

    enum Align { Center,Left,Right }

    struct Mark
    {
        public Box box;
        public string text,sprite;
        public int size,color;
        public float alpha,rotation;
        public bool serif,shade;
        public Align align;
        public int layer;
    }

    // One retained pool of Unity graphics consumes these three ordered groups.
    // Only the middle group is inside the scrolling paper's RectMask2D.
    sealed class Pad
    {
        public const int Milk=0xfff3cf, Ink=0x532c1d, Cocoa=0x91512f, Blue=0x07555e, Honey=0xffcf81;
        public const int White=0xffffff;
        public const string Amber="ui-amber",Green="ui-aqua",Go="ui-go",Plate="ui-plate",Slim="ui-slim",Note="ui-note",
            Entry="ui-entry",Gold="ui-entry-gold",Toast="ui-toast",Paper="ui-pocket";
        public readonly List<Mark> marks=new List<Mark>(170);
        public readonly List<Hit> hits=new List<Hit>(80);
        public float height,top,foot;
        public float bottom=>height-foot;
        public float usable=>bottom-top;
        public Box window,dialog;
        public float scroll,range;
        int layer,firstHit;
        public Cmd pressed;
        public int pressIndex;
        public void Begin()
        {
            marks.Clear(); hits.Clear();
            layer=firstHit=0; window=dialog=default;
        }
        public void Base() { layer=0; }
        public void Scroll() { layer=1; }
        public void Front() { layer=2; }
        public void Block() { firstHit=hits.Count; }
        public void Register(Box box,Cmd id,int n=0)
        {
            if(id!=Cmd.None) hits.Add(new Hit(box,id,n,layer==1));
        }
        public bool Down(Cmd id,int n) => pressed==id && id!=Cmd.None && n==pressIndex;
        public Hit HitTest(Point p)
        {
            for(int i=hits.Count-1;i>=firstHit;i--)
            {
                var h=hits[i];
                var b=h.box;
                if(h.scroll)
                {
                    if(!window.Contains(p)) continue;
                    b=b.Move(0,window.y-scroll);
                }
                if(b.Contains(p)) return new Hit(b,h.cmd,h.n,h.scroll);
            }
            return default;
        }

        public void Rect(Box b,int color,float alpha=1) => marks.Add(new Mark{box=b,color=color,alpha=alpha,layer=layer});
        public void Pic(Box b,string sprite,int color=White,float opacity=1,float turn=0,bool shade=false)
        {
            if(string.IsNullOrEmpty(sprite) || b.w<=0 || b.h<=0) return;
            marks.Add(new Mark{box=b,sprite=sprite,color=color,alpha=opacity,rotation=turn,shade=shade,layer=layer});
        }
        public void Icon(float x,float y,string icon,float edge,int color=White,float opacity=1,bool shade=false)
            => Pic(Box.At(x,y,edge,edge),icon,color,opacity,0,shade);

        public void Face(Box b,string key,float opacity=1,int tint=White,float turn=0)
        {
            float margin=key switch
            {
                "ui-sheet"=>16,"ui-card" or "ui-count" or "ui-spent"=>4,
                "ui-rail" or "ui-fill"=>2,"ui-pin"=>3,"ui-disc"=>1,"ui-fade"=>0,_=>10
            };
            Pic(b.Pad(margin),key,tint,opacity,turn);
        }
        public void Text(Box b,string value,int size,int color=Ink,bool serif=false,Align align=Align.Center,
                         bool shade=false,float opacity=1,float turn=0)
        {
            if(string.IsNullOrEmpty(value) || b.w<=0 || b.h<=0) return;
            float w=Typography.Width(value,size,serif);
            if(w>b.w && w>0) size=Max(9,(int)Floor(size*b.w/w));
            marks.Add(new Mark { box=b,text=value,size=size,serif=serif,color=color,alpha=opacity,
                rotation=turn,align=align,shade=shade,layer=layer });
        }
        public void Pair(Box b,string label,string icon,int size,int ink,bool serif=false,bool shade=false,float opacity=1,float iconSize=0)
        {
            float pad=iconSize>0?iconSize:icon==null?0:label==null?Min(b.w,b.h)*.57f:Min(b.h*.63f,size*1.36f);
            float gap=label==null || icon==null?0:5;
            float textWidth=label==null?0:Min(b.w-pad-gap-6,Typography.Width(label,size,serif)+3);
            float start=b.MidX-(textWidth+pad+gap)*.5f;
            if(icon!=null) Icon(start+pad/2,b.MidY,icon,pad,icon.StartsWith("ic-",StringComparison.Ordinal)?ink:White,opacity,shade);
            if(label!=null) Text(new Box(start+pad+gap,b.y,textWidth,b.h),label,size,ink,serif,Align.Center,shade,opacity);
        }
        public void Button(Box box,Cmd cmd,string label=null,string icon=null,string face=Amber,int n=0,
                           int size=16,bool enabled=true,bool serif=false,float iconSize=0)
        {
            if(enabled) Register(box,cmd,n);
            bool down=enabled && Down(cmd,n);
            bool dark=face==Green || face==Go || face==Slim || face==Plate || face==Toast || face=="ui-green";
            var b=down?box.Move(0,2):box;
            float alpha=enabled?1:.68f;
            Face(b,face,alpha,enabled?down?0xeed4b9:White:0xbba79a);
            Pair(b,label,icon,size,dark?Milk:Ink,serif,dark,enabled?1:.76f,iconSize);
        }

        public void Stars(float x,float y,int score,float size=23,int max=3,bool arc=false)
        {
            for(int i=0;i<max;i++)
                Icon(x+(i-(max-1)*.5f)*(size+5),y+(arc && i==1?4:0),"star",size,i<score?White:0x322c34,1,true);
        }
        public void Bar(Box b,double amount)
        {
            Face(b,"ui-rail");
            float length=(float)Clamp(amount,0,1)*b.w;
            if(length>0) Face(new Box(b.x,b.y,Max(length,4),b.h),"ui-fill");
        }
    }
}
