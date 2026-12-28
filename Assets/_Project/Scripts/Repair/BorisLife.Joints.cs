#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;

namespace BORis
{
    public sealed partial class BorisLife
    {
        // Each loom has three conductors. They share the two strain reliefs and
        // a rounded guide outside the pin. All points are in physical world space.
        const int Root = 6, Entry = Root+2, Ramp = 14, Wrap = 16;
        const int Exit = Entry + 2*Ramp + Wrap;
        const int LoomPoints = Exit + 4;
        const float Relief = .2f;

        sealed class LimbLoom
        {
            public LineRenderer supply, returnLead, command;
            public LineRenderer supplyInlet, returnInlet, commandInlet;
            public Pulse request, reply;
            public readonly Vector3[] centre = new Vector3[LoomPoints];
            public readonly float[] wave = new float[Ramp+1];
            public Section upper, lower;
            public Drive root, hinge;
            public Transform sensor, boot, cuff;
            public Renderer lens;
            public bool reporting, requested;
            readonly List<Renderer> covers = new(), mechanisms = new();
            bool? exposed;

            public void Cover(params Transform[] roots)
            {
                foreach (var root in roots) covers.AddRange(root.GetComponentsInChildren<Renderer>(true));
            }

            public void Inside(Transform root) => mechanisms.AddRange(root.GetComponentsInChildren<Renderer>(true));

            public void Cutaway(bool show)
            {
                if (exposed == show) return;
                exposed = show;
                foreach (var skin in covers) skin.enabled = !show;
                foreach (var part in mechanisms) part.enabled = show;
            }
        }

        LimbLoom BuildLimb(bool leg)
        {
            var loom = new LimbLoom
            {
                supply = Cable(leg ? "Leg harness" : "Arm harness",.012f,LoomPoints),
                returnLead = Cable(leg ? "Foot return" : "Feedback",.009f,LoomPoints),
                command = Cable(leg ? "Step command" : "Grip command",.006f,LoomPoints),
                request = Marker(instruction,.026f),
                reply = Marker(glow,.029f)
            };
            LineRenderer Inlet(LineRenderer cable) => Cable(cable.name+" inlet",cable.widthMultiplier,Root);
            loom.supplyInlet = Inlet(loom.supply);
            loom.returnInlet = Inlet(loom.returnLead);
            loom.commandInlet = Inlet(loom.command);
            for (int i=1;i<Ramp;i++)
            {
                float a = i*(Mathf.PI*2/Ramp);
                loom.wave[i] = .8f*(Mathf.Sin(a)-.45f*Mathf.Sin(a*2));
            }
            BuildSection(loom,leg);
            return loom;
        }

        // Tangents from the clamps to the round guide, then the arc on the
        // outside of the bend. As wrap increases, the S-bends in the two
        // sleeves flatten to pay out the same length of wire.
        static Vector3 FlexJoint(LimbLoom loom,Vector3 start,Vector3 pivot,Vector3 end,bool leg)
        {
            var p = loom.centre;
            var a = (start-pivot).normalized;
            var b = (end-pivot).normalized;
            var axis = Vector3.Cross(a,b).normalized;
            float radius = leg ? .061f : .031f;
            float cos = radius/Relief, sin = Mathf.Sqrt(1-cos*cos);
            Vector3 first = a*cos-Vector3.Cross(axis,a)*sin;
            Vector3 last = b*cos+Vector3.Cross(axis,b)*sin;
            Vector3 outside = -(a+b).normalized;
            float arc = 0;
            for (int i=0;i<=Wrap;i++)
            {
                float t = i*(2f/Wrap);
                var normal = t <= 1 ? Vector3.Slerp(first,outside,t) : Vector3.Slerp(outside,last,t-1);
                int j = Entry+Ramp+i;
                p[j] = pivot + normal*radius;
                if (i>0) arc += Vector3.Distance(p[j],p[j-1]);
            }

            float stock = leg ? .54f : .48f;
            float step = Mathf.Sqrt(Relief*Relief-radius*radius)/Ramp;
            float lo = 0, hi = .042f;
            for (int pass=0;pass<10;pass++)
            {
                float bow = (lo+hi)*.5f;
                float length = arc;
                for (int j=1;j<=Ramp;j++)
                {
                    float dz = bow*(loom.wave[j]-loom.wave[j-1]);
                    length += 2*Mathf.Sqrt(step*step + dz*dz);
                }
                if (length<stock) lo = bow;
                else hi = bow;
            }
            for (int i=0;i<Ramp;i++)
            {
                float t = i/(float)Ramp;
                var slack = axis*(loom.wave[i]*(lo+hi)*.5f);
                p[Entry+i] = Vector3.Lerp(pivot+a*Relief,p[Entry+Ramp],t)+slack;
                p[Exit-i] = Vector3.Lerp(pivot+b*Relief,p[Exit-Ramp],t)-slack;
            }
            p[Root] = start;
            p[Root+1] = Vector3.Lerp(start,p[Entry],.54f);
            p[Exit+1] = Vector3.Lerp(p[Exit],end,.48f);
            p[Exit+2] = end;
            return axis;
        }

        void RouteLimb(LimbLoom loom,int sign,bool leg,Vector3 start,Vector3 pivot,
            Vector3 end,Vector3 sensor,bool powered,bool moving,bool reading)
        {
            var line = loom.supply;
            var back = loom.returnLead;
            var command = loom.command;
            bool open = inspection.gameObject.activeSelf;
            bool exposed = open && jointFocus && closeUp >= .5f && focusSide == sign && kneeFocus == leg;
            loom.Cutaway(exposed);
            if (open)
            {
                loom.reporting = reading;
                loom.requested = moving;
                line.sharedMaterial = powered ? flex : insulation;
                back.sharedMaterial = ReturnMaterial(leg ? powered && !service : powered,reading);
                command.sharedMaterial = !powered ? dark : moving ? instruction : controlWire;
                var axis = FlexJoint(loom,start,pivot,end,leg);
                var spine = loom.centre;
                spine[Exit+3] = sensor;
                var separation = axis*(.012f*sign);
                for (int i=Root;i<LoomPoints;i++)
                {
                    var offset = i==Exit+3 ? body.right*(.012f*sign) : separation;
                    line.SetPosition(i,spine[i]+offset);
                    back.SetPosition(i,spine[i]-offset);
                    command.SetPosition(i,spine[i]);
                }
                PoseSection(loom,leg,sign,pivot,axis,powered,moving);
            }
            // Keep the full moving path for timing and measurement. With the
            // cover on, only the first run up to the cabinet gland is visible.
            void Route(LineRenderer cable,LineRenderer inlet)
            {
                cable.enabled = open;
                cable.forceRenderingOff = !exposed;
                inlet.enabled = open && !exposed;
                if (!inlet.enabled) return;
                inlet.sharedMaterial = cable.sharedMaterial;
                for (int i=0;i<Root;i++) inlet.SetPosition(i,cable.GetPosition(i));
            }
            Route(line,loom.supplyInlet);
            Route(back,loom.returnInlet);
            Route(command,loom.commandInlet);
            int visible = exposed ? LoomPoints : Root;
            loom.request.Show(command,moving,false,visiblePoints:visible);
            loom.reply.Show(back,reading,finish:!leg && powered && moving,visiblePoints:visible);
        }
    }
}
#endif
