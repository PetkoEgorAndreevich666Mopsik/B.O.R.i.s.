using UnityEngine;
using Part = BORis.BobBenchState.Part;
using GearKind = BORis.BobBenchState.GearKind;
using Load = BORis.BobBenchState.Load;

namespace BORis
{
    public sealed partial class BobBench
    {
        static readonly Color Ink = new(.079f,.138f,.139f,.96f);
        static readonly Color Paper = new(1,.948f,.812f);
        static readonly Color Brass = new(.98f,.755f,.363f);
        static readonly Color Wine = new(.48f,.13f,.18f);
        static readonly Color Mint = new(.45f,.865f,.78f);
        GUIStyle label;
        bool guiding;
        float Scale => GameplaySettings.BenchScale(1000, 710);
        float W => Screen.width / Scale;
        float H => Screen.height / Scale;
        Vector2 MouseGUI => new(pointer.x/Scale,H-pointer.y/Scale);
        bool OverControls => MouseGUI.y >= H-66 || MouseGUI.y < 80 && (MouseGUI.x < 315 || MouseGUI.x > W-250);

        static string NameOf(Part part) => part switch
        {
            Part.Vest => "Жилет", Part.Skirt => "Нижняя крышка", Part.Belt => "Ремень",
            Part.Low => "Малый шкив", Part.Tension => "Прижимной ролик", Part.Plug => "Вилка",
            Part.Drive => "Привод ПР-2", Part.DriveLid => "Крышка редуктора",
            Part.DriveA or Part.DriveB => "Винт привода",
            Part.StudTop or Part.StudLow => "Пуговица жилета",
            _ => "Винт крышки"
        };

        string Hint()
        {
            if (hover == Part.None || Busy) return "";
            if (hover == Part.Gear)
            {
                if (wheel == State.Installed) return "Шестерня   ·   снять с оси";
                if (!Demo && wheel == GearKind.New && !State.GearUsed) return $"Установить   ·   −{WorkshopSession.BobGearPrice} при выдаче";
                return wheel == GearKind.Worn ? "Родная шестерня   ·   установить" :
                       "Целая шестерня   ·   установить";
            }
            string name = NameOf(hover);
            bool off = State.Off(hover);
            if (Bolt(hover)) return !RepairHUD.ShowControlHints && !guiding ? name
                : name + (SettingsMenu.ToggleHoldEnabled ? "   ·   ЛКМ" : "   ·   держите ЛКМ");
            if (hover == Part.Tension) return name + (off ? "   ·   прижать" : "   ·   отвести");
            if (hover == Part.Drive) return name + (off ? "   ·   вернуть в корпус" : "   ·   на стенд");
            return name + (off ? "   ·   вернуть" : "   ·   снять");
        }

        enum Button { Empty, Cup, Meal, Test, View, Focus, Lid, Drive, Exchange }
        Rect Box(Button id) => id switch
        {
            Button.Empty or Button.Cup or Button.Meal => new(18+(int)id*125,H-53,119,40),
            Button.Test => new(W-253,H-53,235,40),
            Button.View => new(W-230,18,212,46),
            Button.Focus => new(18,H-53,162,40),
            Button.Lid => new(186,H-53,185,40),
            Button.Exchange => new(560,H-53,182,40),
            _ => new(377,H-53,177,40)
        };

        bool ClickControl()
        {
            bool Hit(Button b) => Box(b).Contains(MouseGUI);
            if (Hit(Button.View)) SwapView();
            else if (!service && Hit(Button.Empty)) Select(Load.Empty);
            else if (!service && Hit(Button.Cup)) Select(Load.Cup);
            else if (!service && Hit(Button.Meal)) Select(Load.Meal);
            else if (OnPad && Hit(Button.Focus)) Run(Focus(!stand));
            else if (stand && !State.Replacement && Hit(Button.Lid)) Act(Part.DriveLid,GearKind.Empty);
            else if (stand && !Demo && !OpenLid && Hit(Button.Exchange)) SwapModule();
            else if (stand && !OpenLid && Hit(Button.Drive)) Act(Part.Drive,GearKind.Empty);
            else if (Hit(Button.Test) && (!service || stand)) Test();
            else return OverControls;
            return true;
        }

        static void Fill(Rect r,Color c)
        {
            GUI.color = c;
            GUI.DrawTexture(r,Texture2D.whiteTexture);
        }

        void Text(Rect r,string text,Color color,int size = 16,bool center = false,bool bold = false)
        {
            label.fontSize = size;
            label.alignment = center ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft;
            label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            GUI.color = color;
            GUI.Label(r,text,label);
        }

        void Control(Button id,string caption,bool active = false)
        {
            var r = Box(id);
            bool over = !Busy && r.Contains(MouseGUI);
            Fill(r,over ? Paper : active ? Wine : Ink);
            if (active) Fill(new Rect(r.x,r.yMax-3,r.width,3),Brass);
            Text(r,caption,over ? Ink : Paper,16,true,active);
        }

        internal RepairHUD GuideHud;

        void DrawGoal(bool hints)
        {
            Part target = Part.None;
            Button? button = null;
            string task;
            if (State.Finished) task = hints ? "Esc   К окну выдачи" : "Отнесите Боба к окну выдачи";
            else if (!service && State.SawFault && !State.Fixed)
            { task = "Осмотрите привод на верстаке"; button = Button.View; }
            else if (!service && load != Load.Meal)
            { task = "Выберите обед для проверки"; button = Button.Meal; }
            else if (!service) { task = "Поднимите поднос с обедом"; button = Button.Test; }
            else if (State.Fixed && State.Complete) { task = "Вернитесь к подносу"; button = Button.View; }
            else if (OnPad && !stand) { task = "Перейдите к стенду"; button = Button.Focus; }
            else if (OnPad && State.Fixed && !State.TestedDrive) { task = "Установите и проверьте привод"; button = Button.Test; }
            else if (OpenLid && State.Fixed) { task = "Закройте редуктор"; button = Button.Lid; }
            else if (OpenLid)
            {
                target = Part.Gear;
                task = State.Off(target) ? "Установите целую шестерню" : "Снимите изношенную шестерню";
            }
            else if (OnPad && State.Fixed) { task = "Верните привод в корпус"; button = Button.Drive; }
            else if (OnPad && !State.TestedDrive) { task = "Установите и проверьте привод"; button = Button.Test; }
            else if (OnPad) { task = "Откройте редуктор или смените ПР-2"; button = Button.Lid; }
            else
            {
                for (int i = (int)Part.StudTop; i <= (int)Part.Drive; i++)
                {
                    var part = (Part)i;
                    if (State.Off(part) == State.Fixed && State.Blocked(part) == null) { target = part; break; }
                }
                task = target == Part.None ? session.RoomGoal : NameOf(target) + "   ·   " +
                    (State.Fixed ? Bolt(target) ? "закрепить" : "вернуть" : Bolt(target) ? "освободить" : "снять");
                if (guiding && Bolt(target)) task += SettingsMenu.ToggleHoldEnabled ? " · ЛКМ" : " · держите ЛКМ";
            }
            string keys = hints ? (guiding ? "F1  Скрыть" : "F1  Помощь") + (session.TabletConnected ? "    Tab  Журнал" : "") : "";
            if (GuideHud != null) GuideHud.ShowBobGuide(State,task,keys);
            if (!guiding || Busy) return;
            if (button.HasValue)
            {
                Rect r = Box(button.Value);
                Fill(new Rect(r.x,r.y-5,r.width,3),Mint);
            }
            else if (target != Part.None)
            {
                Vector2 p = ScreenPoint(target)/Scale;
                float d = 19+3*Mathf.Sin(Time.unscaledTime*4);
                for (int i=-1;i<=1;i+=2)
                    for (int j=-1;j<=1;j+=2)
                    {
                        float a = p.x+i*d, b = H-p.y+j*d;
                        Fill(new Rect(a-(i>0?10:0),b-1,10,2),Mint);
                        Fill(new Rect(a-1,b-(j>0?10:0),2,10),Mint);
                    }
            }
        }

        void OnGUI()
        {
            if (rig == null || journal || Time.timeScale == 0 || Event.current.type != EventType.Repaint) return;
            label ??= new GUIStyle(GUI.skin.label) { normal = { textColor = Color.white }, padding = new RectOffset() };
            var matrix = GUI.matrix;
            var color = GUI.color;
            GUI.matrix = Matrix4x4.Scale(new Vector3(Scale,Scale,1));
            Fill(new Rect(18,18,283,64),Ink);
            Fill(new Rect(18,18,4,64),State.Finished ? Mint : Brass);
            Text(new Rect(35,24,250,24),Demo ? $"БОБ     /     ПРОБА   0{index+1}" : "БОБ     /     B-001",Brass,14,false,true);
            string where = service ? stand ? "Стенд ПР-2" : "Ремонт на верстаке" : "Проверка подноса";
            Text(new Rect(35,46,250,28),State.Finished ? "Обед подан" : where,State.Finished ? Mint : Paper,20,false,true);
            bool hints = RepairHUD.ShowControlHints || guiding;
            Control(Button.View,service ? hints ? "B    К подносу" : "К подносу" : hints ? "B    На верстак" : "На верстак");
            Fill(new Rect(0,H-66,W,66),Ink);
            if (!service)
            {
                Control(Button.Empty,hints ? "1    Пустой" : "Пустой",load == Load.Empty);
                Control(Button.Cup,hints ? "2    Чашка" : "Чашка",load == Load.Cup);
                Control(Button.Meal,hints ? "3    Обед" : "Обед",load == Load.Meal);
                Control(Button.Test,lift > 0 ? hints ? "Пробел    Повторить" : "Повторить" : hints ? "Пробел    Поднять" : "Поднять",true);
            }
            else if (OnPad)
            {
                Control(Button.Focus,stand ? hints ? "E    Общий план" : "Общий план" : hints ? "E    Стенд" : "Стенд");
                if (stand)
                {
                    if (!State.Replacement) Control(Button.Lid,OpenLid ? "Закрыть редуктор" : "Открыть редуктор");
                    if (!OpenLid)
                    {
                        if (!Demo) Control(Button.Exchange,State.Replacement
                            ? hints ? "X    Вернуть родной" : "Вернуть родной"
                            : hints ? "X    Сменить ПР-2" : "Сменить ПР-2");
                        Control(Button.Drive,"Вернуть в корпус");
                    }
                    else if (hints) Text(new Rect(377,H-53,215,40),"A / D    Вращать вручную",Brass,16,true);
                    Control(Button.Test,hints ? "Пробел   В корпус и пуск" : "В корпус и пуск",true);
                }
            }
            else if (hints)
            {
                Text(new Rect(24,H-53,650,40),"ЛКМ    Выбрать деталь       ПКМ    Обзор       Колесо    Ближе       F    Центр",Paper);
            }
            string help = hints ? "Tab   Случай     R   Сброс" : "";
            if (OnPad && Demo) Text(new Rect(W-230,67,212,26),help,Mint,14,true);
            if (!OnPad && Demo) Text(new Rect(service ? W-242 : 400,H-53,service ? 225 : W-660,40),help,Mint,15,true);
            if (!Demo)
            {
                DrawGoal(hints);
                Fill(new Rect(18,82,283,36),Ink);
                Text(new Rect(35,82,260,36),$"К выплате   {session.NetReward}" + (hints ? "     ·     Esc   Выйти" : ""),Mint,16);
                if (session.CustomerCheckpointPending || stand && OpenLid && !State.GearUsed)
                {
                    Fill(new Rect(18,118,476,39),Ink);
                    Text(new Rect(18,118,476,39),session.CustomerCheckpointPending ?
                        "Не удалось сохранить ремонт. Повторяем запись." :
                        $"Шестерня   ·   −{WorkshopSession.BobGearPrice} при установке. Снятие без возврата.",Brass,15,true);
                }
            }
            string hint = Hint();
            if (hint.Length != 0)
            {
                float x = Mathf.Clamp(MouseGUI.x+20,8,W-327);
                float y = Mathf.Clamp(MouseGUI.y-54,5,H-109);
                Fill(new Rect(x,y,318,40),Ink);
                Text(new Rect(x,y,318,40),hint,Paper,16,true);
            }
            if (Time.time < noteUntil && !Busy)
            {
                Fill(new Rect(W/2-344,H-121,688,40),Ink);
                Text(new Rect(W/2-344,H-121,688,40),note,Paper,16,true);
            }
            if (screw > 0 || reset > 0)
            {
                float amount = Mathf.Clamp01(Mathf.Max(screw,reset));
                Fill(new Rect(W/2-98,H-78,196,7),Ink);
                Fill(new Rect(W/2-98,H-78,196*amount,7),Brass);
            }
            if (fade > 0) Fill(new Rect(0,0,W,H),new Color(.04f,.074f,.072f,fade));
            GUI.matrix = matrix;
            GUI.color = color;
        }
    }
}
