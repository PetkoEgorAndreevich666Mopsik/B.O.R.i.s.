using UnityEngine;

namespace BORis
{
    public sealed partial class MiraBench
    {
        Rect ServiceControl(int index) => index switch
        {
            0 => new Rect(W-188,23,164,33),
            1 => new Rect(W-367,23,171,33),
            2 => new Rect(W-570,23,195,33),
            3 => new Rect(W-203,H-53,177,35),
            4 => new Rect(25,H-53,113,35),
            _ => new Rect(145,H-53,144,35)
        };

        bool OverServiceUI() => CursorGui.y < 74 || CursorGui.y >= H-63;
        int HoverControl()
        {
            for (int i=0; i<(State.BoardOut ? 6 : 1); i++)
                if (ServiceControl(i).Contains(CursorGui)) return i;
            return -1;
        }

        void BenchKey(int index, string title, bool active=false)
        {
            var r = ServiceControl(index);
            bool over = r.Contains(CursorGui);
            Fill(r,over ? Paper : active ? Teal : new Color(.14f,.26f,.27f));
            Label(r,title,15,over || active ? Ink : Paper,true);
        }

        string AssemblyHint()
        {
            if (!RepairHUD.ShowControlHints) return "";
            if (State.LidOff)
            {
                if (Within(station.Lid,.125f,.046f,.013f)) return "ЛКМ   ·   Вернуть крышку блока";
                if (Within(Pcb,.109f,.038f)) return "ЛКМ   ·   Перенести плату на опоры";
                return reassembling ? "ЛКМ   ·   Верните крышку из дальнего лотка" :
                    "ЛКМ   ·   Извлеките плату или верните крышку";
            }
            int i = ClipAtPointer();
            if (i >= 0) return State.Unlatched(i) ? "ЛКМ   ·   Защёлкнуть язычок" : "ЛКМ   ·   Отжать язычок";
            if (reassembling) return State.Unlatched(0) || State.Unlatched(1) ?
                "ЛКМ   ·   Верните обе защёлки" : "Блок собран   ·   Esc   Вернуться к Мире";
            return State.Unlatched(0) && State.Unlatched(1) ? "ЛКМ   ·   Снимите крышку" :
                "ЛКМ   ·   Отожмите латунные защёлки с торцов";
        }

        string BoardHint()
        {
            if (!RepairHUD.ShowControlHints)
            {
                if (!applying) return hoveredPin >= 0 ? "Вывод " + (hoveredPin + 1) : "";
                return heat <= 0 ? "Нет касания" : heat < 1 ? "Прогрев" : "Пайка";
            }
            if (reading == 1 && (iron || hoveredPin < 0)) return "Цепь исправна   ·   E   Вернуть плату в корпус";
            if (!iron)
            {
                if (hoveredPin >= 0) return "Вывод " + (hoveredPin+1) + "   ·   ЛКМ   Проверить люфт";
                return "Осмотрите кольца припоя и нажмите на выводы";
            }
            if (!applying) return (SettingsMenu.ToggleHoldEnabled ? "ЛКМ" : "Удерживайте ЛКМ") +
                " на трещине и ведите жало по кругу";
            if (heat < 1) return heat <= 0 ? "Верните жало на кольцо" : "Прогрев";
            return "Ведите по кольцу   ·   Тёмные участки ещё не пропаяны";
        }

        void BoardIndicators()
        {
            bool hints = RepairHUD.ShowControlHints;
            BenchKey(1,hints ? "E   Вернуть плату" : "Вернуть плату");
            BenchKey(2,hints ? "Пробел   Прозвонка" : "Прозвонка");
            BenchKey(3,magnified ? hints ? "F   Вся плата" : "Вся плата" : hints ? "F   Лупа" : "Лупа",magnified);
            BenchKey(4,hints ? "1   Осмотр" : "Осмотр",!iron);
            BenchKey(5,hints ? "2   Паяльник" : "Паяльник",iron);

            if (hoveredPin >= 0 && !iron)
            {
                var centre = MiraCircuitBoard.Pin(hoveredPin);
                var p = Project(Pcb.TransformPoint(centre));
                float r = Vector2.Distance(p,Project(Pcb.TransformPoint(centre+Vector3.right*.0094f)));
                GUI.DrawTexture(new Rect(p.x-r,p.y-r,2*r,2*r),Texture2D.whiteTexture,ScaleMode.StretchToFill,
                    true,0,pressing == hoveredPin ? Gold : Teal,1.65f,r);
            }
            if (applying && heat>0 && station.Iron.gameObject.activeSelf)
            {
                var tip = Project(station.Iron.position);
                float r = 3+heat*3;
                Fill(new Rect(tip.x-r,tip.y-r,2*r,2*r),Gold,r);
                Fill(new Rect(tip.x-2,tip.y-2,4,4),Paper,2);
            }
            if (iron && State.DamagedPin >= 0 && (applying || State.Seam != 0))
            {
                for (int j=0; j<12;j++)
                    Fill(new Rect(150+j*11,H-16,9,4),(State.Seam & 1<<j)!=0 ? Gold : Quiet*.55f,2);
            }
        }

        void ControllerUI()
        {
            if (Busy || State.ServiceSlot < 0) return;
            bool board = State.BoardOut;
            Fill(new Rect(14,14,board ? 391 : 354,51),Ink,9);
            Label(new Rect(28,14,115,51),"БЛОК   " + Names[State.ServiceBlock],17,Gold,true,true);
            string status = board ? reading switch
            {
                -1 => "Обрыв цепи",
                1 => "Сигнал устойчив",
                _ => "Плата привода"
            } : State.LidOff ? "Крышка снята" :
                "Защёлки   ·   " + ((State.Unlatched(0)?0:1)+(State.Unlatched(1)?0:1)) + " / 2";
            Label(new Rect(144,14,220,51),status,16,board && reading != 0 ? reading > 0 ? Teal : Gold : Paper,true,true);
            Fill(new Rect(W-(board?580:198),14,board?566:184,51),Ink,9);
            BenchKey(0,RepairHUD.ShowControlHints ? "Esc   К Мире" : "К Мире");
            Fill(new Rect(14,H-62,W-28,53),Ink,9);
            if (board) BoardIndicators();
            else if (!State.LidOff)
            {
                for (int i=0; i<2; i++)
                {
                    var p = Project(station.Clips[i].position);
                    if (ClipAtPointer() == i)
                        GUI.DrawTexture(new Rect(p.x-24,p.y-24,48,48),Texture2D.whiteTexture,
                            ScaleMode.StretchToFill,true,0,Gold,2,8);
                }
            }
            bool notice = Time.unscaledTime < messageUntil;
            var caption = board ? new Rect(297,H-62,W-508,53) : new Rect(32,H-62,W-64,53);
            Label(caption,notice ? message : board ? BoardHint() : AssemblyHint(),17,notice ? Gold : Paper,true);
        }
    }
}
