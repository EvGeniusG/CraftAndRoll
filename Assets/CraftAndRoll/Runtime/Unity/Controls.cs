using UnityEngine;

namespace CraftAndRoll
{
    static class Controls
    {
        public static void Read(Session session,InterfaceView view)
        {
            for(int i=0;i<Input.touchCount;i++)
            {
                Touch t=Input.GetTouch(i);
                var p=view.Local(t.position);
                switch(t.phase)
                {
                    case TouchPhase.Began: session.Down(t.fingerId,p); break;
                    case TouchPhase.Moved: session.Move(t.fingerId,p); break;
                    case TouchPhase.Ended: session.Up(t.fingerId,p); break;
                    case TouchPhase.Canceled: session.Up(t.fingerId,p,true); break;
                }
            }
            if(Input.touchCount==0 && Input.mousePresent)
            {
                var point=view.Local(Input.mousePosition);
                if(Input.GetMouseButtonDown(0)) session.Down(-1,point);
                if(Input.GetMouseButton(0)) session.Move(-1,point);
                if(Input.GetMouseButtonUp(0)) session.Up(-1,point);
                float wheel=Input.mouseScrollDelta.y;
                if(Mathf.Abs(wheel)>.001f) session.Wheel(wheel,point);
            }
            Keys(session);
        }

        static void Keys(Session g)
        {
            bool Press(KeyCode key)=>Input.GetKeyDown(key);
            int Hold(KeyCode a,KeyCode b)=>Input.GetKey(a) || Input.GetKey(b)?1:0;
            if(Press(KeyCode.Escape)) { g.Back(); return; }
            if(g.Suspended)
            {
                if(Press(KeyCode.P) && g.sheet==Sheet.Pause) g.Act(Cmd.Resume);
                if(Press(KeyCode.M) && g.sheet==Sheet.Map) g.Back();
                return;
            }
            if(g.mode==Mode.Replay)
            {
                if(Press(KeyCode.Space)) g.Act(Cmd.Play);
                if(Press(KeyCode.LeftArrow)) g.Act(Cmd.Event,-1);
                if(Press(KeyCode.RightArrow)) g.Act(Cmd.Event,1);
                if(Press(KeyCode.F)) g.Act(Cmd.Speed);
                if(Press(KeyCode.V)) g.Act(Cmd.View);
                return;
            }
            if(g.mode==Mode.Preview)
            {
                if(Press(KeyCode.M)) g.Act(Cmd.Map);
                if(Press(KeyCode.Return)) g.Act(Cmd.Start);
                return;
            }
            if(g.mode==Mode.Build)
            {
                if(Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.LeftCommand))
                {
                    if(Press(KeyCode.Z)) g.Act(Input.GetKey(KeyCode.LeftShift)?Cmd.Redo:Cmd.Undo);
                    if(Press(KeyCode.Y)) g.Act(Cmd.Redo);
                }
                if(Press(KeyCode.Return) || Press(KeyCode.KeypadEnter)) g.Act(Cmd.Start);
                if(Press(KeyCode.M)) g.Act(Cmd.Preview);
                return;
            }
            if(!g.Racing) return;
            if(Press(KeyCode.P)) { g.Pause(); return; }
            if(Press(KeyCode.V)) g.Act(Cmd.View);
            if(g.Free)
            {
                if(Press(KeyCode.M)) {g.Act(Cmd.RoomMap); return;}
                if(Press(KeyCode.C)) {g.Act(Cmd.Respawn); return;}
            }
            else
            {
                if(Press(KeyCode.LeftArrow)) g.Act(Cmd.Steer,-1);
                if(Press(KeyCode.RightArrow)) g.Act(Cmd.Steer,1);
            }
            int power=Hold(KeyCode.W,KeyCode.UpArrow)-Hold(KeyCode.S,KeyCode.DownArrow);
            int steering=Hold(KeyCode.D,KeyCode.RightArrow)-Hold(KeyCode.A,KeyCode.LeftArrow);
            g.KeyAxes(power,steering,Input.GetKey(KeyCode.F),Input.GetKey(KeyCode.Q));
            if(Press(KeyCode.Space)) g.Act(Cmd.Power,(int)Part.Spring);
            if(Press(KeyCode.R)) g.Act(Cmd.Power,(int)Part.Rocket);
            if(Press(KeyCode.X)) g.Act(Cmd.Power,(int)Part.Piston);
            if(Press(KeyCode.H)) g.Act(Cmd.Power,(int)Part.Hinge);
            if(Press(KeyCode.E)) g.Act(Cmd.Power,(int)Part.Eject);
            if(Press(g.Free?KeyCode.G:KeyCode.D)) g.Act(Cmd.Power,(int)Part.Latch);
        }
    }
}
