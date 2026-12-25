using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using static BORis.MiraControllerModel;

namespace BORis
{
    public sealed partial class MiraBench
    {
        MiraControllerModel station;
        bool servicing, magnified, reassembling;
        int reading;
        float lens;
        Transform Pcb => station.Board.Root;

        bool ServiceRect(int i, out Rect rect)
        {
            var slot = slots[i];
            var p = Project(slot.position - slot.up*.168f);
            var next = Project(slot.position - slot.up*.168f + slot.right*.178f);
            float width = Mathf.Clamp(Mathf.Abs(next.x-p.x)-4,34,58);
            rect = new Rect(p.x-width/2,p.y-2,width,25);
            return rect.x > 0 && rect.xMax <= W && rect.y > 0 && rect.yMax < H-58 &&
                (rect.xMax < W-326 || rect.y > (current.history[0].mode != null ? 199 : 109));
        }

        int ServiceButton()
        {
            for (int i=2; i<slots.Length; i++)
                if (State.At(i)>=0 && ServiceRect(i,out var r) && r.Contains(CursorGui)) return i;
            return -1;
        }

        bool OverCradle() => !OverPanel() && Within(station.Root,.212f,.204f,.02f);

        void PutDown()
        {
            if (!OverCradle()) { Drop(DropSlot()); return; }
            // Reserve a return spot even when the block came straight from Mira.
            int slot = held;
            if (slot < 2)
            {
                slot = 2;
                while (slot < slots.Length && State.At(slot) >= 0) slot++;
                if (slot == slots.Length || Blocked(State.Move(held,slot))) { Drop(-1); return; }
            }
            held = -1;
            StartService(slot);
        }

        void StartService(int slot)
        {
            if (Blocked(State.BeginService(slot))) return;
            servicing = true;
            reassembling = magnified = iron = false;
            lens = reading = 0;
            messageUntil = 0;
            station.Board.ShowJoint(State.DamagedPin,State.Seam);
            Run(Transfer(slot,true));
        }

        void FinishService()
        {
            ReleaseTool();
            int slot = State.ServiceSlot;
            if (!Blocked(State.EndService())) Run(Transfer(slot,false));
        }

        void FocusBench(float focus, float close, float detail)
        {
            Vector3 target = Vector3.Lerp(new Vector3(0,.060f,.030f),
                BoardTray + Vector3.right*(.061f*detail), close);
            float height = Mathf.Lerp(.385f,Mathf.Lerp(.161f,.084f,detail),close);
            float width = Mathf.Lerp(.448f,Mathf.Lerp(.255f,.123f,detail),close);
            float distance = Mathf.Max(height,width/view.aspect) / (2*Mathf.Tan(22*Mathf.Deg2Rad));
            var tilt = transform.rotation * Quaternion.Euler(74+close*(8+detail*5),0,0);
            var position = station.Root.TransformPoint(target) - tilt*Vector3.forward*distance;
            if (focus < 1)
            {
                CameraPose();
                position = Vector3.Lerp(view.transform.position,position,focus);
                tilt = Quaternion.Slerp(view.transform.rotation,tilt,focus);
            }
            view.transform.SetPositionAndRotation(position,tilt);
            view.fieldOfView = Mathf.Lerp(49,44,focus);
        }

        IEnumerator Transfer(int slot, bool toBench)
        {
            var block = blocks[State.At(slot)];
            var start = toBench ? new Pose(block.position,block.rotation) : slots[slot];
            Vector3 end = station.Root.TransformPoint(0,.066f,.024f);
            Quaternion roll = transform.rotation * Quaternion.Euler(-90,0,0) * Quaternion.Euler(0,0,-90);
            WorkshopAudio.Play(WorkshopSound.PartPickUp,.2f);
            bool seatedHere = !toBench;
            for (float t=0;t<1;t+=Delta/.86f)
            {
                float k = toBench ? t : 1-t;
                float u = Ease(k/.75f);
                bool settled = k >= .75f;
                if (settled != seatedHere)
                {
                    seatedHere = settled;
                    block.gameObject.SetActive(!settled);
                    station.Housing.gameObject.SetActive(settled);
                    if (settled) WorkshopAudio.Play(WorkshopSound.ModuleOnMat,.20f,end);
                }
                block.SetPositionAndRotation(Vector3.Lerp(start.position,end,u)
                    + Vector3.up*(.13f*Mathf.Sin(Mathf.PI*u)), Quaternion.Slerp(start.rotation,roll,u));
                FocusBench(Ease(k),0,0);
                yield return null;
            }
            station.Housing.gameObject.SetActive(toBench);
            block.gameObject.SetActive(!toBench);
            servicing = toBench;
            if (toBench) FocusBench(1,0,0);
            else
            {
                Set(block,slots[slot]);
                CameraPose();
                WorkshopAudio.Play(WorkshopSound.ModuleOnMat,.22f,block.position);
                bool empty = State.CanPlace(slot,0) == null || State.CanPlace(slot,1) == null;
                Say("Блок " + Names[State.At(slot)] + " на коврике" +
                    (empty ? ". Перенесите его в гнездо" : ""));
            }
        }

        IEnumerator Clip(int i)
        {
            bool away = State.Unlatched(i);
            bool snapped = false;
            for (float t=0; t<1; t+=Delta/.24f)
            {
                float k = Ease(Mathf.Min(1,t*1.45f)) + .09f*Mathf.Sin(t*Mathf.PI*3)*t;
                station.Flex(i,away ? k : 1-k);
                // The catch seats before the tongue finishes vibrating.
                if (!snapped && t >= .65f)
                {
                    WorkshopAudio.Play(WorkshopSound.LatchSnap,away ? .22f : .31f,station.Clips[i].position);
                    snapped = true;
                }
                yield return null;
            }
            station.Flex(i,away ? 1 : 0);
        }

        IEnumerator PlacePart(bool board)
        {
            bool removing = board ? State.BoardOut : State.LidOff;
            var part = board ? Pcb : station.Lid;
            var home = board ? BoardHome : LidHome;
            var tray = board ? BoardTray : LidTray;
            WorkshopAudio.Play(WorkshopSound.PartPickUp,.16f);
            // Rise clear of the locating pins before translating across the rim.
            for (float t=0; t<1; t+=Delta/(board ? .78f:.63f))
            {
                float k = removing ? t : 1-t;
                float u = Ease(Mathf.InverseLerp(.18f,.8f,k));
                part.localPosition = Vector3.Lerp(home,tray,u) + Vector3.up*(.085f*Mathf.Sin(Mathf.PI*k));
                part.localRotation = Quaternion.Euler((board ? -7:9)*Mathf.Sin(Mathf.PI*k),0,0);
                if (board) FocusBench(1,Ease(Mathf.InverseLerp(.34f,1,k)),lens);
                yield return null;
            }
            part.localPosition = removing ? tray : home;
            part.localRotation = Quaternion.identity;
            if (board) FocusBench(1,removing ? 1:0,0);
            reassembling = !removing;
            WorkshopAudio.Play(board ? WorkshopSound.BoardOnSupports :
                removing ? WorkshopSound.LidInTray : WorkshopSound.PartInstall, board ? .24f : .19f,part.position);
        }

        void MoveBoard()
        {
            ReleaseTool();
            iron = false;
            if (Blocked(State.ToggleBoard())) return;
            if (State.BoardOut) { magnified = false; lens = 0; }
            Run(PlacePart(true));
        }

        // All interaction points are measured on the same physical plane as the artwork.
        Vector3 OnSurface(Transform part, float y)
        {
            Ray ray = view.ScreenPointToRay(pointer);
            var plane = new Plane(part.up,part.position + part.up*y);
            if (plane.Raycast(ray,out float distance))
                return part.InverseTransformPoint(ray.GetPoint(distance));
            return Vector3.one;
        }

        bool Within(Transform part, float halfX, float halfZ, float surface = 0)
        {
            Vector3 p = OnSurface(part,surface);
            return Mathf.Abs(p.x) <= halfX && Mathf.Abs(p.z) <= halfZ;
        }

        int ClipAtPointer()
        {
            for (int i=0;i<2;i++)
                if (Within(station.Clips[i],.019f,.022f)) return i;
            return -1;
        }

        void CheckBoard()
        {
            ReleaseTool();
            bool ok = State.DamagedPin < 0;
            reading = ok ? 1 : -1;
            WorkshopAudio.Play(ok ? WorkshopSound.StandPassed : WorkshopSound.StandFailed,.18f);
            Say(ok ? "Сигнал устойчив. Плату можно вернуть в корпус" :
                "Цепь разомкнута. Проверьте выводы колодки",2.4f);
        }

        void UpdateController(Mouse mouse, Keyboard key)
        {
            if (mouse == null) { ReleaseTool(); return; }
            bool click = mouse.leftButton.wasPressedThisFrame;
            int control = click ? HoverControl() : -1;
            if (click) messageUntil = 0;
            if (key?.escapeKey.wasPressedThisFrame == true || control == 0) { FinishService(); return; }
            if (State.BoardOut)
            {
                if (control == 1 || key?.eKey.wasPressedThisFrame == true) { MoveBoard(); return; }
                if (control == 2 || key?.spaceKey.wasPressedThisFrame == true) { CheckBoard(); return; }
                float wheel = mouse.scroll.ReadValue().y;
                if (control == 3 || key?.fKey.wasPressedThisFrame == true || wheel != 0)
                {
                    ReleaseTool();
                    magnified = wheel == 0 ? !magnified : wheel > 0;
                    return;
                }
                if (control >= 4 || key?.digit1Key.wasPressedThisFrame == true ||
                    key?.digit2Key.wasPressedThisFrame == true || mouse.rightButton.wasPressedThisFrame)
                {
                    ReleaseTool();
                    iron = control == 5 || key?.digit2Key.wasPressedThisFrame == true;
                    WorkshopAudio.Play(iron ? WorkshopSound.ToolPickUp : WorkshopSound.FrameCatch,.15f);
                    messageUntil = 0;
                    return;
                }
                lens = Mathf.MoveTowards(lens,magnified ? 1 : 0,Delta/.32f);
                FocusBench(1,1,Ease(lens));
                BoardInput(mouse);
                return;
            }
            FocusBench(1,0,0);
            if (!click || OverServiceUI()) return;
            int clip = ClipAtPointer();
            if (clip >= 0)
            {
                if (!Blocked(State.ToggleClip(clip))) Run(Clip(clip));
            }
            else if (Within(station.Lid,.125f,.046f,.013f))
            {
                if (!Blocked(State.ToggleLid())) Run(PlacePart(false));
            }
            else if (State.LidOff && Within(Pcb,.109f,.038f)) MoveBoard();
        }
    }
}
