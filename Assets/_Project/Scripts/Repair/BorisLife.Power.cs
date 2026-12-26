#if UNITY_EDITOR
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace BORis
{
    public sealed partial class BorisLife
    {
        bool inputClosed = true, headConnected = true, service, checkBoth;
        float sway;
        int caller;
        Quaternion callFrom;
        AudioSource plugIn, plugOut, relay, handMotor;
        Text leftPlug, rightPlug, inputPlug, serviceSwitch, handTest, keyLeft, keyRight, detailHint;

        RobotPower Supply(Side part) => new(inputClosed,part.connected,true,service,headConnected,part.legConnected);
        RobotPower Power => Supply(Active);
        bool Transferring => Power.Awake && Power.DrivePowered && Clasping && grip<Done &&
                             (LegsConnected || grip<Clamp);
        bool TestingHands => limbs[0].connected && limbs[0].probe > 0 ||
                             limbs[1].connected && limbs[1].probe > 0;
        bool LegsConnected => limbs[0].legConnected && limbs[1].legConnected;
        bool AllConnected => inputClosed && headConnected && LegsConnected && limbs[0].connected && limbs[1].connected;

        bool PowerInput(Keyboard keys, Vector2 cursor, bool down)
        {
            bool Hit(Text t) => down && RectTransformUtility.RectangleContainsScreenPoint((RectTransform)t.transform.parent,cursor);
            bool AtPlug(Transform plug) => down && !dragging && !jointFocus && !serviceDoor.gameObject.activeSelf &&
                Vector2.Distance(cursor,view.WorldToScreenPoint(plug.position)) <= .047f*view.pixelHeight/(2*view.orthographicSize);
            if (keys?.qKey.wasPressedThisFrame == true || Hit(leftPlug) || AtPlug(limbs[0].plug))
                SwitchBranch(limbs[0], -1);
            else if (keys?.eKey.wasPressedThisFrame == true || Hit(rightPlug) || AtPlug(limbs[1].plug))
                SwitchBranch(limbs[1], 1);
            else if (AtPlug(headPlug))
            {
                headConnected = !headConnected;
                if (!headConnected)
                {
                    checkBoth = false;
                    SilenceHead();
                    if (Clasping) StopTransfer();
                }
                ClickPlug(headConnected,0);
            }
            else if (AtPlug(limbs[0].legPlug)) SwitchLeg(limbs[0],-1);
            else if (AtPlug(limbs[1].legPlug)) SwitchLeg(limbs[1],1);
            else if (keys?.gKey.wasPressedThisFrame == true || Hit(inputPlug) || AtPlug(mainBridge))
            {
                inputClosed = !inputClosed;
                if (!inputClosed)
                {
                    Sleep();
                    checkBoth = false;
                }
                else if (TestingHands) handMotor.Play();
                ClickPlug(inputClosed, 0);
            }
            else if (keys?.sKey.wasPressedThisFrame == true || Hit(serviceSwitch))
            {
                if (!service)
                {
                    service = true;
                    // Do not replay an unanswered call as a fresh reach after
                    // the service check. Keep any panel on the carriage.
                    if (!Clasping) caller = 0;
                    Sleep();
                    relay.Play();
                }
                else if (AllConnected && !Clasping && !TestingHands && !dragging)
                    TestHands(true);
            }
            else if (keys?.spaceKey.wasPressedThisFrame == true || Hit(handTest))
            {
                if (!Clasping && !dragging && (!offered || service) && !TestingHands) TestHands(false);
            }
            else return false;
            return true;
        }

        void TestHands(bool full)
        {
            checkBoth = full;
            foreach (var part in limbs)
                if (Supply(part).DrivePowered) part.probe = .001f;
            if (TestingHands && inputClosed) handMotor.Play();
        }

        void AdvancePower(float delta)
        {
            if (!TestingHands) return;
            foreach (var part in limbs)
            {
                if (part.probe <= 0 || !Supply(part).DrivePowered) continue;
                part.probe += delta;
                if (part.probe >= 1.1f) part.probe = 0;
            }
            if (!TestingHands && checkBoth)
            {
                checkBoth = service = false;
                relay.Play();
            }
        }

        void SwitchBranch(Side part, int direction)
        {
            part.connected = !part.connected;
            if (!part.connected)
            {
                checkBoth = false;
                if (part == Active && Clasping || !Clasping && !TestingHands)
                    handMotor.Stop();
                if (part == Active) { contact.Stop(); step.Stop(); }
            }
            else if (inputClosed && part.probe > 0) handMotor.Play();
            ClickPlug(part.connected, direction);
        }

        void SwitchLeg(Side part,int direction)
        {
            part.legConnected = !part.legConnected;
            if (!part.legConnected)
            {
                checkBoth = false;
                if (grip >= Clamp) StopTransfer();
            }
            ClickPlug(part.legConnected,direction);
        }

        void ClickPlug(bool closed, int direction)
        {
            var source = closed ? plugIn : plugOut;
            source.panStereo = .62f * direction;
            source.Play();
        }

        void Sleep()
        {
            SilenceHead();
            StopTransfer();
        }

        void SilenceHead()
        {
            // Keep the pose, but discard the entire interrupted exchange,
            // including any answer that had not yet reached its voice cue.
            heard = false;
            answer.Stop();
            servo.Stop();
        }

        void StopTransfer()
        {
            handMotor.Stop();
            contact.Stop();
            step.Stop();
        }

        void PowerCaptions()
        {
            InspectionCaptions();
            leftPlug.text = limbs[0].connected ? "Q   Отключить руку" : "Q   Подключить руку";
            rightPlug.text = limbs[1].connected ? "E   Отключить руку" : "E   Подключить руку";
            inputPlug.text = inputClosed ? "G   Разомкнуть ввод" : "G   Замкнуть ввод";
            serviceSwitch.text = !service ? "S   Обслуживание" : checkBoth ? "Проверка…" : "S   Полная проверка";
            handTest.text = "Пробел   Проба кистей";
            if (dragging) return;
            if (service)
                hint.text = Clasping ? "R   Разгрузить руки для проверки" :
                    !AllConnected ? "Обслуживание   ·   Проверьте соединения" : "Обслуживание";
            else if (!inputClosed || TestingHands || Clasping && !Power.DrivePowered)
                hint.text = "";
            else if (!headConnected) hint.text = Clasping ? "Подключите голову для продолжения" :
                "Голова отключена   ·   Пробел   Проба кистей";
            else if (!LegsConnected && grip >= Clamp && grip < Done)
                hint.text = "Шаг остановлен   ·   Подключите обе ноги";
            if (closeUp >= .5f)
                hint.text = jointFocus ? "Отпустите Shift для общего вида" :
                    service && Clasping ? "R   Разгрузить" :
                    service && !AllConnected ? "Проверьте вилки" :
                    !headConnected ? "Голова отключена" :
                    !LegsConnected && grip >= Clamp && grip < Done ? "Подключите ноги" : "ЛКМ   Разъём";
        }
    }
}
#endif
