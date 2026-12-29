using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace BORis
{
    internal sealed partial class C07Workshop
    {
        Transform fineEquipment, entranceSeat, slidingBoard, boardWheelLeft, boardWheelRight, reserve;
        Collider boardHandle, taskControl;
        Light taskPool;
        Renderer taskBulb;
        Material opal;
        bool dressingPreview, boardClosed, boardMoving, taskOn;
        float boardPosition;

        // Choose one construction before generating any of the bench trim.
        // A missing or partially imported model uses the procedural fallback.
        MeshFilter[] joineryParts;
        static MeshFilter[] LoadJoinery()
        {
            var model = Resources.Load<GameObject>("C07Workstations/Joinery");
            if (!model) return null;
            var meshes = model.GetComponentsInChildren<MeshFilter>(true);
            foreach (var part in meshes)
                if (part.sharedMesh && part.name == "Island_dark") return meshes;
            return null;
        }

        // Keep every interactive prefab at its original datum. Joinery.fbx contains
        // one named mesh per finish per assembly, with metric UVs and bevels.
        void Workstations()
        {
            if (joineryParts == null || !room) return;
            var bench = session.BenchTarget.parent;
            if (!bench) return;
            var island = Node("Верстак 03 • круглый дуб",bench.position);
            island.rotation = bench.rotation;
            var station = Node("Точная механика • стол 15А",new(-5.06f,0,1.07f));
            station.rotation = Quaternion.Euler(0,-90,0);
            fineEquipment = Node("Приборы • 15А",station.position);
            fineEquipment.rotation = station.rotation;
            // The rails sit in front of the 240 mm deep west wall framing.
            // Continue their fixing lugs to the masonry behind the worktop.
            foreach (float y in new[] { 1.278f, 1.91f })
                for (int i=0; i<5; i++)
                    Box(graphite,new(-.694f+.485f*i,y,.12f),new(.08f,.14f,.24f));
            Flush(station);
            foreach (float x in new[] { -.69f,.351f })
                Box(graphite,new(x,1.749f,.12f),new(.047f,.064f,.24f));
            // The duct is fixed to the face of the last upright.
            Box(iron,new(1.483f,2.13f,.028f),new(.098f,1.31f,.056f));
            // Damp the narrow seams under the cast base, duct and gear tray.
            // The pads switch with the equipment, leaving the original bare oak.
            var contact = owned.Find(o=>o is Material m && m.name=="Contact • workshop") as Material;
            if (contact)
            {
                ContactPad(contact,new(.214f,.9183f,-.70f),.25f,.254f);
                ContactPad(contact,new(1.486f,.9183f,-.36f),.486f,.396f);
                ContactPad(contact,new(.764f,.9303f,-.59f),.351f,.26f);
                ContactPad(contact,new(.514f,.9303f,-.59f),.297f,.239f);
                ContactPad(contact,new(-1.249f,.1344f,-.565f),.74f,.525f);
            }
            Flush(fineEquipment);
            var hooks = Node("Крючки • вход",new(-4.23f,0,-6.575f));
            hooks.rotation = Quaternion.Euler(0,180,0);
            entranceSeat = Node("Лавка • вход",hooks.position);
            entranceSeat.rotation = hooks.rotation;
            slidingBoard = Node("Доска • рама на роликах",fineEquipment.position);
            slidingBoard.SetParent(fineEquipment,false);
            slidingBoard.localPosition = Vector3.zero;
            Transform Wheel(float x)
            {
                var pivot = new GameObject("Ролик").transform;
                pivot.SetParent(slidingBoard,false);
                pivot.localPosition = new(x,2.0455f,-.179f);
                return pivot;
            }
            boardWheelLeft = Wheel(-.209f);
            boardWheelRight = Wheel(.351f);
            var stores = room.Find("Stock");
            foreach (var strip in stores.GetComponentsInChildren<Light>(true))
            {
                if (strip.name != "Shelf downlight") continue;
                // Soften the highlights on the metallic case directly below the strip.
                strip.color = new Color(1,.83f,.65f);
                strip.intensity = .93f;
                strip.range = 3.08f;
            }
            reserve = new GameObject("Пополнение склада • C-07").transform;
            reserve.SetParent(stores,false);
            var finish = JoineryFinishes();
            foreach(var part in joineryParts)
            {
                string id = part.name;
                int mark = id.IndexOf('_');
                if (mark < 1 || !finish.TryGetValue(id.Substring(mark+1),out var paint)) continue;
                Transform parent = id.Substring(0,mark) switch
                {
                    "Island" => island, "Station" => station,
                    "Stock" => stores, "Reserve" => reserve,
                    "Fitout" => fineEquipment, "Board" => slidingBoard,
                    "WheelLeft" => boardWheelLeft, "WheelRight" => boardWheelRight,
                    "Hooks" => hooks, "Settle" => entranceSeat, _ => null
                };
                if (!parent) continue;
                var batch = new GameObject(id,typeof(MeshFilter),typeof(MeshRenderer));
                batch.transform.SetParent(parent,false);
                if (parent == boardWheelLeft || parent == boardWheelRight)
                    batch.transform.localPosition = -parent.localPosition;
                batch.GetComponent<MeshFilter>().sharedMesh = part.sharedMesh;
                var renderer = batch.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = paint;
                if (id == "Fitout_glass")
                {
                    var optical = Resources.Load<Shader>("C07Workstations/OpticalGlass");
                    if (optical && optical.isSupported)
                    {
                        var lens = new Material(optical) {name="Лупа 3А • просветление"};
                        lens.SetVector("_LensOrigin",part.sharedMesh.bounds.center);
                        owned.Add(lens);
                        renderer.sharedMaterial = lens;
                    }
                }
                if (id == "Fitout_opal") taskBulb = renderer;
            }

            joineryParts = null;
            FitRoundBench(bench);
            // The three scene cabinets are centred on the narrow shelf and
            // the two halves of the oak top. Keep them as the fallback model.
            foreach(Transform unit in room)
            {
                if (unit.name!="Parts locker") continue;
                foreach(var shell in unit.GetComponentsInChildren<MeshRenderer>(true))
                    shell.enabled = false;
                var body = unit.Find("Cabinet").GetComponent<BoxCollider>();
                bool shelving = station.InverseTransformPoint(unit.position).x < -.8f;
                Vector3 size = shelving ? new(.69f,2.196f,.873f) : new(.767f,.9175f,1.254f);
                Vector3 scale = body.transform.lossyScale;
                body.size = new(size.x/scale.x,size.y/scale.y,size.z/scale.z);
                body.center = body.transform.InverseTransformPoint(unit.position + Vector3.up*(size.y*.5f));
            }
            var stool = station.gameObject.AddComponent<CapsuleCollider>();
            stool.center = new(.787f,.295f,-1.075f);
            stool.radius = .192f;
            stool.height = .586f;
            var seat = entranceSeat.gameObject.AddComponent<BoxCollider>();
            seat.center = new(0,.232f,-.358f);
            seat.size = new(.909f,.465f,.341f);
            FitTaskLight();
            SetJoineryState(false);
            StartCoroutine(AfterFirstRepairs());
        }

        Dictionary<string,Material> JoineryFinishes()
        {
            var oak = Resources.Load<Material>("C07Surfaces/Oak");
            var coating = Resources.Load<Texture2D>("C07Console/Enamel");
            Material Timber(string name,Color32 tint)
            {
                var mat = new Material(oak){name=name,color=tint};
                mat.SetFloat("_Smoothness",.81f);
                owned.Add(mat);
                return mat;
            }
            var pressed = Paint("Графитовый каучук",0x26292e,.015f,.13f);
            var nickel = Paint("Сатинированная сталь",0xd4d1c9,.57f,.58f);
            var green = Paint("Эмаль настольной лампы",0x39574a,.24f,.49f);
            opal = Paint("Опал • настольная лампа",0xffe3b6,.04f,.53f,1.45f);
            pressed.SetTexture("_BaseMap",coating);
            nickel.SetTexture("_BaseMap",coating);
            green.SetTexture("_BaseMap",coating);
            Material Patina(string name, int tint, float metallic, float smoothness)
            {
                var surface = Paint(name,tint,metallic,smoothness);
                surface.SetTexture("_BaseMap",coating);
                return surface;
            }
            return new Dictionary<string,Material>
            {
                ["oak"] = Timber("Дуб • стол 15А",new(166,197,215,255)),
                ["dark"] = Timber("Тёмный дуб • верстак 03",new(69,89,108,255)),
                ["rim"] = Timber("Следы на торце",new(216,227,210,255)),
                ["opal"] = opal,
                ["iron"] = iron, ["cast"] = graphite, ["black"] = shadow,
                ["nickel"] = nickel, ["rubber"] = pressed, ["oxide"] = oxide,
                ["bone"] = Paint("Фарфоровая эмаль",0xe6d8c0,.02f,.43f),
                ["green"] = green, ["ink"] = Paint("Синий маркер",0x315772,0,.36f),
                ["alloy"] = Patina("Шлифованный сплав",0xb3ab9c,.47f,.45f),
                ["brass"] = Patina("Бронза • венцы",0xcb9853,.63f,.52f),
                ["pad"] = Patina("Коврик • вулканизированная резина",0x344c43,.03f,.23f),
                ["slate"] = Patina("Синяя эмаль • склад",0x466370,.22f,.4f),
                ["linen"] = Patina("Бумага • опись",0xdecfaf,0,.25f),
                ["paper"] = paper,
                ["felt"] = Patina("Фетр",0x625653,.01f,.15f),
                ["glass"] = glass
            };
        }

        void FitRoundBench(Transform bench)
        {
            // The original surface and all interaction anchors stay in place.
            // The rectangular trim and both placeholder pedestals are hidden.
            var model = bench.Find("WorkbenchModel/BlenderMesh");
            model.GetComponent<Renderer>().enabled = false;
            bench.Find("ServiceMat").GetComponent<Renderer>().enabled = false;
            foreach(Transform item in bench)
            {
                if (!item.name.StartsWith("BenchRim")) continue;
                item.GetComponent<Renderer>().enabled = false;
                item.GetComponent<Collider>().enabled = false;
            }

            // The drawer's controller owns its local slide. Orient the complete
            // guide radially so the grip and both wells clear the new overhang.
            var trim = bench.Find("Joinery");
            trim.localRotation = Quaternion.Euler(0,-25.5f,0);
            trim.localPosition = trim.localRotation * new Vector3(-1.03f,0,-.792f);
            var spring = new Vector3(1.03f,.798f,-.893f);
            foreach(int side in new[]{-1,1})
            {
                var point = spring+new Vector3(.394f*side,0,.29f);
                Box(graphite,point,new(.039f,.245f,.565f));
                Box(steel,point-Vector3.up*.064f,new(.035f,.024f,.571f));
            }
            Box(graphite,spring+new Vector3(0,.117f,.297f),new(.824f,.061f,.575f));
            Box(iron,spring+new Vector3(0,-.117f,.297f),new(.824f,.023f,.575f));
            var slides = Node("Крепление А-02",trim.position);
            slides.rotation = trim.rotation;
            Flush(slides);

            // RobotTransport and RepairPart cache these original colliders.
            // Inscribe their boxes inside the new perimeter without changing
            // the transform used for carried objects or the working height.
            var top = bench.Find("TableTop").GetComponent<BoxCollider>();
            var mat = bench.Find("ServiceMat").GetComponent<BoxCollider>();
            top.size = new(2.46f / top.transform.localScale.x,1,2.46f / top.transform.localScale.z);
            mat.size = new(1.28f / mat.transform.localScale.x,1,1.28f / mat.transform.localScale.z);
            // Collision uses a low-sided, bevel-free hull. Feeding the art mesh
            // directly exceeds the convex cooking limit and leaves gaps.
            var apron = new GameObject("TableTop").AddComponent<MeshCollider>();
            apron.transform.SetParent(bench,false);
            apron.convex = true;
            const int sides = 48;
            var vertices = new Vector3[sides*2];
            var indices = new List<int>(12*sides);
            for (int i=0; i<sides; i++)
            {
                var ray = Quaternion.Euler(0,360f*i/sides,0) * Vector3.forward;
                vertices[i] = ray * 1.755f + Vector3.up * .961f;
                vertices[i+sides] = ray * 1.755f + Vector3.up * 1.101f;
                int n = (i+1)%sides;
                indices.Add(i); indices.Add(n); indices.Add(i+sides);
                indices.Add(n); indices.Add(n+sides); indices.Add(i+sides);
                if (i == 0 || n == 0) continue;
                indices.Add(0); indices.Add(n); indices.Add(i);
                indices.Add(sides); indices.Add(i+sides); indices.Add(n+sides);
            }
            var hull = new Mesh { name="Круглая столешница • 48 граней", vertices=vertices };
            hull.SetTriangles(indices,0);
            owned.Add(hull);
            apron.sharedMesh = hull;
        }

        IEnumerator AfterFirstRepairs()
        {
            while (session && !session.IsProgressReady) yield return null;
            if (session) MountGangway();
            if (!session || dressingPreview) yield break;
            while (session && session.CompletedOrders == 0 && !dressingPreview) yield return null;
            if (session && !dressingPreview) SetJoineryState(true);
        }

        void SetJoineryState(bool equipped)
        {
            fineEquipment.gameObject.SetActive(equipped);
            reserve.gameObject.SetActive(equipped);
            entranceSeat.gameObject.SetActive(equipped);
            taskOn = equipped;
            SetTaskLight();
        }

        void MountGangway()
        {
            // BorisRamp owns both the kinematic anchors and the collision deck.
            // Dress its three leaves and capture the axle on two stationary ears.
            var gangway = session.GetComponentInChildren<BorisRamp>(true);
            if (!gangway) return;
            var mount = Node("Трап • опорные щёки",gangway.Upper);
            mount.SetParent(gangway.transform,true);
            var wear = Paint("Борт трапа • никель",0xb5b0a2,.5f,.46f);
            foreach(Transform leaf in gangway.transform)
            {
                if (leaf.name == "Hinge") leaf.GetComponent<Renderer>().sharedMaterial = wear;
                if (leaf.name == "Rubber stop") leaf.GetComponent<Renderer>().sharedMaterial = shadow;
                if (leaf.name != "Sliding deck") continue;
                foreach(Transform panel in leaf)
                    panel.GetComponent<Renderer>().sharedMaterial = panel.name switch
                    {
                        "Tread" => iron, "Edge" => yellow, _ => graphite
                    };
            }
            foreach (int side in new[]{-1,1})
            {
                float z = .403f*side;
                Vector3 pivot = new(0,-.048f,z);
                Vector3 axis = Vector3.forward*side;
                Box(graphite,new(-.104f,-.136f,z),new(.22f,.172f,.059f));
                Box(iron,new(-.131f,-.218f,z),new(.249f,.052f,.102f));
                Box(steel,new(-.168f,-.052f,z),new(.188f,.016f,.086f));
                Tube(iron,pivot-axis*.033f,pivot+axis*.033f,.061f,24);
                Tube(shadow,pivot+axis*.033f,pivot+axis*.039f,.045f,24);
                Tube(wear,pivot-axis*.044f,pivot+axis*.043f,.032f,20);
                Tube(steel,pivot+axis*.043f,pivot+axis*.055f,.024f,6);
                for(int i=0;i<2;i++)
                {
                    var p = new Vector3(-.12f-.087f*i,-.044f,z);
                    Tube(shadow,p,p+Vector3.up*.005f,.021f,16);
                    Tube(wear,p+Vector3.up*.005f,p+Vector3.up*.016f,.014f,6);
                }
                // Two diagonal webs transmit the load into the apron.
                Tube(iron,new(-.302f,-.232f,z),new(-.073f,-.325f,z),.017f,10);
                Tube(iron,new(-.073f,-.325f,z),new(-.073f,-.221f,z),.017f,10);
                Box(graphite,new(-.313f,-.232f,z),new(.102f,.033f,.076f));
            }
            Flush(mount);
        }

        void FitTaskLight()
        {
            var handle = slidingBoard.gameObject.AddComponent<BoxCollider>();
            handle.center = new(-.298f,1.57f,-.373f);
            handle.size = new(.102f,.259f,.087f);
            boardHandle = handle;
            var head = new GameObject("Плафон 2А").transform;
            head.SetParent(fineEquipment,false);
            head.localRotation = Quaternion.LookRotation(new(-.45f,-1,-.15f));
            head.localPosition = new(1.006f,1.516f,-.644f);
            var shadeHit = head.gameObject.AddComponent<BoxCollider>();
            shadeHit.center = new(0,0,.064f);
            shadeHit.size = new(.216f,.214f,.187f);
            taskControl = shadeHit;
            var socket = new GameObject("Свет 2А").transform;
            socket.SetParent(head,false);
            socket.localPosition = Vector3.forward*.15f;
            taskPool = socket.gameObject.AddComponent<Light>();
            taskPool.type = LightType.Spot;
            taskPool.color = new(1f,.8f,.54f);
            taskPool.innerSpotAngle = 58;
            taskPool.spotAngle = 104;
            taskPool.range = 1.36f;
            taskPool.intensity = .63f;
            taskPool.shadows = LightShadows.None;
            StartCoroutine(WatchTaskFeed());
        }

        bool HasTaskFeed => session && (!session.Arrival || session.Arrival.Circuit(2));

        IEnumerator WatchTaskFeed()
        {
            while (session && taskPool)
            {
                if (taskOn && taskPool.enabled != HasTaskFeed) SetTaskLight();
                yield return null;
            }
        }

        void SetTaskLight()
        {
            taskPool.enabled = taskOn && HasTaskFeed;
            if (taskBulb) taskBulb.sharedMaterial = taskPool.enabled ? opal : paper;
        }

        internal bool ReadWorkstation(Collider target, bool pressed, out string prompt)
        {
            prompt = "";
            if (!target || !fineEquipment || !fineEquipment.gameObject.activeInHierarchy) return false;
            if (target == taskControl)
            {
                if (pressed)
                {
                    taskOn = !taskOn;
                    SetTaskLight();
                    WorkshopAudio.Play(WorkshopSound.LeverPress,.24f,taskControl.transform.position);
                }
                prompt = taskOn ? "Выключить лампу" : "Включить лампу";
                if (!HasTaskFeed) prompt += " · Розетки обесточены";
                return true;
            }
            if (target != boardHandle) return false;
            if (pressed)
            {
                boardClosed = !boardClosed;
                WorkshopAudio.Play(WorkshopSound.HingeMotion,.25f,slidingBoard.position);
                if (!boardMoving) StartCoroutine(SlideBoard());
            }
            prompt = boardClosed ? "Сдвинуть доску вправо" : "Сдвинуть доску влево";
            return true;
        }

        IEnumerator SlideBoard()
        {
            boardMoving = true;
            while (slidingBoard && boardPosition != (boardClosed ? 1f : 0f))
            {
                boardPosition = Mathf.MoveTowards(boardPosition, boardClosed ? 1f : 0f, Time.deltaTime / .52f);
                slidingBoard.localPosition = Vector3.left * (.376f * Mathf.SmoothStep(0,1,boardPosition));
                boardWheelLeft.localRotation = boardWheelRight.localRotation =
                    Quaternion.Euler(0,0,-slidingBoard.localPosition.x / .061f * Mathf.Rad2Deg);
                yield return null;
            }
            boardMoving = false;
            if (slidingBoard) WorkshopAudio.Play(WorkshopSound.FrameCatch,.19f,slidingBoard.position);
        }

        // Visual review override, independent of the active save slot.
        internal void SetWorkstationDressing(bool equipped)
        {
            dressingPreview = true;
            SetJoineryState(equipped);
        }
    }
}
