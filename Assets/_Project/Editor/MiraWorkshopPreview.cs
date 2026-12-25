using System;
using System.IO;
using System.Linq;
using BORis;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

// This window never enters Play Mode. All changes are confined to an isolated copy of the workshop.
public sealed class MiraWorkshopPreview : EditorWindow
{
    enum Shot { Quarter, Floor, Back, Wave, Box, Belt, Bench, Open, Inside, Module, Shoulder, Coolant }
    static readonly string[] Titles =
    {
        "В мастерской · три четверти", "Спереди", "Со спины", "Приветствие", "С коробкой",
        "У окна приёма", "Верстак · игровой ракурс", "Верстак · крышка в лотке",
        "Под крышкой", "Левый блок", "Левое плечо", "Фильтр и обдув"
    };

    sealed class View
    {
        public Shot shot;
        public float wave, box, opening, module, shoulder, cooling, yaw, tilt, zoom = 1;
        public bool Bench => shot >= Shot.Bench;

        public View(Shot shot)
        {
            this.shot = shot;
            if (shot == Shot.Wave) wave = 1;
            if (shot == Shot.Box) box = 1;
            if (shot is Shot.Open or Shot.Inside or Shot.Module) opening = 1;
            if (shot == Shot.Module) module = 1;
            if (shot == Shot.Shoulder) shoulder = 1;
            if (shot == Shot.Coolant) opening = cooling = 1;
        }
    }

    Studio studio;
    View view;
    Image image;
    DropdownField presets;
    Slider wave, box, opening, module, shoulder, cooling;
    bool redraw;

    [MenuItem("BORis/Мира/Примерка в мастерской")]
    public static void ShowPreview()
    {
        var window = GetWindow<MiraWorkshopPreview>("Мира · примерка");
        window.minSize = new Vector2(660, 450);
        window.Show();
    }

    void OnEnable() => EditorApplication.playModeStateChanged += ModeChanged;

    void OnDisable()
    {
        EditorApplication.playModeStateChanged -= ModeChanged;
        Release();
    }

    void ModeChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.ExitingEditMode || state == PlayModeStateChange.EnteredEditMode)
            CreateGUI();
    }

    void Release()
    {
        redraw = false;
        if (image != null) image.image = null;
        studio?.Dispose();
        studio = null;
        rootVisualElement.Clear();
    }

    public void CreateGUI()
    {
        Release();
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            rootVisualElement.Add(new Label("Для примерки Миры выйдите из режима игры."));
            return;
        }
        try
        {
            studio = new Studio();
            var bar = Row();
            bar.Add(new Label("МИРА") { style = { unityFontStyleAndWeight = FontStyle.Bold, marginRight = 10 } });
            presets = new DropdownField(Titles.ToList(), 0);
            presets.style.flexGrow = 1;
            presets.RegisterValueChangedCallback(e => SelectShot((Shot)Array.IndexOf(Titles, e.newValue)));
            bar.Add(presets);
            bar.Add(new Button(() => Step(-1)) { text = "Назад" });
            bar.Add(new Button(() => Step(1)) { text = "Далее" });
            bar.Add(new Button(() => SelectShot(view.shot)) { text = "Сбросить" });
            bar.Add(new Button(CreateGUI) { text = "Обновить", tooltip = "Заново загрузить модель и мастерскую" });

            image = new Image { image = studio.Frame, scaleMode = ScaleMode.ScaleToFit };
            image.style.flexGrow = 1;
            image.style.flexBasis = 0;
            image.style.minHeight = 0;
            image.style.backgroundColor = new Color(.07f, .09f, .09f);
            rootVisualElement.Add(image);
            image.RegisterCallback<PointerDownEvent>(e =>
            {
                if (e.button == 0) image.CapturePointer(e.pointerId);
            });
            image.RegisterCallback<PointerMoveEvent>(e =>
            {
                if (!image.HasPointerCapture(e.pointerId)) return;
                view.yaw += e.deltaPosition.x * .35f;
                view.tilt += e.deltaPosition.y * .3f;
                redraw = true;
            });
            image.RegisterCallback<PointerUpEvent>(e => image.ReleasePointer(e.pointerId));
            image.RegisterCallback<WheelEvent>(e =>
            {
                view.zoom = Mathf.Clamp(view.zoom * Mathf.Exp(.045f * e.delta.y), .32f, 1.5f);
                redraw = true;
                e.StopPropagation();
            });

            var poses = Row();
            wave = Control("Взмах", x => { view.wave = x; view.box = 0; });
            box = Control("Коробка", x => { view.box = x; view.wave = 0; });
            opening = Control("Крышка", x => { view.opening = x; if (x < 1) view.module = 0; });
            module = Control("Блок", x => { view.module = x; if (x > 0) view.opening = 1; });
            shoulder = Control("Плечо", x => view.shoulder = x);
            cooling = Control("Снять фильтр и накладку", x => view.cooling = x);
            cooling.labelElement.style.width = 190;
            Slider Control(string label, Action<float> change)
            {
                var slider = new Slider(label, 0f, 1f);
                slider.style.flexGrow = 1;
                slider.style.flexBasis = 0;
                slider.labelElement.style.minWidth = 60;
                slider.labelElement.style.width = 60;
                slider.RegisterValueChangedCallback(e => { change(e.newValue); Sync(); });
                poses.Add(slider);
                return slider;
            }

            var hint = new Label("ЛКМ · вращать камеру       Колесо · приблизить       Сбросить · вернуть исходную позу и ракурс");
            hint.style.unityTextAlign = TextAnchor.MiddleCenter;
            hint.style.marginBottom = 6;
            rootVisualElement.Add(hint);
            SelectShot(Shot.Quarter);
        }
        catch (Exception e)
        {
            Release();
            rootVisualElement.Add(new Label("Не удалось открыть примерку. " + e.Message));
            rootVisualElement.Add(new Button(CreateGUI) { text = "Повторить" });
            Debug.LogException(e);
        }
    }

    VisualElement Row()
    {
        var row = new VisualElement();
        row.style.flexDirection = FlexDirection.Row;
        row.style.alignItems = Align.Center;
        row.style.height = 34;
        row.style.paddingLeft = row.style.paddingRight = 8;
        rootVisualElement.Add(row);
        return row;
    }

    void Step(int delta) => SelectShot((Shot)(((int)view.shot + delta + Titles.Length) % Titles.Length));

    void SelectShot(Shot shot)
    {
        view = new View(shot);
        presets.SetValueWithoutNotify(Titles[(int)shot]);
        bool floor = shot < Shot.Belt;
        wave.style.display = box.style.display = floor ? DisplayStyle.Flex : DisplayStyle.None;
        opening.style.display = module.style.display = shoulder.style.display =
            view.Bench && shot != Shot.Coolant ? DisplayStyle.Flex : DisplayStyle.None;
        cooling.style.display = shot == Shot.Coolant ? DisplayStyle.Flex : DisplayStyle.None;
        wave.parent.style.display = shot == Shot.Belt ? DisplayStyle.None : DisplayStyle.Flex;
        Sync();
    }

    void Sync()
    {
        wave.SetValueWithoutNotify(view.wave);
        box.SetValueWithoutNotify(view.box);
        opening.SetValueWithoutNotify(view.opening);
        module.SetValueWithoutNotify(view.module);
        shoulder.SetValueWithoutNotify(view.shoulder);
        cooling.SetValueWithoutNotify(view.cooling);
        redraw = true;
    }

    // Coalesce all pointer events into one render. Keep the existing texture while idle.
    void Update()
    {
        if (!redraw || studio == null) return;
        redraw = false;
        studio.Render(view);
        image.MarkDirtyRepaint();
        Repaint();
    }

    public static void Capture()
    {
        string folder = Environment.GetEnvironmentVariable("MIRA_FIT_EVIDENCE");
        if (string.IsNullOrWhiteSpace(folder) || !Path.IsPathRooted(folder))
            throw new ArgumentException("Задайте полный путь к папке в MIRA_FIT_EVIDENCE.");
        Directory.CreateDirectory(folder);
        using var capture = new Studio();
        var frame = capture.Frame;
        var pixels = new Texture2D(frame.width, frame.height, TextureFormat.RGB24, false);
        var previous = RenderTexture.active;
        try
        {
            foreach (Shot shot in Enum.GetValues(typeof(Shot)))
            {
                capture.Render(new View(shot));
                RenderTexture.active = frame;
                pixels.ReadPixels(new Rect(0, 0, frame.width, frame.height), 0, 0);
                RenderTexture.active = previous;
                File.WriteAllBytes(Path.Combine(folder, shot.ToString().ToLowerInvariant() + ".png"), pixels.EncodeToPNG());
            }
        }
        finally
        {
            RenderTexture.active = previous;
            DestroyImmediate(pixels);
        }
    }

    internal static void PrepareWorkshop(Transform bench, Transform[] objects) => Studio.PrepareWorkshop(bench, objects);

    sealed class Studio : IDisposable
    {
        readonly Scene scene;
        readonly MiraRig rig;
        readonly Transform bench, platform, cameraAnchor;
        readonly Renderer[] occluders;
        readonly Camera camera;
        readonly float benchFov, benchTilt;
        public readonly RenderTexture Frame;

        public Studio()
        {
            scene = EditorSceneManager.OpenPreviewScene("Assets/_Project/Scenes/CoastalWorkshop.unity");
            try
            {
                // Look up objects only inside this scene, even if the user has CoastalWorkshop open.
                var objects = scene.GetRootGameObjects().SelectMany(x => x.GetComponentsInChildren<Transform>(true)).ToArray();
                Transform Find(string name) => objects.First(t => t.name == name);
                bench = Find("Workbench");
                platform = Find("RobotPlatform");
                using var settings = new SerializedObject(bench.GetComponent<Workbench>());
                cameraAnchor = (Transform)settings.FindProperty("cameraAnchor").objectReferenceValue;
                benchFov = settings.FindProperty("inspectionFieldOfView").floatValue;
                benchTilt = settings.FindProperty("repairTilt").floatValue;
                var masks = settings.FindProperty("inspectionOccluders");
                occluders = Enumerable.Range(0, masks.arraySize)
                    .Select(i => (Renderer)masks.GetArrayElementAtIndex(i).objectReferenceValue).Where(r => r).ToArray();

                PrepareWorkshop(bench, objects);
                using var service = new SerializedObject(Find("ServiceWindow").GetComponent<ServiceWindow>());
                Find("LiftDoor").localPosition += Vector3.up * service.FindProperty("doorTravel").floatValue;

                camera = Find("PlayerCamera").GetComponent<Camera>();
                camera.enabled = false;
                camera.scene = scene;
                camera.nearClipPlane = .025f;
                camera.useOcclusionCulling = false;
                Frame = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32)
                    { hideFlags = HideFlags.HideAndDontSave };
                camera.targetTexture = Frame;
                camera.aspect = (float)Frame.width / Frame.height;
                rig = new MiraRig(scene);
                // Prime the URP lighting and shader variants before the first visible frame.
                Render(new View(Shot.Quarter));
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        internal static void PrepareWorkshop(Transform bench, Transform[] objects)
        {
            // Preserve the two original trays and all workshop tools. The old rig owns the trays.
            foreach (Transform child in bench.Find("RobotPrototype"))
                child.gameObject.SetActive(child.name == "CoverTray" || child.name == "ScrewTray");
            bench.Find("RobotPrototype/CoverTray/BlenderTray/CoverTrayModel/BlenderMesh")
                .GetComponent<MeshRenderer>().enabled = true;
            bench.Find("SolderingStationPreview").gameObject.SetActive(false);
            foreach (var t in objects)
                if (t.TryGetComponent<Canvas>(out var ui)) ui.enabled = false;
            var opening = objects.First(t => t.name == "Workshop opening");
            opening.gameObject.SetActive(true);
            using var settings = new SerializedObject(opening.GetComponent<WorkshopOpening>());
            var curtains = settings.FindProperty("curtains");
            for (int i = 0; i < curtains.arraySize; ++i)
            {
                var part = curtains.GetArrayElementAtIndex(i);
                var panel = (Transform)part.FindPropertyRelative("panel").objectReferenceValue;
                var p = panel.localPosition;
                p.z = part.FindPropertyRelative("openZ").floatValue;
                panel.localPosition = p;
                panel.localScale = new Vector3(1, 1, part.FindPropertyRelative("openWidth").floatValue);
            }
            var daylight = (Light)settings.FindProperty("daylight").objectReferenceValue;
            daylight.intensity = settings.FindProperty("daylightIntensity").floatValue;
            daylight.enabled = true;
        }

        public void Render(View v)
        {
            foreach (var r in occluders) r.forceRenderingOff = v.Bench;

            var origin = bench.TransformPoint(2.95f, 0, 1.25f);
            var pose = bench.rotation;
            if (v.Bench)
            {
                origin = bench.TransformPoint(MiraRig.BenchLocal);
                pose = bench.rotation * Quaternion.Euler(benchTilt, 0, 0);
            }
            else if (v.shot == Shot.Belt)
            {
                origin = platform.position;
                pose = platform.rotation;
            }
            rig.Apply(origin, pose, v.wave, v.box, v.opening, v.module, v.shoulder, v.cooling);

            Vector3 focus = origin + Vector3.up * .60f;
            float pitch = 12, yaw = 0, distance = 2.13f, fov = 39;
            switch (v.shot)
            {
                case Shot.Quarter:
                    yaw = -32;
                    pitch = 15;
                    break;
                case Shot.Back:
                    yaw = 158;
                    break;
                case Shot.Wave:
                    focus += new Vector3(.09f, .09f, 0);
                    yaw = -19;
                    distance = 2.5f;
                    break;
                case Shot.Box:
                    focus.z -= .14f;
                    yaw = -29;
                    distance = 2.35f;
                    pitch = 18;
                    break;
                case Shot.Belt:
                    yaw = platform.eulerAngles.y;
                    distance = 1.87f;
                    pitch = 3;
                    fov = 47;
                    break;
                case Shot.Bench:
                case Shot.Open:
                    distance = 1.78f;
                    focus = cameraAnchor.position + cameraAnchor.forward * distance;
                    yaw = cameraAnchor.eulerAngles.y;
                    pitch = cameraAnchor.eulerAngles.x;
                    fov = benchFov;
                    break;
                case Shot.Inside:
                    focus = origin + pose * new Vector3(0, .61f, -.17f);
                    pitch = benchTilt;
                    distance = 1.20f;
                    break;
                case Shot.Module:
                    focus = origin + pose * new Vector3(.08f, .60f, -.25f);
                    pitch = 48;
                    yaw = -35;
                    distance = 1.02f;
                    break;
                case Shot.Coolant:
                    focus = origin + new Vector3(-.47f,.14f,.56f);
                    pitch = 63;
                    distance = 1.95f;
                    break;
                case Shot.Shoulder:
                    focus = origin + pose * new Vector3(.50f, .835f, .045f);
                    pitch = 14;
                    yaw = -74;
                    distance = 1.06f;
                    break;
            }

            var orientation = Quaternion.Euler(Mathf.Clamp(pitch + v.tilt, v.Bench ? 7 : 0, 89), yaw + v.yaw, 0);
            camera.transform.SetPositionAndRotation(focus - orientation * Vector3.forward * distance, orientation);
            camera.fieldOfView = fov * v.zoom;
            camera.Render();
        }

        public void Dispose()
        {
            if (camera) camera.targetTexture = null;
            if (Frame) DestroyImmediate(Frame);
            rig?.Dispose();
            if (scene.IsValid()) EditorSceneManager.ClosePreviewScene(scene);
        }
    }
}
