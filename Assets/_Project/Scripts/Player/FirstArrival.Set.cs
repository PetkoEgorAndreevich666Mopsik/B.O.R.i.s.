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
            var grain = Resources.Load<Texture2D>("C07Console/Enamel");
            foreach (var cover in new[] { trim, caseGreen, leather })
            {
                cover.SetTexture("_BaseMap", grain);
                cover.SetTextureScale("_BaseMap", new Vector2(2, 1));
            }
            brass.SetFloat("_Metallic", .46f);
            brass.SetFloat("_Smoothness", .55f);
            var bronze = Paint(0xb9854b);
            bronze.SetFloat("_Metallic", .42f);
            bronze.SetFloat("_Smoothness", .47f);
            Material amber = Paint(0xeca73c, .54f);
            signal = Paint(0xce812f, .38f);
            Material ivory = Paint(0xffe6b3, .15f);
            printStock = Paint(0xffe6b3, .15f);
            printGlow = printStock.GetColor("_EmissionColor");
            var cabin = session.Opening.CorridorStart;
            needle = Group("Needle", cabin, new(0, 2.226f, .69f));
            leftDoor = Group("Lift gate", cabin, GatePosition(-1, 0));
            rightDoor = Group("Lift gate", cabin, GatePosition(1, 0));

            // The workshop stand stays at working height. The freight cart has a
            // separate low deck, so placing the case still uses RestingCase.
            stand = Group("Suitcase stand", transform, new(-4.19f, 0, -5.48f));
            stand.rotation = Quaternion.Euler(0, 180, 0);
            Box(stand, new(0, .77f, 0), new(.76f, .044f, .45f), charcoal);
            Box(stand, new(0, .148f, 0), new(.73f, .056f, .418f), caseGreen);
            foreach (int x in new[] { -1, 1 })
            foreach (int z in new[] { -1, 1 })
            {
                Box(stand, new(.335f * x, .45f, .18f * z), new(.034f, .694f, .034f), charcoal);
                Disc(stand, new(.335f * x, .063f, .18f * z), .127f, .049f, charcoal, true);
            }
            trolley = Group("Porter's trolley", transform, cabin.TransformPoint(-1.46f, -.05f, 1.21f));
            trolley.rotation = Quaternion.Euler(0, -60, 0);
            var platform = trolley.gameObject.AddComponent<BoxCollider>();
            platform.center = new(0, CartDeck * .5f, 0);
            platform.size = new(.86f, CartDeck, .49f);
            var bow = trolley.gameObject.AddComponent<BoxCollider>();
            bow.center = new(-.397f, .61f, 0);
            bow.size = new(.047f, .84f, .345f);
            placement = stand.gameObject.AddComponent<BoxCollider>();
            placement.center = new(0, .7f, 0);
            placement.size = new(.82f, .25f, .52f);
            var body = Group("Master's case", trolley, Vector3.up * CartDeck);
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
                Box(body, new(x * .287f, .109f, -.228f), new(.031f, .035f, .005f), bronze);
                Disc(body, new(x * .287f, .112f, -.232f), .017f, .005f, brass, true);
                Box(body, new(x * .287f, .11f, -.235f), new(.004f, .009f, .001f), trim);
                Disc(body, new(x * .287f, .035f, -.214f), .012f, .005f, bronze, true);
                Disc(body, new(x * .081f, .082f, -.226f), .031f, .045f, bronze, true);
                Shape(body, new(x * .081f, .082f, -.254f), new(.034f, .034f, .034f), brass, "Sphere");
                Shape(lid, new(x * .211f, -.003f, -.015f), new(.019f, .096f, .019f), bronze, "Cylinder")
                    .localRotation = Quaternion.Euler(0, 0, 90);
            }
            Shape(body, new(0, .082f, -.254f), new(.033f, .146f, .033f), trim, "Cylinder")
                .localRotation = Quaternion.Euler(0, 0, 90);
            CaseFittings(body, trim, bronze, brass);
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
            Box(photo, Vector3.zero, new(.212f, .005f, .181f), printStock);
            var printCanvas = new GameObject("Harbour", typeof(Canvas), typeof(UnityEngine.UI.RawImage));
            var picture = printCanvas.GetComponent<UnityEngine.UI.RawImage>();
            cabinPrint = picture;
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
            BuildPhotoMount();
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
            PackDrivers(body, leather, caseGreen, brass, trim);

            // Keep the archive shortcut on the lower cabinet, clear of the independent call button.
            var lamp = Group("Incoming mail", transform, Vector3.zero);
            var bay = session.Window.transform;
            lamp.SetPositionAndRotation(bay.TransformPoint(1.84f, .59f, .422f), bay.rotation);
            Box(lamp, new(0, 0, -.009f), new(.73f, .139f, .032f), charcoal);
            Box(lamp, new(.313f, 0, .009f), new(.041f, .089f, .009f), signal);
            var label = Sign(lamp, "ПОЧТА    /    01", new(-.023f, 0, .014f), .545f, Gold);
            label.localRotation = Quaternion.Euler(0, 180, 0);
            mailLabel = label.GetComponentInChildren<UnityEngine.UI.Text>();
            mailbox = lamp.gameObject.AddComponent<BoxCollider>();
            mailbox.size = new(.73f, .16f, .032f);
            mailbox.gameObject.SetActive(false);
        }

        void CaseFittings(Transform body, Material trim, Material bronze, Material brass)
        {
            var piping = Paint(0x987044);
            foreach (int side in new[] { -1, 1 })
            {
                // Piping follows the inner lid. The corner guards turn over the outer edge.
                Box(lid, new(side * .316f, -.0045f, -.208f), new(.002f, .002f, .36f), piping);
                Box(lid, new(0, -.0045f, -.208f + side * .18f), new(.632f, .002f, .002f), piping);
                foreach (int end in new[] { -1, 1 })
                {
                    float z = -.208f + end * .19f;
                    Box(lid, new(side * .326f, -.005f, z), new(.054f, .005f, .039f), bronze);
                    Box(lid, new(side * .351f, .023f, z), new(.005f, .056f, .039f), bronze);
                    Disc(lid, new(side * .301f, -.005f, z), .039f, .005f, bronze);
                    Disc(lid, new(side * .302f, -.009f, z), .011f, .004f, brass);
                    Box(body, new(side * .333f, .019f, end * .209f), new(.042f, .038f, .006f), bronze);
                    Box(body, new(side * .351f, .019f, end * .19f), new(.006f, .038f, .042f), bronze);
                    Disc(body, new(side * .333f, .021f, end * .213f), .011f, .004f, brass, true);
                }
            }
            // A shallow document sleeve on the unoccupied side of the lining.
            Box(lid, new(-.162f, -.006f, -.122f), new(.26f, .003f, .131f), trim);
            Box(lid, new(-.162f, -.009f, -.184f), new(.26f, .005f, .01f), piping);
            foreach (float x in new[] { -.282f, -.042f })
                Disc(lid, new(x, -.012f, -.184f), .009f, .002f, bronze);
        }

        void PackDrivers(Transform body, Material leather, Material green, Material brass, Material trim)
        {
            var steel = Paint(0xb6b4a8);
            steel.SetFloat("_Metallic", .64f);
            steel.SetFloat("_Smoothness", .62f);
            for (int i = 0; i < 3; i++)
            {
                float x = .149f + .058f * i;
                float width = .031f + i * .002f;
                var handle = i == 1 ? green : leather;
                var tool = Group("Driver", body, new(x, .16f, 0));
                Disc(tool, new(0, 0, .079f), .007f + i * .001f, .145f, steel, true);
                Box(tool, new(0, 0, .156f), new(.009f + i * .002f, .003f, .018f), steel);
                Disc(tool, new(0, 0, -.061f), width, .112f, handle, true);
                Shape(tool, new(0, 0, -.112f), new(width, width, .056f), handle, "Sphere");
                Disc(tool, new(0, 0, -.005f), width * .84f, .017f, trim, true);
                Disc(tool, new(0, 0, .008f), .022f, .019f, brass, true);
                foreach (float z in new[] { -.102f, -.095f, -.026f })
                    Disc(tool, new(0, 0, z), width + .0015f, .003f, trim, true);
            }
            Box(body, new(.207f, .166f, .071f), new(.183f, .006f, .026f), trim);
            for (int i = 0; i < 4; i++)
                Disc(body, new(.12f + i * .058f, .17f, .071f), .009f, .004f, brass);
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
            ReleaseOcclusion();
            DisposeInk();
            GameplaySettings.ScaleChanged -= ApplyScale;
            if (harbourPrint != null) Destroy(harbourPrint);
            DisposeInterior();
            foreach (var mat in palette) Destroy(mat);
        }
    }
}
