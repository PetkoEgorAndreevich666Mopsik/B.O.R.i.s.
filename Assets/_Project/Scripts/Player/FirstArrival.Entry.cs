using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BORis
{
    // Entry.fbx has a mesh per finish and per articulated part. The two sides
    // of the portal share a single kit, including the material instances.
    internal sealed partial class C07Workshop
    {
        readonly Dictionary<string,List<(Mesh mesh,Material finish)>> entryParts = new();
        internal bool HasEntry => entryParts.Count != 0;

        void PrepareEntry(Dictionary<string,Material> shop)
        {
            var kit = Resources.Load<GameObject>("C07Workstations/Entry");
            if (!kit) return;
            var surfaces = new Dictionary<string,Material>(shop);
            Material Finish(string slot, int hex, float metal, float gloss)
            {
                var m = Paint("C-07 / 09 • "+slot,hex,metal,gloss);
                m.SetTexture("_BaseMap",Resources.Load<Texture2D>("C07Console/Enamel"));
                surfaces[slot] = m;
                return m;
            }
            Finish("carbon",0x666365,.34f,.35f);
            Finish("patina",0x756f67,.43f,.47f);
            Finish("seal",0x201e1b,.025f,.21f);
            Finish("vermilion",0xc34329,.16f,.56f);
            Finish("wool",0x273444,.01f,.13f);
            Finish("jacket",0xc18732,.02f,.24f);
            Finish("hide",0x70432e,.025f,.32f);
            var zinc = Finish("zinc",0xdad9d2,.37f,.42f);
            var steelMap = Resources.Load<Texture2D>("C07Workstations/Spangle");
            if (steelMap) zinc.SetTexture("_BaseMap",steelMap);
            var pane = new Material(glass) {name="09 • смотровые стёкла",color=new Color(.144f,.176f,.18f,.39f)};
            pane.SetFloat("_Smoothness",.91f);
            owned.Add(pane);
            surfaces["sight"] = pane;
            surfaces["opal"] = Paint("09 • янтарное стекло",0xffc57b,.03f,.33f,1.39f);
            foreach (var f in kit.GetComponentsInChildren<MeshFilter>(true))
            {
                int split = f.name.IndexOf('_');
                if (!f.sharedMesh || split < 1 || !surfaces.TryGetValue(f.name.Substring(split+1),out var material))
                {
                    entryParts.Clear();
                    return;
                }
                var group = f.name.Substring(0,split);
                if (!entryParts.TryGetValue(group,out var list))
                    entryParts[group] = list = new();
                list.Add((f.sharedMesh,material));
            }
            foreach (string name in new[]{"Hooks","Settle","Cart","Jamb","Panel","Wing","Handle","Clamp","Lower","Upper","Crank"})
                if (!entryParts.ContainsKey(name)) { entryParts.Clear(); break; }
        }

        internal void AttachEntry(string group, Transform parent)
        {
            if (group == "Cart")
            {
                var contact = owned.Find(o=>o is Material m && m.name=="Contact • workshop") as Material;
                if (contact)
                {
                    ContactPad(contact,new(0,.0024f,0),1.03f,.693f);
                    Flush(parent);
                }
            }
            foreach (var (mesh,material) in entryParts[group])
            {
                var node = new GameObject(mesh.name,typeof(MeshFilter),typeof(MeshRenderer));
                node.transform.SetParent(parent,false);
                node.GetComponent<MeshFilter>().sharedMesh = mesh;
                var surface = node.GetComponent<MeshRenderer>();
                surface.sharedMaterial = material;
                if (material.renderQueue >= (int)RenderQueue.Transparent)
                    surface.shadowCastingMode = ShadowCastingMode.Off;
            }
        }
    }

    public sealed partial class FirstArrival
    {
        Transform servicePivot, crank09, topPin, bottomPin;
        BoxCollider wingHandle, wingBody;
        float wingPhase;
        bool blockedWing;
        const float ReleasePhase = .29f;
        const float WingAngle = 88f;

        bool InstallEntry(Transform face, Transform fixedLeaf, BoxCollider stop)
        {
            var portal = swingDoor.transform.parent;
            var art = portal.parent.GetComponentInChildren<C07Workshop>(true);
            if (!art || !art.HasEntry) return false;
            var frame = Group("Портал 09",portal,Vector3.zero);
            frame.rotation = Quaternion.identity;
            portal.parent.Find("Stencil exit").gameObject.SetActive(false);
            var sill = portal.parent.Find("Threshold");
            if (sill) sill.GetComponent<Renderer>().enabled = false;
            // The key and striker still use the original lock centre.
            foreach (var original in new[]{face,fixedLeaf,doorLever})
                original.GetComponent<MeshRenderer>().enabled = false;
            art.AttachEntry("Jamb",frame);
            art.AttachEntry("Panel",face);
            art.AttachEntry("Handle",doorLever);
            swingDoor.HasVisionSlots = true;
            servicePivot = Group("Ось малой створки",frame,new(-.678f,0,0));
            fixedLeaf.SetParent(servicePivot,false);
            fixedLeaf.SetLocalPositionAndRotation(new(.678f,0,0),Quaternion.identity);
            wingBody = stop;
            art.AttachEntry("Wing",fixedLeaf);
            art.AttachEntry("Clamp",fixedLeaf);
            topPin = Group("Верхняя тяга",fixedLeaf,Vector3.zero);
            bottomPin = Group("Нижняя тяга",fixedLeaf,Vector3.zero);
            crank09 = Group("Шпингалет 09",fixedLeaf,new(-.601f,1.115f,.134f));
            art.AttachEntry("Upper",topPin);
            art.AttachEntry("Lower",bottomPin);
            art.AttachEntry("Crank",crank09);
            wingHandle = crank09.gameObject.AddComponent<BoxCollider>();
            wingHandle.center = new(.018f,-.046f,.005f);
            wingHandle.size = new(.098f,.212f,.084f);
            wingPhase = state.serviceWingOpen ? 1 : 0;
            PoseServiceWing();

            foreach (Transform item in stand)
                if (item.TryGetComponent<MeshRenderer>(out var old)) old.enabled = false;
            art.AttachEntry("Cart",stand);
            Mark(frame,"C-07",new(0,2.771f,-.197f),.52f,true);
            WarmPool(frame,new(0,2.65f,.598f),1.48f,3.03f,new(0,-1,-.22f));
            // Indirect task light from the luggage side and the corridor fixtures.
            var bounce = Group("Отражение • холл",frame,new(.11f,1.76f,-1.79f)).gameObject.AddComponent<Light>();
            bounce.type = LightType.Spot;
            bounce.color = new(.91f,.939f,1);
            bounce.spotAngle = 96;
            bounce.innerSpotAngle = 48;
            bounce.range = 3.1f;
            bounce.intensity = 2.23f;
            bounce.transform.localRotation = Quaternion.LookRotation(new(0,-.385f,1));
            WarmPool(frame,new(-1.25f,2.47f,1.635f),2.52f,3.33f,new(-.1f,-1,-.85f));
            return true;
        }

        internal void ParkStand()
        {
            if (!servicePivot || !state.casePlaced || !state.connected || session.CompletedOrders == 0) return;
            // Once the bench arrives, park the cart in the gap beside the rack.
            // The lid, photograph and hit targets all travel with it.
            stand.SetPositionAndRotation(new(-4.76f,0,-5.557f),Quaternion.Euler(0,-90,0));
        }

        // Pull both rods clear before swinging away from the room. One phase
        // variable lets the player reverse anywhere, even during unlatching.
        static float WingRotation(float phase) =>
            WingAngle*Mathf.SmoothStep(0,1,Mathf.InverseLerp(ReleasePhase,1,phase));

        void PoseServiceWing()
        {
            float lift = Mathf.SmoothStep(0,1,wingPhase/ReleasePhase);
            topPin.localPosition = Vector3.down * (.049f*lift);
            bottomPin.localPosition = Vector3.up * (.049f*lift);
            crank09.localRotation = Quaternion.Euler(0,0,73*lift);
            servicePivot.localRotation = Quaternion.Euler(0,WingRotation(wingPhase),0);
            swingDoor.ServiceWingUnlatched = wingPhase > 0;
        }

        void TickServiceWing()
        {
            if (!servicePivot) return;
            float target = state.serviceWingOpen ? 1 : 0;
            if (wingPhase == target) return;
            float next = Mathf.MoveTowards(wingPhase,target,Time.deltaTime/.83f);
            if (Mathf.Max(wingPhase,next) > ReleasePhase)
            {
                var turn = Quaternion.Euler(0,WingRotation(next),0);
                var centre = servicePivot.position + turn * (wingBody.transform.localPosition + wingBody.center);
                // Move() keeps a skin around the controller which is absent
                // from overlap queries. Stop before that skin is displaced.
                float clearance = player.GetComponent<CharacterController>().skinWidth + .01f;
                var half = wingBody.size*.5f + new Vector3(clearance,0,clearance);
                if (swingDoor.OccupiedByPlayer(centre,half,turn))
                {
                    if (!blockedWing) Notify("Нужно отойти от створки");
                    blockedWing = true;
                    return;
                }
            }
            blockedWing = false;
            if ((wingPhase < ReleasePhase) != (next < ReleasePhase))
                WorkshopAudio.Play(WorkshopSound.LatchSnap,.23f,crank09.position);
            wingPhase = next;
            PoseServiceWing();
            if (wingPhase == target)
                WorkshopAudio.Play(WorkshopSound.FrameCatch,.22f,crank09.position);
        }
    }
}
