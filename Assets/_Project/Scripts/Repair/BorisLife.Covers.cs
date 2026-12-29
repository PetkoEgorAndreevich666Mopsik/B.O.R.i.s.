#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;

namespace BORis
{
    public sealed partial class BorisLife
    {
        readonly List<Section> sections = new(8);
        Transform lidRacks;
        const float PadHeight = .068f;

        void BuildLidRacks()
        {
            lidRacks = Child(transform,"Lid racks",default);
            for (int sign=-1;sign<=1;sign+=2)
            {
                var rack = Child(lidRacks,sign<0 ? "Left rack" : "Right rack",new(0,0,-.58f));
                Piece(rack,"Base",new(sign*.891f,.027f,0),new(.87f,.054f,.17f),jade);
                Piece(rack,"Front rail",new(sign*.891f,.066f,-.058f),new(.865f,.034f,.024f),dark);
                for (int i=0;i<4;i++)
                {
                    float x = sign*SlotX(i);
                    Piece(rack,"Rest",new(x,.061f,0),new(.197f,.014f,.108f),rubber);
                    Piece(rack,"Backstop",new(x,.103f,.014f),new(.114f,.098f,.027f),steel);
                    Piece(rack,"Index",new(x,.066f,-.071f),new(.086f,.011f,.004f),i%2==0 ? cream : jade);
                }
            }
            lidRacks.gameObject.SetActive(false);
        }

        static float SlotX(int slot) => .57f+.214f*slot;

        // A bench lid has a permanent seat on the moving link. Its travel
        // belongs to the inspection view, never to the kinematic chain.
        sealed class Section
        {
            public Transform frame, stay, seat, lid;
            public Vector3 rack;
            public Bounds pick;
            public bool removed;
            public float travel;
            readonly List<Renderer> covers = new(), mechanisms = new();
            bool? exposed;

            public void Cover(params Transform[] roots)
            {
                foreach (var root in roots)
                foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
                    if (!renderer.transform.IsChildOf(lid)) covers.Add(renderer);
            }

            public void Inside(Transform root) => mechanisms.AddRange(root.GetComponentsInChildren<Renderer>(true));

            public void Inside(Drive drive)
            {
                Inside(drive.housing);
                if (drive.trunnion) Inside(drive.trunnion);
                Inside(drive.bus);
                Inside(drive.pilot);
                Inside(drive.takeoff);
            }

            public bool Show(bool open,bool preview)
            {
                if (!open) removed = false;
                travel = open ? Mathf.MoveTowards(travel,removed ? 1 : 0,Time.deltaTime/.4f) : 0;
                // Lift off normal to the flange before carrying the plate to
                // its place. Reversing the motion picks up at the same point.
                float lift = Ease(travel,0,.29f);
                float carry = Ease(travel,.29f,1);
                var raised = seat.position - seat.forward*(.094f*lift);
                var arc = new Vector3(0,.12f,-.55f)*(4*carry*(1-carry));
                lid.SetPositionAndRotation(Vector3.Lerp(raised,rack,carry)+arc,
                    Quaternion.Slerp(seat.rotation,Quaternion.identity,carry));
                bool hideLid = preview && travel==0;
                if (lid.gameObject.activeSelf == hideLid) lid.gameObject.SetActive(!hideLid);
                bool show = preview || travel > .12f;
                if (exposed != show)
                {
                    exposed = show;
                    foreach (var skin in covers) skin.enabled = !show;
                    foreach (var part in mechanisms) part.enabled = show;
                }
                return show;
            }

            public void Pick(Ray ray,ref Section chosen,ref float nearest)
            {
                void Test(Transform face,ref Section hit,ref float range)
                {
                    var local = new Ray(face.InverseTransformPoint(ray.origin),face.InverseTransformVector(ray.direction));
                    if (!pick.IntersectRay(local,out float distance)) return;
                    float depth = (face.TransformPoint(local.GetPoint(distance))-ray.origin).sqrMagnitude;
                    if (depth >= range) return;
                    range = depth;
                    hit = this;
                }
                Test(seat,ref chosen,ref nearest);
                if (travel>0) Test(lid,ref chosen,ref nearest);
            }
        }

        void FitLid(Section section,Transform mount,Vector3 centre,float yaw,
            float width,float height,Material paint,int sign,int slot)
        {
            sections.Add(section);
            var seat = section.seat = Child(mount,"Lid seat",centre);
            seat.localRotation = Quaternion.Euler(0,yaw,0);
            var plate = section.lid = Child(seat,"Removable lid",default);
            section.rack = transform.TransformPoint(sign*SlotX(slot),PadHeight+(height-.005f)*.5f,-.58f);
            section.pick = new Bounds(new(0,0,.024f),new(width,height,.125f));

            // The same perimeter seal and slotted fasteners as the chest.
            Piece(plate,"Gasket",new(0,0,-.002f),new(width-.005f,height-.005f,.005f),dark);
            Piece(plate,"Enamel",new(0,0,-.014f),new(width-.009f,height-.009f,.022f),paint);
            void Fasten(int x,int y)
            {
                var p = new Vector3(x*(width*.5f-.028f),y*(height*.5f-.028f),-.025f);
                Disc(plate,"Seat",p,.022f,.003f/drum.bounds.size.y,dark);
                Disc(plate,"Screw",p+Vector3.back*.002f,.016f,.004f/drum.bounds.size.y,brass);
                Piece(plate,"Slot",p+Vector3.back*.004f,new(.012f,.0035f,.001f),rubber)
                    .localRotation = Quaternion.Euler(0,0,x*28);
            }
            for (int j=-1;j<=1;j+=2)
            {
                Fasten(j,j);
                if (slot==1) Fasten(j,-j);
            }
            if (slot<2)
            {
                for (int i=-1;i<=1;i++)
                    Piece(plate,"Vent",new(0,i*.019f,-.025f),new(width*.43f,.010f,.002f),dark,fingerShell);
            }
            else if (paint == jade)
            {
                for (int i=-1;i<=1;i++)
                {
                    var vent = new Vector3(0,i*.018f,-.025f);
                    Piece(plate,"Vent",vent,new(width*.42f,.009f,.003f),dark);
                    Piece(plate,"Louvre",vent+new Vector3(0,.005f,-.002f),
                        new(width*.45f,.006f,.006f),jade).localRotation = Quaternion.Euler(22,0,0);
                }
            }
        }

        void ToggleLid(Vector2 cursor)
        {
            var ray = view.ScreenPointToRay(cursor);
            Section chosen = null;
            float nearest = float.PositiveInfinity;
            foreach (var section in sections) section.Pick(ray,ref chosen,ref nearest);
            if (chosen==null) return;
            chosen.removed = !chosen.removed;
            relay.Play();
        }
    }
}
#endif
