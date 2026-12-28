#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace BORis
{
    public sealed partial class BorisLife
    {
        readonly List<Object> owned = new();
        Material cream, dark, rubber, steel, enamel, jade, brass, flex, lens, glow, amber;
        Mesh box, ball, drum, rounded, fingerShell;
        Font font;
        static readonly Vector3 CameraRest = new(0,1.64f,-5);

        static Transform Child(Transform parent, string label, Vector3 position)
        {
            var t = new GameObject(label).transform;
            t.SetParent(parent, false);
            t.localPosition = position;
            return t;
        }

        Material Paint(string hex, float metal = .05f, float sheen = .39f, float light = 0)
        {
            ColorUtility.TryParseHtmlString("#" + hex, out var color);
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = color };
            mat.SetFloat("_Metallic", metal);
            mat.SetFloat("_Smoothness", sheen);
            if (light > 0)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", color.linear * light);
            }
            owned.Add(mat);
            return mat;
        }

        Transform Piece(Transform root, string label, Vector3 at, Vector3 size, Material finish, Mesh mesh = null)
        {
            var t = Child(root, label, at);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh ? mesh : box;
            t.gameObject.AddComponent<MeshRenderer>().sharedMaterial = finish;
            t.localScale = size;
            return t;
        }

        Transform Disc(Transform root, string label, Vector3 at, float diameter, float depth, Material finish)
        {
            var t = Piece(root, label, at, new(diameter, depth, diameter), finish, drum);
            t.localRotation = Quaternion.Euler(90, 0, 0);
            return t;
        }

        // Use a wider fillet for enamel castings and a rounded tip on each digit.
        Mesh Housing(float radius = .08f, float taper = 0)
        {
            var v = new List<Vector3>();
            var normals = new List<Vector3>();
            var triangles = new List<int>();
            float coreSize = .5f - radius;
            float[] stops = { -.5f, -.5f + .4f*radius, -.5f + .72f*radius, -coreSize,
                coreSize, .5f - .72f*radius, .5f - .4f*radius, .5f };
            foreach (Vector3 n in new[] { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back })
            {
                var u = n.y == 0 ? Vector3.up : Vector3.right;
                var w = Vector3.Cross(n, u);
                int first = v.Count;
                for (int j = 0; j < stops.Length; j++)
                for (int i = 0; i < stops.Length; i++)
                {
                    var p = n * .5f + u * stops[i] + w * stops[j];
                    var core = Vector3.Max(-coreSize * Vector3.one, Vector3.Min(coreSize * Vector3.one, p));
                    var normal = (p - core).normalized;
                    var point = core + radius * normal;
                    float scale = 1 + taper * point.y;
                    normal.y -= taper * (normal.x*point.x + normal.z*point.z) / scale;
                    v.Add(new(point.x*scale, point.y, point.z*scale));
                    normals.Add(normal.normalized);
                    if (i == 0 || j == 0) continue;
                    int b = first + j * stops.Length + i, a = b - stops.Length;
                    triangles.AddRange(new[] { a - 1, a, b, a - 1, b, b - 1 });
                }
            }
            var mesh = new Mesh { name = "Enamel radius" };
            mesh.SetVertices(v);
            mesh.SetNormals(normals);
            mesh.SetTriangles(triangles, 0);
            owned.Add(mesh);
            return mesh;
        }

        Mesh UnitMesh(string name)
        {
            var mesh = Instantiate(Resources.GetBuiltinResource<Mesh>(name));
            var vertices = mesh.vertices;
            float scale = 1 / mesh.bounds.size.x;
            for (int i = 0; i < vertices.Length; i++) vertices[i] *= scale;
            mesh.vertices = vertices;
            mesh.RecalculateBounds();
            owned.Add(mesh);
            return mesh;
        }

        void BuildStage()
        {
            box = Housing(.115f);
            rounded = Housing(.26f);
            fingerShell = Housing(.40f);
            drum = UnitMesh("Cylinder.fbx");
            ball = UnitMesh("Sphere.fbx");
            cream = Paint("F8E2BC", .12f, .52f);
            dark = Paint("26393F", .42f);
            rubber = Paint("142227", 0, .17f);
            steel = Paint("92A9A3", .53f);
            enamel = Paint("D74118", .19f, .48f);
            jade = Paint("158988", .29f, .52f);
            brass = Paint("F3A727", .30f, .6f);
            flex = Paint("FFB440", .09f, .34f, .78f);
            lens = Paint("071C24", .17f, .71f);
            glow = Paint("39E9F2", .1f, .44f, 1.5f);
            amber = Paint("FFAA48", .1f, .4f, 1.3f);

            view = Child(transform, "Working camera", CameraRest).gameObject.AddComponent<Camera>();
            view.tag = "MainCamera";
            view.transform.LookAt(new Vector3(0, 1.043f, 0));
            frontView = view.transform.localRotation;
            view.orthographic = true;
            view.orthographicSize = 1.23f;
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = new Color(.065f, .118f, .135f);
            view.gameObject.AddComponent<AudioListener>();
            var key = Child(transform, "Bench lamp", default).gameObject.AddComponent<Light>();
            key.type = LightType.Directional;
            key.transform.rotation = Quaternion.Euler(44, 32, 0);
            key.color = new Color(1, .92f, .81f);
            key.intensity = 1.45f;
            key.shadows = LightShadows.Soft;
            key.shadowBias = .012f;
            var fill = Child(transform, "Window", new(2, 2.4f, -1.15f)).gameObject.AddComponent<Light>();
            fill.color = new Color(.51f, .84f, 1);
            fill.intensity = 6;
            fill.range = 4;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.46f, .51f, .53f);

            var wall = Paint("243F46", 0, .18f);
            var mat = Paint("285553", 0, .16f);
            Piece(transform, "Workshop wall", new(0, 1, 1), new(12, 6, .2f), wall);
            Piece(transform, "Bench", new(0, -.08f, 0), new(11, .16f, 4), mat);
            Piece(transform, "Back stop", new(0, .08f, .8f), new(12, .16f, .15f), dark);
            var strip = Paint("FFDE96", 0, .2f, .62f);
            for (int s = -1; s <= 1; s += 2)
            {
                Piece(transform, "Upright", new(2.05f * s, 1, .79f), new(.15f, 4, .16f), dark);
                Piece(transform, "Lamp shade", new(1.72f * s, 2.208f, .76f), new(2, .1f, .23f), dark);
                Piece(transform, "Strip", new(1.72f * s, 2.150f, .75f), new(1.83f, .026f, .17f), strip);
                for (int i = 0; i < 9; i++)
                    Piece(transform, "Bench mark", new((.065f + i * .083f) * s, .001f, -.65f),
                        new(.008f, .003f, i % 4 == 0 ? .17f : .08f), steel);
            }
        }

        void BuildControls()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var hud = new GameObject("Bench controls", typeof(Canvas), typeof(CanvasScaler));
            hud.transform.SetParent(transform, false);
            var canvas = hud.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = hud.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new(1280, 720);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            Text Label(Transform parent, string title, float x, float y, float width, int size, bool button = false)
            {
                RectTransform Rect(Transform owner, string name, Vector2 offset)
                {
                    var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
                    r.SetParent(owner, false);
                    r.sizeDelta = new(width, 44);
                    r.anchoredPosition = offset;
                    return r;
                }
                var slot = Rect(parent, title, new(x, y));
                if (button)
                {
                    slot.gameObject.AddComponent<Image>().color = new Color(.04f, .11f, .13f, .86f);
                    slot = Rect(slot, "Label", default);
                }
                var t = slot.gameObject.AddComponent<Text>();
                t.font = font;
                t.fontSize = size;
                t.text = title;
                t.alignment = TextAnchor.MiddleCenter;
                t.color = button ? new(.77f, .95f, .91f) : new(1, .9f, .69f);
                t.gameObject.AddComponent<Shadow>().effectDistance = new(1, -1);
                return t;
            }

            var root = hud.transform;
            leftPlug = Label(root, "Left plug", -424, 196, 264, 19, true);
            rightPlug = Label(root, "Right plug", 424, 196, 264, 19, true);
            sourceButton = Label(root, "Power source", -485, -218, 210, 17, true);
            branchButton = Label(root, "Head branch", 490, -218, 210, 17, true);
            inputPlug = Label(root, "Main plug", -270, 320, 250, 19, true);
            serviceSwitch = Label(root, "Service", 270, 320, 250, 19, true);
            handTest = Label(root, "Test hands", 0, 320, 270, 19, true);
            leftCall = Label(root, "←   Окликнуть слева", -424, 245, 264, 20, true).rectTransform.parent as RectTransform;
            rightCall = Label(root, "Окликнуть справа   →", 424, 245, 264, 20, true).rectTransform.parent as RectTransform;
            subtitle = Label(root, "Voice", 0, 140, 370, 25);
            keyLeft = Label(root, "Pack and controller", -444, 74, 340, 17, true);
            keyRight = Label(root, "Lines", 444, 74, 340, 17, true);
            foreach (var text in new[] {keyLeft,keyRight})
            {
                text.rectTransform.sizeDelta = new(334,82);
                ((RectTransform)text.transform.parent).sizeDelta = new(340,82);
            }
            detailHint = Label(root, "Inspect", 444, 14, 390, 17);
            keyLeft.color = keyRight.color = new(.77f,.92f,.87f);
            hint = Label(root, "Action", 0, -321, 586, 20);
            var back = new GameObject("Inspection caption",typeof(RectTransform),typeof(Image));
            back.transform.SetParent(root,false);
            back.transform.SetSiblingIndex(hint.transform.GetSiblingIndex());
            var rect = (RectTransform)back.transform;
            rect.sizeDelta = new(358,40);
            rect.anchoredPosition = hint.rectTransform.anchoredPosition;
            inspectionBackdrop = back.GetComponent<Image>();
            inspectionBackdrop.color = new(.04f,.11f,.13f,.9f);
            inspectionBackdrop.raycastTarget = false;
            mode = Label(root, "Input", -485, -321, 210, 18, true);
            wideLabel = Label(root, "1  Кисть А", -540, -269, 100, 17, true);
            slimLabel = Label(root, "2  Кисть Б", -430, -269, 100, 17, true);
            doorLabel = Label(root, "C   Под крышкой", 490, -269, 210, 17, true);
            sound = Label(root, "Audio", 512, -321, 164, 18, true);
            restart = Label(root, "R   Заново", 378, -321, 100, 17, true).rectTransform.parent as RectTransform;
        }

        void OnDestroy()
        {
            foreach (var obj in owned) Destroy(obj);
        }
    }
}
#endif
