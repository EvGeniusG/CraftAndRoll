using System;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CraftAndRoll
{
    // One convention at the authoring boundary. The course and the contact
    // solver keep +Z on the driver's right, Unity looks along positive Z.
    static class Art
    {
        public const float Deg = 57.29578f;
        public static Vector3 Vec(this V p) => new Vector3((float)p.x,(float)p.y,-(float)p.z);
        public static Quaternion Rot(this Q p) => new Quaternion(-(float)p.x,-(float)p.y,(float)p.z,(float)p.w);
        public static Quaternion Yaw(double a) => Quaternion.AngleAxis(-(float)a*Deg,Vector3.up);
        public static Quaternion Pitch(double a) => Quaternion.AngleAxis(-(float)a*Deg,Vector3.right);
        public static Quaternion Roll(double a) => Quaternion.AngleAxis((float)a*Deg,Vector3.forward);
        public static Quaternion XYZ(double x,double y,double z) => Pitch(x)*Yaw(y)*Roll(z);
        public static Vector3 Scale(double x,double y,double z) => new Vector3((float)x,(float)y,(float)z);

        public static T Require<T>(string key) where T:Object
        {
            var asset=Resources.Load<T>(key);
            if(!asset) throw new InvalidOperationException("Missing CraftAndRoll resource: "+key);
            return asset;
        }

        public static Transform Group(Transform parent,string name)
        {
            var root=new GameObject(name).transform;
            root.SetParent(parent,false);
            return root;
        }
        public static Transform Model(Transform parent,string name,V p=default)
        {
            var model=Object.Instantiate(Require<GameObject>("Models/"+name),parent,false).transform;
            model.name=name;
            model.localPosition=p.Vec();
            return model;
        }
        public static void Put(this CoursePath path,Transform obj,V p)
        {
            obj.localPosition=path.At(p).Vec();
            obj.localRotation=path.Turn(p.x).Rot();
        }
        public static void Show(this Transform t,bool show)
        {
            if(t.gameObject.activeSelf!=show) t.gameObject.SetActive(show);
        }
        public static void Remove(Object obj)
        {
            if(!obj) return;
            if(obj is GameObject go) go.SetActive(false);
            if(Application.isPlaying) Object.Destroy(obj);
            else Object.DestroyImmediate(obj);
        }

        public static Transform FindJoint(this Transform root,string name)
        {
            foreach(var child in root.GetComponentsInChildren<Transform>(true))
                if(child.name==name) return child;
            throw new InvalidOperationException("Joint not found: "+root.name+"/"+name);
        }
        public static void Directional(Light key)
        {
            key.type=LightType.Directional;
            key.transform.rotation=Quaternion.LookRotation(new Vector3(4,-8,4.6f));
            key.shadows=LightShadows.Soft;
            key.shadowBias=.042f;
            key.shadowNormalBias=.21f;
            key.shadowStrength=.83f;
            key.renderMode=LightRenderMode.ForcePixel;
        }
        public static void Lighting(bool run,float mist=0)
        {
            Shader.SetGlobalFloat("_RouteMist",mist);
            Shader.SetGlobalFloat("_Running",run?1:0);
        }

        public static void Tint(MeshRenderer[] renderers,Color color)
        {
            MaterialPropertyBlock block=null;
            if(color.a>0)
            {
                block=new MaterialPropertyBlock();
                block.SetColor("_Accent",color);
            }
            foreach(var r in renderers) r.SetPropertyBlock(block);
        }

        public static Transform Shadow(Transform parent,V position,double width,double depth)
        {
            var s=Model(parent,"shade",position);
            s.localScale=Scale(width,1,depth);
            return s;
        }

        public static void Shade(Transform shadow,float opacity)
        {
            var props=new MaterialPropertyBlock();
            props.SetColor("_Tint",new Color(1,1,1,Mathf.Clamp01(opacity)));
            shadow.GetComponentInChildren<MeshRenderer>().SetPropertyBlock(props);
        }
    }

    sealed class Skin
    {
        public readonly MeshRenderer[] meshes;
        readonly Material[] paint;
        Material veil;

        public Skin(Transform root)
        {
            meshes=root.GetComponentsInChildren<MeshRenderer>(true);
            paint=new Material[meshes.Length];
            for(int i=0;i<meshes.Length;i++) paint[i]=meshes[i].sharedMaterial;
        }
        public void Fade(Material next)
        {
            if(next==veil) return;
            for(int i=0;i<meshes.Length;i++)
                meshes[i].sharedMaterial=next ? next : paint[i];
            veil=next;
        }
    }
}
