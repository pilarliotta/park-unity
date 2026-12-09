using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Build.Reporting;

public static class ParkSceneBuilder {
    public const string ScenePath="Assets/Scenes/HoneyLocustPark.unity";
    public static readonly string BuildPath=Path.GetFullPath("../Walkthrough/Honey_Locust_Park.exe");
    static void Settings() {
        PlayerSettings.companyName="Honey Locust Park";
        PlayerSettings.productName="Honey Locust Park";
        PlayerSettings.bundleVersion="1.0";
        PlayerSettings.colorSpace=ColorSpace.Linear;
        PlayerSettings.defaultScreenWidth=1920; PlayerSettings.defaultScreenHeight=1080;
        PlayerSettings.fullScreenMode=FullScreenMode.FullScreenWindow;
        PlayerSettings.resizableWindow=true; PlayerSettings.runInBackground=true;
        PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Standalone,ScriptingImplementation.Mono2x);
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64,false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64,new[]{GraphicsDeviceType.Direct3D11});
        QualitySettings.antiAliasing=2; QualitySettings.vSyncCount=1;
        QualitySettings.shadows=ShadowQuality.All; QualitySettings.shadowDistance=88;
        QualitySettings.shadowCascades=4;
    }
    static void Sun(ParkManifest scene) {
        float[] v=scene.sunDirection;
        Vector3 dir=v!=null && v.Length==3?new Vector3(v[0],v[1],v[2]):new Vector3(.45f,-1,.38f);
        var light=new GameObject("Daylight | sun").AddComponent<Light>();
        light.type=LightType.Directional;light.transform.rotation=Quaternion.LookRotation(dir.normalized);
        light.color=new Color(1.0f,.94f,.84f);light.intensity=1.2f;
        light.shadows=LightShadows.Soft;light.shadowStrength=.78f;light.shadowBias=.025f;light.shadowNormalBias=.2f;
        RenderSettings.sun=light;
        var sky=new Material(Shader.Find("Skybox/Procedural")){name="Park daylight sky"};
        sky.SetFloat("_SunSize",.034f);sky.SetFloat("_AtmosphereThickness",.86f);sky.SetFloat("_Exposure",1.04f);
        var path="Assets/Park/DaylightSky.mat";
        var old=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(old==null)AssetDatabase.CreateAsset(sky,path);
        else {old.CopyPropertiesFromMaterial(sky);UnityEngine.Object.DestroyImmediate(sky);sky=old;EditorUtility.SetDirty(sky);}
        RenderSettings.skybox=sky;
        RenderSettings.ambientMode=AmbientMode.Trilight;
        RenderSettings.ambientSkyColor=new Color(.74f,.80f,.91f);
        RenderSettings.ambientEquatorColor=new Color(.57f,.60f,.61f);
        RenderSettings.ambientGroundColor=new Color(.42f,.41f,.36f);
        RenderSettings.defaultReflectionMode=DefaultReflectionMode.Skybox;
        RenderSettings.reflectionIntensity=.75f;
        RenderSettings.fog=false;
    }
    static void AddCollision(GameObject o, Mesh mesh, ParkObject rec) {
        if(rec.collision=="none" || rec.collision=="vegetation" || mesh.vertexCount<3) return;
        var n=rec.name.ToLowerInvariant();
        if(n.Contains("sixteen_step_solid_flight")||n.Contains("flamed_granite_treads_projecting"))return;
        if(n.Contains("bicycle") && !n.Contains("rack") && mesh.vertexCount>20000) {
            // Approximate the physical frame and wheels without cooking a display mesh.
            var box=o.AddComponent<BoxCollider>();box.center=mesh.bounds.center;box.size=mesh.bounds.size;
            return;
        }
        var c=o.AddComponent<MeshCollider>();c.sharedMesh=mesh;
    }
    static void StairRamp() {
        var ramp=new GameObject("Walk surface | recessed sixteen-step stair");
        var mesh=new Mesh(){name="Walk surface underneath stair nosings"};
        // Original stair spans 16.86..21.16 m and drops 2.66 m along the path to the bridge garden.
        mesh.vertices=new[]{new Vector3(16.86f,3.199f,20.57f),new Vector3(16.86f,3.199f,22.28f),
            new Vector3(21.31f,.541f,22.28f),new Vector3(21.31f,.541f,20.57f)};
        mesh.triangles=new[]{0,1,2,0,2,3};mesh.RecalculateNormals();mesh.RecalculateBounds();
        string p="Assets/Park/StairWalkSurface.asset";var old=AssetDatabase.LoadAssetAtPath<Mesh>(p);
        if(old){EditorUtility.CopySerialized(mesh,old);UnityEngine.Object.DestroyImmediate(mesh);mesh=old;EditorUtility.SetDirty(old);}
        else AssetDatabase.CreateAsset(mesh,p);
        ramp.AddComponent<MeshCollider>().sharedMesh=mesh;
    }
    static void Walker() {
        var p=new GameObject("Visitor | 64-inch first-person eye");
        p.transform.position=new Vector3(32.00f,.55f,18.94f);
        p.transform.rotation=Quaternion.Euler(0,-81,0);
        var capsule=p.AddComponent<CharacterController>();ParkWalker.ConfigureCapsule(capsule);
        var obj=new GameObject("Main Camera");obj.tag="MainCamera";obj.transform.SetParent(p.transform,false);
        obj.transform.localPosition=new Vector3(0,ParkWalker.EyeHeight,0);
        var camera=obj.AddComponent<Camera>();camera.fieldOfView=66;camera.nearClipPlane=.055f;camera.farClipPlane=540;
        camera.clearFlags=CameraClearFlags.Skybox;camera.allowHDR=true;camera.allowMSAA=true;
        obj.AddComponent<AudioListener>();p.AddComponent<ParkWalker>();
    }
    [MenuItem("Honey Locust Park/Reimport park scene")]
    public static void Create() {
        Settings();
        var manifest=JsonUtility.FromJson<ParkManifest>(File.ReadAllText(Path.Combine(ParkGeometry.Source,"manifest.json")));
        if(manifest.objects.Length<1000 || manifest.meshes.Length<5)throw new Exception("Incomplete exported geometry");
        var materials=ParkMaterials.Build();
        var meshes=ParkGeometry.MakeLibrary(manifest);
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var root=new GameObject("Honey Locust Park | East 59th Street and First Avenue");
        var groups=new Dictionary<string,Transform>(); var missing=new HashSet<string>();
        var fallback=AssetDatabase.GetBuiltinExtraResource<Material>("Default-Material.mat");
        foreach(var r in manifest.objects) {
            string group=string.IsNullOrEmpty(r.group)?"Site":r.group;
            if(!groups.TryGetValue(group,out var parent)) {parent=new GameObject(group).transform;parent.SetParent(root.transform,false);groups.Add(group,parent);}
            var o=new GameObject(r.name);o.transform.SetParent(parent,false);ParkGeometry.ApplyTransform(o.transform,r.matrix);
            var m=meshes[r.mesh];o.AddComponent<MeshFilter>().sharedMesh=m;
            var rr=o.AddComponent<MeshRenderer>();var assigned=new Material[m.subMeshCount];
            for(int i=0;i<assigned.Length;i++) {
                string key=i<(r.materials?.Length??0)?r.materials[i]:"";
                if(key!=null && materials.TryGetValue(key,out var found) && found)assigned[i]=found;
                else {assigned[i]=fallback;if(!string.IsNullOrEmpty(key))missing.Add(key);}
            }
            rr.sharedMaterials=assigned;
            rr.shadowCastingMode=ShadowCastingMode.On;rr.receiveShadows=true;
            rr.lightProbeUsage=LightProbeUsage.Off;rr.reflectionProbeUsage=ReflectionProbeUsage.Off;
            AddCollision(o,m,r);
        }
        if(missing.Count>0)Debug.LogWarning("Missing material keys: "+string.Join(" | ",missing));
        StairRamp(); Sun(manifest); Walker();
        Directory.CreateDirectory("Assets/Scenes");
        AssetDatabase.Refresh();
        if(!EditorSceneManager.SaveScene(scene,ScenePath))throw new Exception("Scene save failed");
        EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(ScenePath,true)};
        AssetDatabase.SaveAssets();
        Debug.LogFormat("PARK SCENE READY. objects={0} meshes={1} materials={2} colliders={3} materialKeysMissing={4}",manifest.objects.Length,meshes.Count,materials.Count,UnityEngine.Object.FindObjectsByType<Collider>(FindObjectsSortMode.None).Length,missing.Count);
    }
    [MenuItem("Honey Locust Park/Build Windows walkthrough")]
    public static void Build() {
        Settings();
        if(!File.Exists(ScenePath))throw new Exception("Create the park scene first");
        Directory.CreateDirectory(Path.GetDirectoryName(BuildPath));
        var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{ScenePath},locationPathName=BuildPath,target=BuildTarget.StandaloneWindows64,options=BuildOptions.None});
        if(report.summary.result!=BuildResult.Succeeded) throw new Exception("Build "+report.summary.result+" errors="+report.summary.totalErrors);
        Debug.Log("PARK PLAYER READY: "+BuildPath+" ("+report.summary.totalSize+" bytes)");
    }
}
