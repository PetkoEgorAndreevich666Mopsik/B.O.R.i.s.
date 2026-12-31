using UnityEngine;

namespace BORis
{
    internal sealed partial class C07Workshop
    {
        // 57/02. All meshes share their assembly's pivot in Enamel57.fbx.
        // Only the shade is hidden during close inspection. The handle keeps
        // its world position and remains usable from every repair camera.
        BenchLampMount EnamelPendant(Material cold, out Transform grip)
        {
            var bench = session.BenchTarget.parent;
            var centre = bench.position;
            centre.y = 2.855f;
            var fixture = room.Find("Suspended bench luminaire/TaskPendant");
            fixture.position = centre;
            foreach (var r in fixture.GetComponentsInChildren<Renderer>()) r.enabled = false;
            shade = Node("Эмалированный подвес",centre);
            // Swing the rigid arm towards the parts tray, keeping the pull
            // clear of the drive stand even at full travel in overhead views.
            var drop = bench.TransformPoint(Quaternion.Euler(0,10,0) * new Vector3(-1.08f,1.68f,-.68f));
            var support = Node("Task light pull",new(centre.x,3.70f,centre.z));
            support.SetParent(GameObject.Find("Roof").transform.parent,true);
            support.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(drop-centre,Vector3.up));
            var pivot = Node("Cord pivot",new(drop.x,3.19f,drop.z));
            pivot.SetParent(support,true);
            pivot.localRotation = Quaternion.identity;
            grip = Node("Ручка • груша",drop);
            grip.SetParent(pivot,true);
            grip.localRotation = Quaternion.identity;

            var model = Resources.Load<GameObject>("C07Workstations/Enamel57");
            var bronze = Paint("Литая бронза • 57",0x915f34,.53f,.39f);
            var brass = Paint("Латунь • 57",0xc79653,.57f,.49f);
            var patina = Paint("Завальцовка • 57",0x64422a,.48f,.35f);
            var flax = Paint("Вощёный лён",0xe1bc83,.02f,.23f);
            var wood = Paint("Груша под маслом",0xffffff,.01f,.41f);
            wood.SetTexture("_BaseMap",Resources.Load<Texture2D>("C07Workstations/Pear57"));
            var yellowGlaze = Paint("Жёлтая эмаль • 57",0xffffff,.16f,.53f);
            yellowGlaze.SetTexture("_BaseMap",Resources.Load<Texture2D>("C07Workstations/Glaze57"));
            yellowGlaze.SetTexture("_MetallicGlossMap",Resources.Load<Texture2D>("C07Workstations/Glaze57Metal"));
            yellowGlaze.SetFloat("_Smoothness",.91f);
            yellowGlaze.EnableKeyword("_METALLICSPECGLOSSMAP");
            var metal = Resources.Load<Texture2D>("C07Console/Enamel");
            bronze.SetTexture("_BaseMap",metal);
            brass.SetTexture("_BaseMap",metal);
            var parts = model.GetComponentsInChildren<MeshFilter>();
            Mesh MeshOf(string id) => System.Array.Find(parts,p => p.name == id).sharedMesh;
            Transform Attach(Transform parent, string id, string title, Material material)
            {
                var part = new GameObject(title,typeof(MeshFilter),typeof(MeshRenderer));
                part.transform.SetParent(parent,false);
                part.GetComponent<MeshFilter>().sharedMesh = MeshOf(id);
                part.GetComponent<Renderer>().sharedMaterial = material;
                return part.transform;
            }
            Attach(support,"socket","Ceiling cord socket",bronze);
            Attach(support,"hub","Штанга и ось",patina);
            Attach(support,"guide","Cord guide",brass);
            var braid = Attach(pivot,"braid","Lamp cord",flax);
            Attach(grip,"ferrule","Cable gland",brass);
            Attach(grip,"handle","Точёная рукоять",wood);
            Attach(grip,"band","Врезное кольцо",patina);
            Attach(shade,"shell","Купол • 57/02",yellowGlaze);
            Attach(shade,"neck","Горловина",bronze);
            Attach(shade,"trim","Кант",patina);
            Attach(shade,"diffuser","Матовое стекло",cold);

            lamp = room.Find("Task lights/Work light").GetComponent<Renderer>();
            lamp.transform.localScale = Vector3.one;
            lamp.transform.SetPositionAndRotation(centre + Vector3.down*.001f,Quaternion.identity);
            lamp.GetComponent<MeshFilter>().sharedMesh = MeshOf("diffuser");
            lamp.sharedMaterial = Paint("Рабочий опал",0xffebcc,.01f,.24f,1.83f);
            var task = session.Opening.BenchLamp;
            task.transform.SetPositionAndRotation(centre + Vector3.down*.062f,Quaternion.Euler(90,0,0));
            task.type = LightType.Spot;
            task.color = new Color(1,.903f,.778f);
            task.range = 3.8f;
            return new BenchLampMount(pivot,braid,grip);
        }
    }
}
