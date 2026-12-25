using UnityEngine;
using UnityEngine.Rendering;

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
            Panel(Root, "Carton", Vector3.up * .012f, new(.46f, .024f, .35f), cardboard);
            Panel(Root, "Insert", Vector3.up * .086f, new(.435f, .14f, .33f), ink);
            for (int i = 0; i < flaps.Length; i++)
            {
                int side = i == 0 ? -1 : 1;
                Panel(Root, "End", new(0, .148f, side * .169f), new(.46f, .296f, .012f), cardboard);
                Panel(Root, "Side", new(side * .224f, .148f, 0), new(.012f, .296f, .33f), cardboard);
                var hinge = flaps[i] = new GameObject("Fold").transform;
                hinge.SetParent(Root, false);
                hinge.localPosition = new(side * .23f, .296f, 0);
                Panel(hinge, "Lid", new(-side * .115f, 0, 0), new(.229f, .008f, .35f), cardboard);
                Panel(hinge, "Paper tape", new(-side * .208f, .006f, 0), new(.042f, .004f, .35f), tape);
            }
            Panel(Root, "Front tape", new Vector3(0, .25f, -.177f), new Vector3(.085f, .1f, .004f), tape);
            Panel(Root, "Back tape", new Vector3(0, .25f, .177f), new Vector3(.085f, .1f, .004f), tape);
            Panel(Root, "Shipping label", new Vector3(0, .138f, -.18f), new Vector3(.36f, .15f, .004f), label);
            stampBase = Panel(Root, "Stamp · contact", new Vector3(-.133f, .105f, -.184f), new Vector3(.051f, .013f, .004f), ink);
            stampArm = Panel(Root, "Stamp · iron", new Vector3(-.119f, .142f, -.184f), new Vector3(.016f, .064f, .004f), ink);
            print = new GameObject("Shipping label print").AddComponent<TextMesh>();
            print.transform.SetParent(Root, false);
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
            Root.localScale = Vector3.one * (tweezers ? ToolBoxScale : 1);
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
        }
    }
}
