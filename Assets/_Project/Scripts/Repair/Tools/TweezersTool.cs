using UnityEngine;
using Finish = BORis.MiraMesh.Finish;

namespace BORis
{
    // Contact is at the tapered ends, not the middle of the handle. Keep
    // the pivot at the grip so the tool is easy to pick up in its cradle.
    public sealed class TweezersTool : RepairTool
    {
        const float Tip = .083f;
        internal override Vector3 WorkPoint => transform.position - transform.right * Tip;
        readonly Transform[] blades = new Transform[2];
        readonly Material[] finishes = new Material[(int)Finish.Brass + 1];
        readonly Mesh[] shapes = new Mesh[3];
        Camera eye;
        bool pinching;
        internal float Compression { get; private set; }
        BoxCollider socket;
        public override bool IsActive => pinching;

        internal static TweezersTool Build(Workbench table, Vector3 position)
        {
            var tool = new GameObject("Tweezers");
            tool.transform.SetParent(table.transform, false);
            tool.transform.localPosition = position;
            // Present the heel to the left hand, tips towards the mat. Set
            // this before Awake records the dock so a return uses the same end.
            // Turn the cradle towards the resting forearm so the wrist can
            // approach from below the tray, with the pads on opposite jaws.
            var approach = Quaternion.AngleAxis(32*Mathf.Sign(position.x),Vector3.up);
            tool.transform.localRotation = position.x < 0
                ? approach*Quaternion.AngleAxis(180,Vector3.forward) : approach;
            var tweezers = tool.AddComponent<TweezersTool>();
            tweezers.BuildTool();
            tweezers.BuildStand(table.transform, position, approach);
            return tweezers;
        }

        internal static Transform BuildPreview(Transform parent)
        {
            var model = new GameObject("Пинцет").transform;
            model.SetParent(parent, false);
            model.gameObject.AddComponent<TweezersTool>().BuildTool();
            return model;
        }

        void Paint(Finish id, int color, float metal)
        {
            var finish = new Material(Shader.Find("Universal Render Pipeline/Lit"))
            {
                color = new Color32((byte)(color >> 16), (byte)(color >> 8), (byte)color, 255),
                hideFlags = HideFlags.HideAndDontSave
            };
            finish.SetFloat("_Metallic", metal);
            finish.SetFloat("_Smoothness", .22f + metal * .43f);
            finishes[(int)id] = finish;
        }

        void BuildTool()
        {
            Paint(Finish.Steel, 0xd9e5e7, .56f);
            Paint(Finish.Rubber, 0x272d30, 0);
            Paint(Finish.Brass, 0xeda848, .44f);
            Paint(Finish.Case, 0x26706c, .15f);
            MakeBlade(0, -1);
            MakeBlade(1, 1);
        }

        void BuildStand(Transform table, Vector3 position, Quaternion approach)
        {
            var tray = new GameObject("Tweezers cradle");
            tray.transform.SetParent(table, false);
            tray.transform.SetLocalPositionAndRotation(position,approach);
            socket = tray.AddComponent<BoxCollider>();
            socket.size = new(.195f, .036f, .071f);
            var model = new MiraMesh();
            model.Box(Finish.Case, 0, 0, 195, 71, -19, -8, 4);
            model.Box(Finish.Rubber, 0, 0, 181, 57, -9, -7, 1);
            for (int side = -1; side <= 1; side += 2)
            {
                model.Box(Finish.Brass, 0, side * 31, 173, 2, -9, -7);
                model.Box(Finish.Case, side * 89, 0, 8, 39, -8, 4, 2);
                model.Box(Finish.Rubber, side * 36, 0, 7, 28, -7, -4, 1);
            }
            shapes[2] = model.Build(tray.transform, "Enamel", finishes);
        }

        void MakeBlade(int index, int side)
        {
            var pivot = new GameObject("Spring").transform;
            pivot.SetParent(transform, false);
            pivot.localPosition = Vector3.right * .074f;
            blades[index] = pivot;
            var part = new MiraMesh();
            // Each spring is rooted at the heel. The tips close on a
            // two-millimetre line while the enamel grips remain apart.
            part.Box(Finish.Steel, -65, side * 3.2f, 141, 2.8f, -4, 4, 1);
            part.Box(Finish.Steel, -146, side * 2.1f, 22, 1.9f, -1.7f, 1.7f, .6f);
            part.Box(Finish.Case, -53, side * 5.4f, 85, 3.5f, -4.4f, 4.4f, 1.4f);
            for (int i = 0; i < 12; i++)
                part.Box(Finish.Brass, -80 + 4 * i, side * 5.6f, 1.6f, 3, 4, 4.8f);
            part.Box(Finish.Brass, 3, side * 1.9f, 9, 4, -4, 4, 1);
            shapes[index] = part.Build(pivot, "Blade", finishes);
            Spread();
        }

        // Follow the logical pinch without delaying a pick or release of the
        // line. The glove samples this same spring travel in its LateUpdate.
        void LateUpdate()
        {
            float target = pinching ? 1 : 0;
            if (Compression == target) return;
            Compression = Mathf.MoveTowards(Compression,target,Time.deltaTime*13);
            Spread();
        }

        void Spread()
        {
            float angle = Mathf.Lerp(1.86f,-.04f,Compression);
            for (int i = 0; i < blades.Length; i++)
                if (blades[i]) blades[i].localRotation = Quaternion.Euler(0, (i == 0 ? -1 : 1) * angle, 0);
        }

        internal bool Hit(Ray ray, float reach) => socket && socket.Raycast(ray, out _, reach);

        internal void Take(Camera camera)
        {
            eye = camera;
            Select(camera);
        }

        internal void At(Vector3 tip, bool pinch)
        {
            pinching = pinch;
            // Approach from below the neighbouring bristle wheel. Rotate
            // about the working tip so the wire remains exactly on the cursor.
            // Mirror the heel and the spring plane about the tip for the
            // left-hand cradle. The working point stays under the pointer.
            bool left = eye.transform.InverseTransformPoint(Dock.position).x < 0;
            var attitude = eye.transform.rotation * Quaternion.Euler(0,left ? 126 : 54,-43)
                * Quaternion.AngleAxis(left ? 96 : 84, Vector3.right);
            transform.SetPositionAndRotation(tip + attitude * Vector3.right * Tip, attitude);
        }

        public override void Drag(Vector2 cursor) => Hover(cursor,null);

        internal void Hover(Vector2 cursor, Vector3? wire)
        {
            if (!IsSelected || pinching) return;
            // Stay just above the work plane. Switching from the wire to
            // a fixed near plane on the first missed pixel enlarges the
            // whole glove and pulls the elbow away from the table.
            float depth = eye.WorldToScreenPoint(wire ?? socket.transform.position).z - .018f;
            At(eye.ScreenToWorldPoint(new Vector3(cursor.x, cursor.y, Mathf.Max(.25f, depth))), false);
        }

        public override void End()
        {
            pinching = false;
            RestorePose();
        }

        void OnDestroy()
        {
            if (socket) Destroy(socket.gameObject);
            foreach (var mesh in shapes) if (mesh) Destroy(mesh);
            foreach (var material in finishes) if (material) Destroy(material);
        }
    }
}
