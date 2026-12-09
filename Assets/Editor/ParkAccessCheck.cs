using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Measurements use the final Unity colliders and the same controller that ships in the player.
public static class ParkAccessCheck
{
    [Serializable] class Catalogue { public float turfY; public Equipment[] items; }
    [Serializable] class Equipment
    {
        public string label, nearest;
        public float width, depth, height, contactHeight, gap, x,z,loX,hiX,loZ,hiZ;
        public string[] parts;
    }
    [Serializable] class Route
    {
        public string label, notes;
        public bool reached;
        public float length, minFeet, maxFeet, endOffset;
        public Vector3[] waypoints;
        public Vector3 lastFeet;
        public float lookingAtDegrees, lookUpDegrees;
        public string firstVisiblePart;
        public Vector3 lookTarget;
    }
    [Serializable] class Width
    {
        public string location;
        public float sampleWidth;
        public bool searchLimitReached;
    }
    [Serializable] class Report
    {
        public Catalogue equipment;
        public List<Route> routes=new List<Route>();
        public List<Width> widths=new List<Width>();
    }
    const float Radius=.27f, Height=1.78f, Grid=.25f;
    const int Layers=~(1<<2);
    static readonly RaycastHit[] hits=new RaycastHit[48];
    static readonly CultureInfo Culture=CultureInfo.InvariantCulture;
    static readonly string Dir=Path.GetFullPath("Conversion");
    static readonly string Delivery=Path.GetFullPath("../Walkthrough");
    static ParkWalker walker;
    static float lowerAllowance;
    static Vector2 XZ(Vector3 v) { return new Vector2(v.x,v.z); }
    static Vector3 World(float x,float z,float floor) {return new Vector3(x,floor,z);}
    static string F(float x){return x.ToString("0.00",Culture);}
    static void SphereCentres(Vector3 feet,out Vector3 low,out Vector3 high)
    {
        // Permit the controller to step across shallow curb lips while planning. The full-height unmodified character verifies every final route.
        low=feet+Vector3.up*(Radius+lowerAllowance);
        high=feet+Vector3.up*(Height-Radius+.06f);
    }
    static bool AdmissibleFloor(string n)
    {
        return n.StartsWith("M177 main paved parcel") || n.StartsWith("East service and mobility apron") ||
               n.StartsWith("Independent fitness court turf") || n.StartsWith("Fitness court paved border") ||
               n.StartsWith("Recessed stair foot") || n.StartsWith("Mapped sidewalk") || n.StartsWith("Sidewalk /");
    }
    static bool FlatFloor(float x,float z,out Vector3 floor)
    {
        // Work down from above the pavement; take the uppermost upward-facing near-ground surface.
        int count=Physics.RaycastNonAlloc(new Vector3(x,1.48f,z),Vector3.down,hits,1.2f,Layers,QueryTriggerInteraction.Ignore);
        float best=-100;bool valid=false;
        for(int i=0;i<count;i++){
            var h=hits[i];if(h.normal.y<.75f||h.point.y>.85f||h.point.y<.38f)continue;
            bool p=AdmissibleFloor(h.collider.name);
            if(h.point.y>best+.002f||(Mathf.Abs(h.point.y-best)<=.002f&&p)){
                best=h.point.y;valid=p;
            }
        }
        floor=new Vector3(x,best,z);
        if(!valid)return false;
        SphereCentres(floor,out var lo,out var hi);
        return !Physics.CheckCapsule(lo,hi,Radius,Layers,QueryTriggerInteraction.Ignore);
    }
    static bool Clear(Vector3 a,Vector3 b)
    {
        if(Mathf.Abs(a.y-b.y)>.23f)return false;
        SphereCentres(a,out var lo,out var hi);
        var delta=b-a;
        if(delta.magnitude>.001f&&Physics.CapsuleCast(lo,hi,Radius,delta.normalized,delta.magnitude,Layers,QueryTriggerInteraction.Ignore))return false;
        int count=Mathf.CeilToInt(delta.magnitude/.20f);
        for(int i=1;i<count;i++){
            var p=Vector3.Lerp(a,b,(float)i/count);
            if(!FlatFloor(p.x,p.z,out _))return false;
        }
        return true;
    }
    class Graph
    {
        readonly float x0,z0; readonly int nx,nz;
        readonly bool[] valid;readonly Vector3[] coords;readonly int[] parent;
        public Graph(float xa,float za,float xb,float zb,Vector2 start)
        {
            x0=xa;z0=za;nx=1+Mathf.FloorToInt((xb-xa)/Grid);nz=1+Mathf.FloorToInt((zb-za)/Grid);
            int n=nx*nz;valid=new bool[n];coords=new Vector3[n];parent=Enumerable.Repeat(-2,n).ToArray();
            for(int j=0;j<nz;j++)for(int i=0;i<nx;i++){
                int k=i+nx*j;valid[k]=FlatFloor(x0+i*Grid,z0+j*Grid,out coords[k]);
            }
            int first=Best(start,null,.5f);if(first<0)throw new Exception("No supported grid start near "+start);
            parent[first]=-1;var queue=new Queue<int>();queue.Enqueue(first);
            var directions=new[]{Vector2Int.right,Vector2Int.up,Vector2Int.left,Vector2Int.down,
                new Vector2Int(1,1),new Vector2Int(-1,1),new Vector2Int(-1,-1),new Vector2Int(1,-1)};
            while(queue.Count>0){
                int k=queue.Dequeue();int ix=k%nx,iz=k/nx;
                foreach(var dd in directions){
                    int i=ix+dd.x,j=iz+dd.y;if(i<0||j<0||i>=nx||j>=nz)continue;
                    int q=i+nx*j;
                    if(valid[q]&&parent[q]==-2&&Clear(coords[k],coords[q])){
                        parent[q]=k;queue.Enqueue(q);
                    }
                }
            }
        }
        int Best(Vector2 goal,Func<int,bool> extra,float limit)
        {
            int best=-1;float min=limit*limit;
            for(int i=0;i<valid.Length;i++)if(valid[i]&&(extra==null||extra(i))){
                float ds=(XZ(coords[i])-goal).sqrMagnitude;
                if(ds<min){min=ds;best=i;}
            }
            return best;
        }
        public List<Vector3> Path(Vector2 goal,float maxError=.41f)
        {
            int end=Best(goal,k=>parent[k]!=-2,maxError);if(end<0)return new List<Vector3>();
            var raw=new List<Vector3>();
            for(int k=end;k!=-1;k=parent[k])raw.Add(coords[k]);
            raw.Reverse();
            var waypoints=new List<Vector3>{raw[0]};
            for(int i=0;i<raw.Count-1;){
                int best=i+1;
                for(int k=i+2;k<raw.Count;k++){
                    if(Vector3.Distance(raw[i],raw[k])>3.0f||!Clear(raw[i],raw[k]))break;
                    best=k;
                }
                i=best;waypoints.Add(raw[i]);
            }
            return waypoints;
        }
    }
    static Route Walk(string title,List<Vector3> points,string context)
    {
        var r=new Route{label=title,notes=context,waypoints=points.ToArray()};
        if(points.Count<2){r.notes+=" | no connected capsule route";return r;}
        walker.Teleport(points[0]+Vector3.up*.035f,0);
        for(int i=0;i<22;i++)walker.SimulateStep(Vector2.zero,Vector2.zero,false,1f/60f);
        Vector3 prev=walker.transform.position;
        r.minFeet=r.maxFeet=prev.y; r.reached=true;
        foreach(var target in points.Skip(1)){
            int max=Mathf.CeilToInt(Vector2.Distance(XZ(prev),XZ(target))*70)+75;
            bool found=false;Vector3 marker=prev;
            for(int i=0;i<max;i++){
                Vector3 p=walker.transform.position; var d=XZ(target)-XZ(p);
                if(d.magnitude<.085f){found=true;break;}
                float yaw=Mathf.Atan2(d.x,d.y)*Mathf.Rad2Deg;
                float delta=Mathf.DeltaAngle(walker.transform.eulerAngles.y,yaw);
                walker.SimulateStep(Vector2.up,new Vector2(delta,0),false,1f/60f);
                Vector3 next=walker.transform.position;r.length+=Vector2.Distance(XZ(next),XZ(prev));prev=next;
                r.minFeet=Mathf.Min(r.minFeet,next.y);r.maxFeet=Mathf.Max(r.maxFeet,next.y);
                if((i+1)%25==0){
                    if(Vector2.Distance(XZ(marker),XZ(next))<.035f)break;
                    marker=next;
                }
            }
            if(!found){r.reached=false;r.notes+=" | controller stopped before "+target.ToString("F2");break;}
        }
        r.lastFeet=walker.transform.position;
        r.endOffset=Vector2.Distance(XZ(r.lastFeet),XZ(points.Last()));
        if(r.reached&&Mathf.Abs(r.lastFeet.y-points.Last().y)>.24f){r.reached=false;r.notes+=" | unexpected final elevation";}
        return r;
    }
    static Width CrossSection(string label,float x,float z,Vector2 side,float limit)
    {
        var r=new Width{location=label}; if(!FlatFloor(x,z,out var centre))return r;
        foreach(int sign in new[]{-1,1}){
            float achieved=0;
            for(int k=1;k*0.05f<=limit+.001f;k++){
                float d=k*.05f;
                if(!FlatFloor(x+sign*side.x*d,z+sign*side.y*d,out var p)||!Clear(centre,p))break;
                achieved=d;
            }
            r.sampleWidth+=achieved;
            if(achieved>=limit-.025f)r.searchLimitReached=true;
        }
        return r;
    }
    static List<Vector3> GateApproach(){ return new List<Vector3>{World(81.75f,4.22f,.534f),World(82.78f,4.22f,.534f),World(83.55f,4.8f,.534f),World(83.62f,5.6f,.541f),World(83.62f,6.65f,.541f),World(83.62f,7.48f,.541f),World(83.65f,8.55f,.640f)}; }
    static Route Approach(Graph graph, Equipment e)
    {
        // Aim to stand beside the working edge; all candidate poses lie outside the equipment.
        var targets=new[]{new Vector2(e.x,e.loZ-.68f),new Vector2(e.x,e.hiZ+.68f),
              new Vector2(e.loX-.68f,e.z),new Vector2(e.hiX+.68f,e.z)};
        var paths=targets.Select(p=>graph.Path(p)).Where(p=>p.Count>=2)
                .OrderBy(p=>Enumerable.Range(1,p.Count-1).Sum(i=>Vector3.Distance(p[i],p[i-1]))).ToList();
        Route last=null;
        foreach(var path in paths){
            path.InsertRange(0,GateApproach());
            last=Walk("Gate to "+e.label,path,"Equipment approach on paving/turf");
            if(last.reached){
                // Aim at a solid working member, rather than the air between the parallel rails.
                var gripName=e.label.StartsWith("Pull-up")?e.parts.Last():e.parts[0];
                var grip=GameObject.Find(gripName).GetComponent<MeshFilter>();
                var points=grip.sharedMesh.vertices.Select(v=>grip.transform.TransformPoint(v)).ToArray();
                float top=points.Max(p=>p.y);
                var handles=points.Where(p=>p.y>top-.065f).ToArray();
                var target=new Vector3(handles.Average(p=>p.x),top-.015f,handles.Average(p=>p.z));
                var eyes=last.lastFeet+Vector3.up*ParkWalker.EyeHeight;
                var facing=target-eyes;
                var planar=new Vector2(facing.x,facing.z);
                last.lookTarget=target;
                last.lookingAtDegrees=Mathf.Repeat(Mathf.Atan2(planar.x,planar.y)*Mathf.Rad2Deg,360f);
                last.lookUpDegrees=Mathf.Atan2(facing.y,planar.magnitude)*Mathf.Rad2Deg;
                walker.SimulateStep(Vector2.zero,new Vector2(Mathf.DeltaAngle(walker.transform.eulerAngles.y,last.lookingAtDegrees),last.lookUpDegrees),false,0);
                if(Physics.Raycast(eyes,facing.normalized,out var visible, facing.magnitude+.15f,Layers,QueryTriggerInteraction.Ignore))
                    last.firstVisiblePart=visible.collider.name;
                else last.firstVisiblePart="No collider on sightline";
                if(!e.parts.Contains(last.firstVisiblePart))continue;
                return last;
            }
        }
        return last??Walk("Gate to "+e.label,new List<Vector3>(),"No approach within 0.41 m of the target pose");
    }
    [MenuItem("Honey Locust Park/Check routes and equipment spacing")]
    public static void Verify()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/HoneyLocustPark.unity");
        walker=UnityEngine.Object.FindFirstObjectByType<ParkWalker>();
        if(!walker)throw new Exception("Visitor controller not found.");
        walker.guidedMode=true;
        walker.gameObject.layer=2;Physics.SyncTransforms();
        var report=new Report();
        report.equipment=JsonUtility.FromJson<Catalogue>(File.ReadAllText(Path.Combine(Dir,"fitness_dimensions.json")));
        foreach(var e in report.equipment.items)foreach(var id in e.parts){
            var component=GameObject.Find(id);
            if(!component||!component.GetComponent<Collider>()) throw new Exception("Missing live equipment collider: "+id);
        }
        lowerAllowance=.24f;
        var stair=new List<Vector3>{World(22.35f,21.43f,.54f),World(21.34f,21.43f,.55f),World(19.1f,21.43f,1.86f),World(16.85f,21.43f,3.2f),World(16.35f,21.43f,3.2f)};
        report.routes.Add(Walk("Garden stair / up",stair,"Bridge-side stair to west deck"));
        stair.Reverse();report.routes.Add(Walk("Garden stair / down",stair,"West deck to bridge-side stair"));
        var garden=new Graph(21.75f,6.25f,39.75f,22.0f,new Vector2(31.6f,7.9f));
        report.routes.Add(Walk("Central garden to bridge rest terrace",garden.Path(new Vector2(26.35f,20.20f)),"Walkable-pavement routing"));
        var gym=new Graph(76.5f,4.25f,93.75f,22f,new Vector2(83.65f,8.55f));
        report.routes.Add(Walk("Fitness entrance to court",GateApproach(),"Gate approach from the street side"));
        foreach(var e in report.equipment.items)report.routes.Add(Approach(gym,e));
        lowerAllowance=.06f;
        report.widths.Add(CrossSection("Fitness gate, centre cross-section",83.8f,6.3f,Vector2.right,2.5f));
        report.widths.Add(CrossSection("Central garden passage",31.6f,9.1f,Vector2.right,3));
        report.widths.Add(CrossSection("Inside fitness entrance",88f,6.9f,Vector2.up,2f));
        Directory.CreateDirectory(Delivery);
        File.WriteAllText(Path.Combine(Dir,"unity_access_results.json"),JsonUtility.ToJson(report,true),new UTF8Encoding(false));
        WriteMarkdown(report);
        foreach(var r in report.routes)Debug.Log("ACCESS "+r.label+": "+r.reached+" | "+r.lastFeet+" | "+r.notes);
        Debug.Log("Finished park accessibility checks: "+report.routes.Count(a=>a.reached)+"/"+report.routes.Count+" route endpoints reached");
    }
    static void WriteMarkdown(Report r)
    {
        var sb=new StringBuilder("# Honey Locust Park — spacing and first-person access\n\n");
        sb.AppendLine("The Unity character has a 1.78 m body, a 0.54 m diameter and a 1.6256 m (64 in) standing eye height. The table records movement of the actual CharacterController through scene colliders. Distances use metres.\n");
        sb.AppendLine("| Route | Result | Travel | Lowest to highest feet | Remaining horizontal distance to endpoint |");
        sb.AppendLine("|---|---|---:|---:|---:|");
        foreach(var a in r.routes)sb.AppendLine("| "+a.label+" | "+(a.reached?"Reached":"Blocked or unavailable")+" | "+F(a.length)+" | "+F(a.minFeet)+" – "+F(a.maxFeet)+" | "+F(a.endOffset)+" |");
        sb.AppendLine("\n## First-person stations\n\nUnity metre coordinates. Yaw 0 faces +Z; positive turns toward +X. Positive pitch looks up. Aim points sit on a working rail or beam. A native Unity ray reports the first visible collider in the direction of gaze.\n\n| Station | Final eye (X, Y, Z) | Yaw | Pitch | Aim point (X, Y, Z) | First collider on sightline |\n|---|---|---:|---:|---|---|");
        foreach(var a in r.routes.Where(v=>v.label.StartsWith("Gate to") && v.reached))sb.AppendLine("| "+a.label.Substring(8)+" | "+(a.lastFeet+Vector3.up*ParkWalker.EyeHeight).ToString("F2")+" | "+F(a.lookingAtDegrees)+"° | "+F(a.lookUpDegrees)+"° | "+a.lookTarget.ToString("F2")+" | "+a.firstVisiblePart+" |");
        sb.AppendLine("\n## Outdoor fitness equipment\n");
        sb.AppendLine("Dimensions use the transformed Unity import geometry. Plan width and depth run along the local street and across the site. Working height goes from the modelled turf to the upper surface of the handrail or beam. Nearest spacing is the shortest horizontal edge-to-edge distance between component footprints, including posts, rails and feet. It includes elevated rails in plan.\n");
        sb.AppendLine("| Station | Width × depth | Working height | Highest point | Nearest other station | Gap |");
        sb.AppendLine("|---|---:|---:|---:|---|---:|");
        foreach(var a in r.equipment.items)sb.AppendLine("| "+a.label+" | "+F(a.width)+" × "+F(a.depth)+" | "+F(a.contactHeight)+" | "+F(a.height)+" | "+a.nearest+" | "+F(a.gap)+" |");
        sb.AppendLine("\n## Traversable centre-position bands\n");
        sb.AppendLine("Each cross-section tests a 1.78 m × 0.54 m capsule with its base 0.06 m above the surface at 0.05 m spacing, from the indicated point outward in both directions. Widths describe lateral movement available to the capsule centre at that section. The body diameter is additional.\n");
        sb.AppendLine("| Location | Sampled width | Search boundary reached on either side |");
        sb.AppendLine("|---|---:|---|");
        foreach(var a in r.widths)sb.AppendLine("| "+a.location+" | "+F(a.sampleWidth)+" | "+(a.searchLimitReached?"Yes — lower bound":"No")+" |");
        sb.AppendLine("\nThe stair uses a sloped walking collider beneath the visible treads. Its successful traversal describes character movement. The park geometry and sample routes are design-model measurements. Wheelchair turning, handrail usability, equipment fall and exercise zones, accessibility code and manufacturer clearances require separate assessment.\n");
        File.WriteAllText(Path.Combine(Delivery,"Spacing_and_accessibility.md"),sb.ToString(),new UTF8Encoding(false));
    }
}



