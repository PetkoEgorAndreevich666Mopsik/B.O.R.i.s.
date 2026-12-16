using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace BORis
{
    public sealed class CleanerBenchView : MonoBehaviour
    {
        const float Spacing = 1.61f, BrushZ = -.93f, MotorZ = 1.65f, ParkX = 4.56f;
        sealed class Side
        {
            public float sign, lift;
            public Transform head, motor, roller, lower, upper, beltMark, bearing;
        }

        readonly List<Material> palette = new();
        readonly Side left = new() { sign = -1 }, right = new() { sign = 1 };
        CleanerDrive leftDrive;
        CleanerSound sound;
        Mesh sand;
        MeshRenderer sandRenderer;
        // One moving mesh for both bands of test sand. Each grain has four corners.
        const int PerSide = 135;
        readonly Vector3[] grains = new Vector3[PerSide * 8];
        float travel;
        Camera eye;
        Text number, hint, status, shortcuts;
        Transform floor, knot;
        LineRenderer line;
        Material mat, shadow, ink, enamel, alloy, amber, ivory, twine;
        Vector3 tip;
        public bool Moving => left.lift is > 0 and < 1 || right.lift is > 0 and < 1;

        public void Build(CleanerDrive first)
        {
            leftDrive = first;
            eye = Group(transform, "Inspection").gameObject.AddComponent<Camera>();
            eye.orthographic = true;
            eye.depth = 2;
            eye.clearFlags = CameraClearFlags.SolidColor;
            eye.backgroundColor = new(.05f, .1f, .11f);
            eye.transform.rotation = Quaternion.Euler(68, 0, 0);
            eye.transform.position = -eye.transform.forward * 9 - eye.transform.up * .14f;
            eye.farClipPlane = 18;
            var sun = Group(transform, "Bench lamp").gameObject.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(49, 143, 0);
            sun.color = new(1f, .94f, .83f);
            sun.intensity = 1.45f;
            sun.shadows = LightShadows.Soft;

            mat = Paint(0x153634);
            shadow = Paint(0x0a1415);
            ink = Paint(0x1e2d30);
            enamel = Paint(0x34796f);
            alloy = Paint(0x9da8a2, .36f);
            amber = Paint(0xf1a043);
            ivory = Paint(0xe1d4b6);
            twine = Paint(0xff6a22);
            twine.EnableKeyword("_EMISSION");
            twine.SetColor("_EmissionColor", new Color(.6f, .074f, .015f));
            Box(transform, new(0, -.29f, 0), new(36, .1f, 19), mat);
            Box(transform, new(0, -.17f, 0), new(6.52f, .15f, 5.13f), shadow);
            Box(transform, new(0, -.08f, 0), new(6.43f, .14f, 5f), enamel);
            floor = Group(transform, "Test surface");
            Box(floor, Vector3.zero, new(6.19f, .1f, 2.91f), ink);
            for (int i = -23; i <= 23; i++)
                Box(floor, new(i * .13f, .061f, 0), new(.068f, .02f, 2.77f), shadow);
            BuildSand();
            for (int i = -3; i <= 3; i++)
                Box(transform, new(i * .112f, .015f, MotorZ), new(.072f, .022f, .54f), shadow);
            BuildSide(left);
            BuildSide(right);

            knot = Disc(transform, Vector3.zero, .087f, .055f, amber);
            line = Group(transform, "Nylon").gameObject.AddComponent<LineRenderer>();
            line.generateLightingData = true;
            line.sharedMaterial = twine;
            line.widthMultiplier = .049f;
            line.numCapVertices = 4;
            line.positionCount = 92;
            sound = new CleanerSound(gameObject);
            BuildLabels();
        }

        void BuildSand()
        {
            var layer = Group(floor, "Sand");
            sand = new Mesh { name = "Cleaner test sand" };
            sand.MarkDynamic();
            var triangles = new int[PerSide * 12];
            var normals = new Vector3[grains.Length];
            for (int i = 0; i < grains.Length; i++) normals[i] = Vector3.up;
            for (int i = 0; i < PerSide * 2; i++)
            {
                int point = i * 4, face = i * 6;
                triangles[face] = triangles[face + 3] = point;
                triangles[face + 1] = point + 1;
                triangles[face + 2] = triangles[face + 4] = point + 2;
                triangles[face + 5] = point + 3;
            }
            sand.vertices = grains;
            sand.normals = normals;
            sand.triangles = triangles;
            sand.bounds = new Bounds(Vector3.zero, new Vector3(6.2f, .5f, 3));
            layer.gameObject.AddComponent<MeshFilter>().sharedMesh = sand;
            sandRenderer = layer.gameObject.AddComponent<MeshRenderer>();
            sandRenderer.sharedMaterial = Paint(0xffc77c);
            sandRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // The stream follows measured brush speed, not the case ID. A spinning
        // brush clears it where the stream meets the outer ring of bristles.
        void Feed(int first, float sign, float speed)
        {
            float sweep = Mathf.InverseLerp(61, 195, Mathf.Abs(speed));
            for (int i = 0; i < PerSide; i++)
            {
                float distance = Mathf.Repeat(travel + i * 2.72f / PerSide, 2.72f);
                float x = (Spacing + .93f) * sign + .13f * Mathf.Sin(i * 17.7f);
                float cleared = Mathf.Clamp01((distance - .48f) / .43f) * sweep;
                float size = (.013f + .012f * (i % 3)) * (1 - cleared);
                if (distance > travel) size = 0;
                x += cleared * .19f;
                var center = new Vector3(x, .083f, 1.36f - distance);
                int index = (first + i) * 4;
                grains[index] = center + Vector3.left * size;
                grains[index + 1] = center + Vector3.forward * size;
                grains[index + 2] = center + Vector3.right * size;
                grains[index + 3] = center + Vector3.back * size;
            }
        }

        void BuildSide(Side side)
        {
            float sign = side.sign, x = Spacing * sign;
            for (int i = 0; i <= 24; i++)
                Box(transform, new(sign * (3.49f + .10f * i), -.228f, 2.15f),
                    new(.016f, .012f, i % 5 == 0 ? .174f : .084f), enamel);
            for (int i = 0; i < 4; i++)
            {
                Vector3 at = new(sign * (i % 2 == 0 ? 3.015f : .194f), .029f, i > 1 ? .719f : 2.264f);
                Disc(transform, at, .091f, .052f, ink);
                Disc(transform, at + Vector3.up * .034f, .068f, .037f, alloy);
                Box(transform, at + Vector3.up * .058f, new(.118f, .013f, .027f), shadow)
                    .localRotation = Quaternion.Euler(0, i * 47f + 21f, 0);
            }
            float pad = ParkX * sign;
            Disc(transform, new(pad, -.196f, BrushZ), 1.42f, .066f, shadow);
            Disc(transform, new(ParkX * sign, -.15f, BrushZ), 1.33f, .037f, mat);
            for (int i = 0; i < 12; i++)
            {
                var rot = Quaternion.Euler(0, 30 * i, 0);
                Box(transform, new Vector3(pad, -.124f, BrushZ) + rot * new Vector3(0, 0, 1.26f),
                    new(.032f, .014f, .113f), enamel).localRotation = rot;
            }
            Box(transform, new(pad, -.117f, BrushZ), new(.034f, .017f, .43f), enamel);
            Box(transform, new(pad, -.117f, BrushZ), new(.43f, .017f, .034f), enamel);
            Disc(transform, new(x, .075f, MotorZ), .661f, .15f, ink);
            Disc(transform, new(x, .182f, MotorZ), .574f, .08f, alloy);
            side.motor = Group(transform, "Motor");
            side.motor.localPosition = new(x, .29f, MotorZ);
            Disc(side.motor, Vector3.zero, .409f, .155f, shadow);
            Disc(side.motor, new(0, .081f, 0), .351f, .04f, enamel);
            Disc(side.motor, new(0, .113f, 0), .147f, .046f, alloy);
            Box(side.motor, new(0, .117f, .25f), new(.114f, .023f, .209f), amber);
            Box(side.motor, new(0, .14f, 0), new(.2f, .014f, .028f), shadow);
            float mid = .765f;
            Box(transform, new(x - sign * .393f, .275f, .36f), new(.083f, .124f, MotorZ - BrushZ), shadow);
            side.beltMark = Box(transform, Vector3.zero, new(.086f, .016f, .057f), ivory);
            side.upper = Box(transform, Vector3.zero, Vector3.one, shadow);
            side.lower = Box(transform, Vector3.zero, Vector3.one, shadow);
            Box(transform, new(x + sign * .421f, .183f, mid), new(.843f, .081f, .162f), ink);
            Box(transform, new(x + sign * .421f, .231f, mid), new(.708f, .022f, .066f), alloy);
            side.roller = Group(transform, "Tensioner");
            side.roller.localPosition = new(x + sign * .24f, .291f, mid);
            Disc(side.roller, Vector3.zero, .185f, .143f, shadow);
            Disc(side.roller, new(0, .1f, 0), .139f, .062f, amber);
            Disc(side.roller, new(0, .14f, 0), .059f, .04f, alloy);

            Disc(transform, new(x, .245f, BrushZ), .429f, .17f, shadow);
            side.bearing = Group(transform, "Shaft");
            side.bearing.localPosition = new(x, .342f, BrushZ);
            Disc(side.bearing, Vector3.zero, .345f, .075f, alloy);
            Disc(side.bearing, new(0, .101f, 0), .162f, .15f, ink);
            Disc(side.bearing, new(0, .188f, 0), .106f, .066f, alloy);
            Box(side.bearing, new(0, .224f, 0), new(.165f, .017f, .036f), shadow);
            side.head = Group(transform, "Brush");
            Disc(side.head, Vector3.zero, .872f, .18f, shadow);
            Disc(side.head, new(0, .104f, 0), .837f, .105f, ivory);
            Disc(side.head, new(0, .16f, 0), .728f, .06f, enamel);
            Disc(side.head, new(0, .206f, 0), .365f, .11f, ink);
            Disc(side.head, new(0, .27f, 0), .279f, .082f, amber);
            Disc(side.head, new(0, .313f, 0), .169f, .035f, alloy);
            Box(side.head, new(0, .338f, 0), new(.248f, .018f, .046f), ink);
            Box(side.head, new(0, .204f, .61f), new(.153f, .025f, .469f), amber);
            for (int i = 0; i < 40; i++)
            {
                var yaw = Quaternion.Euler(0, i * 9, 0);
                bool stripe = i < 3 || i == 39;
                var row = Box(side.head, yaw * new Vector3(0, -.065f, 1.017f),
                    new(.133f, .155f, .609f), stripe ? ink : i % 4 == 0 ? alloy : ivory);
                row.localRotation = yaw * Quaternion.Euler(23, 13, 0);
                Box(side.head, yaw * new Vector3(.035f, .025f, 1.031f),
                    new(.053f, .036f, .59f), stripe ? amber : i % 4 == 0 ? ivory : alloy)
                    .localRotation = yaw * Quaternion.Euler(22, 15, 0);
                if (i % 10 == 5)
                    Disc(side.head, yaw * new Vector3(0, .194f, .55f), .051f, .032f, alloy);
            }
        }

        public void ResetPose(bool second)
        {
            // Leave room for the two status fields above the rollers.
            var scale = number.canvas.GetComponent<CanvasScaler>();
            scale.referenceResolution = new Vector2(1280, 720) * (100f / Mathf.Min(GameplaySettings.UiScale, 104));
            sound.Reset();
            left.lift = right.lift = 0;
            travel = 0;
            number.text = second ? "ПРОБА   02" : "ПРОБА   01";
            floor.localPosition = new(0, .047f, -.94f);
        }

        public void Draw(CleanerDrive a, CleanerDrive b, bool powered, bool loaded, float pull, Vector2 stroke,
            CleanerDrive held, float roller, string prompt, float dt)
        {
            eye.orthographicSize = Mathf.Max(3.6f, 6.2f / eye.aspect);
            DrawSide(left, a, held == a ? roller : 0, dt);
            DrawSide(right, b, held == b ? roller : 0, dt);
            floor.localPosition = Vector3.MoveTowards(floor.localPosition, new Vector3(0, loaded ? .158f : .047f, -.94f), dt * .69f);
            sandRenderer.enabled = loaded;
            if (loaded)
            {
                travel += dt * 2.25f;
                Feed(0, -1, a.Speed);
                Feed(PerSide, 1, b.Speed);
                sand.SetVertices(grains, 0, grains.Length, UnityEngine.Rendering.MeshUpdateFlags.DontRecalculateBounds);
            }
            else travel = 0;
            line.enabled = a.Condition == CleanerDrive.Fault.Snag && left.lift > .32f;
            knot.gameObject.SetActive(line.enabled);
            if (line.enabled)
            {
                var shaft = new Vector3(-Spacing, .425f, BrushZ);
                for (int i = 0; i <= 90; i++)
                {
                    float t = i / 90f;
                    float angle = (t - 1f) * (1 - pull) * 30f;
                    line.SetPosition(i, shaft + new Vector3(Mathf.Sin(angle) * .197f, .08f * t, -Mathf.Cos(angle) * .197f));
                }
                left.bearing.localRotation = Quaternion.Euler(0, pull * -360, 0);
                tip = shaft + new Vector3(.379f, .155f, -.704f);
                var offset = stroke * UnitPerPixel;
                tip += new Vector3(offset.x, 0, offset.y / eye.transform.up.z);
                knot.position = tip;
                line.SetPosition(91, tip);
            }
            hint.text = prompt;
            shortcuts.text = !RepairHUD.ShowControlHints ? "" : held == null
                ? "Пробел   Привод      /      N   Нагрузка      /      Tab   Другая проба      /      R   Сначала      /      Esc   В меню"
                : SettingsMenu.ToggleHoldEnabled ? "ЛКМ   Завершить жест      /      Esc   Отменить"
                : "Отпустите ЛКМ, чтобы закончить      /      Esc   Отменить";
            status.text = loaded ? "ПОД НАГРУЗКОЙ" : powered ? "ХОЛОСТОЙ ХОД" : "ПРИВОД ОТКЛЮЧЁН";
            sound.Draw(a, b, loaded, pull, dt);
        }

        void DrawSide(Side side, CleanerDrive drive, float pull, float dt)
        {
            float sign = side.sign, x = Spacing * sign;
            side.lift = Mathf.MoveTowards(side.lift, drive.Parked ? 1 : 0, dt * 2.4f);
            float t = Mathf.SmoothStep(0, 1, side.lift);
            side.head.localPosition = new(Mathf.Lerp(x, sign * ParkX, t), .433f - .227f * t + Mathf.Sin(t * Mathf.PI) * .71f, BrushZ);
            side.head.localRotation = Quaternion.Euler(0, drive.Angle, 0);
            side.motor.localRotation = Quaternion.Euler(0, drive.PulleyAngle, 0);
            side.bearing.localRotation = side.head.localRotation;
            side.beltMark.localPosition = new(x - sign * .393f, .347f, BrushZ +
                Mathf.Repeat(sign * drive.PulleyAngle * Mathf.Deg2Rad * .399f + 1.68f, MotorZ - BrushZ));
            float tension = drive.Tensioned ? 1 : pull;
            var point = new Vector3(x + sign * (.24f + .32f * tension), .291f, .765f);
            side.roller.localPosition = point;
            point.x += sign * .185f;
            Belt(side.upper, point, new(x + sign * .396f, .291f, MotorZ));
            Belt(side.lower, point, new(x + sign * .396f, .291f, BrushZ));
        }

        static void Belt(Transform part, Vector3 a, Vector3 b)
        {
            part.localPosition = (a + b) / 2;
            part.localRotation = Quaternion.LookRotation(b - a);
            part.localScale = new(.083f, .124f, Vector3.Distance(a, b) + .044f);
        }

        Side Find(CleanerDrive drive) => drive == leftDrive ? left : right;
        public bool IsLeft(Vector2 point) => point.x < eye.pixelWidth * .5f;
        float UnitPerPixel => 2 * eye.orthographicSize / eye.pixelHeight;
        public float Tension(CleanerDrive drive, float dx) => Mathf.Clamp01(dx * UnitPerPixel * Find(drive).sign / .32f);
        public float Unwind(Vector2 start, Vector2 current)
        {
            var shaft = left.bearing.position;
            return Mathf.Clamp01((Offset(current, shaft).magnitude - Offset(start, shaft).magnitude) / 1.22f);
        }
        Vector2 Offset(Vector2 point, Vector3 centre)
        {
            var offset = (point - (Vector2)eye.WorldToScreenPoint(centre)) * UnitPerPixel;
            offset.y /= eye.transform.up.z;
            return offset;
        }
        public bool OnBrush(CleanerDrive drive, Vector2 point, out bool cap)
        {
            var pivot = Find(drive).head.position;
            cap = Offset(point, pivot + Vector3.up * .27f).magnitude < .34f;
            return Offset(point, pivot).magnitude < 1.334f;
        }
        public bool OnRoller(CleanerDrive drive, Vector2 point) =>
            Offset(point, Find(drive).roller.position + Vector3.up * .09f).magnitude < .224f;
        public bool OnLine(Vector2 point) => line.enabled && Offset(point, tip).magnitude < .266f;
        public float Sweep(CleanerDrive drive, Vector2 previous, Vector2 current)
        {
            Vector3 centre = Find(drive).head.position;
            var a = Offset(previous, centre);
            var b = Offset(current, centre);
            return a.magnitude < .18f || b.magnitude < .18f ? 0 : Vector2.SignedAngle(b, a);
        }

        static Transform Group(Transform parent, string name)
        {
            var obj = new GameObject(name).transform;
            obj.SetParent(parent, false);
            return obj;
        }

        Material Paint(int rgb, float metal = .08f)
        {
            var paint = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            paint.color = new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
            paint.SetFloat("_Metallic", metal);
            paint.SetFloat("_Smoothness", .32f);
            palette.Add(paint);
            return paint;
        }

        void OnDestroy()
        {
            sound?.Dispose();
            if (sand != null) Destroy(sand);
            foreach (var paint in palette) Destroy(paint);
        }

        static Transform Box(Transform parent, Vector3 position, Vector3 size, Material paint)
            => Shape(parent, "Cube", position, size, paint);
        static Transform Disc(Transform parent, Vector3 position, float radius, float height, Material paint)
            => Shape(parent, "Cylinder", position, new(radius * 2, height, radius * 2), paint);
        static Transform Shape(Transform parent, string kind, Vector3 position, Vector3 size, Material paint)
        {
            var part = Group(parent, kind);
            part.localPosition = position;
            var mesh = Resources.GetBuiltinResource<Mesh>(kind + ".fbx");
            // The built-in FBX and CreatePrimitive use different cylinder diameters.
            Vector3 span = mesh.bounds.size;
            part.localScale = new(size.x / span.x, size.y / span.y, size.z / span.z);
            part.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            part.gameObject.AddComponent<MeshRenderer>().sharedMaterial = paint;
            return part;
        }

        internal static Text Label(Transform parent, string value, int size, Vector2 bounds)
        {
            var text = new GameObject("Label", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            text.transform.SetParent(parent, false);
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = size;
            text.text = value;
            text.rectTransform.sizeDelta = bounds;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = new(.96f, .91f, .81f);
            text.raycastTarget = false;
            return text;
        }

        void BuildLabels()
        {
            var sheet = new GameObject("Bench labels", typeof(Canvas), typeof(CanvasScaler)).GetComponent<Canvas>();
            sheet.transform.SetParent(transform, false);
            sheet.renderMode = RenderMode.ScreenSpaceOverlay;
            var scale = sheet.GetComponent<CanvasScaler>();
            scale.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scale.referenceResolution = new(1280, 720);
            scale.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            Text Caption(string value, int size, Vector2 point, float width)
            {
                var title = Label(sheet.transform, value, size, new(width, 46));
                title.rectTransform.anchoredPosition = point;
                return title;
            }
            number = Caption("", 18, new(-485, 306), 250);
            number.color = new(1f, .737f, .36f);
            Caption("«После меня остаётся полоса песка»", 25, new(0, 306), 600);
            status = Caption("", 18, new(485, 306), 250);
            hint = Caption("", 20, new(0, -267), 1130);
            shortcuts = Caption("", 17, new(0, -315), 1180);
        }
    }
}
