using System;
using System.Linq;
using BORis;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>Private C-07 workbench. The scene, materials and camera belong only to this preview.</summary>
internal sealed class ZhuzhaStudio : IDisposable
{
    const string Model = "Assets/_Project/Art/Models/ZhuzhaFit.fbx";
    const float HalfHeight = .235f;
    readonly Scene scene;
    readonly Vector3 mat;
    readonly ZhuzhaDisplay display;
    public Transform Root { get; }
    public Camera Camera { get; }
    public RenderTexture Frame { get; }
    public Vector3 ContactPoint { get; private set; }

    public ZhuzhaStudio()
    {
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(Model);
        if (!source) throw new InvalidOperationException("Не найдена модель Жужи в " + Model);
        scene = EditorSceneManager.OpenPreviewScene("Assets/_Project/Scenes/CoastalWorkshop.unity");
        try
        {
            var objects = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToArray();
            Transform Find(string name) => objects.First(t => t.name == name);
            var bench = Find("Workbench");
            MiraWorkshopPreview.PrepareWorkshop(bench, objects);
            // The screw tray blocks the low camera and clips the extended drawer.
            bench.Find("RobotPrototype/ScrewTray").gameObject.SetActive(false);
            using var work = new SerializedObject(bench.GetComponent<Workbench>());
            var occluders = work.FindProperty("inspectionOccluders");
            for (int i = 0; i < occluders.arraySize; i++)
                if (occluders.GetArrayElementAtIndex(i).objectReferenceValue is Renderer r)
                    r.forceRenderingOff = true;
            mat = bench.Find("ServiceMat").TransformPoint(0, .5f, .04f);

            Camera = Find("PlayerCamera").GetComponent<Camera>();
            Camera.enabled = false;
            Camera.scene = scene;
            Camera.useOcclusionCulling = false;
            Camera.nearClipPlane = .008f;
            Camera.fieldOfView = 36;
            var data = Camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.antialiasingQuality = AntialiasingQuality.High;
            Frame = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32)
                { hideFlags = HideFlags.HideAndDontSave };
            Camera.targetTexture = Frame;
            Camera.aspect = (float)Frame.width / Frame.height;

            Root = ((GameObject)Object.Instantiate(source, scene)).transform;
            display = new ZhuzhaDisplay(Root);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public void Render(Vector3 localTarget, Quaternion orbit, float distance, bool inverted)
    {
        var flip = inverted ? Quaternion.Euler(180, 0, 0) : Quaternion.identity;
        var center = mat + Vector3.up * (HalfHeight + (inverted ? .025f : 0));
        Root.SetPositionAndRotation(center - flip * Vector3.up * HalfHeight, flip);
        display.Ground(mat, Quaternion.identity, inverted);
        Camera.transform.SetPositionAndRotation(center + localTarget + orbit * Vector3.back * distance, orbit);
        Camera.Render();
    }

    public string Pick(Vector2 uv)
    {
        string picked = display.Pick(Camera.ViewportPointToRay(uv), out var point);
        ContactPoint = point;
        return picked;
    }

    public void Dispose()
    {
        if (Camera) Camera.targetTexture = null;
        if (Frame) Object.DestroyImmediate(Frame);
        display?.Dispose();
        if (scene.IsValid()) EditorSceneManager.ClosePreviewScene(scene);
    }
}
