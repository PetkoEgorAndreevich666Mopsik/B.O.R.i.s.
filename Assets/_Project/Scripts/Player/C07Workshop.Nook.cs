using UnityEngine;

namespace BORis
{
    internal sealed partial class C07Workshop
    {
        const string NookModel = "C07Workstations/Nook";
        GameObject firstThings, collection, pier;
        Transform paperBoat, paddle;
        Light keepsakeLight, readingLight;
        Renderer lanternGlass, readingBulb;
        Material coldLamp, warmLamp;
        int nookStage = -1, windingOrder = -1;
        float winding;

        void InstallNook()
        {
            // Retain the serialized controls in old saves, but remove all access
            // to the obsolete station, including its independent wall button.
            var control = session.Opening.transform.Find("Opening controls/Calibration switch housing");
            if (control) control.gameObject.SetActive(false);
            EntryClock();

            var model = Resources.Load<GameObject>(NookModel);
            if (!model) return;
            var root = Node("Уголок Бориса • 49",new(6.69f,0,-4.17f));
            root.rotation = Quaternion.Euler(0,90,0);
            var atlas = Paint("Личные вещи • 49",0xffffff,1f,1f);
            atlas.SetTexture("_BaseMap",Resources.Load<Texture2D>(NookModel+"Color"));
            atlas.SetTexture("_MetallicGlossMap",Resources.Load<Texture2D>(NookModel+"Mask"));
            atlas.SetTexture("_BumpMap",Resources.Load<Texture2D>(NookModel+"Normal"));
            atlas.SetFloat("_BumpScale",.72f);
            atlas.EnableKeyword("_METALLICSPECGLOSSMAP");
            atlas.EnableKeyword("_NORMALMAP");
            coldLamp = Paint("Матовое стекло • 49",0xae9576,.09f,.56f);
            warmLamp = Paint("Медовый свет • 49",0xffb557,.05f,.35f,3.2f);

            // One draw per assembly. Use only mesh data from the Blender file,
            // preserving the same Y-up coordinates as the left wall joinery.
            var parts = model.GetComponentsInChildren<MeshFilter>(true);
            GameObject Mount(string key, string title, Transform parent)
            {
                var part = System.Array.Find(parts, p=>p.name==key);
                var go = new GameObject(title,typeof(MeshFilter),typeof(MeshRenderer));
                go.transform.SetParent(parent,false);
                go.GetComponent<MeshFilter>().sharedMesh = part.sharedMesh;
                go.GetComponent<MeshRenderer>().sharedMaterial = atlas;
                return go;
            }
            Mount("Plate","В процессе работы",root);
            firstThings = Mount("First","01 • Первые вещи",root);
            collection = Mount("Collection","02 • Коллекция находок",root);
            pier = Mount("Pier","03 • Личный причал",root);
            paperBoat = Mount("PaperBoat","Бумажный кораблик",firstThings.transform).transform;
            paddle = Mount("PaddleWheel","Гребное колесо",pier.transform).transform;
            paddle.localPosition = new(.556f,.667f,-.425f);
            lanternGlass = Mount("LanternGlass","Стекло фонаря",firstThings.transform).GetComponent<Renderer>();
            readingBulb = Mount("SconceBulb","Лампа бра",pier.transform).GetComponent<Renderer>();
            var crate = firstThings.AddComponent<BoxCollider>();
            crate.center = new(.84f,.28f,-.335f);
            crate.size = new(.806f,.522f,.47f);
            var trunk = collection.AddComponent<BoxCollider>();
            trunk.center = new(-.02f,.231f,-.355f);
            trunk.size = new(.87f,.42f,.516f);
            var shelves = collection.AddComponent<BoxCollider>();
            shelves.center = new(0,1.078f,-.101f);
            shelves.size = new(1.4f,.79f,.216f);

            var wick = new GameObject("Фонарь • 56/09").transform;
            wick.SetParent(firstThings.transform,false);
            wick.localPosition = new(1.10f,.686f,-.354f);
            keepsakeLight = wick.gameObject.AddComponent<Light>();
            keepsakeLight.type = LightType.Point;
            keepsakeLight.color = new(1f,.53f,.21f);
            keepsakeLight.range = 1.21f;
            keepsakeLight.intensity = .37f;
            var pool = new GameObject("Бра • 56/09Б").transform;
            pool.SetParent(pier.transform,false);
            pool.localPosition = new(.89f,1.333f,-.35f);
            pool.localRotation = Quaternion.LookRotation(new Vector3(-.19f,-1,.05f),Vector3.forward);
            readingLight = pool.gameObject.AddComponent<Light>();
            readingLight.type = LightType.Spot;
            readingLight.color = new(1f,.69f,.39f);
            readingLight.range = 1.74f;
            readingLight.spotAngle = 91f;
            readingLight.innerSpotAngle = 52f;
            readingLight.intensity = 1.3f;
            UpdateNook();
        }

        void EntryClock()
        {
            // CoastalWeather locates both canvases by their original room paths.
            const float k = .54f;
            var casing = room.Find("Shift panel");
            casing.SetPositionAndRotation(new(-2.72f,3.18f,-6.54f),Quaternion.identity);
            casing.localScale = Vector3.one*k;
            void Face(string name, float offset)
            {
                var label = room.Find(name);
                label.SetPositionAndRotation(casing.TransformPoint(0,offset,.139f),Quaternion.Euler(0,180,0));
                label.localScale *= k;
            }
            Face("Stencil shift",-.211f);
            Face("Shift clock",.088f);
        }

        void UpdateNook()
        {
            if (!firstThings || !session) return;
            // Trial thresholds use committed deliveries. No new save fields,
            // second Boris or changes to his counter and balcony routes.
            int delivered = session.CompletedOrders;
            int stage = !session.IsProgressReady || session.IsIntroductionPending ? 0 :
                        delivered == 0 ? 1 : delivered < 3 ? 2 : 3;
            if (stage != nookStage)
            {
                nookStage = stage;
                firstThings.SetActive(stage>=1);
                collection.SetActive(stage>=2);
                pier.SetActive(stage>=3);
                paperBoat.localPosition = stage==3 ? new(.072f,1.049f,-.104f) : new(.747f,.542f,-.339f);
                keepsakeLight.enabled = stage is 1 or 2;
                lanternGlass.sharedMaterial = keepsakeLight.enabled ? warmLamp : coldLamp;
                readingLight.enabled = false;
                readingBulb.sharedMaterial = coldLamp;
            }
            if (stage != 3)
            {
                if (stage>0) windingOrder = delivered;
                return;
            }
            bool powered = session.Opening.LightingPowered;
            if (readingLight.enabled != powered)
            {
                readingLight.enabled = powered;
                readingBulb.sharedMaterial = powered ? warmLamp : coldLamp;
            }
            // A spring released on delivery coasts to rest. Loading an old
            // save restores a stationary toy instead of replaying the event.
            if (windingOrder != delivered)
            {
                if (windingOrder >= 0) winding = 1;
                windingOrder = delivered;
            }
            if (winding <= 0) return;
            winding = Mathf.Max(0,winding-Time.deltaTime/3.8f);
            paddle.localRotation = Quaternion.AngleAxis(720*winding*winding,Vector3.forward);
        }
    }
}
