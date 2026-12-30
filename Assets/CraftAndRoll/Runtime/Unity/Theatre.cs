using System;
using UnityEngine;

namespace CraftAndRoll
{
    sealed class Theatre : IStage, IDisposable
    {
        readonly Transform root;
        readonly Camera lens;
        readonly Light key;
        readonly Material timber;
        readonly Workshop bench;
        RaceStage road;
        Trial current;
        float origin,previousHeight=-1,previousTools,previousTop;
        int previousStyle=-1;
        public float Unit=>bench.Unit;

        public Theatre(Transform parent,Camera camera,Light light,Material plank,Catalog data)
        {
            lens=camera; key=light; timber=plank;
            root=Art.Group(parent,"Toy room");
            bench=new Workshop(root,lens,data);
            Art.Directional(key);
            Art.Lighting(false);
        }

        public void Present(Session game,float dt)
        {
            var ui=game.ui;
            bool resize=previousHeight!=ui.height || previousTop!=ui.top || previousTools!=game.toolsTop;
            previousHeight=ui.height; previousTop=ui.top; previousTools=game.toolsTop;
            if(game.trial!=current)
            {
                road?.Dispose();
                road=null; current=game.trial;
                bench.root.Show(current==null);
                if(current!=null)
                {
                    road=new RaceStage(root,lens,key,timber,current,game.Level.route,game.D.uniform);
                    origin=road.chase.orbit;
                }
                resize=true;
            }
            if(road!=null)
            {
                var chase=road.chase;
                if(resize) chase.Resize(ui.height);
                chase.overview=game.overview; chase.side=game.side;
                chase.focus=game.cursor; chase.orbit=origin+game.orbit;
                road.Frame(game.picture,game.Clock,game.CameraInterval(dt),game.Intro,game.Delivery,game.mode==Mode.Preview,game.target);
                return;
            }
            int style=game.mode==Mode.Outfit?game.outfit:-1;
            if(previousStyle>=0 && style<0) bench.Style(-1,game.now);
            bench.Sync(game.work,game.preview,game.Slice,game.test,game.now,game.FitGuide);
            if(style>=0 && previousStyle!=style) bench.Style(style,game.now);
            if(previousStyle!=style) resize=true;
            previousStyle=style;
            if(resize) bench.Resize(ui.height,game.toolsTop,ui.top+130);
            bench.target=game.angle;
            bench.zoom=game.zoom; bench.pan=new Vector2(game.pan.x,game.pan.y);
            bench.spin=game.spin; bench.tilt=game.tilt;
            bench.Tick(game.now,dt,game.D.low);
            game.pan=new Point(bench.pan.x,bench.pan.y);
        }
        public Point Project(V local)
        {
            var pos=bench.Project(local);
            return new Point(pos.x,pos.y);
        }
        public Point World(V trackPosition,out bool ahead)
        {
            var pos=road.chase.Project(trackPosition,previousHeight,out ahead);
            return new Point(pos.x,pos.y);
        }
        public Piece Pick(Point tap,out bool helmet)=>bench.Pick(new Vector2(tap.x,tap.y),out helmet);
        public void Place(Piece p,float now)=>bench.Added(p,now);
        public void Greet(float now)=>bench.Wave(now);

        public void Dispose()
        {
            road?.Dispose();
            Art.Remove(root.gameObject);
            Art.Lighting(false);
        }
    }
}
