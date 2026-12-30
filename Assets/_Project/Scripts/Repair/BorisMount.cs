using UnityEngine;

namespace BORis
{
    // The socket is part of the chassis. Its temporary weld guide folds away after cooling.
    public sealed class BorisMount : MonoBehaviour
    {
        const float Length = .148f;
        readonly Renderer[] beads = new Renderer[10];
        readonly bool[] filled = new bool[10];
        MaterialPropertyBlock tint;
        static readonly Color Steel = new(.17f, .22f, .24f);
        static readonly Color Enamel = new(.9f, .85f, .71f);
        static readonly Color Accent = new(.1f, .65f, .67f);
        static readonly Color Recess = new(.042f, .052f, .053f);
        static readonly Color Brass = new(.91f, .47f, .095f);
        static readonly Color Cooled = new(.46f, .51f, .5f);
        Material paint;
        Transform slot, receiver, guide;
        Transform innerFinger, outerFinger;
        Renderer rim;
        BoxCollider socket;
        Vector3 weldPosition;
        Quaternion installedRotation;
        BoxCollider pick;
        CarryVolume carry;
        BorisMount[] neighbours;
        Pose extraction;
        bool extracting, lifting, guiding;
        MasterPresence pickupHands;
        float lowered, landingTime;
        internal bool Landing { get; private set; }
        internal bool Blocked { get; private set; }
        Pose Installed => new(transform.position, transform.rotation * installedRotation);
        Pose Hover => new(transform.position - transform.forward * .115f, Installed.rotation);
        int filledCount;
        int hot = -1;
        float coolAt;
        public Transform Part { get; private set; }
        public Transform Seam { get; private set; }
        public Vector3 Handle => Part.TransformPoint(0, -.26f, 0);
        public string Label { get; private set; }
        public bool Seated { get; private set; }
        internal bool IsShoulder { get; private set; }
        public bool Welded => filledCount == beads.Length;
        public float Progress => (float)filledCount / beads.Length;
        public Vector3 Point(float t) => Seam.TransformPoint((t - .5f) * Length, 0, -.011f);
        internal float Fraction(Vector3 hit) => Mathf.Clamp01(Seam.InverseTransformPoint(hit).x / Length + .5f);
        internal bool IsPickup(Collider c) => c == pick && !Seated;
        internal bool IsSocket(Collider c) => c != null && c.transform == Seam;
        internal void ShowSocket(bool visible) => socket.enabled = visible && !Welded;

        internal void Build(Transform source, int index, string label)
        {
            tint = new MaterialPropertyBlock();
            Label = label;
            slot = source;
            paint = source.GetComponent<Renderer>().sharedMaterial;
            source.gameObject.SetActive(false);
            bool arm = index == 0;
            IsShoulder = arm;
            installedRotation = arm ? Quaternion.Euler(0, 0, -74) : Quaternion.Euler(90, 0, 0);
            // Stowed parts belong to the bench inventory, outside the transported body bounds.
            Part = Child(slot.parent, label, Vector3.zero);
            if (arm) BuildArm();
            else BuildLeg(index);
            pick = Part.gameObject.AddComponent<BoxCollider>();
            pick.center = new Vector3(0, -.25f, 0);
            pick.size = new Vector3(.16f, .59f, .159f);
            // Empty round bearings sit on the actual shoulder and underside of the case,
            // below the removable panel. Speaking only unlocks their colliders.
            Seam = Child(transform, "Weld " + label, arm ? new(-.043f, 0, -.133f) : new(0, -.031f, -.205f));
            Seam.localRotation = Quaternion.Euler(arm ? 24 : 27, 0, 0);
            socket = Seam.gameObject.AddComponent<BoxCollider>();
            socket.size = new Vector3(.2f, .17f, .036f);
            receiver = Child(Seam, "Open bearing", Vector3.zero);
            Disc(receiver, .063f, .182f, .115f, Steel);
            rim = Disc(receiver, .004f, .155f, .012f, Brass);
            Disc(receiver, -.003f, .124f, .006f, Recess);
            Disc(receiver, -.008f, .058f, .006f, Steel);
            for (int i = 0; i <= index; i++)
                Piece(receiver, "Key", new((i - index * .5f) * .025f, arm ? .067f : -.067f, -.005f),
                    new(.012f, .018f, .004f), Enamel);

            // The forward-folded legs would hide the joint under the soles. Bring the guide
            // up to the top edge of the cuff only once the limb has snapped into place.
            weldPosition = arm ? new(-.054f, .025f, -.2f) : new(0, .136f, -.331f);
            guide = Child(Seam, "Weld guide", Vector3.zero);
            Disc(guide, .055f, .184f, .1f, Steel);
            Disc(guide, .008f, .166f, .02f, Recess);
            Piece(guide, "Groove", new(0, 0, -.002f), new(Length + .01f, .031f, .008f), Steel);
            for (int i = 0; i < beads.Length; i++)
                beads[i] = Piece(guide, "Seam", new(Length * ((i + .5f) / beads.Length - .5f), 0, -.007f),
                    new(Length / beads.Length, .012f, .006f), Brass);
            guide.gameObject.SetActive(false);
            Park();
            ShowSocket(false);
        }

        Renderer Disc(Transform parent, float depth, float diameter, float width, Color color)
        {
            var face = Piece(parent, "Ring", new(0, 0, depth), new(diameter, width / 2, diameter),
                color, PrimitiveType.Cylinder);
            face.transform.localRotation = Quaternion.Euler(90, 0, 0);
            return face;
        }

        static Transform Child(Transform parent, string label, Vector3 local)
        {
            var child = new GameObject(label).transform;
            child.SetParent(parent, false);
            child.localPosition = local;
            return child;
        }

        internal Renderer Piece(Transform parent, string label, Vector3 pos, Vector3 size, Color color,
            PrimitiveType shape = PrimitiveType.Cube)
        {
            var part = GameObject.CreatePrimitive(shape);
            part.name = label;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = pos;
            part.transform.localScale = size;
            var collider = part.GetComponent<Collider>();
            collider.enabled = false;
            Destroy(collider);
            var surface = part.GetComponent<Renderer>();
            surface.sharedMaterial = paint;
            Paint(surface, color);
            return surface;
        }

        void Paint(Renderer surface, Color color)
        {
            tint.SetColor("_BaseColor", color);
            surface.SetPropertyBlock(tint);
        }

        internal void BuildCoverGuides(RepairPart lid)
        {
            const float top = .14f;
            const float length = RepairPart.RailLength;
            foreach (var screw in lid.Screws)
            {
                // Empty holes are smaller than the head. The insertion ghost appears on hover.
                Vector3 centre = screw.transform.localPosition;
                var rim = Piece(lid.transform, "Eyelet", centre, new(.06f, .002f, .06f), Cooled, PrimitiveType.Cylinder);
                var hole = Piece(lid.transform, "Bore", centre + Vector3.back * .003f,
                    new(.031f, .002f, .031f), Recess, PrimitiveType.Cylinder);
                rim.transform.localRotation = hole.transform.localRotation = Quaternion.Euler(90, 0, 0);
                screw.ShowGhostOnHoverOnly();
            }
            foreach (int side in new[] { -1, 1 })
            {
                float x = side * .406f;
                var socket = lid.InstallationAnchor;
                Piece(socket, "Slide channel", new(x, top - length * .5f, -.02f),
                    new(.054f, length + .04f, .052f), Cooled);
                Piece(socket, "Open slot", new(x, top - length * .5f - .009f, -.048f),
                    new(.022f, length + .026f, .006f), Recess);
                Piece(socket, "Upper stop", new(x, top + .023f, -.048f), new(.044f, .014f, .022f), Cooled);
                Piece(lid.transform, "Slide shoe", new(side * .383f, top, -.054f),
                    new(.066f, .032f, .028f), Brass);
                Piece(lid.transform, "Shoe rivet", new(side * .37f, top, -.069f),
                    new(.016f, .003f, .016f), Steel, PrimitiveType.Cylinder).transform.localRotation = Quaternion.Euler(90,0,0);
            }
        }

        void BuildArm()
        {
            Piece(Part, "Bearing", new(0, 0, 0), new(.184f, .084f, .184f), Steel, PrimitiveType.Cylinder)
                .transform.localRotation = Quaternion.Euler(90, 0, 0);
            Disc(Part, -.089f, .143f, .016f, Recess);
            Disc(Part, -.101f, .058f, .012f, Steel);
            Piece(Part, "Link", new(0, -.21f, 0), new(.136f, .298f, .146f), Enamel);
            Piece(Part, "Stripe", new(0, -.195f, 0), new(.14f, .038f, .15f), Accent);
            Piece(Part, "Cuff", new(0, -.355f, 0), new(.15f, .078f, .155f), Steel);
            Piece(Part, "Palm", new(0, -.42f, 0), new(.132f, .061f, .119f), Accent);
            innerFinger = Piece(Part, "Finger", Vector3.zero, new(.043f, .11f, .075f), Steel).transform;
            outerFinger = Piece(Part, "Finger", Vector3.zero, new(.043f, .11f, .075f), Steel).transform;
            SetGrip(0);
        }

        // The mesh pivots are at the centres of the fingers. Keep their upper
        // ends fixed at the palm as the jaws open (-1) and close (+1).
        internal void SetGrip(float amount)
        {
            PoseFinger(innerFinger, 1);
            PoseFinger(outerFinger, -1);
            void PoseFinger(Transform finger, int side)
            {
                var rest = Quaternion.Euler(0, 0, -side * 9);
                var rotation = Quaternion.Euler(0, 0, -side * (9 + 10 * amount));
                var hinge = new Vector3(side * .049f, -.484f, 0) + rest * (Vector3.up * .055f);
                finger.SetLocalPositionAndRotation(hinge + rotation * (Vector3.down * .055f), rotation);
            }
        }

        void BuildLeg(int index)
        {
            Piece(Part, "Hip", Vector3.zero, new(.16f, .17f, .16f), Steel, PrimitiveType.Sphere);
            Piece(Part, "Piston", new(0, -.22f, 0), new(.111f, .218f, .111f), Steel, PrimitiveType.Cylinder);
            Piece(Part, "Thigh", new(0, -.143f, 0), new(.143f, .167f, .14f), Enamel);
            Piece(Part, "Knee", new(0, -.277f, 0), new(.14f, .082f, .14f), Accent, PrimitiveType.Cylinder)
                .transform.localRotation = Quaternion.Euler(0, 0, 90);
            Piece(Part, "Shin", new(0, -.409f, 0), new(.151f, .15f, .143f), Enamel);
            for (int i = 0; i <= index; i++)
                Piece(Part, "Rib", new(0, -.37f - i * .032f, 0), new(.155f, .016f, .15f), Steel);
            Transform foot = Child(Part, "Foot", new(0, -.5f, 0));
            Piece(foot, "Shoe", new(0, -.036f, -.034f), new(.157f, .079f, .192f), Accent);
            Piece(foot, "Sole", new(0, -.084f, -.038f), new(.16f, .024f, .208f), Steel);
            for (int i = 0; i < 4; i++)
                Piece(foot, "Tread", new(0, -.098f, -.111f + i * .048f), new(.128f, .004f, .024f),
                    new Color(.07f, .09f, .12f));
            Piece(foot, "Toe cap", new(0, -.022f, -.103f), new(.149f, .063f, .07f), Enamel);
        }

        internal void Park()
        {
            EndCarry();
            Blocked = Landing = false;
            if (!slot || !Part || !pick || !rim) return;
            Part.SetPositionAndRotation(slot.position - slot.TransformDirection(Vector3.down) * .27f,
                slot.rotation * Quaternion.Euler(0, 90, 0));
            pick.enabled = true;
            Paint(rim, Steel);
        }

        internal void BeginPickup(MasterPresence hands)
        {
            pickupHands = IsShoulder && hands && hands.isActiveAndEnabled ? hands : null;
            if (!pickupHands) WorkshopAudio.Play(WorkshopSound.PartPickUp,.22f);
        }

        internal void Preview(Vector3 pos, bool fits)
        {
            pick.enabled = false;
            if (carry == null)
            {
                var robot = GetComponentInParent<RobotRepair>();
                carry = new CarryVolume(Part, robot, true);
                // Installed limbs normally leave their own seams open to the
                // welding ray. Only use their volumes during another drag.
                neighbours = robot.GetComponentsInChildren<BorisMount>();
                foreach (var other in neighbours)
                    if (other.Seated) other.pick.enabled = true;
                extraction = new Pose(Part.position - transform.GetComponentInParent<Workbench>().transform.forward * .29f,
                    Part.rotation);
                extracting = lifting = true;
            }
            carry.Joint = Installed;
            Blocked = !carry.Path(Hover, Installed, out _);
            Paint(rim, fits && !Blocked ? Accent : Brass);
            carry.Draw(Installed, Blocked);
            if (!fits) guiding = false;
            // In free space carry the link by its handle. Near the socket
            // guide the bearing into position, just as for the final seating.
            if (IsShoulder && !fits)
            {
                float gap = Vector3.ProjectOnPlane(pos-Hover.position,transform.forward).magnitude;
                float hold = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.10f,.49f,gap));
                pos += Installed.rotation*Vector3.up*(.26f*hold);
            }
            Follow(fits ? Hover : new Pose(pos, Installed.rotation), fits);
        }

        void EndCarry()
        {
            pickupHands = null;
            carry = null;
            if (neighbours == null) return;
            foreach (var other in neighbours)
                if (other && other.Seated && other.pick) other.pick.enabled = false;
            neighbours = null;
        }

        void Follow(Pose target, bool fitting)
        {
            // Keep testing the socket and accepting a release during the reach.
            // Start extraction (and its sound) only when both palms have landed.
            if (pickupHands)
            {
                if (pickupHands.isActiveAndEnabled && !pickupHands.Grips(Part)) return;
                pickupHands = null;
                WorkshopAudio.Play(WorkshopSound.PartPickUp,.22f);
            }
            if (extracting)
            {
                carry.Follow(extraction, IsShoulder ? 17f : 32f, 0);
                extracting = Vector3.Distance(Part.position, extraction.position) > .022f;
            }
            else if (lifting)
            {
                // Clear the other limbs and the pendant before turning the fingers
                // towards the bearing. The arm starts on the lowest shelf.
                var raised = extraction;
                raised.position.y = Mathf.Max(extraction.position.y, Hover.position.y + .31f);
                carry.Follow(raised, IsShoulder ? 12f : 23f, 0);
                lifting = Part.position.y < raised.position.y - .06f;
            }
            else
            {
                // Present the bearing from the open side. Lowering vertically onto
                // the shoulder would catch its upper rim before reaching the socket.
                if (fitting && !guiding)
                {
                    target.position -= innerFinger ? transform.right * .17f
                        : transform.forward * .5f + transform.up * .44f;
                    guiding = Vector3.Distance(Part.position, target.position) < .025f
                        && Quaternion.Angle(Part.rotation, target.rotation) < 4;
                }
                carry.Follow(target, IsShoulder ? 16f : 26f, .45f);
            }
        }

        internal bool Settle()
        {
            if (!Landing)
            {
                Landing = true;
                lowered = landingTime = 0;
            }
            landingTime += Time.deltaTime;
            if (lowered == 0 && (Vector3.Distance(Part.position, Hover.position) > .012f
                || Quaternion.Angle(Part.rotation, Hover.rotation) > 1))
            {
                Follow(Hover, true);
                if (landingTime > (IsShoulder ? 1.45f : .8f)) Blocked = true;
                return Blocked;
            }
            lowered = Mathf.Min(1, lowered + Time.deltaTime / .115f);
            Pose next = new(Vector3.Lerp(Hover.position, Installed.position, Mathf.SmoothStep(0, 1, lowered)), Installed.rotation);
            Blocked = !carry.Path(new Pose(Part.position, Part.rotation), next, out _);
            if (!Blocked) Part.SetPositionAndRotation(next.position, next.rotation);
            return Blocked || lowered >= 1;
        }

        internal void Seat()
        {
            Landing = Blocked = false;
            EndCarry();
            Seated = true;
            pick.enabled = false;
            Part.SetParent(transform, false);
            Part.SetLocalPositionAndRotation(Vector3.zero, installedRotation);
            receiver.gameObject.SetActive(false);
            Seam.localPosition = weldPosition;
            socket.size = new Vector3(.2f, .105f, .036f);
            guide.gameObject.SetActive(true);
            ShowSocket(true);
            // The groove is offset from the empty bearing. A fast second click
            // can arrive before FixedUpdate refreshes its new collision volume.
            Physics.SyncTransforms();
        }

        void OnDestroy()
        {
            if (!Seated && Part != null) Destroy(Part.gameObject);
        }

        internal void Stroke(float a, float b, bool silent = false)
        {
            if (!Seated || Welded || Mathf.Abs(a - b) < .0001f) return;
            // The newest hot bead follows the tip even on a fast right-to-left stroke.
            for (int step = 0; step < beads.Length; step++)
            {
                int i = a < b ? step : beads.Length - 1 - step;
                float t = (i + .5f) / beads.Length;
                if (filled[i] || t < Mathf.Min(a, b) - .035f || t > Mathf.Max(a, b) + .035f) continue;
                filled[i] = true;
                filledCount++;
                beads[i].transform.localScale = new Vector3(Length / beads.Length, .02f, .012f);
                Cool();
                Paint(beads[i], silent ? Cooled : new Color(2.6f, .88f, .2f));
                if (!silent) { hot = i; coolAt = Time.time + .28f; }
            }
            if (!Welded) return;
            ShowSocket(false);
            if (silent) guide.gameObject.SetActive(false);
            else WorkshopAudio.Play(WorkshopSound.WeldDone, .23f, Seam.position);
        }

        void Cool()
        {
            if (hot >= 0) Paint(beads[hot], Cooled);
            hot = -1;
        }

        void Update()
        {
            if (Time.time < coolAt) return;
            if (hot >= 0) Cool();
            if (!Welded || !guide.gameObject.activeSelf) return;
            float t = Mathf.SmoothStep(0, 1, (Time.time - coolAt) / .24f);
            guide.position = Vector3.Lerp(Seam.position, transform.position, t);
            guide.localScale = Vector3.one * (1f - .65f * t);
            if (t >= 1) guide.gameObject.SetActive(false);
        }
    }
}
