#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using BORis;
using UnityEngine;
using UnityEngine.UI;
using UnityEditor;
using Object = UnityEngine.Object;

// Real Play Mode camera, including intermediate frames during input and waits.
// The diagnostic lenses only render extra stills and restore the live pose synchronously.
[DefaultExecutionOrder(2000)]
public sealed class MasterPhotography : MonoBehaviour
{
    Camera eye;
    Text label;
    int index;
    string frames;
    public void Record(Camera camera, Text hint, string path)
    {
        eye = camera;
        label = hint;
        frames = path;
        Directory.CreateDirectory(path);
    }
    void LateUpdate()
    {
        if (eye && frames != null)
            MainMenuFlowTests.SaveFrame(eye, label, $"play-{index++:D4}", directory: frames);
    }

    // Extra proof lens. The regular frame has already been rendered with
    // the original player FOV and camera position.
    public static void ToolDetail(Camera view, Text hint, string label, bool left)
    {
        var path = Environment.GetEnvironmentVariable("BORIS_MASTER_STUDY");
        if (string.IsNullOrEmpty(path)) return;
        var player = Object.FindAnyObjectByType<PlayerController>();
        var hand = player.transform.Find("Master · workbench/Glove." + (left ? "L" : "R"));
        if (!hand || !hand.gameObject.activeInHierarchy) return;
        var old = new Pose(view.transform.position,view.transform.rotation);
        var field = view.fieldOfView;
        try
        {
            var centre = hand.TransformPoint(0,-.033f,.095f);
            var offset = view.transform.TransformDirection(left ? .52f : -.52f,.33f,-1);
            view.transform.SetPositionAndRotation(centre + offset.normalized * .48f,
                Quaternion.LookRotation(-offset, old.rotation * Vector3.up));
            view.fieldOfView = 34;
            MainMenuFlowTests.SaveFrame(view,hint,label + "-detail",directory:path);
        }
        finally
        {
            view.transform.SetPositionAndRotation(old.position,old.rotation);
            view.fieldOfView = field;
        }
    }

    public static void Study(Camera view, Text hint, Transform driver, Transform rig)
    {
        var directory = Environment.GetEnvironmentVariable("BORIS_MASTER_STUDY");
        if (string.IsNullOrEmpty(directory)) return;
        var target = driver.TransformPoint(0,.205f,0);
        var old = new Pose(view.transform.position,view.transform.rotation);
        var field = view.fieldOfView;
        var forward = view.transform.forward;
        var up = view.transform.up;
        var right = view.transform.right;
        var hand = rig.Find("Glove.R");
        var presence = rig.GetComponentInParent<MasterPresence>();
        var glove = typeof(MasterPresence).GetField("workRight",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(presence);
        var pose = (Action<float,float>)glove.GetType().GetMethod("Pose").CreateDelegate(typeof(Action<float,float>),glove);
        float Previous(string fieldName) =>
            (float)glove.GetType().GetField(fieldName, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(glove);
        var previousGrip = Previous("lastGrip");
        var previousPinch = Previous("lastPinch");
        var wrist = new Pose(hand.position, hand.rotation);
        var sleeve = hand.GetChild(0);
        var bend = sleeve.localRotation;
        var renderers = rig.GetComponentsInChildren<Renderer>();
        var finish = renderers.Select(r => r.sharedMaterials).ToArray();
        var sources = Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l=>l.enabled).ToArray();
        var clay = new Material(Shader.Find("Universal Render Pipeline/Lit")) {color = new Color(.54f,.5f,.46f)};
        clay.SetFloat("_Smoothness",.09f);
        var key = new GameObject("Raking light").AddComponent<Light>();
        key.type = LightType.Directional;
        key.enabled = false;
        void Snap(string name) => MainMenuFlowTests.SaveFrame(view,hint,name,directory: directory);
        void Lens(Vector3 offset)
        {
            view.fieldOfView = 31;
            view.transform.SetPositionAndRotation(target + offset.normalized * .465f,
                Quaternion.LookRotation(-offset, up));
        }
        try
        {
            Snap("driver-play");
            Lens(-forward); Snap("end");
            Lens(-forward*.56f+right*.69f-up*.42f); Snap("palm");
            Lens(-forward*.54f-right*.78f+up*.36f); Snap("back");
            Lens(-forward*.67f+up*.89f+right*.14f); Snap("three");
            for(int i=0;i<renderers.Length;i++)
                renderers[i].sharedMaterials=Enumerable.Repeat(clay,finish[i].Length).ToArray();
            Snap("clay");
            foreach (var l in sources) l.enabled=false;
            key.enabled = true;
            key.intensity = 2.1f;
            key.transform.rotation=Quaternion.LookRotation(-right-up*.45f+forward*.55f);
            Snap("clay-right");
            key.transform.rotation=Quaternion.LookRotation(right-up*.45f+forward*.55f);
            Snap("clay-left");
            for(int i=0;i<renderers.Length;i++) renderers[i].sharedMaterials=finish[i];
            Snap("rake-left");
            key.transform.rotation=Quaternion.LookRotation(-right-up*.45f+forward*.55f);
            Snap("rake-right");
            // Match the wrist and finger command too, independently of the
            // animated grip direction used by each revision of the game.
            var z = Vector3.ProjectOnPlane(new Vector3(.91f,.42f,.12f),driver.up);
            var orientation = Quaternion.LookRotation(z,Vector3.Cross(z,driver.up))
                * Quaternion.Euler(0,90-Vector3.Angle(hand.forward,driver.up),0);
            hand.SetPositionAndRotation(driver.TransformPoint(0,.222f,0) -
                orientation * new Vector3(0,-.034f,.0876f),orientation);
            sleeve.localRotation = Quaternion.Euler(-16,0,0);
            pose(.80f,0);
            var offset = new Vector3(.2f,1,-.1f);
            key.transform.rotation=Quaternion.LookRotation(new Vector3(-.8f,-.7f,.45f));
            view.transform.SetPositionAndRotation(target + offset.normalized*.43f,
                Quaternion.LookRotation(-offset, Vector3.forward));
            Snap("locked");
            for(int i=0;i<renderers.Length;i++)
                renderers[i].sharedMaterials=Enumerable.Repeat(clay,finish[i].Length).ToArray();
            Snap("locked-clay");
        }
        finally
        {
            key.enabled=false;
            Object.Destroy(key.gameObject);
            Object.Destroy(clay);
            foreach(var l in sources) l.enabled=true;
            for(int i=0;i<renderers.Length;i++) renderers[i].sharedMaterials=finish[i];
            view.transform.SetPositionAndRotation(old.position,old.rotation);
            view.fieldOfView=field;
            hand.SetPositionAndRotation(wrist.position,wrist.rotation);
            sleeve.localRotation = bend;
            pose(previousGrip,previousPinch);
        }
        var player = rig.GetComponentInParent<PlayerController>();
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Player.prefab");
        var log = new System.Text.StringBuilder();
        log.AppendLine($"Unity {Application.unityVersion} / {SystemInfo.graphicsDeviceName} / {SystemInfo.graphicsDeviceType}");
        log.AppendLine($"Scene {player.gameObject.scene.path}, prefab {prefab.GetComponent<MasterPresence>()}, FOV {field}, near {view.nearClipPlane}, player eye {old.position}, centre {target}, axis {driver.up}");
        foreach (var light in sources) log.AppendLine($"{light.name} {light.type} {light.shadows} {light.intensity}");
        // The transport rig also holds imported meshes with CPU readback
        // disabled. Count indices without copying their geometry.
        foreach (var m in rig.GetComponentsInChildren<MeshFilter>())
        {
            var mesh = m.sharedMesh;
            if (!mesh) continue;
            long faces = 0;
            for (int i=0; i<mesh.subMeshCount; ++i)
                faces += mesh.GetIndexCount(i)/3;
            log.AppendLine($"{m.name}  {mesh.vertexCount} vertices  {faces} faces  {mesh.subMeshCount} submeshes");
        }
        foreach(var r in rig.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            var mesh=r.sharedMesh;
            log.AppendLine($"{r.name}  {mesh.vertexCount} vertices  {mesh.triangles.Length/3} faces  {mesh.subMeshCount} submeshes");
            if(r.transform.IsChildOf(rig.Find("Glove.R")))
                Export(mesh,Path.Combine(directory,r.name == "Glove.R" ? "glove.mesh" : "sleeve.mesh"));
        }
        log.AppendLine($"wrist={hand.position:F5} hand={hand.forward:F5} bend={Vector3.Angle(hand.forward, hand.GetChild(0).forward):F2}");
        // CPU only. Exclude camera, readback and file writes. Restore the live pose afterwards.
        var timer = new System.Diagnostics.Stopwatch();
        for(int i=0;i<20;i++) pose(.8f+.09f*Mathf.Sin(i),0);
        var start = GC.GetAllocatedBytesForCurrentThread();
        timer.Start();
        for(int i=0;i<200;i++) pose(.8f+.09f*Mathf.Sin(i),0);
        timer.Stop();
        long bytes=GC.GetAllocatedBytesForCurrentThread()-start;
        log.AppendLine($"200 changing poses: {timer.Elapsed.TotalMilliseconds/200:F4} ms/pose, {bytes} bytes allocated total (managed thread)");
        File.WriteAllText(Path.Combine(directory,"study.txt"),log.ToString());
        pose(previousGrip,previousPinch);
    }

    // Portable patterns for the Blender source and BVH occlusion bake.
    static void Export(Mesh mesh, string file)
    {
        using var writer = new BinaryWriter(File.Create(file));
        void Vectors(Vector3[] data)
        {
            foreach(var v in data) {writer.Write(v.x);writer.Write(v.y);writer.Write(v.z);}
        }
        writer.Write(mesh.vertexCount);
        writer.Write(mesh.subMeshCount);
        writer.Write(mesh.blendShapeCount);
        Vectors(mesh.vertices);
        Vectors(mesh.normals);
        foreach(var v in mesh.uv) {writer.Write(v.x);writer.Write(v.y);}
        foreach(var w in mesh.boneWeights) writer.Write(w.boneIndex0==1 ? w.weight0 : w.weight1);
        for(int i=0;i<mesh.subMeshCount;i++)
        {
            var indices=mesh.GetTriangles(i);
            writer.Write(indices.Length);
            foreach(var p in indices) writer.Write(p);
        }
        var delta=new Vector3[mesh.vertexCount];
        var normals=new Vector3[delta.Length];
        for(int i=0;i<mesh.blendShapeCount;i++)
        {
            mesh.GetBlendShapeFrameVertices(i,0,delta,normals,null);
            Vectors(delta); Vectors(normals);
        }
    }
}
#endif
