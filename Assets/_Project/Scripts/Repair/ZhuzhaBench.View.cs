using UnityEngine;
using UnityEngine.InputSystem;

namespace BORis
{
    public sealed partial class ZhuzhaBench
    {
        float yaw, pitch, zoom;
        Vector3 focus;
        bool viewDirty;
        bool OverPaper => GuideHud && GuideHud.OverGuide(pointer);
        internal bool Reading => journal;
        internal bool HidePointer => Busy || TurningDriver || ToolSelected && !OverPaper || hand != 0 || flipping || orbiting;
        internal WorkbenchPointerMode PointerMode
        {
            get
            {
                if (HidePointer) return WorkbenchPointerMode.Hidden;
                if (CarryingPart || CarryingSand) return WorkbenchPointerMode.Hand;
                if (string.IsNullOrEmpty(Caption())) return WorkbenchPointerMode.Dot;
                if (GripTarget) return RollBlock == null ? WorkbenchPointerMode.Flip : WorkbenchPointerMode.Dot;
                if (hover is "BrushL" or "BrushR" && !LiftsDisc(hover) ||
                    hover is "SpindleL" or "SpindleR" or "MotorL" or "MotorR")
                    return WorkbenchPointerMode.Turn;
                return WorkbenchPointerMode.Hand;
            }
        }

        void RestoreCamera(ZhuzhaProgress saved)
        {
            yaw = saved.yaw;
            pitch = saved.pitch;
            zoom = saved.zoom > 0 ? saved.zoom : 1;
            focus = saved.focus;
            PositionCamera();
        }

        void SaveView()
        {
            if (!bound || !session || !bench || session.ZhuzhaState != State) return;
            State.SaveView(yaw,pitch,zoom,focus);
            session.CommitZhuzha();
            viewDirty = false;
        }

        Vector3 EyeTarget => customer.Center + transform.rotation * (new Vector3(0,.15f,-.035f)+focus);

        void PositionCamera()
        {
            var rotation = transform.rotation * Quaternion.Euler(Mathf.Clamp(62+pitch,7,88),yaw,0);
            // Leave room for the ceiling switch at the left edge of the mat.
            float distance = 2.59f * zoom * Mathf.Max(1,1.6f/view.aspect);
            view.fieldOfView = 47;
            bench.FrameStation(EyeTarget - rotation * Vector3.forward * distance,rotation);
        }

        void Home()
        {
            yaw = pitch = 0;
            zoom = 1;
            focus = Vector3.zero;
            PositionCamera();
            SaveView();
        }

        void MoveView(Mouse mouse,Keyboard keys)
        {
            if (keys.rKey.wasPressedThisFrame || keys.fKey.wasPressedThisFrame)
            {
                Home();
                return;
            }
            if (orbiting)
            {
                Vector2 delta = bench.InspectionDelta(mouse.delta.ReadValue());
                yaw = Mathf.DeltaAngle(0,yaw+delta.x*.22f);
                pitch = Mathf.Clamp(pitch-delta.y*.18f,-55,26);
                viewDirty = true;
            }
            float wheel = mouse.scroll.ReadValue().y;
            if (wheel != 0 && !OverPaper)
            {
                // Zoom towards the part under the cursor. Backing out retraces the
                // same path so the table and both trays remain easy to recover.
                float next = bench.InspectionZoom(zoom,wheel,.128f,1.15f);
                if (next < zoom)
                {
                    var ray = PointerRay;
                    if (customer.Pick(ray,out var point) == null)
                    {
                        if (!new Plane(transform.up,customer.Center).Raycast(ray,out float t)) return;
                        point = ray.GetPoint(t);
                    }
                    var toward = Quaternion.Inverse(transform.rotation) * (point-EyeTarget);
                    focus = Vector3.ClampMagnitude(focus + toward*(1-next/zoom),1.56f);
                }
                else if (zoom < 1) focus *= Mathf.Clamp01((1-next)/(1-zoom));
                zoom = next;
                viewDirty = true;
            }
            if (viewDirty)
            {
                PositionCamera();
                if (!orbiting && wheel == 0) SaveView();
            }
        }

        string Advice()
        {
            if (!guiding) return null;
            if (State.Ready) return State.Goal;
            if (motor) return "Сравните щётки. Перед разборкой остановите привод треугольной кнопкой.";
            if (leftCover + rightCover > 0) return "Поверните шкив, нажмите на ремень. Крышка закрывается нажатием.";
            if (Deployed || State.Sand.drawerOpen || State.Fixed && !State.Inverted) return SandGoal;
            if (State.Fixed && !State.Complete) return "Верните щётку на ось, нажмите на пустое гнездо винта и установите колпачок.";
            if (!State.Inverted) return "Потяните Жужу за золотистую ручку в сторону. Для пробы разложите настил.";
            if (State.Fixed) return "Потяните за колесо в сторону, чтобы поставить Жужу на коврик.";
            return State.Left switch
            {
                0 => State.SawFault ? "Снимите колпачок со стороны заедания." : "Прокрутите каждую щётку за ворс.",
                1 => "Отверните винт в центре диска.",
                2 => "Коротко нажмите на диск рядом с гнездом и переложите его на коврик.",
                _ when !State.LineSeen => "Осмотрите вал у основания снятого диска.",
                _ when !TweezersAvailable => ToolSupplyHint,
                _ => "Пинцетом захватите голубой кончик и потяните от оси."
            };
        }

        string Caption()
        {
            if (Busy || orbiting || OverPaper || ToolActive || TurningDriver) return null;
            if (CarryingPart) return Hints ? "ПКМ · вращать   F · весь стол   Esc · вернуть" : HeldPartName.StartsWith("Cap") ? "Колпачок" : "Дисковая щётка";
            if (flipping) return Hints ? "Ведите в сторону, чтобы перевернуть" : null;
            if (hand != 0 || beltSide != 0) return null;
            if (!string.IsNullOrEmpty(ToolHint)) return ToolHint;
            if (CarryingSand || !State.Inverted && !string.IsNullOrEmpty(SandHint)) return SandHint;
            if (hover == "Lamp") return "Рабочая лампа";
            if (hover == "Test") return motor ? "Остановить" : State.Inverted ? "Проверить вращение" : "Проверить уборку";
            if (motor) return null;
            if (GripTarget) return RollBlock ?? (Hints ? "Потяните в сторону, чтобы перевернуть" : "Перевернуть Жужу");
            if (!State.Inverted) return null;
            return hover switch
            {
                "Driver" => "Отвёртка",
                "BoltL" or "BoltR" => (hover=="BoltL" ? State.Left : State.Right)==2 ? "Установить винт" : "Винт щётки",
                "CapL" or "CapR" => "Взять колпачок",
                "BrushL" or "BrushR" => LiftsDisc(hover) ? "Поднять диск" : "Повернуть щётку",
                "CoverL" or "CoverR" => "Крышка ремня",
                "MotorL" or "MotorR" => (hover == "MotorL" ? leftCover : rightCover) == 1 ? "Повернуть шкив" : null,
                "TensionerL" or "TensionerR" => "Натяжной ролик",
                "BeltL" or "BeltR" => "Ремень",
                "SpindleL" or "SpindleR" => (hover == "SpindleL" ? State.Left : State.Right) == 3 ? "Повернуть вал" : null,
                "LineL" when State.LineSeen => "Леска",
                _ => null
            };
        }

        void LateUpdate()
        {
            if (!bound || !GuideHud || journal || Time.timeScale == 0) return;
            string keys = Hints ? (guiding ? "F1  Скрыть" : "F1  Помощь") + (session.TabletConnected ? "    Tab  Журнал" : "") : "";
            GuideHud.ShowZhuzhaGuide(this,Advice(),keys,
                Time.time < until ? note : null,Caption());
        }
    }
}
