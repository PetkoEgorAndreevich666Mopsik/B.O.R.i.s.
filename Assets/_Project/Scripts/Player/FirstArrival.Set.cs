using System.Collections.Generic;
using UnityEngine;

namespace BORis
{
    public sealed partial class FirstArrival
    {
        Transform trolley, needle, lid, tablet;
        Transform leftDoor, rightDoor;
        Collider caseHandle;
        GameObject locator;
        BoxCollider mailbox;
        UnityEngine.UI.Text mailLabel;
        Material signal;
        Texture2D harbourPrint;
        readonly List<Material> palette = new();

        void BuildSet()
        {
            Material charcoal = Paint(0x222b2b), leather = Paint(0x824829), trim = Paint(0x542c20);
            Material caseGreen = Paint(0x326059), brass = Paint(0xe3ad57), enamel = Paint(0xf3dcad);
            Material amber = Paint(0xeca73c, .54f), glass = Paint(0x142932, .24f);
            signal = Paint(0xce812f, .38f);
            Material ivory = Paint(0xffe6b3, .15f);
            var lift = Group("Lift controls", transform,
                session.Opening.CorridorStart.position + new Vector3(-.88f, -.05f, .2f));
            lift.localRotation = Quaternion.Euler(0, -90, 0);
            var gauge = Group("Lift dial", lift, new(0, 1.54f, .36f));
            Box(gauge, new(0, .03f, .04f), new(.48f, .50f, .06f), charcoal);
            Disc(gauge, new(0, 0, .006f), .382f, .022f, Paint(0x80542b), true);
            Disc(gauge, new(0, 0, -.006f), .344f, .008f, Paint(0xc6ad7e), true);
            for (int corner = 0; corner < 4; corner++)
                Disc(gauge, new((corner % 2 - .5f) * .411f, (corner / 2 - .5f) * .431f + .03f, .007f),
                    .012f, .005f, brass, true);
            for (int i = -8; i <= 8; i++)
            {
                var tick = Group("Division", gauge, new(0, 0, -.011f));
                tick.localRotation = Quaternion.Euler(0, 0, i * 8.125f);
                Box(tick, new(0, .14f, 0), new(.006f, i % 4 == 0 ? .035f : .02f, .002f), i == -8 ? leather : charcoal);
            }
            needle = Group("Needle", gauge, new(0, 0, -.015f));
            Box(needle, new(0, .056f, 0), new(.009f, .178f, .004f), leather);
            Disc(needle, new(0, 0, -.01f), .032f, .016f, charcoal, true);
            Disc(needle, new(0, 0, -.019f), .014f, .004f, brass, true);
            Sign(gauge, "А", new(-.095f, .042f, -.012f), .048f, Ink);
            Sign(gauge, "В", new(0, .102f, -.012f), .048f, Ink);
            Sign(gauge, "С", new(.095f, .042f, -.012f), .048f, Ink);
            Sign(gauge, "СПУСК    /    С", new(0, -.073f, -.012f), .147f, Ink);
            Sign(gauge, "ГРУЗОВОЙ   ЛИФТ", new(0, .226f, .008f), .27f, Gold);
            var reading = Group("Reading light", lift, new(0, 1.65f, -.33f)).gameObject.AddComponent<Light>();
            reading.type = LightType.Point;
            reading.range = 1.68f;
            reading.color = new(1, .81f, .61f);
            reading.intensity = .65f;
            if (InPrelude)
            {
                // Only the travelling lift has doors. Remove them behind the jambs
                // before handing the corridor over to the player.
                Transform Door(int side)
                {
                    var panel = Group("Lift gate", session.Opening.CorridorStart, Vector3.zero);
                    Box(panel, Vector3.zero, new(.93f, 2.46f, .047f), caseGreen);
                    Box(panel, new(-.437f * side, 0, -.032f), new(.049f, 2.44f, .038f), charcoal);
                    for (int i = -2; i <= 2; i++)
                        Box(panel, new(i * .16f, 0, -.026f), new(.037f, 2.44f, .024f), charcoal);
                    Box(panel, new(-.39f * side, 0, -.039f), new(.022f, 2.44f, .017f), brass);
                    return panel;
                }
                leftDoor = Door(-1);
                rightDoor = Door(1);
            }

            trolley = Group("Porter's trolley", transform, lift.position);
            trolley.rotation = lift.rotation;
            Box(trolley, new(0, .77f, 0), new(.76f, .044f, .45f), charcoal);
            Box(trolley, new(0, .148f, 0), new(.73f, .056f, .418f), caseGreen);
            foreach (int x in new[] { -1, 1 })
            foreach (int z in new[] { -1, 1 })
            {
                Box(trolley, new(.335f * x, .45f, .18f * z), new(.034f, .694f, .034f), charcoal);
                Disc(trolley, new(.335f * x, .063f, .18f * z), .127f, .049f, charcoal, true);
            }
            var body = Group("Master's case", trolley, new(0, .79f, 0));
            var tag = Group("Case label", trolley, new(0, .68f, -.225f));
            Box(tag, Vector3.zero, new(.54f, .106f, .015f), charcoal);
            Box(tag, new(0, .045f, -.01f), new(.532f, .008f, .012f), amber);
            Sign(tag, "ПЛАНШЕТ    /    C-07", new(0, 0, -.013f), .465f, Gold);
            locator = tag.gameObject;
            locator.SetActive(false);
            var hit = body.gameObject.AddComponent<BoxCollider>();
            hit.center = new(0, .08f, 0);
            hit.size = new(.714f, .172f, .431f);
            caseHandle = hit;
            Box(body, new(0, .065f, 0), new(.702f, .13f, .417f), leather);
            Box(body, new(0, .132f, 0), new(.713f, .012f, .427f), brass);
            Box(body, new(0, .139f, 0), new(.661f, .007f, .39f), charcoal);
            lid = Group("Hinged lid", body, new(0, .143f, .208f));
            Box(lid, new(0, .027f, -.208f), new(.702f, .053f, .417f), leather);
            Box(lid, new(0, -.001f, -.208f), new(.661f, .006f, .39f), caseGreen);
            foreach (int x in new[] { -1, 1 })
            {
                Box(lid, new(x * .287f, .027f, -.208f), new(.048f, .061f, .428f), trim);
                Box(body, new(x * .287f, .066f, 0), new(.048f, .136f, .425f), trim);
                Box(body, new(x * .287f, .109f, -.219f), new(.044f, .05f, .015f), brass);
                Box(body, new(x * .081f, .082f, -.23f), new(.027f, .032f, .047f), brass);
            }
            Box(body, new(0, .082f, -.254f), new(.181f, .031f, .031f), trim);
            var papers = Group("Lease", lid, new(.104f, .058f, -.2f));
            papers.localRotation = Quaternion.Euler(0, -4, 0);
            Box(papers, Vector3.zero, new(.213f, .005f, .298f), enamel);
            Sign(papers, "ДОГОВОР АРЕНДЫ", new(0, .003f, .119f), .182f, Ink, true);
            for (int i = 0; i < 8; i++)
                Box(papers, new(0, .003f, .09f - i * .013f), new(.173f, .001f, i == 0 ? .003f : .0015f), trim);
            var key = Group("C-07 key", papers, new(-.03f, .009f, -.07f));
            key.localRotation = Quaternion.Euler(0, 9, 0);
            Box(key, Vector3.zero, new(.123f, .008f, .057f), charcoal);
            Sign(key, "C-07", new(0, .0045f, 0), .071f, Paper, true);
            Disc(key, new(.072f, 0, 0), .038f, .01f, brass);
            Disc(key, new(.072f, .005f, 0), .02f, .001f, trim);
            Box(key, new(.124f, 0, 0), new(.085f, .007f, .012f), brass);
            Box(key, new(.156f, 0, -.011f), new(.019f, .007f, .019f), brass);
            Box(key, new(.129f, 0, -.007f), new(.012f, .007f, .015f), brass);
            var photo = Group("Harbour print", lid, new(-.135f, .062f, -.194f));
            photo.localRotation = Quaternion.Euler(0, 8, 0);
            Box(photo, Vector3.zero, new(.212f, .005f, .181f), ivory);
            var printCanvas = new GameObject("Harbour", typeof(Canvas), typeof(UnityEngine.UI.RawImage));
            var picture = printCanvas.GetComponent<UnityEngine.UI.RawImage>();
            printCanvas.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            picture.transform.SetParent(photo, false);
            picture.transform.localPosition = new(0, .003f, .019f);
            picture.transform.localRotation = Quaternion.Euler(90, 0, 0);
            picture.transform.localScale = Vector3.one * .0005f;
            picture.rectTransform.sizeDelta = new(384, 246);
            picture.texture = harbourPrint = Harbour();
            picture.raycastTarget = false;
            Box(photo, new(.038f, .004f, .086f), new(.084f, .001f, .019f), enamel);
            Sign(photo, "СТАРЫЙ ПРИЧАЛ", new(0, .003f, -.065f), .121f, Ink, true);
            tablet = Group("Personal tablet", body, new(-.09f, .157f, 0));
            Box(tablet, Vector3.zero, new(.365f, .028f, .259f), caseGreen);
            Box(tablet, new(0, .016f, 0), new(.32f, .006f, .226f), glass);
            Sign(tablet, "C-07", new(0, .02f, 0), .115f, Gold, true);
            tablet.gameObject.SetActive(!state.tabletTaken);
            for (int i = 0; i < 3; i++)
            {
                float x = .146f + .057f * i;
                Box(body, new(x, .153f, 0), new(.012f, .012f, .275f), enamel);
                Box(body, new(x, .16f, -.067f), new(.036f, .032f, .148f), i == 1 ? brass : leather);
            }

            var lamp = Group("Incoming mail", session.Window.transform, new(1.4f, 1.453f, .389f));
            Box(lamp, Vector3.zero, new(.73f, .139f, .011f), caseGreen);
            Box(lamp, new(.313f, 0, .009f), new(.041f, .089f, .009f), signal);
            var label = Sign(lamp, "ПОЧТА    /    01", new(-.023f, 0, .014f), .545f, Gold);
            label.localRotation = Quaternion.Euler(0, 180, 0);
            mailLabel = label.GetComponentInChildren<UnityEngine.UI.Text>();
            mailbox = lamp.gameObject.AddComponent<BoxCollider>();
            mailbox.size = new(.73f, .16f, .032f);
            mailbox.gameObject.SetActive(false);
        }

        void PoseCase() => lid.localRotation = Quaternion.Euler(Mathf.SmoothStep(0, 97, opening), 0, 0);

        static Transform Sign(Transform parent, string text, Vector3 position, float width, Color color, bool flat = false)
        {
            var canvas = new GameObject(text, typeof(Canvas)).GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.transform.SetParent(parent, false);
            canvas.transform.localPosition = position;
            canvas.transform.localScale = Vector3.one * (width / 400);
            if (flat) canvas.transform.localRotation = Quaternion.Euler(90, 0, 0);
            Label(canvas.transform, text, 0, 0, Mathf.Min(110, 600 / text.Length), color, 400, 150);
            return canvas.transform;
        }

        static Transform Group(string title, Transform parent, Vector3 local)
        {
            var item = new GameObject(title).transform;
            item.SetParent(parent, false);
            item.localPosition = local;
            return item;
        }

        Material Paint(int rgb, float glow = 0)
        {
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            mat.color = new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
            mat.SetFloat("_Smoothness", .28f);
            if (glow > 0)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", mat.color * glow);
            }
            palette.Add(mat);
            return mat;
        }

        static void Box(Transform p, Vector3 pos, Vector3 size, Material mat) => Shape(p, pos, size, mat, "Cube");

        static void Disc(Transform p, Vector3 pos, float diameter, float depth, Material mat, bool vertical = false)
        {
            var part = Shape(p, pos, new(diameter, depth, diameter), mat, "Cylinder");
            if (vertical) part.localRotation = Quaternion.Euler(90, 0, 0);
        }

        static Transform Shape(Transform p, Vector3 pos, Vector3 size, Material mat, string kind)
        {
            var part = Group(kind, p, pos);
            var mesh = Resources.GetBuiltinResource<Mesh>(kind + ".fbx");
            var span = mesh.bounds.size;
            part.localScale = new(size.x / span.x, size.y / span.y, size.z / span.z);
            part.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            part.gameObject.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return part;
        }

        void OnDestroy()
        {
            if (harbourPrint != null) Destroy(harbourPrint);
            if (lift != null) Destroy(lift.clip);
            foreach (var mat in palette) Destroy(mat);
        }
    }
}
