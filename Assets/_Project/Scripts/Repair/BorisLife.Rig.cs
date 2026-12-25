#if UNITY_EDITOR
using UnityEngine;

namespace BORis
{
    public sealed partial class BorisLife
    {
        const float WristOffset = .179f;
        const float ShoulderX = .544f, ArmLength = .313f;

        sealed class Side
        {
            public Transform eye, ear, thigh, shin, knee, foot, upper, forearm, elbow, palm, finger, pad, panel, bed;
            public Renderer pickup, sent, back, sole, handle;
            public Transform wrist, wide, slim;
            public readonly Transform[] pads = new Transform[2];
            public readonly Transform[] jaws = new Transform[2];
        }

        readonly Side[] limbs = { new(), new() };
        Side Active => limbs[side > 0 ? 1 : 0];
        Transform body, head, lamp;
        readonly Transform[] grille = new Transform[5];
        readonly Vector3[] loop = new Vector3[25];
        LineRenderer ribbon;

        void BuildBody()
        {
            body = Child(transform, "Chassis", default);
            head = Child(body, "Neck", default);
            BuildShell();
            for (int i=0; i<2; i++) BuildSide(limbs[i], 2*i-1);
        }

        void BuildSide(Side part, int s)
        {
            var root = Child(transform, s < 0 ? "Left of frame" : "Right of frame", default);
            BuildShellSide(part,s);
            BuildArm(part, root, s);
            BuildLeg(part,root);

            Piece(root,"Rail",new(s*1.57f,.486f,PanelZ),new(1.52f,.079f,.19f),steel);
            Piece(root,"Stop",new(s*.83f,.571f,PanelZ),new(.079f,.19f,.16f),brass);
            Piece(root,"Stand",new(1.63f*s,.222f,PanelZ),new(.168f,.45f,.17f),dark);
            part.bed = Piece(root,"Rubber rest",default,new(.576f,.07f,.134f),rubber);
            part.panel = Child(root,"Panel",default);
            Piece(part.panel,"Lip",default,new(.58f,.462f,.088f),cream);
            Piece(part.panel,"Enamel",new(0,0,-.044f),new(.518f,.399f,.021f),enamel);
            for (int j=-1; j<=1; j+=2)
                Disc(part.panel,"Rivet",new(.208f*s,j*.149f,-.064f),.037f,.011f,brass);
            Piece(part.panel,"Handhold",new(.045f*s,.003f,-.062f),new(.238f,.084f,.039f),dark);
            part.handle = Piece(part.panel,"Bar",new(.045f*s,.027f,-.088f),new(.202f,.032f,.042f),steel)
                .GetComponent<Renderer>();
        }

        void Pose()
        {
            float t = side == 0 ? 0 : time;
            float gaze = Ease(t,Look,Look+.22f);
            float yaw = Ease(t,Turn,Reply-.12f);
            float notice = Ease(t,Listen,Look-.06f) - Ease(t,Look-.06f,Look+.09f);
            float weight = Ease(grip,Clamp+.08f,Lift-.1f);
            float settle = .25f*Ease(grip,Land-.32f,Land+.12f) + .75f*Ease(grip,Land,Done);
            float load = weight - settle;
            float dip = Ease(grip,Land-.14f,Land+.1f) - Ease(grip,Land+.1f,Done);
            float rise = Ease(grip,Lift-.09f,Lift+.31f) - Ease(grip,Lift+.31f,Land);
            body.localPosition = new(side*(.088f*settle-.156f*load),
                1.086f + .005f*Mathf.Sin(2.8f*time) - .028f*weight + .018f*rise - .022f*dip,-.062f*settle);
            body.localRotation = Quaternion.Euler(0,0, side*(4*load-1.6f*settle));
            head.localPosition = new(0,.664f,0);
            float pitch = neckFocus * Mathf.Lerp(10,19,neckTravel);
            float turn = 31*yaw + neckFocus * Mathf.Lerp(11,-3,neckTravel);
            head.localRotation = Quaternion.Euler(-pitch-4*notice,-side*turn,-4*(1-yaw)-side*(notice*4+yaw*3));
            lamp.localScale = Vector3.one * (.052f + .017f*notice);
            float talking = t < Reply || t > Ready ? 0 : Mathf.Abs(Mathf.Sin((t-Reply)*13));
            for (int j=0; j<grille.Length; j++)
            {
                grille[j].localScale = new(.012f,.023f + (.058f - .016f*Mathf.Abs(j-2))*talking,.01f);
                grille[j].GetComponent<Renderer>().sharedMaterial = talking > 0 ? amber : steel;
            }
            BendRibbon();
            for (int i=0; i<2; i++)
            {
                var part = limbs[i];
                int s = 2*i-1;
                bool near = s == side;
                float aim = gaze*.074f-yaw*.048f + eyeFocus*Mathf.Lerp(.042f,-.004f,eyeTravel);
                part.eye.localPosition = new(s*.117f+side*aim,.019f-eyeFocus*Mathf.Lerp(.029f,.045f,eyeTravel),-.217f);
                part.eye.localScale = new(.121f,.015f,.121f*(1-.75f*notice));
                part.pickup.sharedMaterial = near && t < Turn ? amber : dark;
                part.sent.sharedMaterial = near && Clasping ? amber : dark;
                part.back.sharedMaterial = near && grip >= Clamp ? glow : dark;
                PlantFoot(part, s, near, load);
                float give = near ? .023f*Press : 0;
                float x = s*(StopX+Travel*(near ? 1-feed : 1));
                part.panel.localPosition = new(x,PanelY-give,PanelZ);
                part.handle.sharedMaterial = near && CanFeed ? (dragging ? glow : amber) : steel;
                part.handle.transform.localPosition = new(.045f*s,near && dragging ? .004f : .027f,-.088f);
                part.bed.localPosition = new(x,.55f-give*.5f,PanelZ);
                part.bed.localScale = new(.576f,.049f-give,.134f);
                CatchEdge(part, s, near);
            }
        }

        void CatchEdge(Side part, int s, bool near)
        {
            float t = near ? grip : 0;
            float balance = near ? 0 : Ease(grip,Touch,Clamp+.28f) - Ease(grip,Land+.08f,Done);
            float raise = Ease(t,0,.40f);
            float reach = Ease(t,.195f,.52f);
            float lower = Ease(t,.46f,Touch);
            float swing = Ease(t,0,.20f) - Ease(t,.34f,.495f);
            float offer = Ease(t,.115f,.43f);

            // Keep the fingers inside the stop until they are high enough. The off hand
            // follows the weight transfer with a small counter-swing, then relaxes again.
            Vector3 rest = body.TransformPoint(s*.592f,-.376f+.430f*balance,-.191f-.304f*balance);
            Vector3 edge = part.panel.position + new Vector3(-s*.222f,.239f,0);
            Vector3 wrist = Vector3.Lerp(rest,edge + new Vector3(-s*WristOffset,.048f,0),reach);
            wrist.y = Mathf.Lerp(rest.y,edge.y+.048f,raise) + .158f*(raise-lower);
            wrist.z = Mathf.Lerp(rest.z,edge.z,Ease(t,0,.25f)) - .094f*swing;
            float turn = Mathf.Lerp(87-23*balance,0,offer);
            float span = Mathf.Lerp(.094f,WristOffset,offer);
            var offset = Quaternion.Euler(0,0,-s*turn) * new Vector3(s*span,0,0);
            offset.z -= .171f*swing+.137f*balance;
            var bridge = offset + Vector3.back*(offer*.064f);
            var socket = Quaternion.FromToRotation(Vector3.right*s,bridge);
            part.palm.position = wrist + offset - Vector3.up*.048f;
            var cuff = slimGrip ? part.slim : part.wide;
            cuff.SetPositionAndRotation(wrist + bridge*.5f,socket);
            cuff.localScale = new((bridge.magnitude-.080f)/.083f,1,1);
            part.palm.localRotation = Quaternion.Euler(0,-s*27*(1-offer),-s*9*(1-offer));
            part.wrist.position = wrist;
            part.wrist.rotation = socket;
            float open = Ease(t,.16f,.46f) - Ease(t,Touch,Clamp);
            part.finger.localRotation = Quaternion.Euler(30*open-25*(1-offer),0,0);
            part.pad.localPosition = part.finger.localPosition +
                part.finger.localRotation * new Vector3(0,-.059f,.029f);
            part.pad.localRotation = part.finger.localRotation;
            BendArm(part,s);
        }

        void PlantFoot(Side part, int s, bool near, float load)
        {
            float t = near ? grip : 0;
            float swing = Ease(t,Lift+.13f,Land);
            float lift = .089f * (Ease(t,Lift+.13f,Lift+.43f) - Ease(t,Lift+.43f,Land));
            float roll = -12*Ease(t,Lift,Lift+.23f) + 21*Ease(t,Lift+.23f,Land-.1f) - 9*Ease(t,Land,Land+.19f);
            // Rock about the bottom corners of the sole. Keep the floor contact fixed
            // until toe-off and again from heel strike to full support.
            float pivotZ = Mathf.Lerp(-.219f,.121f,Ease(t,Lift+.275f,Land-.155f));
            var pivot = new Vector3(0,0,pivotZ);
            var rotation = Quaternion.Euler(roll,0,0);
            part.foot.localRotation = rotation;
            part.foot.localPosition = new Vector3(s*(.19f+.187f*swing),lift,-.125f*swing) + (pivot-rotation*pivot);
            part.sole.sharedMaterial = lift > .001f ? rubber : !near && load > .5f ? glow : jade;
            Joint(part.thigh,part.shin,part.knee,body.TransformPoint(s*.19f,-.345f,0),
                part.foot.TransformPoint(0,.137f,0), Vector3.back, .326f);
            part.knee.rotation = Quaternion.Slerp(part.thigh.rotation,part.shin.rotation,.5f);
        }

        // The head carries one ferrule. Solve for the bow, keeping the same strip
        // between it and the fixed clamp even when Boris looks down at the edge.
        void BendRibbon()
        {
            Vector3 start = new(0,.292f,-.265f);
            Vector3 end = head.localPosition + head.localRotation * new Vector3(0,-.175f,-.151f);
            float low = 0, high = .25f;
            for (int pass = 0; pass < 10; pass++)
            {
                float bow = (low + high) * .5f;
                float length = 0;
                for (int j = 0; j < loop.Length; j++)
                {
                    float u = j / (loop.Length - 1f);
                    loop[j] = Vector3.Lerp(start,end,u) +
                        Mathf.Sin(Mathf.PI*u) * new Vector3(bow,.04f*(2*u-1),-.076f);
                    if (j > 0) length += Vector3.Distance(loop[j-1],loop[j]);
                }
                if (length < .476f) low = bow;
                else high = bow;
            }
            ribbon.SetPositions(loop);
        }

        // Equal-length links. The elbow or knee stays on the pole side of the chord.
        static Vector3 BendPoint(Vector3 from, Vector3 to, Vector3 pole, float length)
        {
            var delta = to-from;
            var bend = Vector3.ProjectOnPlane(pole,delta).normalized;
            return (from+to)*.5f + bend*Mathf.Sqrt(Mathf.Max(0,length*length-delta.sqrMagnitude*.25f));
        }

        static void Joint(Transform first, Transform second, Transform hinge, Vector3 from, Vector3 to, Vector3 pole, float length)
        {
            hinge.position = BendPoint(from,to,pole,length);
            Link(first,from,hinge.position);
            Link(second,hinge.position,to);
        }

        static void Link(Transform rod, Vector3 from, Vector3 to)
        {
            rod.position = (from+to)*.5f;
            rod.rotation = Quaternion.FromToRotation(Vector3.down,to-from);
            var scale = rod.localScale;
            scale.y = Vector3.Distance(from,to);
            rod.localScale = scale;
        }
    }
}
#endif
