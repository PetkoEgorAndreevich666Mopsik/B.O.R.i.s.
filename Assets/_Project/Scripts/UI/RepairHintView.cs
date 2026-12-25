using UnityEngine;
using UnityEngine.UI;

namespace BORis
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class RepairHintView : MaskableGraphic
    {
        public Transform Target { get; private set; }
        public Color Tint { get; set; } = new(.4f, .96f, .82f);
        internal bool SnapReady { get; set; }
        Camera view;
        Canvas owner;
        float padding = 16f, fallbackSize = .08f;
        RepairPart lid;
        Transform panelMesh;
        bool screw;
        readonly Vector2[] outline = new Vector2[8], socket = new Vector2[8];
        bool drawLid, drawSocket;

        protected override void Awake()
        {
            base.Awake();
            raycastTarget = false;
            canvasRenderer.SetAlpha(0f);
        }

        public void Show(Transform target, Camera camera, float border = 16f, float emptySize = .08f)
        {
            if (Target != target)
            {
                screw = target && target.TryGetComponent<ScrewFastener>(out _);
                lid = target ? target.GetComponent<RepairPart>() : null;
                panelMesh = lid && lid.Kind == RepairPartKind.Cover ? target.Find("ServicePanel") : null;
            }
            Target = target;
            view = camera;
            padding = border;
            fallbackSize = emptySize;
        }

        public void Hide()
        {
            Target = null;
            canvasRenderer.SetAlpha(0f);
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            Canvas.preWillRenderCanvases += ProjectTarget;
        }

        protected override void OnDisable()
        {
            Canvas.preWillRenderCanvases -= ProjectTarget;
            base.OnDisable();
        }

        // Use the final camera projection, including a change of aspect or render target
        // between the last input update and drawing the HUD.
        void ProjectTarget()
        {
            if (Target == null || !Target.gameObject.activeInHierarchy || view == null) { Hide(); return; }
            if (owner == null) owner = GetComponentInParent<Canvas>();
            if (owner == null) return;
            var panel = (RectTransform)owner.transform;
            Camera uiCamera = owner.renderMode == RenderMode.ScreenSpaceOverlay ? null : owner.worldCamera;
            Bounds bounds = Target.TryGetComponent(out Collider collider) ? collider.bounds : new Bounds(Target.position, Vector3.one * fallbackSize);
            if (collider == null)
            {
                bool first = true;
                foreach (var renderer in Target.GetComponentsInChildren<Renderer>())
                {
                    if (!renderer.enabled || renderer is ParticleSystemRenderer) continue;
                    if (first) { bounds = renderer.bounds; first = false; }
                    else bounds.Encapsulate(renderer.bounds);
                }
            }
            Vector2 minimum = Vector2.positiveInfinity, maximum = Vector2.negativeInfinity;
            for (int x = -1; x <= 1; x += 2)
            for (int y = -1; y <= 1; y += 2)
            for (int z = -1; z <= 1; z += 2)
            {
                Vector3 screen = view.WorldToScreenPoint(bounds.center + Vector3.Scale(bounds.extents, new Vector3(x, y, z)));
                if (screen.z <= 0f) { canvasRenderer.SetAlpha(0f); return; }
                RectTransformUtility.ScreenPointToLocalPointInRectangle(panel, screen, uiCamera, out Vector2 point);
                minimum = Vector2.Min(minimum, point);
                maximum = Vector2.Max(maximum, point);
            }
            rectTransform.anchoredPosition = (minimum + maximum) * .5f;
            rectTransform.sizeDelta = Vector2.Max(maximum - minimum + Vector2.one * padding, Vector2.one * 38f);
            drawLid = panelMesh && ProjectLid(outline,false,panel,uiCamera);
            drawSocket = drawLid && !lid.IsInstalled && ProjectLid(socket,true,panel,uiCamera);
            if (drawLid) SetVerticesDirty();
            color = new Color(Tint.r, Tint.g, Tint.b, .65f + Mathf.Sin(Time.time * 4f) * .2f);
            canvasRenderer.SetAlpha(1f);
        }

        // Bevels of Mira's trapezoidal service panel, in its own local space.
        static readonly Vector2[] rim = {
            new(-.155f,.218f),new(.155f,.218f),new(.174f,.198f),new(.235f,-.187f),
            new(.218f,-.218f),new(-.218f,-.218f),new(-.235f,-.187f),new(-.174f,.198f)
        };

        bool ProjectLid(Vector2[] points, bool installed, RectTransform canvas, Camera uiCamera)
        {
            for (int i=0;i<rim.Length;i++)
            {
                Vector3 world = panelMesh.TransformPoint(rim[i]);
                if (installed)
                    world = lid.InstallationAnchor.position + lid.InstallationAnchor.rotation *
                        (Quaternion.Inverse(Target.rotation) * (world - Target.position));
                Vector3 screen = view.WorldToScreenPoint(world);
                if (screen.z<=0) return false;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(canvas,screen,uiCamera,out var pos);
                points[i] = pos - rectTransform.anchoredPosition;
            }
            return true;
        }

        static void Stroke(VertexHelper mesh, Vector2 a, Vector2 b, Color c)
        {
            Vector2 normal = Vector2.Perpendicular(b-a).normalized;
            for (int pass=0;pass<2;pass++)
            {
                var tint = c;
                if (pass==0) tint.a *= .22f;
                var offset = normal * (pass==0 ? 4 : 1.3f);
                int k = mesh.currentVertCount;
                mesh.AddVert(a-offset,tint,Vector2.zero);
                mesh.AddVert(a+offset,tint,Vector2.zero);
                mesh.AddVert(b+offset,tint,Vector2.zero);
                mesh.AddVert(b-offset,tint,Vector2.zero);
                mesh.AddTriangle(k,k+1,k+2);
                mesh.AddTriangle(k,k+2,k+3);
            }
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect rect = rectTransform.rect;
            if (drawLid)
            {
                for (int i=0;i<outline.Length;i++)
                {
                    int next = (i+1)%outline.Length;
                    Stroke(mesh,outline[i],outline[next],color);
                    if (drawSocket) Stroke(mesh,socket[i],socket[next],new Color(1,.73f,.23f,color.a));
                }
                return;
            }
            if (screw)
            {
                float radius = Mathf.Min(rect.width,rect.height)*.42f;
                Vector2 a = Vector2.right * radius;
                for(int i=1;i<=32;i++)
                {
                    float angle = i*Mathf.PI/16;
                    Vector2 b = new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*radius;
                    Stroke(mesh,a,b,color);
                    a=b;
                }
                return;
            }
            Color fill = color; fill.a *= .09f;
            Quad(mesh, rect, fill);
            float length = SnapReady ? 19f : 14f;
            float thickness = SnapReady ? 4f : 2f;
            for (int x = -1; x <= 1; x += 2)
            for (int y = -1; y <= 1; y += 2)
            {
                float left = x < 0 ? rect.xMin : rect.xMax - length;
                float bottom = y < 0 ? rect.yMin : rect.yMax - length;
                Quad(mesh, new Rect(left, y < 0 ? rect.yMin : rect.yMax - thickness, length, thickness), color);
                Quad(mesh, new Rect(x < 0 ? rect.xMin : rect.xMax - thickness, bottom, thickness, length), color);
            }
        }

        static void Quad(VertexHelper mesh, Rect rect, Color tint)
        {
            int index = mesh.currentVertCount;
            mesh.AddVert(new Vector2(rect.xMin, rect.yMin), tint, Vector2.zero);
            mesh.AddVert(new Vector2(rect.xMin, rect.yMax), tint, Vector2.zero);
            mesh.AddVert(new Vector2(rect.xMax, rect.yMax), tint, Vector2.zero);
            mesh.AddVert(new Vector2(rect.xMax, rect.yMin), tint, Vector2.zero);
            mesh.AddTriangle(index, index + 1, index + 2);
            mesh.AddTriangle(index, index + 2, index + 3);
        }
    }
}
