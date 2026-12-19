using System.Linq;
using BORis;
using UnityEditor;
using UnityEngine;

// Rebuild the coastal A-001 from the same FBX as the fit preview. Keep the training
// prefab's two trays, fastener IDs and zone order, including the optional drive.
public static class MiraServicePrefab
{
    const string Project = "Assets/_Project/";
    const string Materials = Project + "Art/Materials/Mira";
    const string Path = Project + "Prefabs/MiraService.prefab";

    public static void Rebuild()
    {
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(Project + "Prefabs/MaintenanceRobot.prefab");
        var root = Object.Instantiate(source);
        try
        {
            root.name = "MiraService";
            Assemble(root.GetComponent<RobotRepair>());
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, Path);
            var order = AssetDatabase.LoadAssetAtPath<OrderDefinition>(Project + "Orders/MaintenanceOrder.asset");
            Reference(order, "coastalRobot", prefab.GetComponent<RobotRepair>());
            AssetDatabase.SaveAssets();
        }
        finally { Object.DestroyImmediate(root); }
    }

    static void Reference(Object owner, string property, Object value)
    {
        using var data = new SerializedObject(owner);
        data.FindProperty(property).objectReferenceValue = value;
        data.ApplyModifiedPropertiesWithoutUndo();
    }

    static Material Paint(Material original)
    {
        string path = Materials + "/" + original.name + ".mat";
        var paint = AssetDatabase.LoadAssetAtPath<Material>(path);
        // The display stays legible in the shadow of the conveyor shutter.
        bool screen = original.name == "Mira_Eye";
        var shader = Shader.Find(screen ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Lit");
        if (paint)
        {
            if (screen && paint.shader != shader)
            {
                paint.shader = shader;
                paint.color = original.color;
                EditorUtility.SetDirty(paint);
            }
            return paint;
        }
        paint = new Material(shader) { color = original.color };
        if (!screen) paint.SetFloat("_Smoothness", original.name == "Mira_Glass" ? .7f : .27f);
        AssetDatabase.CreateAsset(paint, path);
        return paint;
    }

    static BoxCollider Box(Transform target, Vector3 center, Vector3 size)
    {
        var box = target.gameObject.AddComponent<BoxCollider>();
        box.center = center;
        box.size = size;
        return box;
    }

    static void Dust(Transform patch, Transform mesh, Vector3 center, Vector2 size, string label)
    {
        patch.SetParent(mesh, false);
        patch.localPosition = center;
        patch.localScale = new Vector3(size.x, size.y, 1);
        patch.GetComponent<MeshRenderer>().enabled = false;
        using var data = new SerializedObject(patch.GetComponent<DirtPatch>());
        var surfaces = data.FindProperty("surfaceRenderers");
        surfaces.arraySize = 1;
        surfaces.GetArrayElementAtIndex(0).objectReferenceValue = mesh.GetComponent<MeshRenderer>();
        data.FindProperty("displayName").stringValue = label;
        data.FindProperty("patternSeed").intValue = 720 + label.Length;
        data.FindProperty("maskCenter").vector2Value = Vector2.one * .5f;
        data.FindProperty("maskSize").vector2Value = Vector2.one * .93f;
        data.FindProperty("patternMode").enumValueIndex = (int)DirtPatternMode.Warehouse;
        data.FindProperty("projectionRotation").vector3Value = Vector3.zero;
        data.ApplyModifiedPropertiesWithoutUndo();
    }

    static void Seat(Transform parent, Vector3[] holes, float scale)
    {
        var screws = parent.GetComponentsInChildren<ScrewFastener>();
        for (int i = 0; i < screws.Length; i++)
        {
            screws[i].transform.localPosition = holes[i];
            screws[i].transform.localScale = Vector3.one * scale;
            if (parent.GetComponent<RepairPart>().Kind == RepairPartKind.Cover)
            {
                var slit = screws[i].transform.Find("ScrewHead/ScrewSlot");
                slit.parent.GetComponent<MeshRenderer>().sharedMaterial =
                    AssetDatabase.LoadAssetAtPath<Material>(Materials + "/Mira_Alloy.mat");
                slit.localRotation = Quaternion.AngleAxis(34f, Vector3.up);
                slit.localScale = new Vector3(.69f, .24f, .137f);
                slit.GetComponent<MeshRenderer>().sharedMaterial =
                    AssetDatabase.LoadAssetAtPath<Material>(Materials + "/Mira_Glass.mat");
            }
        }
    }

    // Use the study rig's exact parked cable, without needing readable FBX data at runtime.
    static Mesh ParkedLead(MeshFilter filter)
    {
        const string path = Project + "Art/Models/MiraParkedLead.asset";
        var source = filter.sharedMesh;
        using var cable = new MiraRig.Cable(filter.transform, 1);
        cable.Bend(1, 0);
        var parked = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (!parked)
        {
            parked = Object.Instantiate(filter.sharedMesh);
            parked.name = "MiraParkedLead";
            AssetDatabase.CreateAsset(parked, path);
        }
        else
        {
            EditorUtility.CopySerialized(filter.sharedMesh, parked);
            parked.name = "MiraParkedLead";
        }
        filter.sharedMesh = source;
        return parked;
    }

    static void Assemble(RobotRepair robot)
    {
        if (!AssetDatabase.IsValidFolder(Materials)) AssetDatabase.CreateFolder(Project + "Art/Materials", "Mira");
        var pivot = robot.InspectionPivot;
        var frame = pivot.Find("Body/FrameDirt");
        var model = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Project + "Art/Models/MiraFit.fbx"), pivot);
        model.name = "Mira";
        model.transform.localPosition = new Vector3(0, -.58f, 0);
        model.transform.localRotation = Quaternion.identity;
        pivot.localPosition = new Vector3(0, 1.77f, .1f);
        var nodes = model.GetComponentsInChildren<MeshRenderer>().ToDictionary(m => m.name, m => m.transform);
        foreach (var part in nodes.Values)
        {
            var renderer = part.GetComponent<MeshRenderer>();
            renderer.sharedMaterials = renderer.sharedMaterials.Select(Paint).ToArray();
            part.gameObject.AddComponent<OutlineTarget>();
        }
        foreach (var side in new[] { "L", "R" })
        {
            int s = side == "L" ? 1 : -1;
            void Attach(string child, string parent) => nodes[child + side].SetParent(nodes[parent + side], true);
            Attach("Cap", "Shoulder");
            Attach("Jumper", "Shoulder");
            Attach("Upper", "Shoulder");
            Attach("Lower", "Upper");
            Attach("Hand", "Lower");
            Attach("Outer", "Hand");
            Attach("Inner", "Hand");
            nodes["Upper" + side].localRotation = Quaternion.Euler(0, 0, s * 25);
            nodes["Lower" + side].localRotation = Quaternion.Euler(0, 0, -s * 20);
            nodes["Hand" + side].localRotation = Quaternion.Euler(0, 0, -s * 5);
            Box(nodes["Shoulder" + side], Vector3.zero, new Vector3(.19f,.28f,.28f));
            Box(nodes["Upper" + side], Vector3.down * .20f, new Vector3(.07f,.24f,.08f));
            Box(nodes["Lower" + side], Vector3.down * .12f, new Vector3(.083f,.27f,.09f));
            Box(nodes["Hand" + side], Vector3.down * .065f, new Vector3(.14f,.18f,.105f));
            nodes["Wheel" + side].gameObject.AddComponent<SphereCollider>().radius = .164f;
        }
        nodes["Head"].localRotation = Quaternion.Euler(0,0,-7);
        Box(nodes["Head"], new Vector3(0,.112f,-.02f), new Vector3(.41f,.21f,.32f));
        Reference(robot, "shoulder", nodes["ShoulderL"]);
        var hull = nodes["Hull"];
        var label = new GameObject("StickerMount").transform;
        label.SetParent(hull, false);
        label.localPosition = new Vector3(.208f, .822f, -.240f);
        Reference(robot, "stickerMount", label);
        var tray = robot.transform.Find("CoverTray/BlenderTray/CoverTrayModel/BlenderMesh");
        if (tray) tray.GetComponent<MeshRenderer>().enabled = true;
        Box(hull, new Vector3(0,.46f,.09f), new Vector3(.65f,.85f,.24f));
        Box(hull, new Vector3(0,.187f,-.14f), new Vector3(.64f,.25f,.25f));
        Box(hull, new Vector3(0,.824f,-.12f), new Vector3(.61f,.12f,.21f));
        foreach (float x in new[] { -.298f,.298f })
            Box(hull, new Vector3(x,.54f,-.107f), new Vector3(.092f,.45f,.199f));
        Dust(frame, hull, new Vector3(-.089f,.822f,-.23f), new Vector2(.414f,.108f), "Рамка корпуса");
        frame.localRotation = Quaternion.identity;
        Object.DestroyImmediate(pivot.Find("Body").gameObject);
        Object.DestroyImmediate(pivot.Find("ShoulderPivot").gameObject);

        var lid = nodes["Cover"];
        var cover = robot.Cover.transform;
        nodes["Filter"].SetParent(lid, true);
        var socket = robot.Cover.InstallationAnchor;
        socket.position = cover.position = lid.position;
        socket.localScale = new Vector3(.55f,.67f,.51f);
        lid.SetParent(cover, true);
        lid.name = "ServicePanel";
        Object.DestroyImmediate(cover.Find("CoverPanel").gameObject);
        Box(lid, new Vector3(0,0,-.003f), new Vector3(.331f,.427f,.044f));
        Box(lid, new Vector3(0,-.101f,-.009f), new Vector3(.447f,.218f,.032f));
        var holes = new Vector3[4];
        for (int i = 0; i < holes.Length; i++)
        {
            var bolt = nodes["Bolt" + i];
            holes[i] = cover.InverseTransformPoint(bolt.position);
            Object.DestroyImmediate(bolt.gameObject);
        }
        Seat(cover, holes, .58f);
        Dust(cover.Find("OuterDirt"), lid, new Vector3(0,.008f,-.026f), new Vector2(.522f,.422f), "Крышка снаружи");
        Dust(cover.Find("InnerDirt"), nodes["Filter"], new Vector3(0,0,.012f), new Vector2(.226f,.266f), "Фильтр под крышкой");
        nodes["Filter"].SetAsLastSibling();

        // The left module remains removable for in-progress v2 orders. No
        // controller work is required to complete this visit.
        var drive = robot.InstalledDrive;
        var block = nodes["ControllerL"];
        drive.InstallationAnchor.position = drive.transform.position = block.position;
        drive.InstallationAnchor.localScale = new Vector3(.25f,.68f,.6f);
        block.SetParent(drive.transform, true);
        foreach (string name in new[] { "DriveBody", "DriveCore", "MotorEndCap", "DriveShaft" })
            Object.DestroyImmediate(drive.transform.Find(name).gameObject);
        Box(block, Vector3.zero, new Vector3(.088f,.248f,.088f));
        Seat(drive.transform, new[] { new Vector3(-.012f,.012f,-.051f), new Vector3(0,-.106f,-.048f) }, .35f);
        var connector = robot.Connector.transform;
        var plug = nodes["PlugL"];
        connector.position = plug.position;
        Object.DestroyImmediate(connector.Find("Socket").gameObject);
        Object.DestroyImmediate(connector.Find("Plug").gameObject);
        plug.SetParent(connector, true);
        Box(plug, Vector3.zero, new Vector3(.049f,.052f,.02f));
        using var data = new SerializedObject(robot.Connector);
        data.FindProperty("plug").objectReferenceValue = plug;
        var lead = nodes["LeadL"].GetComponent<MeshFilter>();
        data.FindProperty("lead").objectReferenceValue = lead;
        data.FindProperty("parkedLead").objectReferenceValue = ParkedLead(lead);
        data.FindProperty("disconnectOffset").vector3Value = new Vector3(.033f,.073f,0);
        data.ApplyModifiedPropertiesWithoutUndo();
    }
}
