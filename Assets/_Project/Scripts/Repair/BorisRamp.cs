using UnityEngine;

namespace BORis
{
    // Both workshops have the same bracket relative to the bench. Use the
    // scene's own steel and warning paint, even if the bench has been moved.
    public sealed class BorisRamp : MonoBehaviour
    {
        readonly Transform[] sections = new Transform[3];
        Transform shoe;
        Collider deck;
        float length;
        Quaternion deployed;
        public float MatHeight { get; private set; }
        public Vector3 Upper => transform.position;
        public Vector3 Lower { get; private set; }
        public Vector3 Landing { get; private set; }
        public Vector3 Counter { get; private set; }
        internal Quaternion CounterFacing { get; private set; }

        public static void Prepare(Transform kit)
        {
            if (kit == null || kit.GetComponentInChildren<BorisRamp>(true) != null) return;
            var framing = kit.parent.Find("Introduction framing");
            var blank = kit.Find("Descent blockout");
            var marker = kit.Find("Landing marker");
            if (!blank || !marker || !framing) return;
            var top = framing.Find("Descent upper");
            var bottom = framing.Find("Descent lower");
            var finish = framing.Find("Finish at service window");
            if (!top || !bottom || !finish) return;

            var bracket = new GameObject("Folding gangway").transform;
            bracket.SetParent(kit, false);
            // The authored mark is level with the mat. The right retaining
            // lip of the bench stands another 60 mm above that surface.
            bracket.position = top.position + Vector3.up * .06f;
            var ramp = bracket.gameObject.AddComponent<BorisRamp>();
            ramp.MatHeight = top.position.y;
            ramp.Landing = new Vector3(marker.position.x, finish.position.y, marker.position.z);
            ramp.Lower = bottom.position;
            // The finish mark is on the lip of the conveyor. Leave the centre
            // of the belt clear for the next order and stand on the room side.
            ramp.Counter = finish.position + finish.forward * .57f - finish.right * 1.04f
                + C07Workshop.CounterOffset(finish);
            ramp.CounterFacing = finish.rotation;
            ramp.Build(blank.GetComponent<Renderer>().sharedMaterial, marker.GetComponent<Renderer>().sharedMaterial);
            blank.gameObject.SetActive(false);
            marker.gameObject.SetActive(false);
        }

        static Transform Part(Transform parent, string name, Vector3 pos, Vector3 size,
            Material material, PrimitiveType shape = PrimitiveType.Cube)
        {
            var part = GameObject.CreatePrimitive(shape);
            part.name = name;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = pos;
            part.transform.localScale = size;
            part.GetComponent<Renderer>().sharedMaterial = material;
            var collider = part.GetComponent<Collider>();
            collider.enabled = false;
            Destroy(collider);
            return part.transform;
        }

        void Build(Material steel, Material paint)
        {
            var slope = Lower - Upper;
            length = slope.magnitude;
            deployed = Quaternion.LookRotation(slope);
            var hinge = Part(transform, "Hinge", new(0, -.048f, 0), new(.094f, .37f, .094f), steel, PrimitiveType.Cylinder);
            hinge.localRotation = Quaternion.Euler(90, 0, 0);
            for (int i = 0; i < sections.Length; ++i)
            {
                var leaf = new GameObject("Sliding deck").transform;
                leaf.SetParent(transform, false);
                sections[i] = leaf;
                float span = length / sections.Length;
                float width = .72f - i * .04f;
                Part(leaf, "Plate", new(0, -.018f, span / 2), new(width, .036f, span - .005f), steel);
                for (int side = -1; side <= 1; side += 2)
                    Part(leaf, "Edge", new(side * (width / 2 - .023f), .003f, span / 2),
                        new(.033f, .015f, span - .012f), paint);
                for (int j = 0; j < 5; j++)
                    Part(leaf, "Tread", new(0, .003f, span * (j + .5f) / 5f),
                        new(width - .105f, .006f, .035f), steel);
            }
            shoe = Part(transform, "Rubber stop", Vector3.zero, new(.16f, .045f, .69f), steel);
            var surface = sections[0].gameObject.AddComponent<BoxCollider>();
            surface.size = new(.69f, .046f, length);
            surface.center = new(0, -.02f, length / 2);
            deck = surface;
            Deploy(0f);
        }

        public void Deploy(float amount)
        {
            // Swing the nested deck clear of the cabinet before extending it.
            float hinge = Mathf.SmoothStep(0f, 1f, amount * 2.5f);
            float slide = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.36f, 1f, amount));
            Quaternion turn = Quaternion.Slerp(Quaternion.Euler(82f, 90f, 0f), deployed, hinge);
            for (int i = 0; i < sections.Length; i++)
                sections[i].SetPositionAndRotation(Upper + turn * new Vector3(0, i * .056f * (1f - slide),
                    length / sections.Length * i * slide), turn);
            shoe.position = sections[^1].position + turn * Vector3.forward * (length / sections.Length) - Vector3.up * .0225f;
            deck.enabled = amount >= 1f;
        }
    }
}
