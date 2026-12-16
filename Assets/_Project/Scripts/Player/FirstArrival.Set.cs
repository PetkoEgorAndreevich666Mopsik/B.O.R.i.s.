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
            Material amber = Paint(0xeca73c, .54f);
            signal = Paint(0xce812f, .38f);
            Material ivory = Paint(0xffe6b3, .15f);
            var lift = Group("Lift controls", transform,
                session.Opening.CorridorStart.position + new Vector3(.88f, -.05f, .2f));
            lift.localRotation = Quaternion.Euler(0, 90, 0);
            var cabin = session.Opening.CorridorStart;
            needle = Group("Needle", cabin, new(0, 2.226f, .69f));
            leftDoor = Group("Lift gate", cabin, GatePosition(-1, 0));
            rightDoor = Group("Lift gate", cabin, GatePosition(1, 0));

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
            stand = Instantiate(trolley, transform);
            stand.name = "Suitcase stand";
            stand.position = new(-4.06f, 0, -4.19f);
            stand.rotation = Quaternion.Euler(0, -90, 0);
            placement = stand.gameObject.AddComponent<BoxCollider>();
            placement.center = new(0, .7f, 0);
            placement.size = new(.82f, .25f, .52f);
            var body = Group("Master's case", trolley, RestingCase);
            var tag = Group("Case label", stand, new(0, .68f, -.225f));
            Box(tag, Vector3.zero, new(.54f, .106f, .015f), charcoal);
            Box(tag, new(0, .045f, -.01f), new(.532f, .008f, .012f), amber);
            standLabel = Sign(tag, "БАГАЖ    /    C-07", new(0, 0, -.013f), .465f, Gold).GetComponentInChildren<UnityEngine.UI.Text>();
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
            Box(papers, new(0, .003f, .096f), new(.173f, .001f, .002f), trim);
            Sign(papers, "Сектор C    /    Прибрежный", new(0, .003f, .072f), .174f, Ink, true);
            Sign(papers, "Мастерская C-07", new(0, .003f, .046f), .173f, Ink, true);
            Sign(papers, "Назначение · ремонт роботов", new(0, .003f, .018f), .174f, Ink, true);
            Sign(papers, "Передано с одним ключом", new(0, .003f, -.003f), .174f, Ink, true);
            Sign(papers, "ПРИНЯТО", new(.039f, .003f, -.036f), .073f, new Color(.6f,.15f,.06f), true)
                .GetComponentInChildren<UnityEngine.UI.Text>().fontSize = 69;
            Box(papers, new(0, .003f, -.053f), new(.174f, .001f, .001f), trim);
            var key = Group("C-07 key", papers, new(-.046f, .011f, -.10f));
            key.localRotation = Quaternion.Euler(0, 9, 0);
            Box(key, Vector3.zero, new(.123f, .008f, .057f), charcoal);
            Box(key, new(0, -.0005f, 0), new(.125f, .006f, .059f), brass);
            foreach (float edge in new[] { -.023f, .023f })
                Box(key, new(0, .0041f, edge), new(.111f, .0003f, .0008f), brass);
            foreach (float end in new[] { -.0555f, .0555f })
                Box(key, new(end, .0041f, 0), new(.0008f, .0003f, .046f), brass);
            Disc(key, new(-.045f, .004f, 0), .0075f, .001f, brass);
            Sign(key, "C-07", new(0, .0045f, 0), .071f, Paper, true);
            Disc(key, new(.072f, 0, 0), .038f, .01f, brass);
            Disc(key, new(.072f, .005f, 0), .02f, .001f, trim);
            Box(key, new(.124f, 0, 0), new(.085f, .007f, .012f), brass);
            Box(key, new(.127f, .00355f, .002f), new(.064f, .00025f, .0018f), trim);
            Box(key, new(.096f, 0, 0), new(.007f, .01f, .018f), brass);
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
            key.SetParent(lid, true);
            photoHit = Pickup(photo, .213f, .182f);
            leaseHit = Pickup(papers, .216f, .30f);
            keyHit = Pickup(key, .232f, .078f);
            keyHit.center = new(.052f, .005f, 0);
            ApplyPockets();
            tablet = Group("Personal tablet", body, RestingTablet);
            Box(tablet, Vector3.zero, new(.365f, .028f, .259f), trim);
            Box(tablet, new(0, .014f, .006f), new(.349f, .008f, .226f), caseGreen);
            Box(tablet, new(0, .018f, .006f), new(.317f, .002f, .198f), ivory);
            Box(tablet, new(-.151f, .016f, -.114f), new(.032f, .011f, .024f), leather);
            Box(tablet, new(.151f, .016f, -.114f), new(.032f, .011f, .024f), leather);
            Box(tablet, new(0, .016f, -.114f), new(.269f, .009f, .011f), caseGreen);
            Box(tablet, new(.108f, .016f, -.114f), new(.008f, .01f, .012f), brass);
            for (int tab = -1; tab <= 1; tab++)
                Box(tablet, new(.186f, .005f, tab * .055f), new(.018f, .007f, .038f),
                    tab < 0 ? enamel : tab == 0 ? amber : caseGreen);
            Sign(tablet, "C-07", new(0, .02f, .005f), .101f, Ink, true);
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
            GameplaySettings.ScaleChanged -= ApplyScale;
            if (harbourPrint != null) Destroy(harbourPrint);
            DisposeInterior();
            foreach (var mat in palette) Destroy(mat);
        }
    }
}
