using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

[Serializable] public class ParkManifest {
    public ParkMesh[] meshes;
    public ParkObject[] objects;
    public float[] sunDirection;
}
[Serializable] public class ParkMesh { public int id; public string file, name; }
[Serializable] public class ParkObject {
    public string name, collision, group;
    public int mesh;
    public float[] matrix;
    public string[] materials;
}

public static class ParkGeometry {
    public const string AssetFolder = "Assets/Park/Geometry";
    public static readonly string Source = Path.GetFullPath("Conversion/Geometry");

    public static Mesh ReadMesh(ParkMesh record) {
        string path = Path.Combine(Source,record.file);
        using (var stream = File.OpenRead(path))
        using (var b = new BinaryReader(stream)) {
            string magic = Encoding.ASCII.GetString(b.ReadBytes(4));
            if (magic != "HLM1") throw new InvalidDataException("Unknown mesh: "+magic+" "+record.file);
            int count = b.ReadInt32(), subs = b.ReadInt32();
            if (count<=0 || count>12000000 || subs<1 || subs>500) throw new InvalidDataException(record.file);
            var pos = new Vector3[count]; var norm = new Vector3[count]; var uv = new Vector2[count];
            for (int i=0;i<count;i++) pos[i]=new Vector3(b.ReadSingle(),b.ReadSingle(),b.ReadSingle());
            for (int i=0;i<count;i++) norm[i]=new Vector3(b.ReadSingle(),b.ReadSingle(),b.ReadSingle());
            for (int i=0;i<count;i++) uv[i]=new Vector2(b.ReadSingle(),b.ReadSingle());
            var mesh=new Mesh {name="M"+record.id+" "+record.name, indexFormat=count>65000?IndexFormat.UInt32:IndexFormat.UInt16};
            mesh.vertices=pos; mesh.normals=norm; mesh.uv=uv; mesh.subMeshCount=subs;
            for (int i=0;i<subs;i++) {
                int n=b.ReadInt32();
                if(n<0 || n%3!=0 || n>36000000) throw new InvalidDataException("Index count "+record.file);
                var ids=new int[n];
                for (int k=0;k<n;k++) ids[k]=b.ReadInt32();
                mesh.SetTriangles(ids,i,false);
            }
            if(stream.Position!=stream.Length) throw new InvalidDataException("Extra data: "+record.file);
            mesh.RecalculateBounds(); mesh.RecalculateTangents();
            return mesh;
        }
    }
    public static Dictionary<int,Mesh> MakeLibrary(ParkManifest manifest) {
        Directory.CreateDirectory(AssetFolder);
        AssetDatabase.Refresh();
        var result=new Dictionary<int,Mesh>();
        var partitions=new Dictionary<int,List<ParkMesh>>();
        foreach(var rec in manifest.meshes) {
            int key=rec.id/64;
            if(!partitions.TryGetValue(key,out var items)) partitions[key]=items=new List<ParkMesh>();
            items.Add(rec);
        }
        foreach(var partition in partitions) {
            string path=AssetFolder+"/Park_"+partition.Key.ToString("D4")+".asset";
            var existing=new Dictionary<string,Mesh>();
            foreach(var obj in AssetDatabase.LoadAllAssetsAtPath(path)) if(obj is Mesh m) existing[m.name]=m;
            bool main=File.Exists(path);
            foreach(var rec in partition.Value) {
                Mesh mesh=ReadMesh(rec);
                if(existing.TryGetValue(mesh.name,out var old)) {
                    EditorUtility.CopySerialized(mesh,old); UnityEngine.Object.DestroyImmediate(mesh);mesh=old;
                    EditorUtility.SetDirty(mesh);
                } else if(!main) { AssetDatabase.CreateAsset(mesh,path);main=true; }
                else AssetDatabase.AddObjectToAsset(mesh,path);
                result.Add(rec.id,mesh);
            }
        }
        AssetDatabase.SaveAssets();
        return result;
    }
    public static void ApplyTransform(Transform t,float[] a) {
        if(a==null || a.Length!=16) throw new InvalidDataException("Object matrix: "+t.name);
        Vector3 x=new Vector3(a[0],a[4],a[8]),y=new Vector3(a[1],a[5],a[9]),z=new Vector3(a[2],a[6],a[10]);
        float sx=x.magnitude,sy=y.magnitude,sz=z.magnitude;
        if(Vector3.Dot(Vector3.Cross(x,y),z)<0)sx=-sx;
        t.localPosition=new Vector3(a[3],a[7],a[11]);
        t.localRotation=(sy>0.00000001f && sz>0.00000001f)?Quaternion.LookRotation(z/sz,y/sy):Quaternion.identity;
        t.localScale=new Vector3(sx,sy,sz);
    }
}
