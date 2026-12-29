#if UNITY_EDITOR
using UnityEngine;

namespace BORis
{
    public sealed partial class BorisLife
    {
        Quaternion frontView;
        Transform jointFocus;
        UnityEngine.UI.Image inspectionBackdrop;
        int focusSide;
        bool kneeFocus, narrowNotes;
        bool WristFocus => jointFocus && jointFocus == limbs[focusSide>0 ? 1 : 0].palm;

        void AimInspection(Vector2 cursor,bool inspect)
        {
            // Pick once in the wide view. A moving hand cannot steal a knee
            // close-up and a second mouse move cannot rotate the camera.
            if (inspect && closeUp == 0)
            {
                float range = .13f*view.pixelHeight/(2*view.orthographicSize);
                void Consider(Transform joint,int sign,bool leg)
                {
                    float d = Vector2.Distance(cursor,view.WorldToScreenPoint(joint.position));
                    if (d >= range) return;
                    range = d;
                    jointFocus = joint;
                    focusSide = sign;
                    kneeFocus = leg;
                }
                for (int i=0;i<2;i++)
                {
                    Consider(limbs[i].elbow,i*2-1,false);
                    Consider(limbs[i].palm,i*2-1,false);
                    Consider(limbs[i].knee,i*2-1,true);
                }
            }
            closeUp = Mathf.MoveTowards(closeUp,inspect ? 1 : 0,Time.deltaTime*5);
            if (closeUp == 0) jointFocus = null;
            float wide = Mathf.Max(1.40f,2.10f/view.aspect);
            float detail = WristFocus ? Mathf.Max(.245f,.36f/view.aspect) :
                jointFocus ? Mathf.Max(kneeFocus ? .35f : .392f,.55f/view.aspect) :
                Mathf.Max(.60f,.82f/view.aspect);
            view.orthographicSize = Mathf.SmoothStep(wide,detail,closeUp);
            var target = WristFocus ? Quaternion.Euler(12,-focusSide*14,0) :
                Quaternion.Euler(5,-focusSide*(kneeFocus ? 46 : 55),0);
            view.transform.localRotation = jointFocus ?
                Quaternion.Slerp(frontView,target,Mathf.SmoothStep(0,1,closeUp)) : frontView;
        }

        void FollowInspection()
        {
            var shift = body.localPosition - new Vector3(0,1.086f,0);
            if (jointFocus)
            {
                var centre = transform.InverseTransformPoint(jointFocus.position);
                var at = Vector3.Lerp(new Vector3(0,1.043f,0),centre,Mathf.SmoothStep(0,1,closeUp));
                view.transform.localPosition = at-view.transform.localRotation*Vector3.forward*5.0355f;
            }
            else view.transform.localPosition = CameraRest + shift*Mathf.SmoothStep(0,1,closeUp);
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (closeUp==1 && !jointFocus && inspection.gameObject.activeSelf && mouse!=null)
                InspectCircuit(mouse.position.ReadValue());
            else SelectRun(null);
        }

        void InspectionCaptions()
        {
            bool show = !serviceDoor.gameObject.activeSelf;
            if (lidRacks.gameObject.activeSelf != show) lidRacks.gameObject.SetActive(show);
            inspectionBackdrop.enabled = show && closeUp>=.5f;
            if (keyLeft.transform.parent.gameObject.activeSelf != show)
            {
                keyLeft.transform.parent.gameObject.SetActive(show);
                keyRight.transform.parent.gameObject.SetActive(show);
            }
            detailHint.enabled = show && !jointFocus && !dragging;
            if (detailHint.enabled) detailHint.text = closeUp < .5f ?
                "ЛКМ   Вилка    ·    Shift   Грудь, локоть, кисть, колено" : "Укажите узел или жгут";
            if (!show) return;
            bool narrow = !jointFocus && closeUp >= .5f;
            if (narrow != narrowNotes)
            {
                narrowNotes = narrow;
                void Place(UnityEngine.UI.Text note,int sign)
                {
                    var panel = (RectTransform)note.transform.parent;
                    panel.anchoredPosition = new(sign*(narrow ? 519 : 444),74);
                    panel.sizeDelta = narrow ? new(222,90) : new(340,82);
                    note.rectTransform.sizeDelta = panel.sizeDelta-new Vector2(6,0);
                }
                Place(keyLeft,-1);
                Place(keyRight,1);
                detailHint.rectTransform.anchoredPosition = new(narrow ? 519 : 444,14);
            }
            if (jointFocus && closeUp >= .5f)
            {
                var part = limbs[focusSide > 0 ? 1 : 0];
                var loom = kneeFocus ? part.legLoom : part.armLoom;
                if (WristFocus)
                {
                    keyLeft.text = "Запястье   ·   Две оси\nВилка держит поперечную ось.\nВторая ось поворачивает кисть вбок.";
                    keyRight.text = !inputClosed ? "Общий ввод разомкнут" :
                        !part.connected ? "Ветка руки отключена" :
                        loom.reporting ? "Датчик подтвердил сжатие" :
                        loom.requested ? "Кисть движется" : "Пробел   ·   Проба кистей";
                    return;
                }
                keyLeft.text = (kneeFocus ? "Колено" : "Локоть") + "   ·   Редуктор 2 к 1\n" +
                    "Мотор вращает малую шестерню.\n" +
                    (kneeFocus ? "Большая поворачивает голень." : "Большая поворачивает предплечье.");
                keyRight.text = (!inputClosed ? "Общий ввод разомкнут" :
                    !(kneeFocus ? part.legConnected : part.connected) ? "Ветка отключена" :
                    loom.reporting ? (kneeFocus ? "Датчик подтвердил опору" : "Датчик подтвердил сжатие") :
                    loom.requested ? "Привод получил команду" : "Питание есть   ·   Привод ждёт") +
                    (loom.requested ? "\nЖгут огибает ось. При сгибании\nпетли отдают запас провода." :
                        "\nПружина прижимает тормоз.\nВал удерживает положение.");
                return;
            }
            if (closeUp >= .5f)
            {
                keyLeft.text = "Слева аккумулятор.\nВверху плата и память.\nОт сердца в центре\nидёт питание к моторам.";
                keyRight.text = "Медь проводит тепло\nот плат к радиатору.\n" +
                    (!inputClosed ? "Вентилятор стоит.\nОбдува нет." : blowerLoad > .45f ? "Поток воздуха\nотклоняет флажок." : "Вентилятор работает\nна малом ходу.");
                return;
            }
            keyLeft.text = "ЛКМ по крышке руки или ноги\nснимает её. Чтобы вернуть,\nнажмите на крышку в стойке.";
            keyRight.text = "<color=#FFCC72>Питание от сердца</color>\n<color=#FF99B9>Команда от платы</color>\n<color=#74F2EF>Ответ датчика в кисти или стопе</color>";
        }
    }
}
#endif
