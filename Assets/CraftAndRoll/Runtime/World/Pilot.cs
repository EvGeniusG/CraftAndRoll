using UnityEngine;
using static UnityEngine.Mathf;

namespace CraftAndRoll
{
    // The pilot is a small articulated figure. All six outfits have the same
    // pivots, including the independent scarf, eyelids and helmet.
    sealed class Pilot
    {
        public readonly Transform root,head;
        readonly Transform scarf;
        readonly Transform[] eyes,arms,legs;
        readonly Vector3 home;
        public readonly Skin skin;
        public static readonly V Socket=new V(-.102,.325,0);

        public Pilot(Transform parent,int uniform)
        {
            root=Art.Model(parent,"pilot-"+uniform,Socket);
            head=root.FindJoint("head");
            home=head.localPosition;
            scarf=root.FindJoint("scarf");
            Transform[] Pair(string name) => new[]{root.FindJoint(name+"0"),root.FindJoint(name+"1")};
            eyes=Pair("eye"); arms=Pair("arm"); legs=Pair("leg");
            skin=new Skin(root);
        }

        public void Pose(float t,float turn,bool flying=false,float speed=0,bool won=false,
                         bool seated=true,bool workshop=false,float wave=-1,float glance=0,V toward=default)
        {
            float yaw=turn+Sin(t*1.49f)*.082f;
            float roll=Sin(t*1.76f)*.047f-(flying?.223f:0);
            float pitch=Sin(t*2.52f)*.026f-.095f;
            float lift=Clamp01(Min(wave*4.4f,(1.46f-wave)*3.54f));
            yaw-=.228f*lift;
            roll+=.117f*lift;
            yaw+=Clamp((float)toward.x*.456f,-.989f,.791f)*glance;
            pitch+=Clamp((1.103f-(float)toward.y)*.159f,-.24f,.246f)*glance;
            head.localRotation=Art.Yaw(yaw)*Art.Pitch(pitch)*Art.Roll(roll);
            head.localPosition=new Vector3(home.x,1.169f+.014f*Sin(t*3.1f)+lift*.023f*Sin(wave*11),home.z);
            float blink=1-.93f*Pow(Max(0,Cos(t*1.6f+.67f)),170);
            for(int i=0;i<2;i++)
            {
                var scale=eyes[i].localScale;
                scale.y=blink; eyes[i].localScale=scale;
                bool cheer=won && i==1;
                float z=cheer?1.54f+Sin(t*11)*.41f:flying?1.2f+Sin(t*8+i*2)*.24f:.32f;
                float y=(i==1?-1:1)*(cheer || flying?.94f:0);
                float x=cheer?.924f:0;
                if(i==1 && lift>0) { z+=(1.07f+.317f*Sin(wave*16))*lift; x=1.173f*lift; }
                arms[i].localRotation=Art.XYZ(x,y,z);
                legs[i].localRotation=Art.Roll(flying?-.75f+.5f*Sin(t*7+i*3):seated?-.14f:-1.38f);
            }
            scarf.localRotation=Art.Yaw(.21f+Cos(t*5.4f)*.123f)*
                Art.Roll(.173f-Min(.45f,speed*.025f)+Sin(t*7)*.092f*(workshop?.52f:1));
        }

        public void Display(float t,float age)
        {
            root.localRotation=Art.Yaw(Workshop.Home-PI*.5f+.436f);
            Pose(t,PI*.5f-.271f,workshop:true);
            for(int i=0;i<2;i++)
            {
                float lift=i==0?Clamp01(Min(age*3.63f,(1.53f-age)*2.19f)):0;
                arms[i].localRotation=Art.XYZ((i==0?1:-1)*.178f+lift*.671f,i==0?.139f:-.139f,-1.24f+lift*(2.394f+.318f*Sin(age*12)));
                legs[i].localRotation=Art.Pitch((i==0?1:-1)*.086f)*Art.Roll(-PI*.5f);
            }
        }
    }
}
