using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BORis
{
    // One view through the plane of C-07. Only draw the large shapes which
    // read in the glass. No second camera, post processing, shadows or ocean.
    [DisallowMultipleComponent]
    internal sealed class CoastReflection : MonoBehaviour
    {
        static readonly int Image = Shader.PropertyToID("_BorisReflection");
        static readonly int Region = Shader.PropertyToID("_BorisReflectionRect");
        static readonly int Mirror = Shader.PropertyToID("_BorisVirtualEye");
        static readonly int Paint = Shader.PropertyToID("_BorisReflectionPaint");
        static readonly int BaseTint = Shader.PropertyToID("_BaseColor");
        static readonly int Circuits = Shader.PropertyToID("_BorisRoom");
        static readonly Bounds Glazing = new(new(1.1f, 1.95f, 2.92f), new(9.6f, 3.8f, .22f));
        readonly Plane[] planes = new Plane[6];
        readonly List<(MeshRenderer model, int part, Color paint)> pieces = new();
        int furnishings;
        WorkshopSession session;
        CoastalWeather weather;
        RobotRepair boris;
        BorisWalk walk;
        Material overridePaint;
        RenderTexture image;
        CommandBuffer buffer;

        void Awake()
        {
            weather = GetComponent<CoastalWeather>();
            foreach (var root in gameObject.scene.GetRootGameObjects())
            {
                if (root.TryGetComponent<WorkshopSession>(out var owner)) session = owner;
                if (!root.TryGetComponent<Workbench>(out var bench)) continue;
                foreach (var r in bench.GetComponentsInChildren<MeshRenderer>(true))
                    if (r.name == "BlenderMesh" && r.transform.parent.name is "WorkbenchModel"
                        or "SolderingStationModel" or "ToolRackModel" or "DriveStandModel") Include(r);
            }
            var room = GetComponentInChildren<WorkshopFurnishing>(true);
            if (room)
                foreach (Transform unit in room.transform)
                    if (unit.name is "Stock · stores" or "Calibration · equipment" or "Workbench · oak and oxide"
                        or "Extraction bench · steel shutters") Include(unit.GetComponent<MeshRenderer>());
            furnishings = pieces.Count;
        }

        void Include(MeshRenderer model)
        {
            if (!model || !model.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh) return;
            var materials = model.sharedMaterials;
            int count = Mathf.Min(materials.Length, filter.sharedMesh.subMeshCount);
            for (int i = 0; i < count; ++i)
            {
                var m = materials[i];
                if (!m || m.renderQueue > 2500) continue;
                var tint = m.HasProperty(BaseTint) ? m.GetColor(BaseTint).linear : Color.gray;
                // The cyan lenses occupy only a few texels in this pass.
                tint.a = m.name.StartsWith("BR_CyanEyes") ? 1 : 0;
                pieces.Add((model, i, tint));
            }
        }

        void TrackCompanion()
        {
            var robot = session.Companion;
            if (!robot && session.IsIntroductionPending) robot = session.ActiveRobot ?? session.VisitorRobot;
            if (ReferenceEquals(robot, boris) && (!boris || boris.Walk == walk)) return;
            pieces.RemoveRange(furnishings, pieces.Count - furnishings);
            boris = robot;
            if (!boris || !boris.InspectionPivot) return;
            walk = boris.Walk;
            // The body moves between the counter and bench. The detachable
            // limbs start on a separate rack and keep the same renderers.
            foreach (var r in boris.InspectionPivot.GetComponentsInChildren<MeshRenderer>(true))
                if (r.name == "BlenderMesh" || r.transform.parent.name is "RobotBodyModel" or "RobotHeadModel"
                    or "RobotHeadVisual" or "RobotBaseVisual" || r.name is "RobotHeadVisual" or "RobotBaseVisual") Include(r);
            foreach (var socket in boris.GetComponentsInChildren<BorisMount>(true))
                if (socket.Part)
                    foreach (var r in socket.Part.GetComponentsInChildren<MeshRenderer>(true))
                        if (r.name is "Link" or "Hip" or "Thigh" or "Shin" or "Bearing" or "Shoe" or "Knee") Include(r);
        }

        void OnEnable() => RenderPipelineManager.beginCameraRendering += Draw;

        void Draw(ScriptableRenderContext context, Camera camera)
        {
            Shader.SetGlobalVector(Region, Vector4.zero);
            if (!weather || !weather.isActiveAndEnabled || weather.Night <= .12f ||
                !session || !session.IsProgressReady || camera.cameraType != CameraType.Game) return;
            var lighting = Shader.GetGlobalVector(Circuits);
            var eye = camera.transform.position;
            float distance = 3 - eye.z;
            if (distance < .04f || lighting.z <= 0 || lighting.x + lighting.y <= 0) return;
            GeometryUtility.CalculateFrustumPlanes(camera, planes);
            if (!GeometryUtility.TestPlanesAABB(planes, Glazing)) return;

            if (!image)
            {
                overridePaint = new Material(Resources.Load<Shader>("CoastReflection"));
                image = new RenderTexture(512, 208, 16, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear)
                {
                    name = "C-07 • отражение мастерской", filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp
                };
                buffer = new CommandBuffer { name = image.name };
            }
            TrackCompanion();
            // Concentrate the texels on the visible glass at close range.
            float w = Mathf.Min(5, 1.8f * distance);
            float h = .4f * w;
            Vector4 crop = new(Mathf.Clamp(eye.x, -3.9f+w, 6.1f-w),
                Mathf.Clamp(eye.y, h, 4-h), 1/w, 1/h);
            Shader.SetGlobalVector(Region, crop);
            Shader.SetGlobalTexture(Image, image);
            buffer.Clear();
            buffer.SetRenderTarget(image);
            buffer.ClearRenderTarget(true, true, Color.clear);
            buffer.SetGlobalVector(Mirror, new Vector4(eye.x, eye.y, 3+distance, distance));
            foreach (var (model, part, paint) in pieces)
            {
                if (!model || !model.enabled || model.forceRenderingOff || !model.gameObject.activeInHierarchy ||
                    model.shadowCastingMode == ShadowCastingMode.ShadowsOnly) continue;
                buffer.SetGlobalVector(Paint, paint);
                buffer.DrawRenderer(model, overridePaint, part, 0);
            }
            buffer.SetRenderTarget(BuiltinRenderTextureType.CameraTarget);
            context.ExecuteCommandBuffer(buffer);
        }

        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= Draw;
            Shader.SetGlobalVector(Region, Vector4.zero);
            Shader.SetGlobalTexture(Image, null);
            buffer?.Release();
            buffer = null;
            if (image) { image.Release(); Destroy(image); image = null; }
            if (overridePaint) Destroy(overridePaint);
        }
    }
}
