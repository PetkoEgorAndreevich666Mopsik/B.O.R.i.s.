using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BORis
{
    // Only the fixed scenery built by CoastalWorkshopBuilder belongs in these groups.
    // Interactive pieces, curtain tracks and the workbench keep their own renderers.
    internal sealed class CoastalGeometry
    {
        readonly List<(GameObject item, Mesh mesh)> combinedObjects = new();
        readonly List<MeshRenderer> sources = new();
        readonly List<(Renderer renderer, ShadowCastingMode shadows)> exterior = new();
        readonly List<(Renderer renderer, ShadowCastingMode shadows)> interior = new();
        // The whole west opening including the moving leaf, with extra
        // clearance on every side for the frame and the oblique view.
        static readonly Bounds Window = new(new(1.1f, 2, 3), new(12.5f, 5, .65f));
        readonly Plane[] frustum = new Plane[6];
        readonly WorkshopOpening opening;
        readonly Transform entrance, glazing;
        bool outsideHidden, roomHidden;

        public CoastalGeometry(Transform root, WorkshopOpening opening)
        {
            this.opening = opening;
            var room = root.Find("Workshop");
            entrance = room.Find("Workshop entrance");
            glazing = room.Find("Panorama/Mullion");
            foreach (Transform section in room)
            {
                if (section.name is "Calibration station" or "Stock" or "Parts locker" or "Motor spares" or "Panorama")
                    Combine(section, false);
            }
            var coast = root.Find("Ocean frontage");
            Combine(coast.Find("Factory"), true);
            Combine(coast.Find("Landing"), true);
            RegisterExterior(coast);
            RenderPipelineManager.beginCameraRendering += BeforeRender;
        }

        // Some weather layers start disabled. The birds, fish and ships
        // start inactive. Leave enabled and activeSelf to their own clocks.
        public void RegisterExterior(Transform root)
        {
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer.forceRenderingOff || renderer.name == "Dusk") continue;
                var shadows = renderer.shadowCastingMode;
                exterior.Add((renderer, shadows));
                if (outsideHidden) SetHidden(renderer, shadows, true);
            }
        }

        void Combine(Transform section, bool outside)
        {
            // Split the long facade into local batches so frustum culling still works
            // on the balcony. The indoor groups each occupy a single shelf or cabinet.
            if (!section) return;
            var batches = new Dictionary<(Material material, ShadowCastingMode shadows, int layer,
                bool receiveShadows, Vector2Int cell), List<MeshRenderer>>();
            var lit = section.Find("Lit surfaces");
            foreach (var renderer in section.GetComponentsInChildren<MeshRenderer>())
            {
                if (!renderer.enabled || renderer.forceRenderingOff || renderer.HasPropertyBlock()
                    || renderer.isPartOfStaticBatch || renderer.lightmapIndex >= 0
                    || (lit && renderer.transform.IsChildOf(lit))
                    || renderer.GetComponentInParent<WorkshopDoor>()) continue;
                var material = renderer.sharedMaterial;
                if (!material || material.renderQueue > 2500 || renderer.sharedMaterials.Length != 1
                    || !renderer.TryGetComponent<MeshFilter>(out var filter)) continue;
                var mesh = filter.sharedMesh;
                if (!mesh || !mesh.isReadable || mesh.subMeshCount != 1) continue;
                var bounds = renderer.bounds;
                if (outside && bounds.size.magnitude > 32) continue;
                var cell = outside ? new Vector2Int(Mathf.RoundToInt(bounds.center.x / 12),
                    Mathf.RoundToInt(bounds.center.y / 12)) : Vector2Int.zero;
                var key = (material, renderer.shadowCastingMode, renderer.gameObject.layer, renderer.receiveShadows, cell);
                if (!batches.TryGetValue(key,out var group)) batches.Add(key,group = new List<MeshRenderer>());
                group.Add(renderer);
            }

            foreach (var (key, group) in batches)
            {
                if (group.Count < 2) continue;
                var parts = new CombineInstance[group.Count];
                for (int i = 0; i < parts.Length; i++)
                {
                    var source = group[i];
                    parts[i].mesh = source.GetComponent<MeshFilter>().sharedMesh;
                    parts[i].transform = section.worldToLocalMatrix * source.localToWorldMatrix;
                }
                var merged = new Mesh { name = section.name + " " + key.material.name };
                merged.CombineMeshes(parts);
                merged.UploadMeshData(true);
                var item = new GameObject(merged.name);
                item.transform.SetParent(section,false);
                item.layer = key.layer;
                item.AddComponent<MeshFilter>().sharedMesh = merged;
                var combined = item.AddComponent<MeshRenderer>();
                combined.sharedMaterial = key.material;
                combined.shadowCastingMode = key.shadows;
                combined.receiveShadows = key.receiveShadows;
                combinedObjects.Add((item, merged));
                sources.AddRange(group);
                if (!outside) interior.Add((combined,key.shadows));
                foreach (var source in group) source.enabled = false;
            }
        }

        void BeforeRender(ScriptableRenderContext context, Camera camera)
        {
            if (!opening || !opening.EntryDoor) return;
            float z = camera.transform.position.z;
            // Restore the scenery for editor and reflection cameras. Leave clearance
            // for the swinging door, curtain folds and the scripted fly-through.
            bool gameplay = camera.cameraType == CameraType.Game;
            bool corridor = gameplay && entrance && z < entrance.position.z - .35f && opening.EntryDoor.BlocksView(camera);
            bool hidden = corridor;
            if (!hidden && gameplay && glazing && z < glazing.position.z - .75f)
            {
                hidden = opening.CurtainProgress == 0;
                if (!hidden)
                {
                    GeometryUtility.CalculateFrustumPlanes(camera, frustum);
                    hidden = !GeometryUtility.TestPlanesAABB(frustum, Window);
                }
            }
            SetHidden(interior, corridor, ref roomHidden);
            SetHidden(exterior, hidden, ref outsideHidden);
        }

        static void SetHidden(List<(Renderer renderer, ShadowCastingMode shadows)> group,
            bool hide, ref bool hidden)
        {
            if (hidden == hide) return;
            hidden = hide;
            foreach (var (renderer, shadows) in group)
                if (renderer) SetHidden(renderer, shadows, hide);
        }

        static void SetHidden(Renderer renderer, ShadowCastingMode shadows, bool hide)
        {
            if (shadows == ShadowCastingMode.Off) renderer.forceRenderingOff = hide;
            else renderer.shadowCastingMode = hide ? ShadowCastingMode.ShadowsOnly : shadows;
        }

        public void Dispose()
        {
            RenderPipelineManager.beginCameraRendering -= BeforeRender;
            SetHidden(exterior, false, ref outsideHidden);
            SetHidden(interior, false, ref roomHidden);
            foreach (var source in sources)
                if (source) source.enabled = true;
            foreach (var (item, mesh) in combinedObjects)
            {
                Object.Destroy(mesh);
                if (item) Object.Destroy(item);
            }
        }
    }
}
