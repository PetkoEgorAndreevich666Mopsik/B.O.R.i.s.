#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;

namespace BORis
{
    public sealed partial class BorisLife
    {
        // The ends are actual ferrules in the cabinet. In the cutaway they
        // also act as test points. Selection leaves both readings visible.
        sealed class LoomRun
        {
            readonly Renderer from, to, tracer;
            readonly Material jacket;
            readonly List<Renderer> ties = new();
            readonly Vector3[] path;
            bool selected;

            public LoomRun(Transform root,Vector3[] spine)
            {
                from = root.Find("Start ferrule").GetComponent<Renderer>();
                to = root.Find("End ferrule").GetComponent<Renderer>();
                tracer = root.Find("Insulated core").GetComponent<Renderer>();
                jacket = tracer.sharedMaterial;
                foreach (Transform child in root)
                    if (child.name == "Crimp") ties.Add(child.GetComponent<Renderer>());
                path = spine;
            }

            public void Show(Material source,Material target)
            {
                from.sharedMaterial = source;
                to.sharedMaterial = target;
            }

            public void Select(bool on,Material finish)
            {
                if (selected==on) return;
                selected = on;
                tracer.sharedMaterial = on ? finish : jacket;
                foreach (var tie in ties) tie.sharedMaterial = finish;
            }

            // Orthographic ray in cabinet space. The sampled spine also
            // defines the actual swept geometry, including the short bends.
            public float DistanceSquared(Ray ray)
            {
                float best = float.PositiveInfinity;
                foreach (var point in path)
                    best = Mathf.Min(best,Vector3.Cross(ray.direction,point-ray.origin).sqrMagnitude);
                return best;
            }
        }

        LoomRun selectedRun;

        void ShowLooms(RobotPower power)
        {
            var supply = power.Heart ? flex : insulation;
            controllerRun.Show(supply,supply);
            var sense = power.Heart ? signal : dark;
            isolatorRun.Show(sense,sense);
            var tach = !power.Heart ? dark : blowerLoad>.45f ? glow : signal;
            fanRun.Show(tach,tach);
            var turn = ReturnMaterial(power.Awake,encoderTime>0);
            encoderRun.Show(turn,turn);
            foreach (var limb in limbs)
            {
                bool request = limb.armLoom.requested || limb.legLoom.requested;
                bool reply = limb.armLoom.reporting || limb.legLoom.reporting;
                limb.driverRun.Show(!power.Heart ? dark : request ? instruction : controlWire,
                    ReturnMaterial(power.Heart,reply));
            }
            // Each end reports its own support, even if the other leg is isolated.
            pelvicRun.Show(limbs[0].loadPad.sharedMaterial,limbs[1].loadPad.sharedMaterial);
        }

        void SelectRun(LoomRun run)
        {
            if (run==selectedRun) return;
            selectedRun?.Select(false,steel);
            selectedRun = run;
            selectedRun?.Select(true,cream);
        }

        void InspectCircuit(Vector2 pixel)
        {
            var ray = view.ScreenPointToRay(pixel);
            ray = new Ray(body.InverseTransformPoint(ray.origin),body.InverseTransformDirection(ray.direction));
            Vector3 point = ray.GetPoint((-.34f-ray.origin.z)/ray.direction.z);
            float x = Mathf.Abs(point.x), y = point.y;
            bool overPlug(Transform plug) =>
                Vector3.Cross(ray.direction,plug.localPosition-ray.origin).sqrMagnitude <= .047f*.047f;
            // A switch takes precedence over any wire passing behind it.
            string note = null;
            var part = limbs[point.x>0 ? 1 : 0];
            LoomRun run = null;
            if (overPlug(mainBridge))
                note = onBattery ? "Вилка стенда снята.\nВыбран аккумулятор." :
                    inputClosed ? "Ввод стенда\nПитает сердце.\nG разомкнёт цепь." : "Ввод разомкнут.\nАккумулятор отделён.\nG вернёт питание.";
            else if (overPlug(packSwitch))
                note = onBattery ? "Аккумулятор выбран.\nB вернёт стенд." : "Аккумулятор отключён.\nB выберет батарею.";
            else if (overPlug(headPlug))
                note = onBattery ? "Вилка головы\nДо контакта   " + (Power.HeadFeedPowered ? "есть" : "нет") +
                    "\nПосле   " + (Power.HeadPowered ? "есть" : "нет") + (HeadLocked ? "\nСтопор закрыт" : "\nСтопор открыт") :
                    headConnected ? "Вилка головы\nПитает шею, приёмники\nи голосовой блок." : "Голова отключена.\nКисти можно проверить\nотдельно.";
            else if (overPlug(part.plug))
                note = part.connected ? "Вилка руки\nОтсюда питание идёт\nк плечу и кисти." : "Вилка руки вынута.\nПривод удерживает\nтормоз.";
            else if (overPlug(part.legPlug))
                note = part.legConnected ? "Вилка ноги\nБедро и колено\nна одной ветви." : "Вилка ноги вынута.\nДля шага нужны\nобе опоры.";
            else if (x<.073f && Mathf.Abs(y+.057f)<.066f)
                note = inputClosed ? "Сердце\nПять выходов к телу\nи питание платы." : "Сердце без питания.\nПроверьте ввод\nпод ним.";
            else if (point.x>-.086f && point.x<-.034f && y>.063f && y<.117f)
                note = !inputClosed ? "Процессор обесточен.\nОт сердца нет питания." :
                    service ? "Обслуживание\nДоступна местная проба.\nГолова пока спит." :
                    "Процессор\nПолучает ответ датчиков\nи даёт команды\nплатам приводов.";
            else if (point.x>.073f && point.x<.141f && y>.02f && y<.159f)
                note = "Кассета памяти\nТри карты соединены\nс процессором шиной.\nФиксаторы по краю.";
            else if (point.x>.37f && point.x<.433f && y>.04f && y<.154f)
                note = "Флажок на выходе\nОтклоняется сильнее,\nкогда растёт обдув.";
            else if (point.x>.17f && point.x<.319f && y>.033f && y<.163f)
                run = fanRun;
            else if (point.x<-.145f && point.x>-.305f && y>.055f && y<.159f)
                run = isolatorRun;
            else
            {
                float best = .023f*.023f;
                void Try(LoomRun candidate)
                {
                    float gap = candidate.DistanceSquared(ray);
                    if (gap>=best) return;
                    best = gap;
                    run = candidate;
                }
                Try(controllerRun);
                Try(isolatorRun);
                Try(fanRun);
                Try(encoderRun);
                Try(pelvicRun);
                Try(part.driverRun);
                if (run==null && x>.108f && x<.312f && y<-.086f && y>-.231f)
                    run = part.driverRun;
            }
            SelectRun(run);
            if (run==isolatorRun) note = onBattery && inputClosed ? "Питание от батареи.\nПлата видит положение\nпереключателя." :
                "Аккумулятор отключён\nот силовой цепи. Пара\nот изолятора сообщает\nоб этом плате.";
            else if (run==fanRun) note = "Датчик оборотов\nВозвращает плате\nскорость вентилятора.\nРеле над памятью.";
            else if (run==controllerRun) note = "Питание платы\nОт сердца к процессору.\nВилки рук и ног\nего не прерывают.";
            else if (run==encoderRun) note = "Датчик поворота\nСообщает процессору\nо движении шеи.";
            else if (run==pelvicRun) note = "Шина опоры\nСвязывает обе платы.\nНа каждом конце\nответ своей стопы.";
            else if (run==part.driverRun) note = "Плата приводов\nСверху вход от платы\nуправления. Ниже\nвыходы к руке и ноге.";
            if (note!=null) keyLeft.text = note;
        }
    }
}
#endif
