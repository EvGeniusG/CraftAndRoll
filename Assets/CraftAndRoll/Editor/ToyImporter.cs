using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;
using UnityEngine.Rendering;

namespace CraftAndRoll.Editor
{
    [ScriptedImporter(1,"glb")]
    public sealed class ToyImporter : ScriptedImporter
    {
        public const string Materials="Assets/CraftAndRoll/Materials/";
        public override void OnImportAsset(AssetImportContext ctx)
        {
            var model=BinaryModel.Load(ctx.assetPath,JsonUtility.FromJson<BinaryModel>);
            var parts=new GameObject[model.nodes.Length];
            var surfaceCache=new Dictionary<string,Material>();
            Material GetMaterial(string id)
            {
                if(surfaceCache.TryGetValue(id,out var m)) return m;
                string path=Materials+id+".mat";
                ctx.DependsOnArtifact(path);
                m=AssetDatabase.LoadAssetAtPath<Material>(path);
                if(!m) throw new InvalidDataException("Missing CraftAndRoll material "+path);
                return surfaceCache[id]=m;
            }
            for(int i=0;i<parts.Length;i++)
            {
                var node=model.nodes[i];
                var go=parts[i]=new GameObject(node.name);
                var pose=go.transform;
                if(node.translation?.Length==3) pose.localPosition=new Vector3(node.translation[0],node.translation[1],-node.translation[2]);
                if(node.rotation?.Length==4) pose.localRotation=new Quaternion(-node.rotation[0],-node.rotation[1],node.rotation[2],node.rotation[3]);
                if(node.scale?.Length==3) pose.localScale=new Vector3(node.scale[0],node.scale[1],node.scale[2]);
                var shape=model.MeshOf(node);
                if(shape==null) continue;
                foreach(var primitive in shape.primitives)
                {
                    var draw=new BinaryModel.Draw(model,primitive);
                    var part=go;
                    if(shape.primitives.Length>1)
                    {
                        part=new GameObject(node.name+"_"+draw.material);
                        part.transform.SetParent(pose,false);
                    }
                    var mesh=Convert(draw);
                    mesh.name=node.name+"_"+draw.material;
                    ctx.AddObjectToAsset("mesh:"+mesh.name,mesh);
                    part.AddComponent<MeshFilter>().sharedMesh=mesh;
                    var renderer=part.AddComponent<MeshRenderer>();
                    renderer.sharedMaterial=GetMaterial(draw.material);
                    renderer.lightProbeUsage=LightProbeUsage.Off;
                    renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
                    renderer.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
                    bool background=model.nodes[0].name=="bedroom" || model.nodes[0].name=="studio";
                    if(background || draw.material!="paint") renderer.shadowCastingMode=ShadowCastingMode.Off;
                    if(background) renderer.receiveShadows=false;
                }
            }
            for(int i=0;i<parts.Length;i++)
            {
                var children=model.nodes[i].children;
                if(children==null) continue;
                foreach(int child in children) parts[child].transform.SetParent(parts[i].transform,false);
            }
            ctx.AddObjectToAsset("main",parts[0]);
            ctx.SetMainObject(parts[0]);
        }

        public static Mesh Convert(BinaryModel.Draw draw)
        {
            int n=draw.positions.count;
            var positions=new Vector3[n]; var normals=new Vector3[n]; var colors=new Color32[n];
            var uv=new Vector2[n]; var finish=new Vector2[n];
            var indices=new int[draw.indices.count];
            for(int i=0;i<n;i++)
            {
                positions[i]=new Vector3(draw.positions.Get(i,0),draw.positions.Get(i,1),-draw.positions.Get(i,2));
                normals[i]=new Vector3(draw.normals.Get(i,0),draw.normals.Get(i,1),-draw.normals.Get(i,2));
                var tint=new Color(draw.colors.Get(i,0),draw.colors.Get(i,1),draw.colors.Get(i,2),draw.colors.Get(i,3));
                colors[i]=tint.gamma;
                uv[i]=new Vector2(draw.uv.Get(i,0),1-draw.uv.Get(i,1));
                finish[i]=new Vector2(Mathf.Round(draw.finish.Get(i,0)*8),0);
            }
            for(int i=0;i<indices.Length;i+=3)
            {
                indices[i]=draw.indices.Index(i);
                indices[i+1]=draw.indices.Index(i+2);
                indices[i+2]=draw.indices.Index(i+1);
            }
            var mesh=new Mesh{indexFormat=n>=65535?IndexFormat.UInt32:IndexFormat.UInt16};
            mesh.vertices=positions;
            mesh.normals=normals;
            mesh.colors32=colors;
            mesh.uv=uv;
            mesh.uv2=finish;
            mesh.triangles=indices;
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
