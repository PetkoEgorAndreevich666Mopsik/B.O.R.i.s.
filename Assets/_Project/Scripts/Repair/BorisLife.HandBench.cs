#if UNITY_EDITOR
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace BORis
{
    public sealed partial class BorisLife
    {
        Text trialHint, trialMode, trialMute, trialRelease, beforeRepair, afterRepair, trialReset;

        void BuildHandTrial()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var target = new Vector3(.005f,.272f,0);
            view.transform.position = target + new Vector3(.86f,.51f,-2.24f);
            view.transform.LookAt(target);
            view.orthographicSize = .382f;
            view.nearClipPlane = .04f;
            var key = transform.Find("Bench lamp").GetComponent<Light>();
            key.transform.rotation = Quaternion.Euler(50,-32,0);
            key.intensity = 1.05f;
            key.shadowNormalBias = .05f;
            key.shadowBias = .003f;
            var fill = transform.Find("Window").GetComponent<Light>();
            fill.transform.position = new(-.55f,.67f,-.58f);
            fill.intensity = .32f;
            fill.range = 1.8f;
            var rim = Child(transform,"Inspection light",new(.19f,.68f,.32f)).gameObject.AddComponent<Light>();
            rim.color = new(1,.78f,.46f);
            rim.intensity = .36f;
            rim.range = 1.2f;

            BuildHandCradle();
            BuildGrip(TrialArm,transform,1);
            var arm = TrialArm;
            // The tabletop trial bolts the palm to a fixed carriage.
            Piece(arm.wrist,"Wrist pin",new(.047f,0,0),new(.032f,.020f,.032f),steel,drum)
                .localRotation = Quaternion.Euler(0,0,90);
            Piece(arm.wide,"Cuff",default,new(.083f,.084f,.088f),jade,rounded);
            for (int j=-1;j<=1;j+=2)
                Piece(arm.slim,"Cuff",new(0,0,j*.025f),new(.083f,.080f,.037f),jade,rounded);
            arm.wide.localPosition = arm.slim.localPosition = new(-.101f,.037f,0);
            arm.wide.localScale = arm.slim.localScale = new(1.32f,1,1);
            arm.wrist.localPosition = new(-.16f,.037f,0);
            arm.wrist.localRotation = Quaternion.identity;
            loadMark = Piece(arm.palm,"Plunger",default,new(.005f,.009f,.024f),brass);
            Piece(arm.palm,"Plunger track",new(.065f,.027f,-.062f),new(.005f,.028f,.028f),dark);
            Disc(arm.palm,"Cap",new(0,.028f,-.094f),.031f,.002f,dark);
            Disc(arm.palm,"Seat",new(0,.028f,-.097f),.024f,.002f,brass);
            sensorLight = Disc(transform,"Sensor",handHome+new Vector3(0,.028f,-.100f),
                .017f,.0015f,lens).GetComponent<Renderer>();
            cardRoot = BuildIntakeCard(transform);
            gameObject.AddComponent<MasterHandoff>().Bind(cardRoot, () => carrying);
            arm.enamelFace = cardRoot.Find("Finger land");
            arm.thumbFace = cardRoot.Find("Thumb land");
            shade = Paint("102628",0,.12f);
            contactShade = Piece(transform,"Contact shadow",default,Vector3.one,shade,ball);

            var levels = WorkshopSettings.Read().volume;
            WorkshopMix.Apply(levels[0],levels[1],levels[2],levels[3],levels[4]);
            paperLift = Sound("PaperLift",.28f);
            cardDrop = Sound("ModuleOnMat",.28f);
            cardDrop.pitch = 1.12f;
            cardMotor = Sound("BorisServo",.18f);
            padTouch = Sound("FrameCatch",.31f);
            padRelay = Sound("ConnectorOn",.16f);
            padRelay.pitch = 1.21f;
            twoClicks = SettingsMenu.ToggleHoldEnabled;
            BuildTrialPanel();
            ResetCard(true);
        }

        void BuildHandCradle()
        {
            var mat = Paint("254849",0,.19f);
            matColour = mat.color;
            var line = Paint("386060",0,.16f);
            var ink = Paint("8CACA0",0,.22f);
            var wood = Paint("88462B",0,.43f);
            var bench = Child(transform,"Test cradle",default);
            Piece(bench,"Oak",new(0,-.017f,0),new(2,.024f,1),wood);
            Piece(bench,"Rubber mat",new(0,-.005f,.05f),new(1.17f,.01f,.685f),mat);
            for (int i=-11;i<=11;i++)
                Piece(bench,"Division",new(i*.05f,.00015f,.05f),new(.001f,.0001f,.644f),line);
            for (int i=-5;i<=7;i++)
                Piece(bench,"Division",new(0,.00015f,i*.05f),new(1.116f,.0001f,.001f),line);
            for (int i=-50;i<=50;i++)
                Piece(bench,"Scale",new(i*.01f,.0001f,-.253f),new(.0015f,.00016f,i%5==0?.025f:.011f),ink);
            Piece(bench,"Rear lip",new(0,.033f,.46f),new(2,.078f,.074f),dark);
            Piece(bench,"Tray back",new(0,.42f,.52f),new(2,.77f,.034f),Paint("263738",.11f,.17f));
            Piece(bench,"Brass reveal",new(0,.068f,.418f),new(2,.006f,.006f),brass);
            for (int i=0;i<6;i++)
            {
                float x = i*.257f-.59f;
                Piece(bench,"Drawer",new(x,.19f,.489f),new(.248f,.178f,.033f),mat);
                Piece(bench,"Pull",new(x,.193f,.458f),new(.093f,.021f,.048f),dark);
                Piece(bench,"Pull lip",new(x,.201f,.435f),new(.096f,.007f,.011f),steel);
            }
            Piece(bench,"Cradle base",new(-.395f,.022f,.04f),new(.251f,.044f,.268f),dark);
            Piece(bench,"Cast foot",new(-.395f,.056f,.04f),new(.216f,.044f,.216f),jade);
            Piece(bench,"Guide post",new(-.41f,.269f,.036f),new(.112f,.407f,.12f),dark);
            Piece(bench,"Post trim",new(-.41f,.282f,-.024f),new(.074f,.36f,.014f),steel);
            Piece(bench,"Post slot",new(-.41f,.28f,-.032f),new(.016f,.316f,.008f),rubber);
            for (int i=0;i<4;i++)
                Piece(bench,"Bellow",new(-.412f,.416f+i*.014f,.023f),new(.141f,.009f,.152f),rubber);
            wristCarriage = Child(transform,"Wrist mount",handHome);
            Piece(wristCarriage,"Arm rest",new(-.343f,.037f,.014f),new(.168f,.121f,.192f),enamel);
            Piece(wristCarriage,"Sleeve",new(-.24f,.037f,0),new(.163f,.134f,.143f),jade,rounded);
            Piece(wristCarriage,"Band",new(-.192f,.037f,0),new(.018f,.134f,.147f),cream,rounded);
            Piece(wristCarriage,"Socket",new(-.163f,.037f,0),new(.028f,.098f,.097f),dark,rounded);
            Piece(wristCarriage,"Cuff",new(-.157f,.037f,0),new(.01f,.085f,.086f),steel,rounded);
            for (int i=0;i<4;i++)
                Piece(wristCarriage,"Flute",new(-.284f+i*.019f,.04f,-.071f),
                    new(.009f,.049f,.007f),dark).localRotation = Quaternion.Euler(0,0,-12);
            Disc(wristCarriage,"Inspection port",new(-.358f,.035f,-.083f),.073f,.008f,dark);
            replyLight = Disc(transform,"Reply",handHome+new Vector3(-.358f,.035f,-.093f),
                .044f,.006f,lens).GetComponent<Renderer>();
            for (int i=-1;i<=1;i+=2)
            {
                Disc(wristCarriage,"Post bolt",new(-.407f,.037f+i*.032f,-.084f),.014f,.005f,steel);
                Disc(bench,"Foot bolt",new(-.395f+i*.077f,.055f,-.067f),.019f,.006f,brass);
                Piece(bench,"Position",new(cardHome.x+i*.114f,.0002f,-.048f),new(.075f,.0003f,.005f),ink);
            }
        }

        void BuildTrialPanel()
        {
            var hud = new GameObject("Hand controls",typeof(Canvas),typeof(CanvasScaler));
            hud.transform.SetParent(transform,false);
            hud.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scale = hud.GetComponent<CanvasScaler>();
            scale.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scale.referenceResolution = new(1280,720);
            scale.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            Text Label(string id, string words, float x, float y, int width, int size = 18)
            {
                var slot = new GameObject(id,typeof(Image)).GetComponent<Image>();
                slot.transform.SetParent(hud.transform,false);
                slot.rectTransform.anchoredPosition = new(x,y);
                slot.rectTransform.sizeDelta = new(width,44);
                slot.color = new(.039f,.105f,.116f,.94f);
                var t = new GameObject("Label",typeof(Text)).GetComponent<Text>();
                t.transform.SetParent(slot.transform,false);
                t.rectTransform.sizeDelta = new(width,44);
                t.font = font;
                t.fontSize = size;
                t.text = words;
                t.alignment = TextAnchor.MiddleCenter;
                t.color = new(.87f,.94f,.9f);
                return t;
            }
            Label("Name","БОРИС     /     Проба захвата", 62,314,290,19).color = new(1,.82f,.53f);
            beforeRepair = Label("Before","1    До ремонта",316,314,174);
            afterRepair = Label("After","2    После ремонта",516,314,196);
            trialMode = Label("Input","",-508,-311,212);
            trialMute = Label("Sound","",-331,-311,128);
            trialHint = Label("Gesture","",0,-311,506,19);
            trialHint.color = new(1,.86f,.62f);
            trialRelease = Label("Test","",379,-311,224);
            trialReset = Label("Reset","R   Заново",560,-311,108);
        }

        static bool TrialHit(Text t, Vector2 pointer, bool down) => down &&
            RectTransformUtility.RectangleContainsScreenPoint((RectTransform)t.transform.parent,pointer);

        bool TrialControls(Keyboard k, Vector2 pointer, ref bool down)
        {
            bool first = k?.digit1Key.wasPressedThisFrame == true || TrialHit(beforeRepair,pointer,down);
            bool second = k?.digit2Key.wasPressedThisFrame == true || TrialHit(afterRepair,pointer,down);
            if (first || second || k?.rKey.wasPressedThisFrame == true || TrialHit(trialReset,pointer,down))
            {
                ResetCard(first || !second && fault);
                return true;
            }
            if (k?.mKey.wasPressedThisFrame == true || TrialHit(trialMute,pointer,down))
            {
                muted = !muted;
                foreach (var source in GetComponentsInChildren<AudioSource>()) source.mute = muted;
                down = false;
            }
            if (k?.tabKey.wasPressedThisFrame == true || TrialHit(trialMode,pointer,down))
            {
                DropPlayerGrip();
                twoClicks = !twoClicks;
                down = false;
            }
            return false;
        }

        void TrialLabels()
        {
            Color active = new(.12f,.38f,.36f), idle = new(.039f,.105f,.116f,.94f);
            beforeRepair.transform.parent.GetComponent<Image>().color = fault ? active : idle;
            afterRepair.transform.parent.GetComponent<Image>().color = !fault ? active : idle;
            trialMode.text = twoClicks ? "Tab   Два нажатия" : "Tab   Удержание";
            trialMute.text = muted ? "M   Тихо" : "M   Звук";
            trialRelease.text = Pinched ? "Пробел   Разжать" : "Пробел   Проба кисти";
            trialHint.text = Pinched ? carrying ? (twoClicks ? "ЛКМ   Передать карточку" : "Отпустите ЛКМ") : "ЛКМ   Забрать карточку"
                : carrying ? retryBlocked ? "Отведите карточку для повтора"
                : grasp == Grasp.Closing ? "Пальцы смыкаются" : "Подайте край между пальцами"
                : "ЛКМ   Поднесите карточку к ладони";
        }
    }
}
#endif
