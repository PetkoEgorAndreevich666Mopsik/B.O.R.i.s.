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
        Transform capsule, capHinge, clasp;
        TextMesh destinationTag;
        Material red, brass, nickel, seal;
        Mesh shell;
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
            if (pneumatic && !capsule) BuildCapsule();
            if (capsule) capsule.gameObject.SetActive(pneumatic);
            if (pneumatic)
            {
                PoseCapsule(0);
                destinationTag.text = gear ? "ПР-2   /   А-02" : "ПИНЦЕТ";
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

        // A split carrier with the pivot along the back. Both halves share the
        // same turned profile and lining. Dimensions in the mesh are millimetres.
        void BuildCapsule()
        {
            Transform Pivot(Transform parent, string name, Vector3 at)
            {
                var joint = new GameObject(name).transform;
                joint.SetParent(parent, false);
                joint.localPosition = at;
                return joint;
            }

            Material FinishMetal(string name, Color32 color, float metal, float gloss)
            {
                var paint = MakeMaterial(name, color);
                paint.SetFloat("_Metallic", metal);
                paint.SetFloat("_Smoothness", gloss);
                return paint;
            }

            capsule = Pivot(Root, "Pneumatic carrier", Vector3.zero);
            capHinge = Pivot(capsule, "Rear hinge", new(0, .002f, .121f));
            var upper = Pivot(capHinge, "Upper shell", Vector3.back * .121f);
            red = FinishMetal("Carrier · red enamel", new(177, 45, 27, 255), .16f, .54f);
            brass = FinishMetal("Carrier · brass", new(208, 154, 87, 255), .65f, .52f);
            nickel = FinishMetal("Carrier · nickel", new(164, 150, 130, 255), .71f, .58f);
            seal = FinishMetal("Carrier · rubber", new(38, 33, 30, 255), 0, .21f);
            var paints = new Material[System.Enum.GetValues(typeof(Finish)).Length];
            paints[(int)Finish.Case] = red;
            paints[(int)Finish.Steel] = nickel;
            paints[(int)Finish.Brass] = brass;
            paints[(int)Finish.Rubber] = seal;

            var model = new MiraMesh();
            const int steps = 40;
            Vector3 Arc(float x, float r, int i)
            {
                float a = Mathf.PI * i / steps;
                return new(x, r * Mathf.Sin(a), r * Mathf.Cos(a));
            }
            void Band(Finish finish, float x, float r, float end, float radius)
            {
                for (int i = 0; i < steps; i++)
                    model.Quad(finish, Arc(x,r,i), Arc(end,radius,i), Arc(end,radius,i+1), Arc(x,r,i+1));
            }
            Band(Finish.Case, -150,115,150,115);
            Band(Finish.Rubber, 187,104,-187,104);
            foreach (int side in new[] { -1, 1 })
            {
                float last = 150, radius = 115;
                void Ring(Finish finish, float x, float r)
                {
                    if (side == 1) Band(finish,last,radius,x,r);
                    else Band(finish,-x,r,-last,radius);
                    last = x;
                    radius = r;
                }
                Ring(Finish.Brass,153,119);
                Ring(Finish.Brass,159,119);
                Ring(Finish.Steel,161,117);
                Ring(Finish.Case,178,117);
                Ring(Finish.Steel,183,124);
                Ring(Finish.Steel,193,124);
                Ring(Finish.Rubber,196,128);
                Ring(Finish.Rubber,211,128);
                Ring(Finish.Rubber,214,123);
                Ring(Finish.Steel,220,123);
                Ring(Finish.Steel,226,116);
                Ring(Finish.Rubber,226,93);
                Ring(Finish.Case,231,87);
                Ring(Finish.Case,231,32);
                Ring(Finish.Brass,235,29);
                Ring(Finish.Brass,235,0);
                if (side == 1) Band(Finish.Rubber,187,0,187,104);
                else Band(Finish.Rubber,-187,104,-187,0);
                model.Box(Finish.Rubber, side * 206,0,38,234,0,5,1);
                model.Box(Finish.Rubber,0,side * 109,374,12,0,4,1);
            }
            shell = model.Build(upper,"Enamel and seals",paints);
            var lower = Object.Instantiate(upper.GetChild(0), capsule, false);
            lower.name = "Lower shell";
            lower.SetLocalPositionAndRotation(Vector3.down * .002f, Quaternion.Euler(180,0,0));
            Panel(capsule,"Cradle",new(0,-.075f,0),new(.329f,.053f,.114f),seal);
            void Pin(Transform parent, Vector3 position, float length, float radius, Material material)
            {
                var axle = Panel(parent,"Pivot",position,new(radius*2,length/2,radius*2),material);
                axle.localRotation = Quaternion.Euler(0,0,90);
                axle.GetComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Cylinder.fbx");
            }
            foreach (int side in new[] { -1, 1 })
            {
                Pin(capsule,new(side*.106f,0,.121f),.064f,.012f,nickel);
                Pin(capsule,new(side*.106f,0,.121f),.077f,.007f,brass);
                Panel(capsule,"Gasket",new(0,0,side*.112f),new(.436f,.005f,.009f),seal);
            }
            Panel(upper,"Catch",new(0,.013f,-.117f),new(.050f,.020f,.012f),nickel);
            clasp = Pivot(capsule,"Release",new(0,-.036f,-.117f));
            Panel(clasp,"Buckle",new(0,.027f,-.010f),new(.041f,.056f,.010f),brass);
            Pin(clasp,Vector3.back*.009f,.058f,.009f,nickel);
            Pin(clasp,new(0,.056f,-.009f),.052f,.007f,brass);
            var plate = Pivot(upper,"Mail tag",new(0,.069f,-.094f));
            plate.localRotation = Quaternion.Euler(36,0,0);
            Panel(plate,"Bezel",Vector3.zero,new(.191f,.048f,.009f),brass);
            Panel(plate,"Inset",Vector3.back*.005f,new(.18f,.038f,.004f),seal);
            destinationTag = Object.Instantiate(print, plate, false);
            destinationTag.transform.localPosition = Vector3.back * .008f;
            destinationTag.fontStyle = FontStyle.Bold;
            destinationTag.color = new Color32(255,221,159,255);
            destinationTag.characterSize = .0054f;
        }

        void PoseCapsule(float t)
        {
            float release = Mathf.SmoothStep(0, 1, t / .105f);
            float open = Mathf.SmoothStep(0, 1, (t - .095f) / .27f);
            clasp.localRotation = Quaternion.Euler(-115 * release,0,0);
            // Slide the carrier forward first so the open lid clears the receiver.
            float slide = Mathf.SmoothStep(0, 1, t / .20f);
            capsule.localPosition = new(0,.130f,-.076f - .095f * slide);
            capHinge.localRotation = Quaternion.Euler(78 * open,0,0);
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
            bool pneumatic = capsule && capsule.gameObject.activeSelf;
            if (pneumatic) WorkshopAudio.Play(WorkshopSound.LatchSnap, .27f, Root.position);
            bool lifted = false;
            for (float t = 0; t < .91f; t += Time.deltaTime)
            {
                if (pneumatic) PoseCapsule(t);
                else
                {
                    for (int i = 0; i < flaps.Length; i++)
                    {
                        float turn = Mathf.SmoothStep(0, 1, (t - .055f * i) / .32f);
                        float angle = 111 * turn + 8 * Mathf.Sin(Mathf.PI * turn);
                        flaps[i].localRotation = Quaternion.Euler(0, 0, i == 0 ? angle : -angle);
                    }
                }
                if (!lifted && t > .32f)
                {
                    lifted = true;
                    WorkshopAudio.Play(WorkshopSound.PartPickUp, .26f, Root.position);
                }
                float lift = pneumatic ? Mathf.SmoothStep(0, 1, (t - .29f) / .32f)
                    : Mathf.SmoothStep(0, 1, (t - .18f) / .37f);
                float away = Mathf.SmoothStep(0, 1, (t - .62f) / .28f);
                if (contents != null)
                {
                    contents.transform.localPosition = pneumatic
                        ? capsule.localPosition + new Vector3(0, -.025f + lift * .28f, -.12f * lift)
                        : new(0, (containsGear ? .176f : .20f) + lift * .24f, .012f * (1 - lift));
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
            if (red) Object.Destroy(red);
            if (brass) Object.Destroy(brass);
            if (nickel) Object.Destroy(nickel);
            if (seal) Object.Destroy(seal);
        }
    }
}
