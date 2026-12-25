using System;
using BORis;
using UnityEditor;
using UnityEngine;

/// <summary>Hands-on fitting in a private copy of C-07. No save slot or Play Mode required.</summary>
public sealed class ZhuzhaWorkshopPreview : EditorWindow
{
    enum View { Body, Bristles, Under, Repair, Drive, Hood, Drawer, Roller }
    static readonly string[] Titles =
        { "Жужа", "Ворс", "Днище", "Ремонт", "Приводы", "Купол", "Ящик", "Валик" };
    static readonly string[] Eyes = { "Взгляд", "Вниз", "Улыбка" };
    static readonly float[] BrushStops = { 0, 1f/3, 2f/3, 1 };
    static readonly float[] HoodStops = { 0, .10f, .46f, .61f, .75f, .85f, 1 };
    static readonly float[] Ends = { 0, 1 };
    static readonly string[] BrushSteps = { "Колпачок", "Винт", "Диск", "Вал" };
    static readonly string[] HoodSteps = { "Замки", "Купол", "Вилка", "Вентилятор", "Фиксаторы", "Фильтр", "Открыто" };

    readonly CleanerDrive left = new(), right = new();
    ZhuzhaStudio studio;
    ZhuzhaRig rig;
    View view;
    Vector3 focus;
    float pitch, yaw, distance, progress, target, removed, runningAngle;
    float pressure, stroke;
    bool pending, dirty, motor, pulling, closeUp, rightBrush;
    string problem;
    int eyes;
    double lastTick, lastDrag;
    Vector2 press;
    string picked;
    int held;
    bool moved;

    bool Inverted => view is View.Under or View.Repair or View.Drive or View.Roller;
    bool Service => view >= View.Repair;
    bool Snag => removed < 1;
    bool CanPull => view == View.Repair && progress >= 1;
    float[] Stops => view == View.Repair ? BrushStops : view == View.Hood ? HoodStops : Ends;

    [MenuItem("BORis/Жужа/Примерка в мастерской")]
    public static void ShowPreview()
    {
        var window = GetWindow<ZhuzhaWorkshopPreview>("Жужа · C-07");
        window.minSize = new Vector2(760, 490);
        window.Show();
        window.Focus();
    }

    void OnEnable()
    {
        pending = true;
        EditorApplication.update += Tick;
        EditorApplication.playModeStateChanged += ModeChanged;
    }

    void OnDisable()
    {
        EditorApplication.update -= Tick;
        EditorApplication.playModeStateChanged -= ModeChanged;
        CloseStudio();
    }

    void ModeChanged(PlayModeStateChange change)
    {
        if (change == PlayModeStateChange.ExitingEditMode) CloseStudio();
        if (change == PlayModeStateChange.EnteredEditMode) pending = true;
    }

    void CloseStudio()
    {
        rig?.Dispose();
        rig = null;
        studio?.Dispose();
        studio = null;
        held = 0;
    }

    void Load()
    {
        pending = false;
        CloseStudio();
        problem = null;
        try
        {
            studio = new ZhuzhaStudio();
            rig = new ZhuzhaRig(studio.Root);
            ResetPreview();
            lastTick = EditorApplication.timeSinceStartup;
        }
        catch (Exception e)
        {
            CloseStudio();
            problem = e.Message;
            Debug.LogException(e);
        }
        Repaint();
    }

    void ResetPreview()
    {
        removed = 0;
        eyes = 0;
        rightBrush = false;
        Select(View.Body);
    }

    void Rest()
    {
        held = 0;
        pressure = stroke = 0;
        rig.Bend(0, 0);
        motor = false;
        runningAngle = 0;
        left.Reset(Snag ? CleanerDrive.Fault.Snag : CleanerDrive.Fault.None);
        right.Reset(CleanerDrive.Fault.None);
        dirty = true;
    }

    void Select(View next)
    {
        // Return loose pieces to their seats before turning the chassis over.
        if (removed < 1) removed = 0;
        view = next;
        Rest();
        progress = target = 0;
        pulling = false;
        FrameView();
    }

    void FrameView()
    {
        // Camera target relative to the centre of the chassis, in metres.
        closeUp = false;
        int side = rightBrush ? -1 : 1;
        (focus, pitch, yaw, distance) = view switch
        {
            View.Bristles => (new Vector3(side*.137f,-.176f,-.247f), 12f,-28f*side,.42f),
            View.Under => (new Vector3(0,.13f,0), 81f,180f,1.26f),
            View.Repair => (new Vector3(.213f,.231f,.21f), 64f,196f,.74f),
            View.Drive => (new Vector3(0,.167f,.131f), 86f,180f,.81f),
            View.Hood => (new Vector3(0,.145f,.068f), 34f,-31f,2.07f),
            View.Drawer => (new Vector3(0,-.07f,.214f), 26f,151f,1.43f),
            View.Roller => (new Vector3(0,.154f,-.103f), 66f,165f,1.65f),
            _ => (new Vector3(0,-.056f,0), 17f,-29f,1.36f)
        };
        dirty = true;
    }

    void SetProgress(float value)
    {
        progress = target = Mathf.Clamp01(value);
        if (closeUp && !CanPull) FrameView();
        if (!CanPull && removed < 1) removed = 0;
        pulling = false;
        dirty = true;
    }

    void MoveTo(float value)
    {
        if (closeUp && value < 1) FrameView();
        pulling = false;
        if (removed < 1) removed = 0;
        target = value;
        dirty = true;
    }

    void Pull(float value)
    {
        if (!CanPull) return;
        removed = Mathf.Clamp01(value);
        if (!Snag) { pulling = false; Rest(); }
        dirty = true;
    }

    int Stage()
    {
        var stops = Stops;
        for (int i = 0; i < stops.Length; ++i)
            if (progress <= stops[i] + .0001f) return i;
        return stops.Length-1;
    }

    void Step(int direction)
    {
        int k = Stage();
        if (direction > 0 && progress < Stops[k] - .0001f) MoveTo(Stops[k]);
        else MoveTo(Stops[Mathf.Clamp(k + direction, 0, Stops.Length-1)]);
    }

    void Tick()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isUpdating || EditorApplication.isCompiling)
            return;
        if (pending) Load();
        if (studio == null) return;
        double now = EditorApplication.timeSinceStartup;
        float dt = Mathf.Clamp((float)(now-lastTick), 0, .08f);
        lastTick = now;
        if (target != progress)
        {
            float speed = view == View.Hood ? .32f : view == View.Repair ? .52f : .85f;
            progress = Mathf.MoveTowards(progress, target, speed*dt);
            dirty = true;
        }
        if (pulling) Pull(removed + dt*.45f);
        if ((pressure > 0 && held == 0) || stroke != 0)
        {
            if (held == 0) pressure = Mathf.MoveTowards(pressure, 0, dt*6);
            stroke = Mathf.MoveTowards(stroke, 0, dt*5);
            rig.Bend(pressure,stroke);
            dirty = true;
        }
        if (!Service && (motor || held != 0 || Mathf.Abs(left.Speed)+Mathf.Abs(right.Speed) > .15f ||
            left.MotorSpeed+right.MotorSpeed > 0 || (Snag && Mathf.Abs(left.Angle) > .02f)))
        {
            left.Advance(dt, held == 1, motor, false);
            right.Advance(dt, held == -1, motor, false);
            runningAngle = (runningAngle + right.MotorSpeed * dt) % 360;
            dirty = true;
        }
        if (dirty) Repaint();
    }

    void DrawModel()
    {
        float Travel(View page) => page == view ? progress : 0;
        rig.Pose(Travel(View.Repair), Travel(View.Drive), Travel(View.Hood),
                 Travel(View.Drawer), Travel(View.Roller), Inverted);
        rig.Spin(left.Angle, -right.Angle);
        rig.SetLine(removed);
        rig.SetEyes(0, eyes == 1 ? 1 : 0, eyes == 2 ? 1 : 0);
        rig.Run(runningAngle, runningAngle*4);
        studio.Render(focus, Quaternion.Euler(pitch,yaw,0), distance, Inverted);
        dirty = false;
    }

    void OnGUI()
    {
        if (studio == null)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                EditorGUILayout.HelpBox("Останови игру для примерки Жужи.", MessageType.Info);
            else if (!pending)
            {
                if (problem != null) EditorGUILayout.HelpBox(problem, MessageType.Error);
                if (GUILayout.Button("Открыть мастерскую")) pending = true;
            }
            return;
        }
        using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
        {
            var next = (View)GUILayout.Toolbar((int)view, Titles, EditorStyles.toolbarButton,
                GUILayout.Width(Mathf.Max(200,position.width-180)));
            if (view != next) Select(next);
            if (GUILayout.Button("Камера", EditorStyles.toolbarButton, GUILayout.Width(69))) FrameView();
            if (GUILayout.Button("Сбросить всё", EditorStyles.toolbarButton, GUILayout.Width(98))) ResetPreview();
        }

        var area = GUILayoutUtility.GetRect(0, 0, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
        var size = new Vector2(studio.Frame.width, studio.Frame.height);
        size *= Mathf.Min(area.width / size.x, area.height / size.y);
        var image = new Rect(area.center - size*.5f, size);
        if (Event.current.type == EventType.Repaint)
        {
            if (dirty) DrawModel();
            EditorGUI.DrawRect(area, new Color(.055f,.079f,.08f));
            GUI.DrawTexture(image, studio.Frame, ScaleMode.StretchToFill, false);
        }
        Pointer(image);
        GUILayout.Space(4);
        using (new EditorGUILayout.HorizontalScope())
        {
            GUILayout.Space(6);
            if (Service) ServiceBar();
            else RunBar();
            GUILayout.Space(6);
        }
        if (CanPull)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Space(6);
                GUILayout.Label(Snag ? "Вытянуть леску" : "Вал свободен", GUILayout.Width(117));
                EditorGUI.BeginChangeCheck();
                float pull = GUILayout.HorizontalSlider(removed, 0, 1);
                if (EditorGUI.EndChangeCheck()) { pulling = false; Pull(pull); }
                GUILayout.Label($"{Mathf.RoundToInt(removed*100)} %", GUILayout.Width(50));
                if (GUILayout.Button(pulling ? "Стоп" : Snag ? "Размотать" : "Намотать", GUILayout.Width(101)))
                {
                    if (!Snag) Pull(0);
                    else pulling = !pulling;
                }
                GUILayout.Space(6);
            }
        }
        string action = Service ? (CanPull && Snag ? "Потяни леску мышью" : "ЛКМ · снять или вернуть деталь")
            : motor ? "Останови привод для ручной пробы" : "ЛКМ · нажать на ворс и крутить";
        GUILayout.Label(action + "     ПКМ · обзор     Колесо · масштаб     Средняя кнопка · сдвиг",
            EditorStyles.centeredGreyMiniLabel);
        GUILayout.Space(4);
    }

    void RunBar()
    {
        if (GUILayout.Button(motor ? "Остановить" : "Запустить щётки", GUILayout.Width(127)))
        {
            motor = !motor;
            dirty = true;
        }
        bool jam = GUILayout.Toggle(Snag, "Леска на левом валу", GUILayout.Width(151));
        if (jam != Snag) { removed = jam ? 0 : 1; Rest(); }
        GUILayout.FlexibleSpace();
        if (view == View.Bristles)
        {
            if (GUILayout.Button(rightBrush ? "К левой щётке" : "К правой щётке", GUILayout.Width(140)))
            {
                rightBrush = !rightBrush;
                FrameView();
            }
        }
        else if (view != View.Under)
        {
            int mood = GUILayout.Toolbar(eyes, Eyes, GUILayout.Width(192));
            if (mood != eyes) { eyes = mood; dirty = true; }
        }
        if (GUILayout.Button(view == View.Under ? "На колёса" : "Перевернуть", GUILayout.Width(110)))
            Select(view == View.Under ? View.Body : View.Under);
        if (GUILayout.Button("К ремонту", GUILayout.Width(102))) Select(View.Repair);
    }

    void ServiceBar()
    {
        int step = Stage();
        string label = view == View.Repair ? BrushSteps[step] :
                       view == View.Hood ? HoodSteps[step] : Titles[(int)view];
        GUILayout.Label(label, GUILayout.Width(105));
        using (new EditorGUI.DisabledScope(progress <= 0))
            if (GUILayout.Button("Назад", GUILayout.Width(70))) Step(-1);
        EditorGUI.BeginChangeCheck();
        float value = GUILayout.HorizontalSlider(progress, 0, 1, GUILayout.MinWidth(80));
        if (EditorGUI.EndChangeCheck()) SetProgress(value);
        using (new EditorGUI.DisabledScope(progress >= 1))
            if (GUILayout.Button("Далее", GUILayout.Width(70))) Step(1);
        if (GUILayout.Button(progress != target ? "Стоп" : progress >= 1 ? "Собрать" : "Разобрать", GUILayout.Width(106)))
        {
            if (progress != target) SetProgress(progress);
            else MoveTo(progress >= 1 ? 0 : 1);
        }
        if (view == View.Repair)
        {
            using (new EditorGUI.DisabledScope(!CanPull))
                if (GUILayout.Button(closeUp ? "Общий вид" : "Вал крупно", GUILayout.Width(96)))
                    ToggleShaft();
            if (GUILayout.Button("Проверить", GUILayout.Width(96))) Select(View.Under);
        }
    }

    void ToggleShaft()
    {
        if (closeUp) { FrameView(); return; }
        focus = new Vector3(.15f,.151f,.21f);
        distance = .245f;
        pitch = 37;
        yaw = 357;
        closeUp = true;
        dirty = true;
    }

    void OnLostFocus()
    {
        held = 0;
        picked = null;
    }

    void Pointer(Rect image)
    {
        var e = Event.current;
        int id = GUIUtility.GetControlID(FocusType.Passive, image);
        var point = e.mousePosition;
        Vector2 UV(Vector2 p) => new((p.x-image.x)/image.width, 1-(p.y-image.y)/image.height);
        switch (e.GetTypeForControl(id))
        {
            case EventType.ScrollWheel when image.Contains(point):
                distance = Mathf.Clamp(distance*Mathf.Exp(e.delta.y*.055f), .15f, 2.55f);
                break;
            case EventType.MouseDown when image.Contains(point) && e.button <= 2:
                GUIUtility.hotControl = id;
                picked = e.button == 0 ? studio.Pick(UV(point)) : null;
                press = point;
                moved = false;
                lastDrag = EditorApplication.timeSinceStartup;
                if (!Service && !motor)
                {
                    held = picked switch
                    {
                        "BrushL" or "CapL" => 1,
                        "BrushR" or "CapR" => -1,
                        _ => 0
                    };
                    if (picked is "BrushL" or "BrushR")
                    {
                        rig.Touch(picked,studio.ContactPoint);
                        pressure = 1;
                        stroke = 0;
                        rig.Bend(pressure,stroke);
                    }
                }
                break;
            case EventType.MouseDrag when GUIUtility.hotControl == id:
                if ((point-press).sqrMagnitude > 9) moved = true;
                if (held != 0)
                {
                    double now = EditorApplication.timeSinceStartup;
                    float dt = Mathf.Max(.008f, (float)(now-lastDrag));
                    lastDrag = now;
                    var brush = studio.Root.Find(held > 0 ? "BrushL" : "BrushR");
                    float degrees = Sweep(brush, UV(point-e.delta), UV(point));
                    stroke = Mathf.Clamp(stroke + degrees/14, -1, 1);
                    rig.Bend(pressure,stroke);
                    (held > 0 ? left : right).Turn(degrees * held, dt);
                }
                else if (Snag && CanPull && picked is "LineL" or "SpindleL")
                {
                    pulling = false;
                    Pull(removed + e.delta.magnitude / (image.height*.65f));
                }
                else if (e.button == 2)
                {
                    float m = 2 * distance * Mathf.Tan(studio.Camera.fieldOfView * Mathf.Deg2Rad * .5f) / image.height;
                    focus += studio.Camera.transform.rotation * new Vector3(-e.delta.x,e.delta.y,0) * m;
                }
                else
                {
                    yaw += .36f * e.delta.x;
                    pitch = Mathf.Clamp(pitch + .3f * e.delta.y, 2, 89);
                }
                break;
            case EventType.MouseUp when GUIUtility.hotControl == id:
                GUIUtility.hotControl = 0;
                held = 0;
                if (!moved && e.button == 0 && image.Contains(point)) Click(picked);
                picked = null;
                break;
            default: return;
        }
        dirty = true;
        e.Use();
    }

    float Sweep(Transform brush, Vector2 start, Vector2 end)
    {
        var plane = new Plane(brush.up, brush.position);
        Vector3 Radial(Vector2 uv)
        {
            var ray = studio.Camera.ViewportPointToRay(uv);
            return plane.Raycast(ray, out var t) ? ray.GetPoint(t)-brush.position : Vector3.zero;
        }
        var a = Radial(start);
        var b = Radial(end);
        if (pitch < 30 || a.magnitude < .012f || b.magnitude < .012f)
            return (start.x-end.x)*distance*600;
        return Mathf.Clamp(Vector3.SignedAngle(a,b,brush.up), -55, 55);
    }

    void Click(string name)
    {
        if (name == null) return;
        if (view == View.Repair)
        {
            if (CanPull && name is "LineL" or "SpindleL") { if (Snag) pulling = !pulling; return; }
            int item = name switch { "CapL" => 0, "BoltL" => 1, "BrushL" => 2, _ => -1 };
            if (item >= 0) MoveTo(BrushStops[progress >= BrushStops[item+1] ? item : item+1]);
        }
        else if (Service)
        {
            if (view == View.Hood) Step(progress >= 1 ? -1 : 1);
            else MoveTo(progress >= 1 ? 0 : 1);
        }
        else if (name is "Hood" or "LatchL" or "LatchR" or "Handle") Select(View.Hood);
        else if (name is "Drawer" or "DrawerLatch") Select(View.Drawer);
        else if (name is "CoverL" or "CoverR") Select(View.Drive);
        else if (name is "Roller" or "RollerCaddy") Select(View.Roller);
        else if (name is "EyeL" or "EyeR" or "OpticL" or "OpticR") eyes = (eyes+1)%3;
    }
}
