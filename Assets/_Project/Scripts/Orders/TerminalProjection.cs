using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace BORis
{
    sealed class TerminalProjection
    {
        const int PreviewLayer = 31;
        readonly Camera camera;
        readonly Transform stage;
        readonly Material material;
        readonly RenderTexture texture;
        readonly RawImage image;
        readonly bool amber;
        Transform model, source;
        readonly Transform turntable;

        public TerminalProjection(Transform parent, RawImage image, bool amber = false)
        {
            this.image = image;
            this.amber = amber;
            stage = new GameObject("Terminal projection stage").transform;
            stage.SetParent(parent);
            stage.position = new Vector3(5000f, 1000f, 0f);
            turntable = new GameObject("Projection turntable").transform;
            turntable.SetParent(stage, false);
            var drag = new EventTrigger.Entry { eventID = EventTriggerType.Drag };
            drag.callback.AddListener(Rotate);
            image.gameObject.AddComponent<EventTrigger>().triggers.Add(drag);
            texture = new RenderTexture(384, 384, 16) { name = "Terminal projection", antiAliasing = 2 };
            image.texture = texture;
            camera = new GameObject("Terminal projection camera").AddComponent<Camera>();
            camera.transform.SetParent(stage, false);
            camera.transform.localPosition = amber ? new Vector3(1.16f, .7f, -2.55f) : new Vector3(1.5f, 1.05f, -2.4f);
            camera.transform.LookAt(stage.position, Vector3.up);
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = amber ? new Color(.18f, .078f, .022f, 0) : new Color(.022f, .065f, .088f);
            camera.cullingMask = 1 << PreviewLayer;
            camera.orthographic = true;
            camera.orthographicSize = amber ? .62f : .68f;
            camera.nearClipPlane = .1f;
            camera.farClipPlane = 8f;
            camera.targetTexture = texture;
            camera.enabled = false;
            material = new Material(Resources.Load<Shader>("TerminalProjection"));
        }

        // Keep eyes and dark faceplates distinct when converting the visitor to a monochrome signal.
        static void TintPreview(MeshRenderer original, MeshRenderer copy, int count)
        {
            var slots = original.sharedMaterials;
            var pixels = new MaterialPropertyBlock();
            for (int i = 0; i < count && i < slots.Length; i++)
            {
                var source = slots[i];
                if (!source) continue;
                float value = source.HasProperty("_BaseColor") ? source.GetColor("_BaseColor").linear.grayscale : .5f;
                bool lit = source.HasProperty("_EmissionColor") && source.GetColor("_EmissionColor").maxColorComponent > .25f;
                var tint = lit ? new Color(1.8f, 1.2f, .58f) : new Color(1, .43f, .065f) * (.034f + value);
                pixels.SetVector("_Phosphor", tint);
                copy.SetPropertyBlock(pixels, i);
            }
        }

        void Rotate(BaseEventData data)
        {
            if (Time.timeScale == 0 || data is not PointerEventData pointer || pointer.button != PointerEventData.InputButton.Left) return;
            RectTransform rect = image.rectTransform;
            float width = rect.rect.width * rect.lossyScale.x;
            Turn(pointer.delta.x / Mathf.Max(1f, width));
        }

        public void Turn(float fraction) =>
            turntable.Rotate(Vector3.up, -270f * fraction * GameplaySettings.TurnMultiplier, Space.World);

        public void Freeze() => camera.enabled = false;

        public void Show(Transform target)
        {
            if (target == null) { Hide(); return; }
            image.enabled = true;
            camera.enabled = true;
            if (source == target) return;
            source = target;
            if (model != null)
            {
                model.gameObject.SetActive(false);
                Object.Destroy(model.gameObject);
            }
            turntable.localRotation = Quaternion.identity;
            model = new GameObject("Projection model").transform;
            model.SetParent(turntable, false);
            Bounds bounds = default;
            bool hasMesh = false;
            var robot = target.GetComponent<RobotRepair>();
            bool spare = target.TryGetComponent<RepairPart>(out _);
            foreach (MeshFilter filter in target.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh == null || !filter.TryGetComponent(out MeshRenderer renderer) || !renderer.enabled)
                    continue;
                if (spare && filter.GetComponentInParent<ScrewFastener>(true) != null) continue;
                Transform part = filter.transform;
                while (part != target && part.parent != target && part.gameObject.activeSelf) part = part.parent;
                if (part != target && !part.gameObject.activeSelf) continue;
                // Match the body carried on the belt. Tray items share the robot prefab.
                if (robot != null && part != robot.InspectionPivot &&
                    (!part.TryGetComponent(out RepairPart component) || !component.IsInstalled)) continue;

                var copy = new GameObject("Projection mesh") { layer = PreviewLayer };
                copy.transform.SetParent(model, false);
                Matrix4x4 pose = target.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                copy.transform.localPosition = pose.GetColumn(3);
                copy.transform.localRotation = pose.rotation;
                copy.transform.localScale = pose.lossyScale;
                copy.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                var surface = copy.AddComponent<MeshRenderer>();
                var materials = new Material[filter.sharedMesh.subMeshCount];
                System.Array.Fill(materials, material);
                surface.sharedMaterials = materials;
                if (amber) TintPreview(renderer, surface, materials.Length);
                surface.shadowCastingMode = ShadowCastingMode.Off;
                surface.receiveShadows = false;
                if (hasMesh) bounds.Encapsulate(surface.bounds);
                else bounds = surface.bounds;
                hasMesh = true;
            }

            if (hasMesh)
            {
                float scale = 1f / Mathf.Max(.001f, Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z));
                model.localPosition = (stage.position - bounds.center) * scale;
                model.localScale = Vector3.one * scale;
                turntable.localRotation = Quaternion.Euler(0, robot != null ? -10f : 8f, 0);
            }
        }

        public void Hide()
        {
            if (image != null) image.enabled = false;
            if (camera != null) camera.enabled = false;
        }

        public void Dispose()
        {
            if (camera != null) camera.targetTexture = null;
            if (image != null) image.texture = null;
            texture.Release();
            Object.Destroy(texture);
            Object.Destroy(material);
            if (stage != null) Object.Destroy(stage.gameObject);
        }
    }
}
