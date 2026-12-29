using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using BORis;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

// Build from the original scene so the bench, order definitions and UI remain wired.
public sealed partial class CoastalWorkshopBuilder
{
    const string Scenes = "Assets/_Project/Scenes/";
    const string Destination = Scenes + "CoastalWorkshop.unity";
    const string Art = "Assets/_Project/Art/Coastal";
    const float Center = 1.1f, WindowZ = 3, FacadeZ = 3.4f, EndZ = 6.65f, ShoreZ = 8.4f;
    const float Left = Center-5, Right = Center+5;
    const float West = -5.3f, East = 6.7f, Back = -6.6f, EntryX = -2.72f, BayX = 2.3f, VentZ = -3.72f;
    const float RoomWidth = East-West, RoomDepth = WindowZ-Back;
    readonly Vector3 benchShift = new(.7f, 0, -2.9f);
    Transform root, room, outside, tower, opening;
    Material steel, enamel, brass, plaster, floor, glass, glow, facade, panel, paint, stone;

    [MenuItem("BORis/Coastal workshop/Rebuild from prototype")]
    public static void Build()
    {
        if (!Application.isBatchMode && (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo() ||
            !EditorUtility.DisplayDialog("Coastal workshop", "Rebuild CoastalWorkshop from WorkshopPrototype? This replaces edits in the coastal scene.", "Rebuild", "Cancel"))) return;
        Generate();
    }

    public static void Generate()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorSceneManager.sceneCount != 1 ||
            UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty)
            throw new InvalidOperationException("Requires a single clean scene in Edit Mode.");
        var scene = EditorSceneManager.OpenScene(Scenes+"WorkshopPrototype.unity");
        if (!AssetDatabase.IsValidFolder(Art)) AssetDatabase.CreateFolder("Assets/_Project/Art","Coastal");
        var builder = new CoastalWorkshopBuilder();
        builder.Assemble();
        AssetDatabase.SaveAssets();
        if (!EditorSceneManager.SaveScene(scene,Destination)) throw new IOException(Destination);
        EditorSceneManager.OpenScene(Destination);
        Debug.Log("CoastalWorkshop saved and reopened.");
    }

    static Transform Group(string name, Transform parent = null)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent,false);
        return t;
    }

    static Transform Box(Transform parent,string name,Vector3 position,Vector3 size,Material mat,bool solid=false)
    {
        var go=GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name=name;
        go.transform.SetParent(parent,false);
        go.transform.localPosition=position;
        go.transform.localScale=size;
        if(!solid) Object.DestroyImmediate(go.GetComponent<BoxCollider>());
        var renderer=go.GetComponent<MeshRenderer>();
        renderer.sharedMaterial=mat;
        if (mat.shader.name=="BORis/Coastal sunset" || mat.renderQueue>=3000)
            renderer.shadowCastingMode=ShadowCastingMode.Off;
        return go.transform;
    }

    static void Set(Object component,string name,Action<SerializedProperty> change)
    {
        var data=new SerializedObject(component);
        change(data.FindProperty(name));
        data.ApplyModifiedPropertiesWithoutUndo();
    }

    static T Asset<T>(T value,string name,string ext) where T:Object
    {
        var path=Art+"/"+name+ext;
        value.name=name;
        var saved=AssetDatabase.LoadAssetAtPath<T>(path);
        if (!saved) { AssetDatabase.CreateAsset(value,path); return value; }
        EditorUtility.CopySerialized(value,saved);
        EditorUtility.SetDirty(saved);
        Object.DestroyImmediate(value);
        return saved;
    }

    static Material Finish(string name,string hex,int kind=-1)
    {
        var mat=new Material(Shader.Find(kind<0?"Universal Render Pipeline/Lit":"BORis/Coastal sunset"));
        ColorUtility.TryParseHtmlString("#"+hex,out Color color);
        if(kind<0)
        {
            mat.color=color;
            mat.SetFloat("_Smoothness",.32f);
        }
        else
        {
            mat.SetFloat("_Surface",kind);
            mat.SetFloat("_Shore",ShoreZ);
            mat.SetColor("_Tint",color);
            if(kind==0) mat.renderQueue=2499;
        }
        return Asset(mat,name,".mat");
    }

    void Assemble()
    {
        tower=GameObject.Find("TowerBlockout").transform;
        var session=Object.FindAnyObjectByType<WorkshopSession>();
        opening=session.Opening.transform;
        Set(session,"standaloneIntroduction",p=>p.boolValue=true);
        glass=tower.Find("Facade/Glazing and sliding threshold/Fixed facade glass").GetComponent<Renderer>().sharedMaterial;
        steel=Finish("Graphite","38424A");
        enamel=Finish("Patina","54817B");
        floor=Finish("Slate","797674");
        plaster=Finish("Ivory","D1BD98");
        brass=Finish("Safety ochre","E5983D");
        glow=Finish("Opal","FFCB80");
        glow.globalIlluminationFlags=MaterialGlobalIlluminationFlags.RealtimeEmissive;
        glow.EnableKeyword("_EMISSION");
        glow.SetColor("_EmissionColor",new Color(2.5f,1.15f,.32f));
        facade=Finish("Ceramic","8793A7",2);
        panel=Finish("Buttress","697388",2);
        paint=Finish("Sector","DF9950",4);
        stone=Finish("Cobbles","686772",3);
        root=Group("C-07 | Seaward works");
        room=Group("Workshop",root);
        outside=Group("Ocean frontage",root);
        FitRoom(session);
        Lift();
        Tunnel(session.Window);
        WorkshopDetails();
        Window(session.Opening);
        Landing();
        Factory();
        Beach();
        Legends();
        var signs=root.gameObject.AddComponent<WorkshopSigns>();
        Set(signs,"table",p=>p.objectReferenceValue=AssetDatabase.LoadAssetAtPath<TextAsset>(Art+"/Signs.txt"));
        Set(signs,"signs",p=>{
            p.arraySize=labels.Count;
            for (int i=0;i<labels.Count;i++) p.GetArrayElementAtIndex(i).objectReferenceValue=labels[i];
        });
        signs.SetLanguage("ru");
        Set(session.Opening,"signs",p=>p.objectReferenceValue=signs);
        Lighting();
        root.gameObject.AddComponent<CoastalWeather>();
        tower.name="Existing workshop fittings";
    }

    static void Remove(Transform parent,params string[] children)
    {
        foreach(string name in children) Object.DestroyImmediate(parent.Find(name).gameObject);
    }

    void FitRoom(WorkshopSession session)
    {
        Remove(tower,"Blue hour lighting");
        var pendant=tower.Find("InteriorFinish/Suspended bench luminaire");
        pendant.SetParent(room);
        pendant.position+=benchShift;
        var fixture=pendant.Find("TaskPendant");
        fixture.position+=Vector3.up*.18f;
        // Mounting plate centres in the TaskPendant mesh, up to the 4 m ceiling.
        float suspension=4f-(fixture.position.y+.387f);
        Remove(tower,"WorkshopTower","LivingNook","InteriorFinish","Balcony");
        Remove(opening,"City from workshop windows");
        var shell=tower.Find("Shell");
        foreach(Transform t in shell.Cast<Transform>().ToArray())
            if(t.name!="Roof") Object.DestroyImmediate(t.gameObject);
        var roof=shell.Find("Roof");
        roof.localPosition=new(.7f,4.14f,-1.7f);
        roof.localScale=new(RoomWidth+.4f,.28f,RoomDepth+.46f);
        roof.GetComponent<Renderer>().sharedMaterial=steel;
        Box(room,"Floor",new(.7f,-.125f,-1.8f),new(RoomWidth,.25f,RoomDepth),floor,true);
        Box(room,"East wall",new(East+.1f,2,-1.8f),new(.2f,4,RoomDepth+.2f),plaster,true);
        Box(room,"West return",new((West+Left)/2,2,3.1f),new(Left-West,4,.2f),plaster,true);
        Box(room,"East return",new((East+Right)/2,2,3.1f),new(East-Right,4,.2f),plaster,true);
        for(int j=0;j<=8;j++)
        {
            float x=West+j*1.5f;
            if(Mathf.Abs(x-BayX)<1f)
                Box(room,"Wall rib",new(BayX,3.57f,Back+.04f),new(.083f,.86f,.085f),steel);
            else if(Mathf.Abs(x-EntryX)>.86f)
                Box(room,"Wall rib",new(x,2,Back+.04f),new(.083f,4,.085f),steel);
            Box(room,"Floor joint",new(x,.001f,-1.8f),new(.011f,.002f,RoomDepth),steel);
        }
        for(int j=0;j<=6;j++)
        {
            float z=Back+.12f+j*1.55f;
            Box(room,"Roof truss",new(.7f,3.91f,z),new(RoomWidth,.18f,.13f),steel);
            Box(room,"Floor joint",new(.7f,.0015f,z),new(RoomWidth,.002f,.011f),steel);
            Box(room,"Column",new(East-.065f,2,z),new(.13f,4,.13f),steel);
        }
        for(int i=0;i<2;i++)
        {
            Box(room,"Overhead conduit",new(6.14f+i*.21f,3.74f,-1.8f),new(.095f,.095f,RoomDepth),i==0?brass:enamel);
            Box(room,"Suspension",new(fixture.position.x+(i==0?-.58f:.58f),4f-suspension/2,fixture.position.z),new(.018f,suspension,.018f),steel);
        }
        Box(room,"Skirting",new(East-.08f,.17f,-1.74f),new(.156f,.34f,RoomDepth-.12f),enamel);
        var storage=tower.Find("Storage");
        storage.localRotation=Quaternion.Euler(0,180,0);
        storage.localPosition=new(2.35f,0,-2.88f);
        storage.Find("Ventilation switch").SetPositionAndRotation(new(East-.032f,1.33f,VentZ),Quaternion.Euler(0,90,0));
        var diffuser=storage.Find("Under-shelf fixture/Shelf diffuser");
        var strips=Group("Task lights",room);
        diffuser.SetParent(strips);
        Box(strips,"Work light",fixture.position-Vector3.up*.01f,new(1.48f,.017f,.26f),glow);
        Set(session.Opening,"benchLight.fixtureGlow",p=>p.objectReferenceValue=strips.gameObject);
        var mainStrips=Group("Ceiling diffusers",room);
        Set(session.Opening,"mainLight.fixtureGlow",p=>p.objectReferenceValue=mainStrips.gameObject);
        for(int i=0;i<2;i++)
        {
            float x=Center+(i==0?-1:1)*3.16f;
            Box(room,"Channel",new(x,3.77f,-1.8f),new(.31f,.1f,7.6f),steel);
            Box(mainStrips,"Opal glass",new(x,3.71f,-1.8f),new(.225f,.026f,7.44f),glow);
        }
        var spares=Group("Motor spares",room);
        spares.position=new(-4.85f,0,-1.55f);
        Box(spares,"Base",new(0,.41f,0),new(.66f,.82f,1.61f),enamel,true);
        Box(spares,"Counter",new(0,.86f,0),new(.72f,.08f,1.67f),steel);
        for(int j=0;j<3;j++)
        {
            float z=(j-1)*.52f;
            Box(spares,"Parts bin",new(.025f,1.02f,z),new(.48f,.26f,.48f),j==1?brass:enamel);
            Box(spares,"Bin tag",new(.27f,1.04f,z),new(.02f,.072f,.22f),plaster);
            Box(spares,"Latch",new(.35f,.7f,z),new(.053f,.066f,.2f),steel);
        }
        Box(room,"Parts shelf",new(-4.96f,2.12f,-1.55f),new(.55f,.08f,1.68f),steel);
        Box(mainStrips,"Service strip",new(-4.76f,2.064f,-1.55f),new(.056f,.032f,1.48f),glow);
        opening.Find("Opening controls/Workbench lamp switch housing").SetPositionAndRotation(
            new(-1.07f,1.33f,Back+.03f),Quaternion.identity);
        for(int i=0;i<3;i++)
        {
            var rack=Group("Parts locker",room);
            rack.position=i switch
            {
                0 => new(-4.553f,0,-.179f),
                1 => new(-4.529f,0,.93f),
                _ => new(-4.529f,0,2.184f)
            };
            rack.rotation=Quaternion.Euler(0,180,0);
            Box(rack,"Cabinet",new(0,1.06f,0),new(.67f,2.12f,1.12f),steel,true);
            for(int j=0;j<6;j++)
            {
                Box(rack,"Drawer",new(-.35f,.2f+j*.337f,0),new(.045f,.31f,1.055f),enamel);
                Box(rack,"Pull",new(-.4f,.26f+j*.337f,0),new(.075f,.036f,.34f),brass);
                Box(rack,"Index",new(-.38f,.19f+j*.337f,-.38f),new(.01f,.06f,.135f),plaster);
            }
        }
        var bench=GameObject.Find("Workbench").transform;
        bench.position+=benchShift;
        var task=bench.Find("TaskLight").GetComponent<Light>();
        task.transform.position=fixture.position+Vector3.up*.076f;
        task.intensity=2f;
        PrefabUtility.RecordPrefabInstancePropertyModifications(task.transform);
        PrefabUtility.RecordPrefabInstancePropertyModifications(task);
        FitToolDrawers(bench);
        // The orbit camera rises through the lamp and roof at steep work angles.
        Set(bench.GetComponent<Workbench>(),"inspectionOccluders",p=>{
            foreach(var renderer in room.GetComponentsInChildren<MeshRenderer>(true))
            {
                if(renderer.name!="Work light" && renderer.name!="Suspension" && renderer.name!="Roof truss") continue;
                int slot=p.arraySize++;
                p.GetArrayElementAtIndex(slot).objectReferenceValue=renderer;
            }
        });
        PrefabUtility.RecordPrefabInstancePropertyModifications(bench.GetComponent<Workbench>());
        session.transform.Find("Introduction kit and descent").position+=benchShift;
        session.transform.Find("Introduction threshold").SetPositionAndRotation(new(EntryX,.05f,Back+1.12f),Quaternion.Euler(0,29,0));
        foreach(Transform t in session.transform.Find("Introduction framing"))
            if(t.name.StartsWith("03") || t.name.StartsWith("04") || t.name.StartsWith("Descent")) t.position+=benchShift;
            else if(t.name.StartsWith("01")) t.position=new(EntryX,1.65f,Back+1.12f);
            else if(t.name.StartsWith("02"))
                t.SetPositionAndRotation(new(BayX+.92f,1.68f,Back+2.75f),Quaternion.Euler(0,-90,0)*t.rotation);
            else if(t.name=="Finish at service window")
                t.SetPositionAndRotation(new(BayX,0,Back+1.55f),Quaternion.identity);
    }

    void FitToolDrawers(Transform bench)
    {
        var trim=Group("Joinery",bench);
        var wood=Finish("Oiled oak","AC6936");
        Box(trim,"Front edge",new(0,1.016f,-.956f),new(3.41f,.112f,.025f),wood);
        foreach(float side in new[]{-1f,1f})
        {
            Box(trim,"Side edge",new(1.7f*side,1.016f,0),new(.025f,.112f,1.92f),wood);
            float x=side*1.03f;
            Box(trim,"Drawer case",new(x,.585f,-.39f),new(.82f,.655f,.98f),steel);
            for(int j=0;j<3;j++)
            {
                float y=.374f+j*.212f;
                Box(trim,"Tool drawer",new(x,y,-.893f),new(.774f,.19f,.044f),enamel);
                Box(trim,"Handle",new(x,y+.028f,-.94f),new(.265f,.033f,.063f),brass);
                Box(trim,"Label",new(x-.28f*side,y,-.917f),new(.126f,.055f,.012f),plaster);
            }
        }
    }

    readonly List<UnityEngine.UI.Text> labels=new();

    void Label(Transform parent,string message,Vector3 position,float size,float yaw=0)
    {
        var panel=new GameObject("Stencil "+message,typeof(RectTransform),typeof(Canvas));
        panel.transform.SetParent(parent,false);
        panel.transform.localPosition=position;
        panel.transform.localRotation=Quaternion.Euler(0,yaw,0);
        panel.transform.localScale=Vector3.one*(size/60);
        panel.GetComponent<Canvas>().renderMode=RenderMode.WorldSpace;
        var text=new GameObject("Letters",typeof(RectTransform),typeof(UnityEngine.UI.Text)).GetComponent<UnityEngine.UI.Text>();
        text.transform.SetParent(panel.transform,false);
        text.rectTransform.sizeDelta=new(1760,144);
        text.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.raycastTarget=false;
        text.alignment=TextAnchor.MiddleCenter;
        text.fontSize=80;
        text.fontStyle=FontStyle.Bold;
        text.color=new Color(.97f,.81f,.5f);
        text.text=message;
        if (message=="18:30") return;
        text.name=message;
        labels.Add(text);
    }

    static void Pipe(Transform parent,Vector3 a,Vector3 b,float diameter,Material material)
    {
        var go=GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.name="Conduit";
        go.transform.SetParent(parent,false);
        go.transform.localPosition=(a+b)*.5f;
        go.transform.localRotation=Quaternion.FromToRotation(Vector3.up,b-a);
        go.transform.localScale=new(diameter,Vector3.Distance(a,b)/2,diameter);
        go.GetComponent<MeshRenderer>().sharedMaterial=material;
    }

    static void Pool(Transform parent,Vector3 pos,Color color,float power,float range)
    {
        var l=Group("Practical",parent).gameObject.AddComponent<Light>();
        l.transform.localPosition=pos;
        l.color=color;
        Beam(l,Vector3.down,108,power,range);
    }

    static void FinishGrain(Material material, Texture2D grain,float x,float y)
    {
        material.SetTexture("_BaseMap",grain);
        material.SetTextureScale("_BaseMap",new Vector2(x,y));
        EditorUtility.SetDirty(material);
    }

    void WorkshopDetails()
    {
        var grain=new Texture2D(256,256,TextureFormat.RGB24,true);
        var oak=new Texture2D(256,256,TextureFormat.RGB24,true);
        var rng=new System.Random(73);
        for(int y=0;y<256;y++)
        for(int x=0;x<256;x++)
        {
            float u=x/256f,v=y/256f;
            float wear=(float)rng.NextDouble();
            float t=.69f+.13f*Mathf.PerlinNoise(u*8,v*8)+.12f*wear+.06f*Mathf.PerlinNoise(u*34,v*34);
            grain.SetPixel(x,y,new Color(t,t,t));
            float ring=Mathf.PerlinNoise(u*3,45*v+Mathf.Sin(u*5+v*7));
            oak.SetPixel(x,y,Color.Lerp(new Color(.54f,.34f,.23f),Color.white,.93f*ring+.07f*wear));
        }
        grain.Apply(); oak.Apply();
        var fleck=Asset(grain,"Powdercoat",".asset");
        FinishGrain(floor,fleck,5,4);
        FinishGrain(enamel,fleck,1,1);
        FinishGrain(plaster,fleck,2,2);
        FinishGrain(steel,fleck,1,1);
        var wood=AssetDatabase.LoadAssetAtPath<Material>(Art+"/Oiled oak.mat");
        FinishGrain(wood,Asset(oak,"Woodgrain",".asset"),1,1);
        var station=Group("Calibration station",room);
        station.position=new(East,0,.62f);
        station.rotation=Quaternion.Euler(0,90,0);
        Box(station,"Service cabinet",new(0,.52f,-.48f),new(2.94f,1.04f,.78f),enamel,true);
        Box(station,"Oak counter",new(0,1.08f,-.54f),new(3.12f,.1f,.95f),wood);
        Box(station,"Panel",new(0,2.1f,-.19f),new(2.96f,1.82f,.12f),steel);
        for(int i=0;i<5;i++)
        {
            float x=-1.16f+.58f*i;
            Box(station,"Access",new(x,.54f,-.89f),new(.54f,.86f,.05f),steel);
            Box(station,"Catch",new(x,.85f,-.931f),new(.23f,.058f,.044f),brass);
            for(int j=0;j<4;j++)
                Box(station,"Cooling slot",new(x,.24f+j*.059f,-.926f),new(.32f,.018f,.03f),enamel);
            if(i==0)
            {
                Pipe(station,new(x,1.13f,-.62f),new(x,1.46f,-.62f),.3f,enamel);
                Pipe(station,new(x,1.46f,-.62f),new(x,1.50f,-.62f),.32f,brass);
                for(int bit=0;bit<4;bit++)
                {
                    float tip=x+bit*.06f-.1f;
                    Pipe(station,new(tip,1.5f,-.62f),new(tip,1.72f-.028f*bit,-.62f),.041f,plaster);
                }
            }
            for(int j=0;j<2;j++)
            {
                float tx=x-.12f+j*.24f;
                Pipe(station,new(tx,2.49f,-.32f),new(tx,1.91f+i*.042f,-.32f),.035f,plaster);
                Pipe(station,new(tx,2.5f,-.32f),new(tx,2.31f,-.32f),.075f,j==0?brass:enamel);
            }
        }
        Instrumentation(station);
        StationLight(station,"calibrationLight","Calibration switch",new(East-.03f,1.33f,-1.19f),-90,2.56f,-1.13f,2.9f);
        Box(station,"Header",new(0,2.724f,-1.13f),new(2.94f,.235f,.092f),steel);
        Label(station,"tools",new(0,2.732f,-1.185f),.12f);

        var rack=Group("Stock",room);
        rack.position=new(-5.06f,0,-3.78f);
        rack.rotation=Quaternion.Euler(0,-90,0);
        Box(rack,"Stores",new(0,1.44f,-.19f),new(2.53f,2.86f,.34f),steel,true);
        foreach(float side in new[]{-1f,1f})
            Box(rack,"Upright",new(side*1.25f,1.42f,-.55f),new(.084f,2.84f,.68f),enamel,true);
        for(int i=0;i<4;i++)
        {
            float y=.18f+i*.61f;
            Box(rack,"Shelf",new(0,y,-.55f),new(2.5f,.07f,.71f),wood,true);
            for(int j=0;j<4;j++)
            {
                if((j+2*i)%7==1) continue;
                float x=-.88f+j*.585f;
                float h=.28f+.17f*(float)rng.NextDouble();
                Box(rack,"Spare parts",new(x,y+.04f+h/2,-.6f),new(.532f,h,.44f),(j+i)%4==0?brass:enamel);
                Box(rack,"Handle",new(x,y+.22f,-.84f),new(.17f,.044f,.04f),steel);
                Box(rack,"Paper tag",new(x-.16f,y+.132f,-.824f),new(.117f,.057f,.014f),plaster);
            }
        }
        StationLight(rack,"stockLight","Stock switch",new(EntryX-1.38f,1.33f,Back+.03f),0,2.55f,-1.15f,2.4f);
        Box(rack,"Header",new(0,2.723f,-1.15f),new(2.44f,.24f,.09f),steel);
        Label(rack,"stock",new(0,2.73f,-1.204f),.115f);

        for(int side=0;side<2;side++)
        {
            float x=West+.44f+side*.19f;
            Pipe(room,new(x,3.54f,-6.5f),new(x,3.54f,2.74f),.122f,side==0?enamel:brass);
            for(int j=0;j<6;j++)
                Pipe(room,new(x,3.54f,-6+j*1.5f),new(x,3.54f,-5.9f+j*1.5f),.158f,steel);
        }
        // The large digits are readable across the workbench, above the tool rack.
        const float clockX=6.465f, clockY=3.21f, clockZ=-2.55f;
        var casing=Group("Shift panel",room);
        casing.SetLocalPositionAndRotation(new(clockX,clockY,clockZ),Quaternion.Euler(0,-90,0));
        Box(casing,"Housing",Vector3.zero,new(2.12f,.83f,.19f),enamel);
        Box(casing,"Bezel",new(0,0,.098f),new(2.04f,.756f,.045f),steel);
        Box(casing,"Display",new(0,0,.123f),new(1.83f,.674f,.016f),
            AssetDatabase.LoadAssetAtPath<Material>(Art+"/Rubber.mat"));
        foreach(float x in new[]{-.967f,.967f})
        foreach(float y in new[]{-.307f,.307f})
            Pipe(casing,new(x,y,.119f),new(x,y,.133f),.028f,brass);
        Label(room,"shift",new(clockX-.139f,clockY-.211f,clockZ),.088f,90);
        Label(room,"18:30",new(clockX-.139f,clockY+.088f,clockZ),.34f,90);
        room.Find("Stencil 18:30").name="Shift clock";
    }

    void Lift()
    {
        var lobby=tower.Find("CargoLobby");
        var portal=Group("Workshop entrance",room);
        portal.position=new(EntryX,0,Back-.1f);
        portal.rotation=Quaternion.Euler(0,-90,0);
        var door=lobby.Find("Workshop entry door");
        var frame=lobby.Find("Workshop entry frame");
        door.SetParent(portal,false);
        frame.SetParent(portal,false);
        foreach(Transform part in door)
            if (part.name=="Kick plate") part.localScale=Vector3.Scale(part.localScale,new(.98f,1,.98f));
        door.localPosition=new(0,0,-.678f);
        frame.localPosition=Vector3.zero;
        Set(door.GetComponent<WorkshopDoor>(),"openAngle",p=>p.floatValue=90);
        Remove(tower,"CargoLobby");
        foreach(Transform t in opening.Cast<Transform>().Where(t=>t.name=="Corridor guide inlay").ToArray())
            Object.DestroyImmediate(t.gameObject);
        opening.Find("Door locator").SetPositionAndRotation(new(EntryX,2.26f,Back-.26f),portal.rotation);
        Remove(opening,"Threshold guide");
        opening.Find("Opening controls/Main light switch housing").position=new(EntryX-.94f,1.33f,Back+.03f);
        const float car = -8f;
        opening.Find("Opening corridor start").SetPositionAndRotation(new(EntryX,.05f,Back+car-FirstArrival.RiderSetback),Quaternion.identity);
        foreach(float side in new[]{-1f,1f})
        {
            float edge=side<0?West:BayX-1f;
            float from=EntryX+side*.71f;
            float x=(edge+from)/2, width=Mathf.Abs(edge-from);
            Box(room,"Tool wall",new(x,2,Back-.1f),new(width,4,.2f),plaster,true);
            Box(room,"Skirting",new(x-.07f*side,.16f,Back+.04f),new(width-.14f,.32f,.08f),enamel);
        }
        Box(room,"Entry header",new(EntryX,3.17f,Back-.1f),new(1.42f,1.66f,.214f),steel,true);
        Box(room,"Threshold",new(EntryX,.007f,Back-.1f),new(1.42f,.014f,.39f),brass);
        Label(room,"workshop",new(EntryX,2.63f,Back-.214f),.112f);
        Label(room,"exit",new(EntryX,2.63f,Back+.015f),.117f,180);
        var hall=Group("Freight lift and corridor",room);
        hall.position=new(EntryX,0,Back);
        // The cabin shell ends at the portal. FirstArrival supplies the wider cross-aisle.
        Box(hall,"Floor",new(0,-.105f,car-1.1f),new(4.42f,.21f,4.48f),floor,true);
        Box(hall,"Canopy",new(0,2.96f,car-1.1f),new(4.42f,.18f,4.48f),steel,true);
        Box(hall,"Lift rear",new(0,1.45f,car-3.28f),new(4.42f,2.9f,.16f),steel,true);
        Box(hall,"Lift header",new(0,2.66f,car+.95f),new(4.42f,.42f,.24f),steel,true);
        for(int i=0;i<4;i++)
        {
            float z=-.82f-1.72f*i;
            Box(hall,"Light housing",new(0,2.78f,z),new(1.58f,.15f,.34f),steel);
            Box(hall,"Glass",new(0,2.695f,z),new(1.32f,.024f,.21f),glow);
            Pool(hall,new(0,2.625f,z),i==0?new(1,.66f,.33f):new Color(.44f,.67f,1),i==0?3.7f:1.55f,3.6f);
        }
        foreach(float side in new[]{-1f,1f})
        {
            Box(hall,"Side",new(2.13f*side,1.45f,car-1.1f),new(.16f,2.9f,4.48f),steel,true);
            Box(hall,"Lift jamb",new(1.78f*side,1.22f,car+.95f),new(.82f,2.45f,.24f),enamel,true);
            Box(hall,"Lift edge",new(1.39f*side,1.22f,car+.95f),new(.035f,2.44f,.25f),brass);
            Pipe(hall,new(1.18f*side,1,-7.07f),new(1.18f*side,1,-5),.084f,brass);
            Pipe(hall,new(1.18f*side,2.57f,-4.8f),new(1.18f*side,2.57f,-.2f),.125f,enamel);
            for(int i=0;i<4;i++)
            {
                float z=-.79f-i*1.14f;
                Box(hall,"Panel",new(1.33f*side,1.45f,z),new(.1f,2.22f,1.105f),enamel);
                Box(hall,"Kick plate",new(1.267f*side,.5f,z),new(.04f,.33f,1.095f),steel);
                Box(hall,"Guide",new(.76f*side,.003f,z),new(.045f,.004f,1.07f),brass);
                Box(hall,"Glow",new(1.23f*side,.24f,z),new(.03f,.043f,.72f),glow);
            }
        }
        for(int j=0;j<12;j++)
            Box(hall,"Tread",new(-.85f+j*.153f,.005f,car+.95f),new(.082f,.008f,.3f),brass)
                .localRotation=Quaternion.Euler(0,22,0);
    }

    void Tunnel(ServiceWindow window)
    {
        var bay=window.transform;
        bay.SetPositionAndRotation(new(BayX,0,Back),Quaternion.identity);
        var safety=bay.Find("LiftDoor/DoorSafetyEdge");
        safety.localScale=Vector3.Scale(safety.localScale,new(.99f,1,.99f));
        PrefabUtility.RecordPrefabInstancePropertyModifications(safety);
        opening.Find("Opening controls/Service window lamp switch housing").SetPositionAndRotation(
            new(BayX-1.28f,1.33f,Back+.03f),Quaternion.identity);
        // C: leave a continuous wall for stock and precision work. The belt
        // shares the entrance wall, in its own tunnel parallel to the approach.
        Box(room,"Service wall",new(West-.11f,2,Back+RoomDepth/2),new(.22f,4,RoomDepth),plaster,true);
        Box(room,"Kick rail",new(West+.028f,.16f,Back+RoomDepth/2),new(.06f,.32f,RoomDepth-.018f),enamel);
        float span=East-BayX-1f, x=East-span/2;
        Box(room,"Tool wall",new(x,2,Back-.1f),new(span,4,.2f),plaster,true);
        Box(room,"Skirting",new(x,.16f,Back+.04f),new(span-.02f,.32f,.08f),enamel);
        Box(room,"Above service bay",new(BayX,3.25f,Back-.1f),new(2,1.5f,.2f),steel,true);
        Box(room,"Under belt",new(BayX,.4f,Back-.1f),new(2,.8f,.2f),steel,true);
        Label(room,"intake",new(BayX,3.45f,Back+.025f),.15f,180);
        const float extension=4.4f;
        bay.Find("OutsideArrival").localPosition=new(0,.99f,-.95f-extension);
        Set(window,"transitDuration",p=>p.floatValue=4.85f);
        Set(window,"beltExtension",p=>p.floatValue=extension);
        var slats=bay.Cast<Transform>().Where(t=>t.name=="BeltSlat").ToList();
        for(int j=0;j<Mathf.RoundToInt(extension/.1f);j++)
        {
            var next=Object.Instantiate(slats[0],bay);
            next.name="BeltSlat";
            next.localPosition=new(0,.972f,-1.05f-j*.1f);
            slats.Add(next);
        }
        foreach(var slat in slats) slat.GetComponent<Renderer>().sharedMaterial=steel;
        Set(window,"beltSlats",p=>{
            p.arraySize=slats.Count;
            for(int j=0;j<slats.Count;j++) p.GetArrayElementAtIndex(j).objectReferenceValue=slats[j];
        });
        var windowTitle=bay.GetComponentsInChildren<UnityEngine.UI.Text>(true).Single(t=>t.name=="WindowTitleText");
        labels.Add(windowTitle);
        var tube=Group("Dispatch tunnel",bay);
        Box(tube,"Conveyor bed",new(0,.9f,-3.66f),new(1.7f,.12f,4.92f),steel);
        Box(tube,"Ceiling",new(0,2.61f,-3.19f),new(2.02f,.14f,5.96f),steel);
        Box(tube,"Blind end",new(0,1.69f,-6.1f),new(2.1f,2,.15f),steel);
        foreach(float side in new[]{-1f,1f})
        {
            Box(tube,"Tunnel wall",new(.97f*side,1.73f,-3.17f),new(.14f,1.8f,6.1f),steel);
            Box(tube,"Guide",new(.88f*side,1.03f,-3.61f),new(.088f,.1f,4.78f),brass);
            for(int j=0;j<6;j++)
            {
                float z=-.5f-j*.93f;
                Box(tube,"Rib",new(side*.854f,1.78f,z),new(.084f,1.54f,.115f),enamel);
                Box(tube,"Edge light",new(side*.807f,1.31f,z),new(.025f,.14f,.07f),glow);
                if(side<0) continue;
                Box(tube,"Crossbar",new(0,2.49f,z),new(1.76f,.089f,.13f),enamel);
                Box(tube,"Strip",new(0,2.43f,z),new(.84f,.029f,.075f),glow);
            }
        }
        Pool(tube,new(0,2.3f,-1.88f),new(.38f,.76f,1),1.95f,3.5f);
        var fog=Asset(new Material(Shader.Find("BORis/Dispatch vapor")),"Vapor",".mat");
        for(int i=0;i<13;i++)
        {
            var layer=GameObject.CreatePrimitive(PrimitiveType.Quad);
            layer.name="Vapor";
            Object.DestroyImmediate(layer.GetComponent<Collider>());
            layer.transform.SetParent(tube,false);
            layer.transform.localPosition=new(0,1.73f,-.65f-i*.315f);
            layer.transform.localScale=new(1.89f,1.64f,1);
            var renderer=layer.GetComponent<Renderer>();
            renderer.sharedMaterial=fog;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
        }
    }

    void Window(WorkshopOpening controls)
    {
        var frame=Group("Panorama",room);
        var door=tower.Find("Facade/Glazing and sliding threshold/Sliding balcony door");
        door.SetParent(frame);
        foreach(Transform t in door.Cast<Transform>().ToArray()) Object.DestroyImmediate(t.gameObject);
        const float leftJamb=2.85f, rightJamb=5.25f;
        const float width=rightJamb-leftJamb, half=width/2, center=leftJamb+half;
        // Keep the grab exposed beyond the fixed pane, even from the balcony.
        const float travel=width-.22f;
        door.localPosition=new(center,0,2.832f);
        var hit=door.GetComponent<BoxCollider>();
        hit.size=new(width+.02f,3.77f,.085f);
        hit.center=new(0,1.9f,0);
        Set(door.GetComponent<WorkshopDoor>(),"openOffset",p=>p.vector3Value=new(-travel,0,0));
        Set(door.GetComponent<WorkshopDoor>(),"travelTime",p=>p.floatValue=.84f);
        Box(door,"Sliding pane",new(0,1.91f,0),new(width-.03f,3.75f,.012f),glass);
        foreach(float side in new[]{-1f,1f})
        {
            Box(door,"Stile",new((half-.02f)*side,1.91f,0),new(.06f,3.79f,.075f),steel);
            Box(door,"Grab",new(half-.107f,1.31f,.09f*side),new(.055f,.62f,.045f),brass);
            foreach(float y in new[]{1.04f,1.5f})
                Box(door,"Handle foot",new(half-.07f,y,.057f*side),new(.13f,.043f,.074f),brass);
        }
        foreach(float y in new[]{.045f,3.77f})
            Box(door,"Rail",new(0,y,0),new(width,.074f,.07f),steel);
        Remove(tower,"Facade");
        float[] xs={Left+.24f,-1.15f,1.39f,leftJamb,rightJamb,Right-.24f};
        for(int j=0;j<xs.Length;j++)
        {
            Box(frame,"Mullion",new(xs[j],1.95f,WindowZ),new(.065f,3.9f,.09f),steel,true);
            if(j==3 || j==xs.Length-1) continue;
            float span=xs[j+1]-xs[j];
            Box(frame,"Pane",new(xs[j]+span/2,1.95f,WindowZ),new(span-.035f,3.81f,.016f),glass,true);
            Box(frame,"Sill",new(xs[j]+span/2,.085f,WindowZ),new(span,.17f,.17f),steel,true);
        }
        Box(frame,"Lintel",new(Center,3.91f,3.17f),new(10,.22f,.46f),steel,true);
        Box(frame,"Weather seal",new(Center,3.74f,3.14f),new(10,.13f,.08f),steel);
        foreach(float x in new[]{Left+.11f,Right-.11f})
            Box(frame,"Reveal",new(x,2,3.1f),new(.25f,4,.6f),steel,true);
        Box(frame,"Curtain valance",new(Center,3.94f,2.57f),new(9.78f,.267f,.41f),steel);
        foreach(float side in new[]{-1f,1f})
            Box(frame,"Curtain pocket",new(Center+side*4.86f,1.98f,2.706f),new(.42f,3.95f,.30f),steel,true);
        Box(frame,"Sliding track",new(center-travel/2,3.86f,2.832f),new(width+travel+.14f,.12f,.135f),steel);
        opening.Find("Opening controls/Curtain pull housing").SetPositionAndRotation(
            new(East-.03f,1.33f,2.39f),Quaternion.Euler(0,-90,0));
        var track=opening.Find("Curtain track");
        track.localScale=new(1,1.45f,1.615f);
        track.localRotation=Quaternion.Euler(0,90,0);
        track.localPosition=new(Center+.48f,0,7.25f);
        Set(controls,"curtains",p=>{
            for(int j=0;j<2;j++)
            {
                var shade=p.GetArrayElementAtIndex(j);
                var fabric=(Transform)shade.FindPropertyRelative("panel").objectReferenceValue;
                fabric.gameObject.AddComponent<BoxCollider>();
                shade.FindPropertyRelative("openWidth").floatValue=.115f;
                shade.FindPropertyRelative("openZ").floatValue=j==0?-3.08f:2.49f;
            }
        });
        var ambience=tower.Find("Workshop ambience");
        ambience.SetPositionAndRotation(new(Center,0,WindowZ),Quaternion.identity);
        ambience.gameObject.AddComponent<CoastalSurf>();
    }

    void Landing()
    {
        var deck=Group("Landing",outside);
        Box(deck,"Concrete",new(Center,-.31f,(EndZ+WindowZ)/2),new(10,.62f,EndZ-WindowZ),floor,true);
        for(int j=0;j<=6;j++)
        {
            float x=Center+9.84f*(j/6f-.5f);
            Post(x,EndZ-.08f);
            if(j==0 || j==6)
            {
                Post(x,3.49f);
                Rail(new(x,0,(3.49f+EndZ-.08f)/2),new(0,0,EndZ-.08f-3.49f));
            }
        }
        Rail(new(Center,0,EndZ-.08f),new(9.84f,0,0));
        for(int j=0;j<=4;j++)
            Box(deck,"Slab joint",new(Center-4+j*2,.002f,4.96f),new(.018f,.003f,3.27f),steel);
        Box(deck,"Drain",new(Center,.004f,3.44f),new(9.78f,.006f,.13f),steel);
        Box(deck,"Edge marker",new(Center,.005f,EndZ-.32f),new(9.8f,.007f,.045f),brass);
        void Post(float x,float z)
        {
            Box(deck,"Post",new(x,.525f,z),new(.055f,1.05f,.055f),brass);
            Box(deck,"Foot",new(x,.026f,z),new(.16f,.052f,.16f),steel);
            Box(deck,"Reflector",new(x,.91f,z),new(.064f,.056f,.064f),plaster);
        }
        void Rail(Vector3 start,Vector3 span)
        {
            Box(deck,"Handrail",start+Vector3.up*1.024f,span+Vector3.one*.052f,brass);
            for(int k=1;k<=3;k++) Box(deck,"Cable",start+Vector3.up*(k*.252f),span+Vector3.one*.013f,steel);
            var barrier=Group("Railing collision",deck).gameObject.AddComponent<BoxCollider>();
            barrier.center=start+Vector3.up*.525f;
            barrier.size=span+new Vector3(.085f,1.05f,.085f);
        }
    }

    void Factory()
    {
        var works=Group("Factory",outside);
        Box(works,"Overhang",new(Center,4.223f,3.125f),new(10.03f,.42f,.57f),panel);
        // Keep the exterior shader behind the plaster returns on both sides of the glazing.
        const float insideFace=WindowZ+.2f;
        foreach(float side in new[]{-1f,1f})
            Box(works,"Plinth",new(Center+side*215,1.2f,(insideFace+FacadeZ)/2),
                new(420,6.4f,FacadeZ-insideFace),panel,true);
        // Positive local Y must point inland (-Z).
        var slope=Group("Batter 10 degrees",works);
        slope.position=new(Center,4.4f,FacadeZ);
        slope.localRotation=Quaternion.Euler(-10,0,0);
        Box(slope,"Upper wall",new(0,210,-.85f),new(850,420,1.7f),facade);
        for(int i=-11;i<11;i++)
        {
            float x=(i+.5f)*36;
            Box(slope,"Spine",new(x,210,.22f),new(2.7f,420,.54f),panel);
            Box(slope,"Return",new(x-1.6f,210,.1f),new(.55f,420,.27f),panel);
            Box(works,"Footing",new(x+Center,1.45f,3.58f),new(2.7f,5.9f,.55f),panel);
            if(Math.Abs(i)>3) continue;
            // Each pier has a deep shaft, a head and a pair of tall service risers.
            Box(slope,"Pier shoulder",new(x,65,.49f),new(1.95f,130,.94f),facade);
            Box(slope,"Central recess",new(x,66,.98f),new(.94f,131,.08f),panel);
            for(int j=0;j<6;j++)
                Box(slope,"Expansion band",new(x,3+j*17,1),new(3.21f,.54f,.36f),panel);
            foreach(float sign in new[]{-1f,1f})
                Box(slope,"Vertical rail",new(x+sign*.88f,65,1.08f),new(.16f,130,.3f),paint);
            if(Mathf.Abs(i)<=2)
            {
                Gallery(slope,x,5.5f,12);
                Gallery(slope,x-7,29,18);
                Gallery(slope,x+8,58,14);
            }
            Box(slope,"Vent well",new(x-6,13,.04f),new(5,2.3f,.11f),steel);
            for(int l=0;l<7;l++)
                Box(slope,"Louvre",new(x-6,12.12f+l*.293f,.18f),new(5,.12f,.26f),panel);
        }
        // Human-sized features stay near the viewer, anchored to the plinth.
        foreach(float side in new[]{-1f,1f})
        {
            float x=Center+side*7.7f;
            Box(works,"Service recess",new(x,1.39f,3.44f),new(1.65f,2.88f,.1f),panel);
            Box(works,"Access hatch",new(x,1.34f,3.52f),new(1.24f,2.49f,.12f),steel);
            Box(works,"Door insert",new(x,1.31f,3.6f),new(1.06f,2.18f,.06f),enamel);
            Box(works,"Handle",new(x-.37f,1.12f,3.67f),new(.19f,.05f,.07f),brass);
            Box(works,"Hatch luminaire",new(x,2.78f,3.61f),new(.72f,.139f,.442f),steel);
            Box(works,"Marker",new(x,2.682f,3.741f),new(.61f,.064f,.14f),glow);
            Label(works,side<0?"left":"right",new(x,1.8f,3.643f),.145f,180);
            Pool(works,new(x,2.61f,3.803f),new(1,.51f,.21f),2,3.2f);
            for(int j=0;j<3;j++)
            {
                float px=x+side*(1.3f+j*.29f);
                Pipe(works,new(px,-.7f,3.61f),new(px,4.52f,3.61f),.198f,j==0?brass:steel);
                for(int h=0;h<3;h++)
                    Pipe(works,new(px,.12f+1.89f*h,3.61f),new(px,.25f+1.89f*h,3.61f),.247f,panel);
            }
            float ladder=x+side*3.1f;
            ServiceRiser(works,slope,ladder,side);
            for(int k=0;k<2;k++)
            {
                float px=ladder+k*.54f;
                Pipe(works,new(px,.48f,3.71f),new(px,4.45f,3.71f),.058f,brass);
                Pipe(slope,new(px-Center,0,.32f),new(px-Center,5.58f,.32f),.06f,paint);
            }
            for(int k=0;k<31;k++)
            {
                float y=.52f+k*.306f;
                if(y<4.4f) Box(works,"Step",new(ladder+.27f,y,3.71f),new(.56f,.039f,.05f),steel);
                else Box(slope,"Step",new(ladder+.27f-Center,y-4.4f,.32f),new(.56f,.046f,.06f),panel);
            }
            Box(works,"Collector",new(Center+side*61,3.96f,3.52f),new(112,.22f,.28f),panel);
            for(int i=0;i<7;i++)
            {
                float at=Center+side*(11+i*16);
                Box(works,"Light bracket",new(at,3.38f,3.61f),new(.85f,.28f,.47f),steel);
                Box(works,"Sodium lens",new(at,3.32f,3.86f),new(.52f,.095f,.04f),glow);
            }
        }
        // Stencilled characters formed from seven bars, no font asset required.
        string[] masks={"1001110","0000001","1111110","1110000"};
        for(int digit=0;digit<4;digit++)
        {
            float x=-8+digit*3.35f;
            for(int b=0;b<7;b++)
            {
                if(masks[digit][b]=='0') continue;
                bool horiz=b==0 || b==3 || b==6;
                float px=x+(horiz?0:b<3?1.19f:-1.19f);
                float y=b==0?2.16f:b==3?-2.16f:b==6?0:b==1||b==5?1.08f:-1.08f;
                Box(slope,"Sector C-07",new(-px,10.4f+y,.034f),horiz?new(2.77f,.43f,.04f):new Vector3(.43f,2.12f,.04f),paint);
            }
        }
        foreach(float x in new[]{Left+1,Center,Right-1})
        {
            Box(works,"Bulkhead",new(x,4.1f,3.625f),new(.54f,.24f,.47f),steel);
            Box(works,"Lens",new(x,3.977f,3.776f),new(.4f,.034f,.134f),glow);
            var light=Group("Landing light",works).gameObject.AddComponent<Light>();
            light.transform.position=new(x,3.91f,3.8f);
            light.color=new Color(1,.55f,.22f);
            Beam(light,new Vector3(0,-1,.48f),86,2.7f,4.8f);
        }
    }

    void Gallery(Transform slope,float x,float y,float width)
    {
        // Keep the walk level despite the inclined cladding.
        var walk=Group("Maintenance gallery",slope);
        walk.localPosition=new(x,y,.06f);
        walk.localRotation=Quaternion.Euler(10,0,0);
        Box(walk,"Girder",new(0,0,1.09f),new(width,.24f,2.3f),panel);
        for(int i=0;i<=6;i++)
        {
            float u=width*(i/6f-.5f);
            Box(walk,"Baluster",new(u,.65f,2.16f),new(.067f,1.1f,.067f),paint);
            if(i%2!=0) continue;
            Box(walk,"Bracket",new(u,-.58f,1.17f),new(.26f,.24f,2.02f),panel)
                .localRotation=Quaternion.Euler(-33,0,0);
            Box(walk,"Signal",new(u,-.024f,2.26f),new(.35f,.078f,.044f),glow);
        }
        for(int i=0;i<2;i++)
            Box(walk,"Rail",new(0,.64f+i*.54f,2.16f),new(width,.066f,.065f),paint);
    }

    void Beach()
    {
        var density=CloudField();
        var sky=Finish("Sky","FFFFFF",0);
        foreach(var mat in new[]{sky,panel,facade,paint,stone})
        {
            mat.SetTexture("_CloudVolume",density);
            EditorUtility.SetDirty(mat);
        }
        Box(outside,"Dusk",Vector3.zero,Vector3.one*1200,sky);
        var sea=Finish("Surf","FFFFFF",1);
        // Concentrate the water mesh at the surf line and spread it towards the horizon.
        const int nx=244,nz=108;
        var points=new Vector3[(nx+1)*(nz+1)];
        var faces=new int[nx*nz*6];
        for(int z=0;z<=nz;z++)
        for(int x=0;x<=nx;x++)
        {
            float u=(float)x/nx*2-1,v=(float)z/nz;
            int k=z*(nx+1)+x;
            points[k]=new(u*(17+530*Mathf.Pow(u,8)),-1,6.6f+v*(13+540*Mathf.Pow(v,7)));
            if(z==nz || x==nx) continue;
            int j=(z*nx+x)*6;
            faces[j]=k; faces[j+1]=k+nx+1; faces[j+2]=k+1;
            faces[j+3]=k+1; faces[j+4]=k+nx+1; faces[j+5]=k+nx+2;
        }
        var waves=new Mesh {vertices=points,triangles=faces};
        waves.RecalculateNormals();
        waves.bounds=new Bounds(new(0,-1,283),new(1100,2,560));
        var water=Group("Sea",outside);
        water.gameObject.AddComponent<MeshFilter>().sharedMesh=Asset(waves,"Waves",".asset");
        water.gameObject.AddComponent<MeshRenderer>().sharedMaterial=sea;
        var rain=Group("Rain",outside);
        rain.position=new(1,9,10);
        var drops=rain.gameObject.AddComponent<ParticleSystem>();
        var main=drops.main;
        main.startLifetime=1.09f;
        main.startSpeed=0;
        main.startSize=.012f;
        main.maxParticles=1600;
        main.startColor=new Color(.73f,.84f,1,.42f);
        var emission=drops.emission;
        emission.rateOverTime=0;
        var shape=drops.shape;
        shape.shapeType=ParticleSystemShapeType.Box;
        shape.scale=new(24,.5f,12);
        var velocity=drops.velocityOverLifetime;
        velocity.enabled=true;
        velocity.x=1.3f; velocity.y=-10.4f; velocity.z=-.42f;
        var dropMat=new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
        dropMat.SetFloat("_Surface",1);
        dropMat.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);
        dropMat.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);
        dropMat.SetFloat("_ZWrite",0);
        dropMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        dropMat.renderQueue=3000;
        var rainRenderer=rain.GetComponent<ParticleSystemRenderer>();
        rainRenderer.renderMode=ParticleSystemRenderMode.Stretch;
        rainRenderer.velocityScale=.013f;
        rainRenderer.lengthScale=1.5f;
        rainRenderer.sharedMaterial=Asset(dropMat,"Drizzle",".mat");
        var shingle=Box(outside,"Shingle",new(0,-.96f,5.91f),new(810,.72f,5.6f),stone);
        shingle.localRotation=Quaternion.Euler(10.5f,0,0);
        var rng=new System.Random(710);
        float RandomValue()=>(float)rng.NextDouble();
        var vertices=new List<Vector3>();
        var triangles=new List<int>();
        var colors=new List<Color32>();
        for(int i=0;i<2900;i++)
        {
            float x=(RandomValue()*2-1)*(i<1900?17:135);
            float z=3.45f+RandomValue()*5.6f;
            float r=(.055f+.265f*RandomValue())*(i<1900?1:2.35f);
            if(i%18==0) r*=1.82f;
            float y=-.59f-(z-5.91f)*.185f;
            if(z<EndZ+.22f && Mathf.Abs(x-Center)<5.4f) y-=r*.85f;
            float h=r*(.41f+RandomValue()*.44f), depth=r*(.53f+RandomValue()*.41f);
            Color32 tint=Color.Lerp(new Color(.29f,.33f,.41f),Color.white,RandomValue());
            const int sides=7;
            for(int row=0;row<5;row++)
            {
                float latitude=row*Mathf.PI/4;
                for(int s=0;s<sides;s++)
                {
                    float a=2*Mathf.PI*s/sides+row*.18f;
                    float radius=Mathf.Sin(latitude)*(.89f+.2f*RandomValue());
                    int b=vertices.Count;
                    vertices.Add(new(x+r*radius*Mathf.Cos(a),y+h*Mathf.Cos(latitude),z+depth*radius*Mathf.Sin(a)));
                    colors.Add(tint);
                    if(row==4) continue;
                    int c=s==sides-1?b-s:b+1;
                    triangles.AddRange(new[]{b,c,b+sides,c,c+sides,b+sides});
                }
            }
        }
        var mesh=new Mesh {indexFormat=IndexFormat.UInt32};
        mesh.SetVertices(vertices); mesh.SetColors(colors); mesh.SetTriangles(triangles,0); mesh.RecalculateNormals();
        var stones=Group("Rounded beach stones",outside);
        stones.gameObject.AddComponent<MeshFilter>().sharedMesh=Asset(mesh,"Shingle",".asset");
        var renderer=stones.gameObject.AddComponent<MeshRenderer>();
        renderer.sharedMaterial=stone;
        renderer.shadowCastingMode=ShadowCastingMode.Off;
    }

    static void Beam(Light light, Vector3 direction, float angle, float intensity, float range)
    {
        light.type=LightType.Spot;
        light.transform.rotation=Quaternion.LookRotation(direction,Vector3.forward);
        light.spotAngle=angle;
        light.innerSpotAngle=angle*.48f;
        light.intensity=intensity;
        light.range=range;
    }

    void StationLight(Transform station, string field, string controlName, Vector3 onWall, float yaw,
        float y, float depth, float width)
    {
        var template=opening.Find("Opening controls/Main light switch housing");
        var housing=Object.Instantiate(template,onWall,Quaternion.Euler(0,yaw,0),template.parent);
        housing.name=controlName+" housing";
        var button=housing.Find("Main light switch");
        button.name=controlName;
        var circuit=opening.GetComponent<WorkshopOpening>();
        Set(circuit,field+".control",p=>p.objectReferenceValue=button.GetComponent<Collider>());
        Set(circuit,field+".indicator",p=>p.objectReferenceValue=housing.Find("On indicator").gameObject);
        foreach(float side in new[]{-1f,1f})
        {
            float x=side*(width*.5f-.06f);
            Box(station,"Lamp arm",new(x,y+.051f,(depth-.18f)*.5f),new(.042f,.048f,-depth-.18f),steel);
        }
        Box(station,"Lamp hood",new(0,y+.045f,depth),new(width+.06f,.065f,.16f),steel);
        var lens=Box(station,"Strip",new(0,y,depth),new(width,.028f,.098f),glow);
        var diffusers=Group("Lit surfaces",station);
        lens.SetParent(diffusers,true);
        var trace=station.Find("Dual trace scope/Trace");
        if(trace) trace.SetParent(diffusers,true);
        Set(circuit,field+".fixtureGlow",p=>p.objectReferenceValue=diffusers.gameObject);
        var lights=new Light[2];
        for(int i=0;i<2;i++)
        {
            var light=Group("Shelf downlight",station).gameObject.AddComponent<Light>();
            lights[i]=light;
            light.transform.localPosition=new((i-.5f)*width*.41f,y-.062f,depth);
            light.color=new Color(1,.74f,.46f);
            Beam(light,station.TransformDirection(new Vector3(0,-1,.47f)),122,2.24f,2.74f);
        }
        SetLights(circuit,field,lights);
    }

    static void SetLights(WorkshopOpening circuit,string field,params Light[] lights)
    {
        Set(circuit,field+".lights",p=>{
            p.arraySize=lights.Length;
            for(int i=0;i<lights.Length;i++) p.GetArrayElementAtIndex(i).objectReferenceValue=lights[i];
        });
    }

    void Lighting()
    {
        RenderSettings.fog=false;
        RenderSettings.ambientMode=AmbientMode.Flat;
        RenderSettings.ambientLight=new Color(.37f,.33f,.38f);

        var sun=RenderSettings.sun;
        sun.transform.rotation=Quaternion.LookRotation(new(.413f,-.083f,-.907f));
        sun.color=new Color(1,.69f,.43f);
        sun.intensity=1.48f;
        sun.shadows=LightShadows.Soft;
        var daylight=opening.Find("Diffuse daylight from glazing");
        daylight.position=new(.2f,2.6f,2.5f);
        daylight.GetComponent<Light>().color=new Color(1,.63f,.38f);
        Set(opening.GetComponent<WorkshopOpening>(),"daylightIntensity",p=>p.floatValue=4.8f);
        var circuit=opening.GetComponent<WorkshopOpening>();
        var main=opening.Find("Main ceiling light").GetComponent<Light>();
        var lights=new List<Light>();
        foreach(float x in new[]{Center-3.16f,Center+3.16f})
        foreach(float z in new[]{-3.7f,.1f})
        {
            var lamp=lights.Count==0?main:Group("Ceiling downlight",opening).gameObject.AddComponent<Light>();
            lamp.transform.position=new(x,3.635f,z);
            lamp.color=new Color(1,.86f,.69f);
            Beam(lamp,Vector3.down,128,7.35f,7);
            lights.Add(lamp);
        }
        var spareLight=Group("Parts shelf downlight",opening).gameObject.AddComponent<Light>();
        spareLight.transform.position=new(-4.76f,2.025f,-1.55f);
        spareLight.color=new Color(1,.82f,.62f);
        Beam(spareLight,Vector3.down,107,.68f,1.9f);
        lights.Add(spareLight);
        SetLights(circuit,"mainLight",lights.ToArray());
        var counter=opening.Find("Service counter lamp").GetComponent<Light>();
        Box(room,"Intake canopy",new(BayX,2.96f,Back+.345f),new(1.93f,.085f,.73f),steel);
        var lens=Box(room,"Intake light",new(BayX,2.9f,Back+.6f),new(1.82f,.04f,.1f),glow);
        Set(circuit,"windowLight.fixtureGlow",p=>p.objectReferenceValue=lens.gameObject);
        counter.transform.position=new(BayX,2.845f,Back+.6f);
        Beam(counter,new Vector3(0,-1,-.14f),109,3.1f,3.5f);
        var under=tower.Find("Storage/Under-shelf fixture").GetComponent<Light>();
        Beam(under,new Vector3(0,-1,-.28f),112,.84f,1.85f);
        sun.enabled=true;
        RenderSettings.reflectionIntensity=.09f;
        var camera=Object.FindAnyObjectByType<PlayerController>().GetComponentInChildren<Camera>();
        camera.farClipPlane=1250;
        PrefabUtility.RecordPrefabInstancePropertyModifications(camera);
    }
}
