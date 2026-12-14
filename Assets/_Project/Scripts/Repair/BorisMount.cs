using UnityEngine;

namespace BORis
{
    // One keyed socket, its matching part and the actual raised bead left by the torch.
    public sealed class BorisMount : MonoBehaviour
    {
        const float Length = .184f;
        readonly Renderer[] beads = new Renderer[10];
        readonly bool[] filled = new bool[10];
        MaterialPropertyBlock tint;
        static readonly Color Steel = new(.17f, .22f, .24f);
        static readonly Color Enamel = new(.9f, .85f, .71f);
        static readonly Color Accent = new(.1f, .65f, .67f);
        static readonly Color Brass = new(1f, .60f, .14f);
        Material paint;
        Transform slot;
        Quaternion installedRotation;
        BoxCollider pick;
        int filledCount;
        int hot = -1;
        float coolAt;
        public Transform Part { get; private set; }
        public Transform Seam { get; private set; }
        public Vector3 Handle => Part.TransformPoint(0, -.26f, 0);
        public string Label { get; private set; }
        public bool Seated { get; private set; }
        public bool Welded => filledCount == beads.Length;
        public float Progress => (float)filledCount / beads.Length;
        public Vector3 Point(float t) => Seam.TransformPoint((t - .5f) * Length, 0, -.011f);
        internal float Fraction(Vector3 hit) => Mathf.Clamp01(Seam.InverseTransformPoint(hit).x / Length + .5f);
        internal bool IsPickup(Collider c) => c == pick && !Seated;
        internal bool IsSocket(Collider c) => c != null && c.transform == Seam;
        internal void ShowSocket(bool visible) => Seam.gameObject.SetActive(visible);

        internal void Build(Transform source, int index, string label)
        {
            tint = new MaterialPropertyBlock();
            Label = label;
            slot = source;
            paint = source.GetComponent<Renderer>().sharedMaterial;
            source.gameObject.SetActive(false);
            bool arm = index == 0;
            installedRotation = arm ? Quaternion.Euler(0, 0, -74) : Quaternion.Euler(90, 0, 0);
            // Stowed parts belong to the bench inventory, outside the transported body bounds.
            Part = Child(slot.parent, label, Vector3.zero);
            if (arm) BuildArm();
            else BuildLeg(index);
            pick = Part.gameObject.AddComponent<BoxCollider>();
            pick.center = new Vector3(0, -.25f, 0);
            pick.size = new Vector3(.16f, .59f, .159f);
            Park();

            // These fixed brackets stay on the shell when the legs swing under it.
            // Keep the entire front bead above the toes in the tilted inspection pose.
            Seam = Child(transform, "Weld " + label, arm ? new(-.124f, .035f, -.143f) : new(0, .165f, -.35f));
            Seam.localRotation = Quaternion.Euler(arm ? 24 : 27, 0, 0);
            if (arm)
            {
                Piece(Seam, "Shoulder bracket", new(.087f, 0, .072f), new(.19f, .081f, .138f), Steel);
                Piece(Seam, "Shoulder saddle", new(.13f, 0, .11f), new(.173f, .112f, .12f), Accent);
            }
            else
            {
                Piece(Seam, "Hip bracket", new(0, -.046f, .083f), new(.168f, .12f, .15f), Steel);
                Piece(Seam, "Hip saddle", new(0, -.087f, .084f), new(.152f, .079f, .154f), Accent);
            }
            var socket = Seam.gameObject.AddComponent<BoxCollider>();
            socket.size = new Vector3(.23f, .104f, .036f);
            Piece(Seam, "Flange", new(0, 0, .031f), new(.226f, .092f, .06f), Steel);
            for (int i = 0; i <= index; i++)
                Piece(Seam, "Key", new((i - index * .5f) * .029f, .031f, 0), new(.017f, .018f, .009f), Enamel);
            for (int i = 0; i < beads.Length; i++)
                beads[i] = Piece(Seam, "Joint", new(Length * ((i + .5f) / beads.Length - .5f), 0, -.005f),
                    new(.013f, .02f, .012f), Brass);
            ShowSocket(false);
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

        void BuildArm()
        {
            Piece(Part, "Bearing", new(0, 0, 0), new(.184f, .084f, .184f), Steel, PrimitiveType.Cylinder)
                .transform.localRotation = Quaternion.Euler(90, 0, 0);
            Piece(Part, "Hub", new(0, 0, -.089f), new(.114f, .008f, .114f), Accent, PrimitiveType.Cylinder)
                .transform.localRotation = Quaternion.Euler(90, 0, 0);
            Piece(Part, "Link", new(0, -.21f, 0), new(.136f, .298f, .146f), Enamel);
            Piece(Part, "Stripe", new(0, -.195f, 0), new(.14f, .038f, .15f), Accent);
            Piece(Part, "Cuff", new(0, -.355f, 0), new(.15f, .078f, .155f), Steel);
            Piece(Part, "Palm", new(0, -.42f, 0), new(.132f, .061f, .119f), Accent);
            for (int side = -1; side <= 1; side += 2)
                Piece(Part, "Finger", new(side * .049f, -.484f, 0), new(.043f, .11f, .075f), Steel)
                    .transform.localRotation = Quaternion.Euler(0, 0, -side * 9);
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
            Part.SetPositionAndRotation(slot.position - slot.TransformDirection(Vector3.down) * .27f,
                slot.rotation * Quaternion.Euler(0, 90, 0));
            pick.enabled = true;
        }

        internal void Preview(Vector3 pos, bool fits)
        {
            pick.enabled = false;
            Part.SetPositionAndRotation(fits ? transform.position : pos, transform.rotation * installedRotation);
        }

        internal void Seat()
        {
            Seated = true;
            pick.enabled = false;
            Part.SetParent(transform, false);
            Part.SetLocalPositionAndRotation(Vector3.zero, installedRotation);
            ShowSocket(true);
        }

        void OnDestroy()
        {
            if (!Seated && Part != null) Destroy(Part.gameObject);
        }

        internal void Stroke(float a, float b, bool silent = false)
        {
            if (!Seated || Welded || Mathf.Abs(a - b) < .0001f) return;
            for (int i = 0; i < beads.Length; i++)
            {
                float t = (i + .5f) / beads.Length;
                if (filled[i] || t < Mathf.Min(a, b) - .035f || t > Mathf.Max(a, b) + .035f) continue;
                filled[i] = true;
                filledCount++;
                beads[i].transform.localScale = new Vector3(.0185f, .033f, .023f);
                Cool();
                Paint(beads[i], silent ? Accent : new Color(2.6f, .88f, .2f));
                if (!silent) { hot = i; coolAt = Time.unscaledTime + .28f; }
            }
            if (Welded && !silent) WorkshopAudio.Play(WorkshopSound.WeldDone, .23f, Seam.position);
        }

        void Cool()
        {
            if (hot >= 0) Paint(beads[hot], Accent);
            hot = -1;
        }

        void Update()
        {
            if (hot >= 0 && Time.unscaledTime >= coolAt) Cool();
        }
    }
}
