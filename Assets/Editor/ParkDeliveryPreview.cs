using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class ParkDeliveryPreview {
    public static void Capture() {
        EditorSceneManager.OpenScene(ParkSceneBuilder.ScenePath);
        Physics.SyncTransforms();
        var camera=Object.FindFirstObjectByType<Camera>();
        string dir=Path.GetFullPath("Conversion/Verification");
        Directory.CreateDirectory(dir);
        var positions=new[]{new Vector3(32,.534f,18.94f),new Vector3(90.8f,.64f,12.25f),
                            new Vector3(28.8f,.534f,19.85f),new Vector3(33.2f,.534f,6.3f)};
        var looks=new[]{new Vector3(22,1.95f,20.5f),new Vector3(84.7f,1.8f,16.9f),
                        new Vector3(18.7f,2.8f,21.41f),new Vector3(32.4f,1.83f,16.7f)};
        var labels=new[]{"Entry","Fitness","Stair","Garden"};
        var rt=new RenderTexture(1280,720,24,RenderTextureFormat.ARGB32);rt.antiAliasing=2;rt.Create();
        var image=new Texture2D(1280,720,TextureFormat.RGB24,false);
        camera.targetTexture=rt;
        for(int i=0;i<positions.Length;i++){
            camera.transform.position=positions[i]+Vector3.up*ParkWalker.EyeHeight;
            camera.transform.LookAt(looks[i]);
            camera.Render();RenderTexture.active=rt;
            image.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);
            image.Apply(false);File.WriteAllBytes(Path.Combine(dir,labels[i]+".png"),image.EncodeToPNG());
        }
        camera.targetTexture=null;RenderTexture.active=null;rt.Release();
        Object.DestroyImmediate(rt);Object.DestroyImmediate(image);
        Debug.Log("PARK CAPTURES SAVED");
    }
    public static void PreviewAndBuild() {Capture();ParkSceneBuilder.Build();}
}
