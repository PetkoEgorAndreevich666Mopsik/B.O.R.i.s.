using UnityEngine;
using UnityEngine.InputSystem;

namespace BORis
{
    public sealed partial class MiraBench
    {
        AudioSource hiss;
        ParticleSystem flux;
        int hoveredPin = -1, pressing = -1, previousSector = -1;
        bool iron, applying;
        float heat, pressure, workedUntil;

        void PrepareFlux()
        {
            var tool = GetComponentInChildren<SolderingTool>(true);
            var source = tool ? tool.GetComponentInChildren<ParticleSystem>(true) : null;
            if (!source) return;
            flux = Instantiate(source,station.Root);
            flux.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = flux.main;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.18f,.36f);
            main.startSize = new ParticleSystem.MinMaxCurve(.0025f,.005f);
            main.startSpeed = .036f;
            var shape = flux.shape;
            shape.radius = .00075f;
            flux.transform.localRotation = Quaternion.Euler(-51,-28,0);
        }

        void ReleaseTool()
        {
            applying = false;
            hoveredPin = pressing = previousSector = -1;
            heat = pressure = workedUntil = 0;
            if (hiss) { hiss.Stop(); hiss.volume = 0; }
            if (flux && flux.isEmitting) flux.Stop();
            if (station == null) return;
            station.Iron.gameObject.SetActive(false);
            station.Board.Press(-1,0);
        }

        static int PinAt(Vector3 local)
        {
            for (int i=0; i<8; i++)
                if ((MiraCircuitBoard.Pin(i)-local).sqrMagnitude < .0099f*.0099f) return i;
            return -1;
        }

        void BoardInput(Mouse mouse)
        {
            if (OverServiceUI()) { ReleaseTool(); return; }
            var local = OnSurface(Pcb,.002f);
            hoveredPin = PinAt(local);
            bool click = mouse.leftButton.wasPressedThisFrame;
            if (!iron)
            {
                if (click)
                {
                    pressure = 0;
                    station.Board.Press(-1,0);
                    pressing = hoveredPin;
                    if (pressing < 0) { Say("Попробуйте слегка нажать на выводы колодки"); return; }
                    bool loose = pressing == State.DamagedPin;
                    WorkshopAudio.Play(loose ? WorkshopSound.ConnectorOff : WorkshopSound.FrameCatch,.12f);
                    Say("Вывод " + (pressing+1) + (loose ? "   ·   Люфт. По кругу видна трещина" :
                        "   ·   Сидит плотно"),1.55f);
                }
                if (pressing >= 0)
                {
                    bool heldHere = mouse.leftButton.isPressed && hoveredPin == pressing;
                    float target = heldHere ? pressing == State.DamagedPin ? 1 : .075f : 0;
                    pressure = Mathf.MoveTowards(pressure,target,Delta*9);
                    station.Board.Press(pressing,pressure);
                    if (!heldHere && pressure == 0)
                    {
                        if (pressing == State.DamagedPin) WorkshopAudio.Play(WorkshopSound.FrameCatch,.09f);
                        pressing = -1;
                    }
                }
                return;
            }

            if (click)
            {
                if (applying && SettingsMenu.ToggleHoldEnabled) { ReleaseTool(); return; }
                if (reading == 1) Blocked("Цепь исправна. Пайка не нужна");
                else if (hoveredPin < 0) Blocked("Коснитесь жалом кольца припоя");
                else if (hoveredPin != State.DamagedPin) Blocked("Здесь шов цел. Проверьте соседние выводы");
                else applying = true;
            }
            if (!SettingsMenu.ToggleHoldEnabled && !mouse.leftButton.isPressed) applying = false;
            bool atFault = hoveredPin >= 0 && hoveredPin == State.DamagedPin;
            Vector3 offset = atFault ? local-MiraCircuitBoard.Pin(hoveredPin) : Vector3.zero;
            bool contact = applying && atFault && offset.sqrMagnitude > .0018f*.0018f;
            var point = contact ? MiraCircuitBoard.Pin(hoveredPin) + offset.normalized*.006f : local;
            bool over = Mathf.Abs(point.x)<.114f && Mathf.Abs(point.z)<.043f;
            station.Iron.gameObject.SetActive(over);
            if (over)
            {
                // Lift along the view ray to clear components without shifting the aiming point.
                var tip = Pcb.TransformPoint(point);
                if (!contact) tip = Vector3.MoveTowards(tip,view.transform.position,.017f);
                station.Iron.SetPositionAndRotation(tip,
                    Pcb.rotation * Quaternion.FromToRotation(Vector3.up,new Vector3(.94f,.55f,-.94f)));
            }
            if (contact)
            {
                heat = Mathf.MoveTowards(heat,1,Delta/.21f);
                float angle = Mathf.Atan2(offset.z,offset.x)*Mathf.Rad2Deg;
                if (heat >= 1) Stroke(Mathf.FloorToInt(Mathf.Repeat(angle,360)/30)%12);
                if (!iron) return; // Last sector parked the iron and silenced it.
            }
            else
            {
                heat = Mathf.MoveTowards(heat,0,Delta/.16f);
                previousSector = -1;
            }
            float volume = contact && (heat < 1 || workedUntil > Time.unscaledTime) ? .16f : 0;
            hiss.pitch = .84f+.24f*heat;
            hiss.volume = Mathf.MoveTowards(hiss.volume,volume,Delta*1.7f);
            if (volume > 0 && !hiss.isPlaying) hiss.Play();
            if (hiss.volume == 0 && hiss.isPlaying) hiss.Stop();
            if (flux)
            {
                flux.transform.position = station.Iron.position + Pcb.up*.001f;
                if (volume > 0 && heat > .6f && !flux.isEmitting) flux.Play();
                else if (volume == 0 && flux.isEmitting) flux.Stop();
            }
        }

        void Stroke(int sector)
        {
            if (sector == previousSector) return;
            int pin = State.DamagedPin;
            int before = State.Seam;
            // Bridge a short arc missed between frames, never jump across the centre.
            if (previousSector >= 0)
            {
                int delta = (sector-previousSector+18)%12-6;
                if (Mathf.Abs(delta)==2) State.Solder(pin,(previousSector+System.Math.Sign(delta)+12)%12);
            }
            previousSector = sector;
            State.Solder(pin,sector);
            if (before == State.Seam) return;
            reading = 0;
            station.Board.ShowJoint(State.DamagedPin,State.Seam);
            workedUntil = Time.unscaledTime+.13f;
            if (State.DamagedPin >= 0) return;
            ReleaseTool();
            iron = false;
            WorkshopAudio.Play(WorkshopSound.SolderComplete,.21f);
            Say("Шов замкнулся. Проверьте цепь пробелом",3);
        }
    }
}
