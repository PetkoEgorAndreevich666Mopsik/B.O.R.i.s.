using UnityEngine;
using UnityEngine.Rendering;
using Finish = BORis.MiraMesh.Finish;

namespace BORis
{
    // Only the destination is durable. The belt and unpacking animations can be interrupted.
    sealed class EquipmentParcel
    {
        readonly GameObject marker;
        readonly Transform[] flaps = new Transform[2];
        GameObject driveModel, gearModel, tweezerModel;
        bool containsGear, containsTweezers;
        const float ToolBoxScale = .72f;
        readonly Transform stampBase, stampArm;
        readonly TextMesh print;
        readonly Material cardboard, tape, label, ink, highlight;
        readonly Transform carton;
        Transform capsule, cap, tray;
        C07Workshop mail;
        TextMesh destinationTag;
        Material red, brass, nickel, seal, felt;
        Mesh shell, capMesh, trayMesh;
        Vector3 velocity;

        public Transform Root { get; }
        public BoxCollider Hitbox { get; }
        public bool Unpacking { get; private set; }

        public EquipmentParcel(Transform window, Transform destination)
        {
            Root = new GameObject("SolderingStationParcel").transform;
            Root.SetParent(window, false);
            Hitbox = Root.gameObject.AddComponent<BoxCollider>();
            Hitbox.size = new Vector3(.46f, .30f, .35f);
            Hitbox.center = Vector3.up * .15f;

            cardboard = MakeMaterial("Parcel · kraft", new Color(.59f, .37f, .20f));
            tape = MakeMaterial("Parcel · ochre tape", new Color(.86f, .58f, .27f));
            label = MakeMaterial("Parcel · paper label", new Color(.85f, .86f, .76f));
            ink = MakeMaterial("Parcel · ink", new Color(.11f, .18f, .20f));
            highlight = MakeMaterial("Installation · amber", new Color(1f, .56f, .19f), true);
            carton = new GameObject("Carton assembly").transform;
            carton.SetParent(Root, false);
            Panel(carton, "Carton", Vector3.up * .012f, new(.46f, .024f, .35f), cardboard);
            Panel(carton, "Insert", Vector3.up * .086f, new(.435f, .14f, .33f), ink);
            for (int i = 0; i < flaps.Length; i++)
            {
                int side = i == 0 ? -1 : 1;
                Panel(carton, "End", new(0, .148f, side * .169f), new(.46f, .296f, .012f), cardboard);
                Panel(carton, "Side", new(side * .224f, .148f, 0), new(.012f, .296f, .33f), cardboard);
                var hinge = flaps[i] = new GameObject("Fold").transform;
                hinge.SetParent(carton, false);
                hinge.localPosition = new(side * .23f, .296f, 0);
                Panel(hinge, "Lid", new(-side * .115f, 0, 0), new(.229f, .008f, .35f), cardboard);
                Panel(hinge, "Paper tape", new(-side * .208f, .006f, 0), new(.042f, .004f, .35f), tape);
            }
            Panel(carton, "Front tape", new Vector3(0, .25f, -.177f), new Vector3(.085f, .1f, .004f), tape);
            Panel(carton, "Back tape", new Vector3(0, .25f, .177f), new Vector3(.085f, .1f, .004f), tape);
            Panel(carton, "Shipping label", new Vector3(0, .138f, -.18f), new Vector3(.36f, .15f, .004f), label);
            stampBase = Panel(carton, "Stamp · contact", new Vector3(-.133f, .105f, -.184f), new Vector3(.051f, .013f, .004f), ink);
            stampArm = Panel(carton, "Stamp · iron", new Vector3(-.119f, .142f, -.184f), new Vector3(.016f, .064f, .004f), ink);
            print = new GameObject("Shipping label print").AddComponent<TextMesh>();
            print.transform.SetParent(carton, false);
            print.transform.localPosition = new Vector3(.034f, .14f, -.184f);
            print.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            print.GetComponent<MeshRenderer>().sharedMaterial = print.font.material;
            print.anchor = TextAnchor.MiddleCenter;
            print.alignment = TextAlignment.Center;
            print.fontSize = 45;
            print.characterSize = .005f;
            print.color = new Color(.10f, .17f, .20f);

            marker = new GameObject("SolderingStationInstallationOutline");
            marker.transform.SetPositionAndRotation(destination.position + Vector3.up * .035f, destination.rotation);
            marker.transform.SetParent(window, true);
            foreach (float side in new[] { -1f, 1f })
            {
                Panel(marker.transform, "Edge", new Vector3(side * .33f, 0, 0), new Vector3(.016f, .008f, .48f), highlight);
                Panel(marker.transform, "Edge", new Vector3(0, 0, side * .24f), new Vector3(.66f, .008f, .016f), highlight);
            }
            Hide();
        }

        public void Label(bool drive, bool gear, bool tweezers)
        {
            containsGear = gear;
            containsTweezers = tweezers;
            bool pneumatic = Root.gameObject.scene.name == "CoastalWorkshop" && (gear || tweezers);
            Root.localScale = Vector3.one * (tweezers && !pneumatic ? ToolBoxScale : 1);
            carton.gameObject.SetActive(!pneumatic);
            Hitbox.size = pneumatic ? new(.24f,.468f,.24f) : new(.46f,.30f,.35f);
            Hitbox.center = Vector3.up * (pneumatic ? .234f : .15f);
            if (pneumatic && !capsule) BuildCapsule();
            if (capsule)
            {
                capsule.gameObject.SetActive(pneumatic);
                cap.gameObject.SetActive(pneumatic);
                tray.gameObject.SetActive(pneumatic);
            }
            if (pneumatic)
            {
                PoseCapsule(0,0);
                destinationTag.text = gear ? "ПР-2\nА-02" : "ПИНЦЕТ";
            }
            // The same carton can later carry a gear or the station. Reset both strokes of the stamp.
            stampBase.localPosition = tweezers ? new(-.133f, .137f, -.184f) : new(-.133f, .105f, -.184f);
            stampBase.localScale = tweezers ? new(.009f, .096f, .004f) : new(.051f, .013f, .004f);
            stampBase.localRotation = Quaternion.Euler(0, 0, tweezers ? -29 : 0);
            stampArm.localScale = tweezers ? new(.009f, .096f, .004f) : new(.016f, .064f, .004f);
            stampArm.localRotation = Quaternion.Euler(0, 0, tweezers ? -11 : -38);
            foreach (var flap in flaps) flap.localRotation = Quaternion.identity;
            if (driveModel) driveModel.SetActive(false);
            if (gearModel) gearModel.SetActive(false);
            if (tweezerModel) tweezerModel.SetActive(false);
            print.fontStyle = FontStyle.Bold;
            print.color = new(.016f, .036f, .042f);
            print.characterSize = gear || tweezers ? .0072f : drive ? .0084f : .005f;
            label.EnableKeyword("_EMISSION");
            label.SetColor("_EmissionColor", new Color(.34f, .33f, .26f));
            Root.name = tweezers ? "TweezersParcel" : gear ? "SpareGearParcel" : drive ? "SpareDriveParcel" : "SolderingStationParcel";
            print.text = tweezers ? "ПИНЦЕТ\nИНСТРУМЕНТ" : gear ? "ШЕСТЕРНЯ\nПР-2   /   А-02"
                : drive ? "ПР-2   /   А-02\n▮▮ ▮ ▮▮▮"
                : "Б.О.Р.И.С.  /  СНАБЖЕНИЕ\nПАЯЛЬНАЯ СТАНЦИЯ\n01   ▮▮ ▮ ▮▮▮";
            tape.color = tweezers ? new Color(.21f, .49f, .68f) : gear ? new Color(.68f, .26f, .18f)
                : drive ? new Color(.12f, .55f, .52f) : new Color(.86f, .58f, .27f);
        }

        // A turned carrier with a bayonet end cap and an axial drawer.
        // Geometry is in millimetres around local Y, the delivery axis.
        void BuildCapsule()
        {
            Transform Pivot(string title)
            {
                var part = new GameObject(title).transform;
                part.SetParent(Root, false);
                return part;
            }
            Material FinishMetal(string name, Color32 color, float metal, float gloss)
            {
                var paint = MakeMaterial(name, color);
                paint.SetFloat("_Metallic", metal);
                paint.SetFloat("_Smoothness", gloss);
                return paint;
            }
            capsule = Pivot("Pneumatic carrier");
            cap = Pivot("Bayonet");
            tray = Pivot("Sliding insert");
            red = FinishMetal("Carrier · red enamel", new(150, 48, 29, 255), .23f, .42f);
            red.SetTexture("_BaseMap",Resources.Load<Texture2D>("C07Console/Enamel"));
            brass = FinishMetal("Carrier · brass", new(208, 154, 87, 255), .65f, .52f);
            nickel = FinishMetal("Carrier · nickel", new(164, 150, 130, 255), .57f, .48f);
            seal = FinishMetal("Carrier · rubber", new(38, 33, 30, 255), 0, .21f);
            felt = FinishMetal("Carrier · felt", new(43, 77, 61, 255), 0, .08f);
            var paints = new Material[System.Enum.GetValues(typeof(Finish)).Length];
            paints[(int)Finish.Case] = red;
            paints[(int)Finish.Steel] = nickel;
            paints[(int)Finish.Brass] = brass;
            paints[(int)Finish.Rubber] = seal;
            paints[(int)Finish.Felt] = felt;
            paints[(int)Finish.Ceramic] = label;
            var model = new MiraMesh();
            model.Turn(Finish.Steel,0,0,56,(0,0),(88,0),(99,6),(102,13),(102,32),(96,37));
            model.Turn(Finish.Case,0,0,56,(96,37),(101,43),(101,414),(98,419));
            model.Turn(Finish.Brass,0,0,56,(98,419),(97,421),(90,421),(87,418));
            model.Turn(Finish.Rubber,0,0,56,(87,418),(87,39),(0,39));
            foreach (int y in new[]{61,378})
            {
                model.Turn(Finish.Rubber,0,0,56,(100,y-14),(111,y-11),(117,y-6),(118,y),
                    (117,y+6),(111,y+11),(100,y+14));
                model.Turn(Finish.Brass,0,0,56,(100,y+15),(103,y+16),(103,y+20),(100,y+21));
            }
            model.Box(Finish.Brass,100,0,9,123,149,315,3);
            model.Box(Finish.Ceramic,105,0,3,112,156,308,1);
            foreach(int y in new[]{149,306}) model.Box(Finish.Steel,107,0,7,37,y-7,y+12,2);
            shell = model.Build(capsule,"Красная эмаль и манжеты",paints);
            destinationTag = Object.Instantiate(print, capsule, false);
            destinationTag.transform.SetLocalPositionAndRotation(new(.109f,.234f,0),Quaternion.Euler(0,-90,0));
            destinationTag.fontStyle = FontStyle.Bold;
            destinationTag.color = new Color32(57,36,26,255);
            destinationTag.characterSize = .0037f;

            model = new MiraMesh();
            model.Turn(Finish.Steel,0,0,64,(0,417),(85,417),(85,421),(102,421),(106,425),
                (106,457),(102,462),(94,466),(0,466));
            model.Turn(Finish.Brass,0,0,56,(89,465),(89,467),(84,467),(84,465));
            for(int i=0;i<48;i++)
            {
                var a=MiraMesh.Radial(i,48);
                var b=MiraMesh.Radial(i+1,48);
                var rib=(a+b).normalized * 110;
                var top=Vector3.up*456;
                var bottom=Vector3.up*426;
                model.Quad(Finish.Steel,a*105+bottom,a*105+top,rib+top,rib+bottom);
                model.Quad(Finish.Steel,rib+bottom,rib+top,b*105+top,b*105+bottom);
            }
            model.Box(Finish.Brass,0,0,26,69,466,471,2);
            capMesh = model.Build(cap,"Рифлёная крышка",paints);

            model = new MiraMesh();
            model.Box(Finish.Steel,-40,0,12,124,104,419,3);
            model.Box(Finish.Felt,-33,0,8,113,111,413,1);
            foreach (int s in new[]{-1,1}) model.Box(Finish.Steel,-22,s*60,42,5,104,417,1);
            model.Box(Finish.Steel,-22,0,42,122,103,110,2);
            trayMesh = model.Build(tray,"Выдвижной лоток",paints);
        }

        void PoseCapsule(float unlocked, float travel)
        {
            cap.localRotation = Quaternion.Euler(0,unlocked*41,0);
            cap.localPosition = tray.localPosition = Vector3.up*(.257f*travel);
        }

        System.Collections.IEnumerator OpenCapsule(GameObject contents)
        {
            WorkshopAudio.Play(WorkshopSound.LatchSnap, .24f, Root.position);
            if (contents) contents.SetActive(false);
            yield return mail.MoveCarrier(Root, true);
            if (contents) contents.SetActive(true);
            bool lifted = false;
            for (float t = 0; t < 1.48f; t += Time.deltaTime)
            {
                float unlock = Mathf.SmoothStep(0,1,Mathf.Min(t,1.48f-t)/.24f);
                float outward = Mathf.SmoothStep(0,1,Mathf.Min(t-.24f,1.24f-t)/.33f);
                PoseCapsule(unlock, outward);
                if (!lifted && t > .53f)
                {
                    WorkshopAudio.Play(WorkshopSound.PartPickUp, .26f, Root.position);
                    lifted = true;
                }
                if (contents != null)
                {
                    float lift = Mathf.SmoothStep(0,1,(t-.53f)/.38f);
                    contents.transform.localPosition = tray.localPosition + new Vector3(-.017f+lift*.285f,.292f,0);
                    contents.transform.localRotation = Quaternion.LookRotation(Vector3.back,Vector3.right)
                        * (containsTweezers ? Quaternion.identity : Quaternion.Euler(90,0,0));
                    contents.transform.localScale=Vector3.one * (.86f*(1-Mathf.SmoothStep(0,1,(lift-.7f)/.30f)));
                }
                yield return null;
            }
            if (contents) contents.SetActive(false);
            PoseCapsule(0,0);
            yield return mail.MoveCarrier(Root,false);
        }

        public System.Collections.IEnumerator Unpack(SpareDriveDrawer drawer)
        {
            Unpacking = true;
            var parcelScale = Root.localScale;
            Hitbox.enabled = false;
            if (containsTweezers)
            {
                if (!tweezerModel) tweezerModel = TweezersTool.BuildPreview(Root).gameObject;
            }
            else if (containsGear)
            {
                if (!gearModel && drawer) gearModel = drawer.MakeParcelPart(Root, true);
            }
            else if (!driveModel && drawer) driveModel = drawer.MakeParcelPart(Root, false);
            var contents = containsTweezers ? tweezerModel : containsGear ? gearModel : driveModel;
            if (contents != null) contents.SetActive(true);
            if (capsule && capsule.gameObject.activeSelf && mail)
            {
                yield return OpenCapsule(contents);
                Hide();
                yield break;
            }
            bool lifted = false;
            for (float t = 0; t < .91f; t += Time.deltaTime)
            {
                for (int i = 0; i < flaps.Length; i++)
                {
                    float turn = Mathf.SmoothStep(0, 1, (t - .055f * i) / .32f);
                    float angle = 111 * turn + 8 * Mathf.Sin(Mathf.PI * turn);
                    flaps[i].localRotation = Quaternion.Euler(0, 0, i == 0 ? angle : -angle);
                }
                if (!lifted && t > .32f)
                {
                    lifted = true;
                    WorkshopAudio.Play(WorkshopSound.PartPickUp, .26f, Root.position);
                }
                float lift = Mathf.SmoothStep(0, 1, (t - .18f) / .37f);
                float away = Mathf.SmoothStep(0, 1, (t - .62f) / .28f);
                if (contents != null)
                {
                    contents.transform.localPosition = new(0, (containsGear ? .176f : .20f) + lift * .24f, .012f * (1 - lift));
                    contents.transform.localScale = Vector3.one * (Mathf.Lerp(.74f, 1, lift * lift) / parcelScale.x);
                    contents.transform.localRotation = Quaternion.Euler(90 - lift * 26, lift * 12, containsTweezers ? 20 : 0);
                }
                Root.localScale = parcelScale * (1 - away);
                yield return null;
            }
            Hide();
        }

        static Material MakeMaterial(string name, Color color, bool lit = false)
        {
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name, color = color };
            material.SetFloat("_Smoothness", .12f);
            if (lit)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", color * .55f);
            }
            return material;
        }

        static Transform Panel(Transform parent, string name, Vector3 position, Vector3 scale, Material material)
        {
            var panel = new GameObject(name);
            panel.transform.SetParent(parent, false);
            panel.transform.localPosition = position;
            panel.transform.localScale = scale;
            panel.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            var renderer = panel.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            if (name != "Carton") renderer.shadowCastingMode = ShadowCastingMode.Off;
            return panel.transform;
        }

        public void SetOn(Transform support)
        {
            mail = support.GetComponentInParent<C07Workshop>();
            Root.SetPositionAndRotation(support.position, support.rotation);
            velocity = Vector3.zero;
            Root.gameObject.SetActive(true);
            Hitbox.enabled = true;
            marker.SetActive(false);
            Physics.SyncTransforms();
        }

        public void Follow(Camera view, int mask)
        {
            Quaternion yaw = Quaternion.Euler(0, view.transform.eulerAngles.y, 0);
            Vector3 offset = view.transform.rotation * new Vector3(.34f, -.62f, 1.10f);
            if (Physics.SphereCast(view.transform.position, .22f, offset.normalized, out RaycastHit wall,
                offset.magnitude, mask, QueryTriggerInteraction.Ignore))
                offset = offset.normalized * Mathf.Max(.23f, wall.distance - .04f);
            Root.position = Vector3.SmoothDamp(Root.position, view.transform.position + offset, ref velocity,
                .09f, Mathf.Infinity, Time.deltaTime);
            Root.rotation = Quaternion.Slerp(Root.rotation, yaw, 1f - Mathf.Exp(-14f * Time.deltaTime));
        }

        public bool CanPlace(Ray ray, float reach, int mask)
        {
            var plane = new Plane(Vector3.up, marker.transform.position);
            if (!plane.Raycast(ray, out float distance) || distance > reach) return false;
            Vector3 point = marker.transform.InverseTransformPoint(ray.GetPoint(distance));
            return Mathf.Abs(point.x) <= .37f && Mathf.Abs(point.z) <= .28f
                && !Physics.Raycast(ray, Mathf.Max(0, distance - .04f), mask, QueryTriggerInteraction.Ignore);
        }

        public void Preview(Ray ray, float reach, int mask)
        {
            marker.SetActive(true);
            highlight.SetColor("_EmissionColor", new Color(1f, .56f, .19f) * (CanPlace(ray, reach, mask) ? 1.45f : .35f));
        }

        public void Hide()
        {
            Unpacking = false;
            Root.gameObject.SetActive(false);
            marker.SetActive(false);
        }

        public void Dispose()
        {
            Object.Destroy(cardboard);
            Object.Destroy(tape);
            Object.Destroy(label);
            Object.Destroy(ink);
            Object.Destroy(highlight);
            if (shell) Object.Destroy(shell);
            if (capMesh) Object.Destroy(capMesh);
            if (trayMesh) Object.Destroy(trayMesh);
            if (felt) Object.Destroy(felt);
            if (red) Object.Destroy(red);
            if (brass) Object.Destroy(brass);
            if (nickel) Object.Destroy(nickel);
            if (seal) Object.Destroy(seal);
        }
    }
}
