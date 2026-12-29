#if UNITY_EDITOR
using UnityEngine;

namespace BORis
{
    public sealed partial class BorisLife
    {
        // Each loom has three conductors. They share the two strain reliefs and
        // a rounded guide outside the pin. All points are in physical world space.
        const int Root = 6, Entry = Root+2, Ramp = 14, Wrap = 16;
        const int Hinge = Entry + Ramp;
        const int Exit = Entry + 2*Ramp + Wrap;
        const int LoomPoints = Exit + 4;
        const float Relief = .2f;

        sealed class LimbLoom
        {
            public LineRenderer supply, returnLead, command;
            public LineRenderer supplyInlet, returnInlet, commandInlet;
            public LineRenderer supplyEnd, returnEnd, commandEnd;
            public Pulse request, reply;
            public readonly Vector3[] centre = new Vector3[LoomPoints];
            public readonly float[] wave = new float[Ramp+1];
            public Section upper, lower;
            public Drive root, hinge;
            public Transform sensor, boot;
            public Renderer lens;
            public bool reporting, requested;
        }

        LimbLoom BuildLimb(bool leg)
        {
            int count = leg ? LoomPoints : LoomPoints+2;
            var loom = new LimbLoom
            {
                supply = Cable(leg ? "Leg harness" : "Arm harness",.012f,count),
                returnLead = Cable(leg ? "Foot return" : "Feedback",.009f,count),
                command = Cable(leg ? "Step command" : "Grip command",.006f,count),
                request = Marker(instruction,.026f),
                reply = Marker(glow,.029f)
            };
            LineRenderer Inlet(LineRenderer cable) => Cable(cable.name+" inlet",cable.widthMultiplier,Root);
            loom.supplyInlet = Inlet(loom.supply);
            loom.returnInlet = Inlet(loom.returnLead);
            loom.commandInlet = Inlet(loom.command);
            LineRenderer End(LineRenderer cable) => Cable(cable.name+" end",cable.widthMultiplier,count-Hinge);
            loom.supplyEnd = End(loom.supply);
            loom.returnEnd = End(loom.returnLead);
            loom.commandEnd = End(loom.command);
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
            bool preview = open && jointFocus && !WristFocus && closeUp >= .5f &&
                focusSide == sign && kneeFocus == leg;
            bool top = loom.upper.Show(open,preview);
            bool bottom = loom.lower.Show(open,preview);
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
                void Bundle(int i,Vector3 centre,Vector3 offset)
                {
                    line.SetPosition(i,centre+offset);
                    back.SetPosition(i,centre-offset);
                    command.SetPosition(i,centre);
                }
                for (int i=Root;i<=Exit+1;i++) Bundle(i,spine[i],separation);
                if (leg)
                {
                    Bundle(Exit+2,end,separation);
                    Bundle(Exit+3,sensor,body.right*(.012f*sign));
                }
                else
                {
                    // Bend the bundle alongside the pin, then follow the moving
                    // output journal and the duct in the palm casting.
                    var part = limbs[sign>0 ? 1 : 0];
                    var fork = part.wristFork;
                    var rocker = part.wristRocker;
                    Bundle(Exit+2,end+fork.right*.015f,fork.forward*.010f);
                    Bundle(Exit+3,end+rocker.up*.026f+rocker.right*.005f,rocker.forward*.010f);
                    // Continue through the heel and along the centre of the casting.
                    var guide = end+rocker.up*.064f-part.palm.up*.010f;
                    Bundle(Exit+4,guide,part.wrist.forward*.0095f);
                    Bundle(Exit+5,sensor,part.palm.right*(.012f*sign));
                }
                PoseSection(loom,leg,sign,pivot,axis,powered,moving);
            }
            // Preserve the full path and signal timing. A single removed
            // cover exposes only the run on that side of the hinge.
            int count = top ? Hinge+1 : Root;
            void Route(LineRenderer cable,LineRenderer inlet,LineRenderer end)
            {
                cable.enabled = open;
                cable.forceRenderingOff = !top || !bottom;
                inlet.enabled = open && cable.forceRenderingOff;
                end.enabled = open && bottom && !top;
                if (!inlet.enabled) return;
                inlet.sharedMaterial = cable.sharedMaterial;
                if (inlet.positionCount != count) inlet.positionCount = count;
                for (int i=0;i<count;i++) inlet.SetPosition(i,cable.GetPosition(i));
                if (!end.enabled) return;
                end.sharedMaterial = cable.sharedMaterial;
                for (int i=Hinge;i<cable.positionCount;i++) end.SetPosition(i-Hinge,cable.GetPosition(i));
            }
            Route(line,loom.supplyInlet,loom.supplyEnd);
            Route(back,loom.returnInlet,loom.returnEnd);
            Route(command,loom.commandInlet,loom.commandEnd);
            int tail = bottom ? Hinge : line.positionCount;
            loom.request.Show(command,moving,false,visiblePoints:count,visibleAfter:tail);
            loom.reply.Show(back,reading,finish:!leg && powered && moving,visiblePoints:count,visibleAfter:tail);
        }
    }
}
#endif
