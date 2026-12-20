using UnityEngine;

namespace BORis
{
    public sealed partial class MiraBench
    {
        enum Part { None, Bolt, Cover, Plug, Block, Socket, Pad, Test }
        Material mat;

        void BuildMat()
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(.16f,.26f,.26f) };
            void Piece(string label, Vector3 centre, Vector3 size, Color color)
            {
                var piece = GameObject.CreatePrimitive(PrimitiveType.Cube);
                piece.name = label;
                piece.GetComponent<Collider>().enabled = false;
                piece.transform.SetParent(transform, false);
                piece.transform.localPosition = centre;
                piece.transform.localScale = size;
                var surface = piece.GetComponent<Renderer>();
                surface.sharedMaterial = mat;
                var tint = new MaterialPropertyBlock();
                tint.SetColor("_BaseColor", color);
                surface.SetPropertyBlock(tint);
            }
            Piece("Коврик", new Vector3(1.028f,1.113f,.28f), new Vector3(.61f,.024f,.41f), new Color(.37f,.52f,.48f));
            for (int i = 2; i < 5; ++i)
                Piece("Ложе", transform.InverseTransformPoint(slots[i].position) - Vector3.up*.05f,
                    new Vector3(.147f,.012f,.335f), new Color(.12f,.23f,.23f));
        }

        void CameraPose()
        {
            // Keep the grip area in frame even on narrow Game tabs. The test backs out
            // from the chest so the fingertips remain visible throughout the stroke.
            float near = zoom;
            Vector3 centre = Vector3.Lerp(transform.TransformPoint(0,1.44f,-.045f),
                rig.Root.TransformPoint(0,.56f,-.16f), near);
            centre = Vector3.Lerp(centre, transform.TransformPoint(0,1.82f,.11f), testView);
            float distance = Mathf.Lerp(Mathf.Lerp(2.41f, 1.05f, near), 2.23f, testView);
            distance *= Mathf.Max(1, Mathf.Lerp(1.39f, .95f, near) / view.aspect);
            var angle = transform.rotation * Quaternion.Euler(Mathf.Lerp(63 + pitch, 52, testView),
                yaw * (1-testView), 0);
            view.transform.SetPositionAndRotation(centre - angle * Vector3.forward * distance, angle);
            view.fieldOfView = 49;
        }

        // Ray against the working face of each part, in metres. Narrow handles have
        // a minimum screen tolerance. No colliders from the story robot take part.
        bool Face(Pose pose, float width, float height, float depth = 0)
        {
            var ray = view.ScreenPointToRay(pointer);
            var origin = pose.position - pose.forward * depth;
            if (!new Plane(pose.forward, origin).Raycast(ray, out float distance)) return false;
            Vector3 d = ray.GetPoint(distance) - origin;
            float pad = 14 * PointerScale * distance / view.pixelHeight;
            return Mathf.Abs(Vector3.Dot(d,pose.right)) < Mathf.Max(width, pad)
                && Mathf.Abs(Vector3.Dot(d,pose.up)) < Mathf.Max(height, pad);
        }

        (Part, int) Pick()
        {
            if (!State.Open)
            {
                for (int i = 0; i < 4; ++i)
                    if (Face(seated[i], .043f, .043f, .011f)) return (Part.Bolt,i);
            }
            else
            {
                for (int i = 0; i < 2; ++i)
                    if (Face(new Pose(plugs[i].position, plugs[i].rotation), .043f, .042f, .008f)) return (Part.Plug,i);
            }
            var lid = rig.Node("Cover");
            if (Face(new Pose(lid.position,lid.rotation), .21f, .222f)) return (Part.Cover,0);
            for (int i = State.Open ? 0 : 2; i < slots.Length; ++i)
                if (Face(slots[i], i < 2 ? .064f : .077f, .144f, .047f))
                    return (State.At(i) >= 0 ? Part.Block : i < 2 ? Part.Socket : Part.Pad, i);
            if (Face(new Pose(button.position, transform.rotation * Quaternion.Euler(90,0,0)), .147f, .10f))
                return (Part.Test,0);
            return default;
        }

        int DropSlot()
        {
            if (OverPanel()) return -1;
            for (int i = State.Open ? 0 : 2; i < slots.Length; i++)
                if (Face(slots[i], .086f, .177f, .03f)) return i;
            return -1;
        }

        string Hint()
        {
            if (turning >= 0) return State.Bolted(turning) ? "Выкручиваю винт" : "Затягиваю винт";
            if (!RepairHUD.ShowControlHints)
                return held >= 0 ? "Блок " + Names[State.At(held)] : testMask != 0 ? "Максимальный угол подъёма плеча" : "";
            if (held >= 0)
            {
                if (OverCradle()) return "Выберите подставку, чтобы осмотреть блок " + Names[State.At(held)];
                int to = DropSlot();
                if (to >= 0 && to != held && State.At(to) != -1) return "Место занято. Выберите свободное";
                return "Блок " + Names[State.At(held)] + (clickToPlace ? "   ·   Укажите место" : "   ·   Отпустите над местом")
                       + "   /   ПКМ отменить";
            }
            if (Busy) return testMask != 0 ? "Максимальный угол подъёма плеча" : "";
            if (ServiceButton() >= 0) return "ЛКМ   ·   Осмотреть блок на верстаке";
            var (part, i) = Pick();
            string action = SettingsMenu.ToggleHoldEnabled ? "ЛКМ" : "Удерживайте ЛКМ";
            return part switch
            {
                Part.Bolt => action + (State.Bolted(i) ? "   ·   Выкрутить винт" : "   ·   Установить винт"),
                Part.Cover => State.Open ? "ЛКМ   ·   Вернуть крышку" : "ЛКМ   ·   Снять крышку",
                Part.Plug => Sides[i] + " рука   ·   " + (State.Plugged(i) ? "Снять вилку" : "Вставить вилку"),
                Part.Block when i >= 2 => "Блок " + Names[State.At(i)] + "   ·   ЛКМ взять   /   E осмотреть",
                Part.Block => "Контроллер " + Names[State.At(i)] + (i < 2 && State.Plugged(i)
                    ? "   ·   Сначала снимите белую вилку" : "   ·   ЛКМ взять или перетащить"),
                Part.Test => "ЛКМ   ·   Проверить обе руки",
                Part.Socket => Sides[i] + " рука   ·   Свободное гнездо",
                Part.Pad => "Место для снятого блока",
                _ when State.Open => "ЛКМ   ·   Вилка, контроллер или крышка в левом лотке",
                _ when current.closing && !State.Complete => action + " на метке винта",
                _ when State.BoltCount == 0 => "ЛКМ   ·   Снять крышку",
                _ => action + " на винте   ·   Отвёртка подойдёт сама"
            };
        }

        static readonly Color Ink = new(.055f,.14f,.15f,.96f), Paper = new(1,.953f,.81f),
            Teal = new(.36f,.88f,.79f), Gold = new(1,.75f,.32f), Quiet = new(.73f,.83f,.81f);
        GUIStyle text;
        float PointerScale => Mathf.Min(Screen.width / 1180f, Screen.height / 690f);
        float Scale => GameplaySettings.BenchScale(1180, 690);
        float W => Screen.width / Scale;
        float H => Screen.height / Scale;
        Vector2 CursorGui => new(pointer.x/Scale, H - pointer.y/Scale);
        Vector2 Project(Vector3 p)
        {
            var s = view.WorldToScreenPoint(p);
            return new Vector2(s.x/Scale, H - s.y/Scale);
        }

        Rect Control(int index) => index switch
        {
            0 => new Rect(26, 82, 118, 29),
            1 => new Rect(151, 82, 130, 29),
            2 => new Rect(W-314, 25, 144, 30),
            3 => new Rect(W-164, 25, 139, 30),
            4 => new Rect(W-314, 62, 91, 35),
            5 => new Rect(W-217, 62, 95, 35),
            _ => new Rect(W-116, 62, 91, 35)
        };

        bool PanelClick()
        {
            for (int i = 0; i <= 6; ++i)
            {
                if (!Control(i).Contains(CursorGui)) continue;
                WorkshopAudio.Play(WorkshopSound.UiClick, .12f);
                if (i < 2) ResetCase(i == 0 ? !secondCase : secondCase, i == 1);
                else if (i < 4) high = i == 3;
                else TryTest(i == 4 ? 2 : i == 5 ? 3 : 1);
                return true;
            }
            return OverPanel();
        }

        bool OverPanel() => CursorGui.y >= H - 58 || CursorGui.x <= 293 && CursorGui.y < 123 ||
            CursorGui.x >= W-326 && CursorGui.y <= (current.history[0].mode != null ? 199 : 109);

        static void Fill(Rect r, Color c, float round = 5)
            => GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, c, 0, round);

        void Label(Rect r, string s, int size, Color color, bool bold = false, bool left = false)
        {
            text.fontSize = size;
            text.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            text.alignment = left ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter;
            text.normal.textColor = color;
            GUI.Label(r,s,text);
        }

        void Key(int i, string label, bool selected = false)
        {
            var rect = Control(i);
            bool over = rect.Contains(CursorGui) && !Busy && held < 0 && turning < 0;
            Fill(rect, over ? Paper : selected ? Teal : new Color(.14f,.26f,.27f));
            Label(rect,label,15,over || selected ? Ink : Paper, true);
        }

        void Tag(Vector3 world, string label, Color color, float width = 22)
        {
            Vector2 p = Project(world);
            Rect r = new(p.x-width*.5f,p.y-11,width,22);
            Fill(r,Ink,6);
            Label(r,label,16,color,true);
        }

        void Guide(int index, bool active)
        {
            var slot = slots[index];
            var centre = slot.position - slot.forward * .03f;
            var p = Project(centre);
            var x = Project(centre + slot.right * .066f) - p;
            var y = Project(centre + slot.up * .148f) - p;
            var matrix = GUI.matrix;
            GUIUtility.RotateAroundPivot(Vector2.SignedAngle(Vector2.right, x), p);
            GUI.DrawTexture(new Rect(p.x-x.magnitude,p.y-y.magnitude,2*x.magnitude,2*y.magnitude),
                Texture2D.whiteTexture, ScaleMode.StretchToFill,true,0,active ? Gold : Teal,active ? 4 : 2,7);
            GUI.matrix = matrix;
        }

        void Markers()
        {
            var (part, index) = Pick();
            if (!State.Open)
            {
                for (int i = 0; i < 4; ++i)
                {
                    if (turning == i) continue;
                    if (!State.Bolted(i) && ghostMaterial && boltMeshes[i]) continue;
                    if (State.Bolted(i) && (part != Part.Bolt || index != i)) continue;
                    var p = Project(seated[i].position);
                    var r = new Rect(p.x-15,p.y-15,30,30);
                    GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0,
                        part == Part.Bolt && index == i ? Gold : new Color(.04f,.38f,.34f,.83f), 2, 16);
                    if (!State.Bolted(i)) Label(r,"+",19,Ink,true);
                }
            }
            else
            {
                for (int i = 0; i < 2; ++i)
                {
                    var p = Project(plugs[i].position);
                    bool over = part == Part.Plug && index == i && held < 0;
                    GUI.DrawTexture(new Rect(p.x-15,p.y-15,30,30), Texture2D.whiteTexture, ScaleMode.StretchToFill,
                        true,0,over ? Gold : new Color(.09f,.26f,.23f,.67f), over ? 3 : 1.5f, 5);
                }
            }
            int drop = held >= 0 ? DropSlot() : -1;
            for (int i = State.Open ? 0 : 2; i < slots.Length; ++i)
            {
                int id = State.At(i);
                if (id >= 0 && held != i && held < 0)
                {
                    var block = blocks[id];
                    Tag(block.TransformPoint(0,.016f,-.05f), Names[id],
                        part == Part.Block && index == i ? Gold : Paper);
                    if (i >= 2 && turning < 0 && ServiceRect(i, out var r))
                    {
                        bool hover = r.Contains(CursorGui);
                        Fill(r,hover ? Paper : Ink);
                        Color tint = hover ? Ink : Teal;
                        Vector2 lensCentre = r.center - new Vector2(8,1);
                        GUI.DrawTexture(new Rect(lensCentre.x-5,lensCentre.y-5,10,10),Texture2D.whiteTexture,
                            ScaleMode.StretchToFill,true,0,tint,1.7f,5);
                        var previous = GUI.matrix;
                        GUI.matrix = previous * Matrix4x4.TRS(lensCentre,Quaternion.Euler(0,0,45),Vector3.one);
                        Fill(new Rect(4,-1,6,2),tint,1);
                        GUI.matrix = previous;
                        Label(new Rect(r.center.x+1,r.y,14,r.height),Names[id],14,tint,true);
                    }
                }
                else if (i == held || id == -1 && (held >= 0 || i < 2))
                    Tag(slots[i].position, i == held ? "↶" : "+", drop == i ? Gold : Teal, 29);
                if (held >= 0 && (id == -1 || i == held))
                {
                    Guide(i, drop == i);
                }
            }
            if (held >= 0)
            {
                int id = State.At(held);
                Tag(station.Root.TransformPoint(0,.02f,0),"Осмотр",OverCradle() ? Gold : Teal,82);
                Tag(blocks[id].TransformPoint(0,.016f,-.05f), Names[id], Gold);
            }
        }

        void TestReadings()
        {
            for (int i = 0; i < 2; i++)
            {
                if ((testMask & (1 << i)) == 0) continue;
                Vector2 p = Project(rig.Node(i == 0 ? "ShoulderL" : "ShoulderR").position);
                p.x += (i == 0 ? 1 : -1) * 162;
                Rect box = new(p.x-66, p.y-26, 132, 52);
                Fill(box, Ink, 8);
                Label(new Rect(box.x, box.y, 132, 24), Sides[i] + "   " + Mathf.RoundToInt(peaks[i]) + "°", 16, Paper, true);
                Fill(new Rect(box.x+12, box.y+32, 108, 7), new Color(.22f,.36f,.35f), 3);
                if (peaks[i] > 0) Fill(new Rect(box.x+12, box.y+32, 108*peaks[i]/125, 7), Teal, 3);
            }
        }

        void OnGUI()
        {
            if (State == null || Event.current.type != EventType.Repaint || Scale <= 0) return;
            text ??= new GUIStyle(GUI.skin.label) { padding = new RectOffset(), clipping = TextClipping.Clip };
            Matrix4x4 old = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(Scale,Scale,1));
            if (servicing)
            {
                ControllerUI();
                GUI.matrix = old;
                return;
            }
            if (!Busy) Markers();
            else if (testView > .95f) TestReadings();

            Fill(new Rect(14,14,279,109),Ink,10);
            Label(new Rect(28,21,250,24),secondCase ? "МИРА    /    СЛУЧАЙ  02" : "МИРА    /    СЛУЧАЙ  01",17,Gold,true,true);
            Label(new Rect(28,47,250,25),State.Open ? "Крышка снята" : $"Крышка   ·   винты  {State.BoltCount} / 4",17,Paper,false,true);
            bool hints = RepairHUD.ShowControlHints;
            Key(0,hints ? "Tab   Другой" : "Другой");
            Key(1,hints ? "R   Сначала" : "Сначала");

            Fill(new Rect(W-326,14,312,95),Ink,10);
            Key(2,hints ? "Z   Подъём" : "Подъём", !high);
            Key(3,hints ? "X   Взмах" : "Взмах", high);
            Key(4,hints ? "1  Правая" : "Правая");
            Key(5,"Обе");
            Key(6,hints ? "2  Левая" : "Левая");
            if (current.history[0].mode != null)
            {
                Fill(new Rect(W-326,115,312,84),Ink,10);
                Label(new Rect(W-314,120,70,20),"ПРОБЫ",13,Teal,true,true);
                Label(new Rect(W-242,120,110,20),"ПРАВАЯ",13,Teal,true);
                Label(new Rect(W-130,120,110,20),"ЛЕВАЯ",13,Teal,true);
                for (int i = 0; i < 2; ++i)
                {
                    var row = current.history[i];
                    if (row.mode == null) continue;
                    int y = 144 + i * 24;
                    Color c = i == 0 ? Paper : Quiet;
                    Label(new Rect(W-314,y,70,23),row.mode,15,c,i == 0,true);
                    Label(new Rect(W-242,y,110,23),row.right,15,c);
                    Label(new Rect(W-130,y,110,23),row.left,15,c);
                }
            }

            Fill(new Rect(14,H-58,W-28,46),Ink,9);
            if (hints) Label(new Rect(26,H-57,316,44),"ПКМ   Ракурс    Колесо   Масштаб    F   Обзор",13,Quiet);
            bool notice = Time.unscaledTime < messageUntil && held < 0 && turning < 0;
            Label(new Rect(340,H-57,W-540,44),notice ? message : Hint(),17,notice ? Gold : Paper,true);
            if (hints) Label(new Rect(W-196,H-57,169,44),"Пробел   Обе руки",15,Teal,true);
            if (turning >= 0) Fill(new Rect(345,H-18,(W-548)*screwProgress,4),Gold,2);
            GUI.matrix = old;
        }
    }
}
