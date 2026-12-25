using System;
using System.IO;
using System.Linq;
using BORis;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Bob's fit and range of motion in a private preview of the coastal workshop.</summary>
public sealed class BobWorkshopPreview : EditorWindow
{
    enum Shot { Quarter, Front, Side, Back, Fault, Success, Belt, Bench, Open, Inside, Drive, Gearbox }
    static readonly string[] Titles =
    {
        "С чашкой · три четверти", "Спереди", "Сбоку", "Со спины", "Обед · заедание",
        "Обед · после ремонта", "На ленте", "Верстак · игровой ракурс", "Верстак · без крышек",
        "Ременная передача", "Снятый ПР-2", "Редуктор"
    };
    static readonly string[] Loads = { "Пусто", "Чашка", "Обед" };

    sealed class View
    {
        public readonly Shot shot;
        public bool Standing => shot < Shot.Belt;
        public bool Bench => shot >= Shot.Bench;
        public int load;
        public bool fault;
        public float lift, yaw, pitch, zoom = 1;
        // A single travel value keeps the order reversible, even when scrubbing out of sequence.
        public float travel;
        public float Open => Mathf.Clamp01(travel);
        public float Removal => Mathf.Clamp01(travel - 1);
        public float Gearbox => Mathf.Clamp01(travel - 2);

        public View(Shot shot)
        {
            this.shot = shot;
            if (Standing)
            {
                load = shot is Shot.Fault or Shot.Success ? 2 : 1;
                fault = shot == Shot.Fault;
                lift = 1;
            }
            if (shot >= Shot.Open) travel = shot == Shot.Gearbox ? 3 : shot == Shot.Drive ? 2 : 1;
        }
    }

    Studio studio;
    View view;
    string error;
    bool redraw, playing, pendingLoad;
    float from, to;
    double started, changed = -1;
    RenderTexture previous;

    [MenuItem("BORis/Боб/Примерка в мастерской")]
    public static void ShowPreview()
    {
        var window = GetWindow<BobWorkshopPreview>("Боб · примерка");
        window.minSize = new Vector2(700, 475);
        if (window.studio == null) window.pendingLoad = true;
        window.Show();
    }

    void OnEnable()
    {
        EditorApplication.playModeStateChanged += OnMode;
        EditorApplication.update += Tick;
        // A restored window can be enabled before URP has rebuilt its volume profiles.
        pendingLoad = true;
    }

    void OnDisable()
    {
        EditorApplication.playModeStateChanged -= OnMode;
        EditorApplication.update -= Tick;
        CloseStudio();
    }

    void OnMode(PlayModeStateChange mode)
    {
        if (mode == PlayModeStateChange.ExitingEditMode) CloseStudio();
        if (mode == PlayModeStateChange.EnteredEditMode) pendingLoad = true;
    }

    void CloseStudio()
    {
        playing = false;
        changed = -1;
        if (previous) DestroyImmediate(previous);
        previous = null;
        studio?.Dispose();
        studio = null;
        Repaint();
    }

    void Load()
    {
        CloseStudio();
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        pendingLoad = false;
        error = null;
        view = new View(Shot.Quarter);
        try
        {
            studio = new Studio();
            redraw = true;
        }
        catch (Exception e)
        {
            error = e.Message;
            Debug.LogException(e);
        }
    }

    void Select(Shot shot)
    {
        // Retain the previous frame for a brief dissolve between two different work positions.
        if (studio.Frame.IsCreated())
        {
            if (!previous)
                previous = new RenderTexture(studio.Frame.width, studio.Frame.height, 0, studio.Frame.format)
                    { hideFlags = HideFlags.HideAndDontSave };
            Graphics.Blit(studio.Frame, previous);
            changed = EditorApplication.timeSinceStartup;
        }
        playing = false;
        view = new View(shot);
        redraw = true;
        Repaint();
    }

    void Play()
    {
        playing = !playing;
        if (!playing) return;
        started = EditorApplication.timeSinceStartup;
        from = view.Bench ? view.travel : view.lift;
        to = view.travel >= 3 ? 0 : 3;
    }

    void Tick()
    {
        if (pendingLoad && !EditorApplication.isPlayingOrWillChangePlaymode &&
            !EditorApplication.isCompiling && !EditorApplication.isUpdating)
            Load();
        if (studio == null) return;
        double now = EditorApplication.timeSinceStartup;
        if (playing)
        {
            float elapsed = (float)(now - started);
            if (view.Bench)
            {
                view.travel = Mathf.MoveTowards(from, to, elapsed / 3.2f);
                playing = view.travel != to;
            }
            else
            {
                // Lower from the current pose first. The load stays attached for the whole test.
                float lower = .72f * from;
                float t = (elapsed - lower - .15f) / 1.9f;
                view.lift = elapsed < lower ? Mathf.SmoothStep(from, 0, elapsed / lower) : Mathf.SmoothStep(0, 1, t);
                playing = t < 1;
            }
            redraw = true;
        }
        if (redraw || changed >= 0) Repaint();
    }

    void OnGUI()
    {
        if (studio == null)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                EditorGUILayout.HelpBox("Для примерки Боба выйдите из режима игры.", MessageType.Info);
            else
            {
                if (error != null) EditorGUILayout.HelpBox(error, MessageType.Error);
                if (GUILayout.Button("Открыть мастерскую")) Load();
            }
            return;
        }
        using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
        {
            int shot = (int)view.shot;
            int next = EditorGUILayout.Popup(shot, Titles, EditorStyles.toolbarPopup);
            bool Button(string title) => GUILayout.Button(title, EditorStyles.toolbarButton);
            if (Button("Назад")) next = (shot + Titles.Length - 1) % Titles.Length;
            if (Button("Далее")) next = (shot + 1) % Titles.Length;
            bool cup = Button("С чашкой");
            if (cup) next = 0;
            bool reset = Button("Сбросить");
            if (next != shot || reset || cup)
            {
                Select((Shot)next);
                GUIUtility.ExitGUI();
            }
            if (Button("Обновить"))
            {
                Load();
                GUIUtility.ExitGUI();
            }
        }

        var area = GUILayoutUtility.GetRect(0, 0, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
        CameraInput(area);
        if (Event.current.type == EventType.Repaint)
        {
            if (redraw)
            {
                redraw = false;
                studio.Render(view);
            }
            EditorGUI.DrawRect(area, new Color(.06f, .08f, .09f));
            GUI.DrawTexture(area, studio.Frame, ScaleMode.ScaleToFit, false);
            if (changed >= 0)
            {
                float t = (float)(EditorApplication.timeSinceStartup - changed) / .27f;
                var color = GUI.color;
                GUI.color = new Color(1, 1, 1, Mathf.SmoothStep(1, 0, t));
                GUI.DrawTexture(area, previous, ScaleMode.ScaleToFit);
                GUI.color = color;
                if (t >= 1) changed = -1;
            }
        }
        using (new EditorGUILayout.HorizontalScope())
        {
            if (view.Standing)
            {
                EditorGUI.BeginChangeCheck();
                view.load = GUILayout.Toolbar(view.load, Loads, GUILayout.Width(222));
                using (new EditorGUI.DisabledScope(view.load != 2))
                    view.fault = GUILayout.Toggle(view.fault, "Заедание", GUILayout.Width(92));
                if (EditorGUI.EndChangeCheck()) StopPlayback();
                Slider("Подъём", view.lift, value => view.lift = value);
                PlayButton("Поднять");
            }
            else if (view.Bench)
            {
                Slider("Крышки", view.Open, value => view.travel = value);
                Slider("ПР-2", view.Removal, value => view.travel = 1 + value);
                Slider("Редуктор", view.Gearbox, value => view.travel = 2 + value);
                PlayButton(view.travel >= 3 ? "Собрать" : "Разобрать");
            }
            else GUILayout.Label("Поднос зафиксирован для перевозки.", EditorStyles.centeredGreyMiniLabel);
        }
        GUILayout.Label("ЛКМ · вращать камеру      Колесо · приблизить      Сбросить · исходная поза и ракурс",
                        EditorStyles.centeredGreyMiniLabel);
        GUILayout.Space(4);
    }

    void StopPlayback()
    {
        playing = false;
        redraw = true;
    }

    void Slider(string title, float value, Action<float> set)
    {
        GUILayout.Label(title, GUILayout.ExpandWidth(false));
        EditorGUI.BeginChangeCheck();
        float x = GUILayout.HorizontalSlider(value, 0, 1, GUILayout.MinWidth(86));
        if (EditorGUI.EndChangeCheck())
        {
            set(x);
            StopPlayback();
        }
    }

    void PlayButton(string title)
    {
        if (GUILayout.Button(playing ? "Стоп" : title, GUILayout.Width(103))) Play();
    }

    void CameraInput(Rect area)
    {
        var e = Event.current;
        int id = GUIUtility.GetControlID(FocusType.Passive, area);
        switch (e.GetTypeForControl(id))
        {
            case EventType.MouseDown when e.button == 0 && area.Contains(e.mousePosition):
                GUIUtility.hotControl = id;
                break;
            case EventType.MouseDrag when GUIUtility.hotControl == id:
                view.yaw += .35f * e.delta.x;
                view.pitch = Mathf.Clamp(view.pitch + .3f * e.delta.y, -85, 85);
                break;
            case EventType.MouseUp when GUIUtility.hotControl == id:
                GUIUtility.hotControl = 0;
                break;
            case EventType.ScrollWheel when area.Contains(e.mousePosition):
                view.zoom = Mathf.Clamp(view.zoom * Mathf.Exp(.045f * e.delta.y), .24f, 1.42f);
                break;
            default: return;
        }
        redraw = true;
        e.Use();
    }

    sealed class Studio : IDisposable
    {
        readonly Scene scene;
        readonly BobRig rig;
        readonly Transform bench, platform, anchor;
        readonly Renderer[] occluders;
        readonly Camera camera;
        readonly float benchFov, repairTilt;
        public readonly RenderTexture Frame;

        public Studio()
        {
            scene = EditorSceneManager.OpenPreviewScene("Assets/_Project/Scenes/CoastalWorkshop.unity");
            try
            {
                var objects = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToArray();
                Transform Find(string name) => objects.First(t => t.name == name);
                bench = Find("Workbench");
                platform = Find("RobotPlatform");
                MiraWorkshopPreview.PrepareWorkshop(bench, objects);
                using var service = new SerializedObject(Find("ServiceWindow").GetComponent<ServiceWindow>());
                Find("LiftDoor").localPosition += Vector3.up * service.FindProperty("doorTravel").floatValue;

                using var work = new SerializedObject(bench.GetComponent<Workbench>());
                anchor = (Transform)work.FindProperty("cameraAnchor").objectReferenceValue;
                benchFov = work.FindProperty("inspectionFieldOfView").floatValue;
                repairTilt = work.FindProperty("repairTilt").floatValue;
                var mask = work.FindProperty("inspectionOccluders");
                occluders = Enumerable.Range(0, mask.arraySize)
                    .Select(i => mask.GetArrayElementAtIndex(i).objectReferenceValue as Renderer).Where(r => r).ToArray();

                camera = Find("PlayerCamera").GetComponent<Camera>();
                camera.enabled = false;
                camera.scene = scene;
                camera.useOcclusionCulling = false;
                camera.nearClipPlane = .02f;
                Frame = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32)
                    { hideFlags = HideFlags.HideAndDontSave };
                camera.targetTexture = Frame;
                camera.aspect = (float)Frame.width / Frame.height;
                rig = new BobRig(scene);
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        public void Render(View v)
        {
            foreach (var r in occluders) r.forceRenderingOff = v.Bench;
            bool belt = v.shot == Shot.Belt;
            var origin = belt ? platform.position : bench.TransformPoint(v.Bench ? BobRig.BenchLocal : new Vector3(2.95f, 0, 1.25f));
            var pose = belt ? platform.rotation : bench.rotation * Quaternion.Euler(v.Bench ? repairTilt : 0, 0, 0);
            rig.Apply(origin, pose, v.Bench, belt, v.lift, v.load, v.fault && v.load == 2, v.Open, v.Removal, v.Gearbox);

            var focus = origin + pose * new Vector3(-.145f, .78f, -.08f);
            float pitch = 10, yaw = 0, distance = 2.18f, fov = 46;
            switch (v.shot)
            {
                case Shot.Quarter:
                    yaw = -28;
                    pitch = 14;
                    break;
                case Shot.Side:
                    yaw = 90;
                    distance = 2.49f;
                    focus = origin + pose * new Vector3(0, .76f, -.06f);
                    pitch = 7;
                    break;
                case Shot.Back:
                    yaw = 168;
                    break;
                case Shot.Fault:
                case Shot.Success:
                    // Match framing so the change in the serving arm is easy to compare.
                    yaw = -15;
                    pitch = 15;
                    break;
                case Shot.Belt:
                    focus = origin + Vector3.up * .66f;
                    yaw = pose.eulerAngles.y;
                    pitch = 4;
                    distance = 2;
                    break;
                case Shot.Bench:
                case Shot.Open:
                    // Retain the inspection angle and give the raised head some extra room.
                    distance = 1.78f;
                    focus = anchor.position + anchor.forward * distance;
                    yaw = anchor.eulerAngles.y;
                    pitch = anchor.eulerAngles.x;
                    distance += .17f;
                    focus += Vector3.up*.065f;
                    fov = benchFov;
                    break;
                case Shot.Inside:
                    focus = origin + pose * new Vector3(0, .59f, -.14f);
                    pitch = repairTilt;
                    distance = 1.27f;
                    break;
                case Shot.Drive:
                case Shot.Gearbox:
                    focus = rig.Node("Drive").position;
                    distance = .84f;
                    if (v.shot == Shot.Gearbox) focus += pose * Vector3.left * .045f;
                    pitch = v.shot == Shot.Drive ? 65 : 75;
                    yaw = v.shot == Shot.Drive ? -12 : 0;
                    break;
            }
            v.pitch = Mathf.Clamp(v.pitch, (v.Bench ? 12 : 0) - pitch, 89 - pitch);
            var rotation = Quaternion.Euler(pitch + v.pitch, yaw + v.yaw, 0);
            camera.transform.SetPositionAndRotation(focus - rotation * Vector3.forward * distance, rotation);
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

        public void Validate(View v)
        {
            var head = rig.Node("Head");
            var tray = rig.Node("Tray");
            var drive = rig.Node("Drive");
            float height = rig.Root.InverseTransformPoint(head.position).y;
            if (!(height > .8f && height < 1.6f))
                throw new InvalidOperationException($"Bob {v.shot}: head pivot at {height:F3} m, check FBX scale and axes.");
            if (v.Standing && Vector3.Angle(Vector3.up, tray.up) > 1)
                throw new InvalidOperationException($"Bob {v.shot}: tray not level.");
            foreach (var part in new[] { head, tray, drive })
            {
                if (part != drive && v.shot >= Shot.Inside) continue;
                var p = camera.WorldToViewportPoint(part.position);
                if (!(p.z > 0 && p.x >= 0 && p.x <= 1 && p.y >= 0 && p.y <= 1))
                    throw new InvalidOperationException($"Bob {v.shot}: {part.name} pivot outside frame {p}.");
            }
            Debug.Log($"Bob {v.shot}: head {height:F3} m, tray {rig.Root.InverseTransformPoint(tray.position):F3}, " +
                      $"drive relative to workbench {bench.InverseTransformPoint(drive.position):F3}");
        }
    }

    // Batch entry point for the same presets as the window. Requires a graphics device.
    public static void Capture()
    {
        string[] args = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(args, "-bobOutput");
        if (i < 0 || i + 1 >= args.Length || !Path.IsPathRooted(args[i + 1]))
            throw new ArgumentException("Укажите полный путь к папке кадров после -bobOutput.");
        string directory = Directory.CreateDirectory(args[i + 1]).FullName;
        using var studio = new Studio();
        studio.Render(new View(Shot.Quarter)); // Warm up lighting in batch mode only.
        var frame = studio.Frame;
        var pixels = new Texture2D(frame.width, frame.height, TextureFormat.RGB24, false);
        var original = RenderTexture.active;
        try
        {
            foreach (Shot shot in Enum.GetValues(typeof(Shot)))
            {
                var preset = new View(shot);
                studio.Render(preset);
                RenderTexture.active = frame;
                pixels.ReadPixels(new Rect(0, 0, frame.width, frame.height), 0, 0);
                RenderTexture.active = original;
                File.WriteAllBytes(Path.Combine(directory, shot.ToString().ToLowerInvariant() + ".png"), pixels.EncodeToPNG());
                studio.Validate(preset);
                var center = pixels.GetPixel(frame.width / 2, frame.height / 2);
                if (Enumerable.Range(1, 9).All(n => pixels.GetPixel(frame.width * n / 10, frame.height / 2) == center))
                    throw new InvalidOperationException($"Bob {shot}: blank frame.");
            }
        }
        finally
        {
            RenderTexture.active = original;
            DestroyImmediate(pixels);
        }
    }
}
