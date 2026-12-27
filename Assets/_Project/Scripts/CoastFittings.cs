using UnityEngine;
using UnityEngine.InputSystem;

namespace BORis
{
    // Four ready-made fittings, stored independently with the room. This switch
    // does not award an item, spend resources or advance a harbour storyline.
    [DisallowMultipleComponent]
    public sealed class CoastFittings : MonoBehaviour
    {
        CoastalWeather weather;
        Transform pointer;
        BoxCollider dial, seat, lantern, pot;
        readonly Collider[] obstacles = new Collider[16];
        int selected;
        public Collider Selector => dial;
        public int Selected => selected;

        static readonly string[] Set =
        {
            "Поставить скамью", "Поставить фонарь", "Поставить растение", "Закрепить накладку"
        };
        static readonly string[] Remove =
        {
            "Убрать скамью", "Убрать фонарь", "Убрать растение", "Снять накладку"
        };

        void Awake()
        {
            weather=GetComponent<CoastalWeather>();
            (dial,pointer,seat,lantern,pot)=GetComponent<CoastArchitecture>().FittingSelector();
        }

        void Update()
        {
            pointer.localRotation=Quaternion.RotateTowards(pointer.localRotation,
                Quaternion.AngleAxis(selected*90,Vector3.right),Time.deltaTime*720);
        }

        internal bool TryUse(Collider target,WorkshopSession session,Camera view,bool pressed,
            out bool available,out string text)
        {
            available=false;
            text="";
            // PlayerController already provides the first unobstructed ray hit within reach.
            if(target!=dial || !isActiveAndEnabled || !session || !session.IsProgressReady ||
                !session.Opening.HasStartedShift || session.Opening.AwaitingBoris ||
                !session.Opening.Balcony || !session.Opening.Balcony.isActiveAndEnabled ||
                view.transform.position.z<3.18f || session.IsBorisWalking ||
                session.Transport?.IsCarrying==true || session.Window?.IsCarryingParcel==true ||
                session.Epilogue?.InDialogue==true) return false;

            int previous=selected;
            float delta=Mouse.current?.scroll.ReadValue().y ?? 0;
            if(delta!=0) selected=(selected+(delta<0 ? 1 : 3))%4;
            var keys=Keyboard.current;
            if(keys!=null)
            {
                if(keys.digit1Key.wasPressedThisFrame) selected=0;
                if(keys.digit2Key.wasPressedThisFrame) selected=1;
                if(keys.digit3Key.wasPressedThisFrame) selected=2;
                if(keys.digit4Key.wasPressedThisFrame) selected=3;
            }
            if(selected!=previous) WorkshopAudio.Play(WorkshopSound.LeverPress,.12f,dial.transform.position);

            var w=weather.Progress;
            bool installed=selected switch {0=>w.bench,1=>w.lamp,2=>w.plant,_=>w.oakRail};
            // If a bench is removed with the lamp present, the lamp returns to the floor.
            var footprint=selected switch {0=>seat,1=>lantern,2=>pot,_=>null};
            bool check=footprint && (!installed || selected==0);
            bool occupied=check && Occupied(footprint,view,session.Companion);
            available=!occupied;
            if(pressed && available)
            {
                installed=!installed;
                switch(selected)
                {
                    case 0: w.bench=installed; break;
                    case 1: w.lamp=installed; break;
                    case 2: w.plant=installed; break;
                    case 3: w.oakRail=installed; break;
                }
                weather.SetWorks(w);
                WorkshopSound sound=!installed ? WorkshopSound.PartPickUp : selected switch
                {
                    0=>WorkshopSound.BoardOnSupports,
                    1=>WorkshopSound.FrameCatch,
                    2=>WorkshopSound.ModuleOnMat,
                    _=>WorkshopSound.LatchSnap
                };
                Vector3 at=footprint ? footprint.transform.TransformPoint(footprint.center) : new(1.1f,1.08f,6.57f);
                WorkshopAudio.Play(sound,.23f,at);
            }
            string action=(installed ? Remove : Set)[selected];
            string prompt=occupied ? "Освободите место у окна" : action;
            text=RepairHUD.ShowControlHints
                ? (occupied ? prompt : "ЛКМ · "+action)+"\nКолесо или 1–4 · выбор"
                : prompt;
            return true;
        }

        bool Occupied(BoxCollider part,Camera view,RobotRepair companion)
        {
            // Transform the shape explicitly. A stored object's collider.bounds is empty.
            Vector3 p=part.transform.TransformPoint(part.center);
            var region=new Bounds(new Vector3(p.x,.55f,p.z),new Vector3(part.size.x,1.04f,part.size.z));
            // Include the master's body before the next physics sync and Boris even
            // when his animated walk has temporarily suppressed part colliders.
            if(Overlaps(region,view.transform.position,.33f)) return true;
            if(companion && companion.isActiveAndEnabled)
            {
                if(Overlaps(region,companion.transform.position,.41f)) return true;
                if(companion.TalkAnchor && Overlaps(region,companion.TalkAnchor.position,.41f)) return true;
            }
            int hits=Physics.OverlapBoxNonAlloc(region.center,region.extents,obstacles,
                Quaternion.identity,Physics.AllLayers,QueryTriggerInteraction.Ignore);
            if(hits==obstacles.Length) return true;
            for(int i=0;i<hits;i++)
            {
                Transform other=obstacles[i].transform;
                if(other!=seat.transform && other!=lantern.transform && other!=pot.transform) return true;
            }
            return false;
        }

        static bool Overlaps(Bounds area, Vector3 p,float radius)
        {
            p.y=area.center.y;
            return area.SqrDistance(p)<radius*radius;
        }
    }

    internal sealed partial class CoastArchitecture
    {
        // A small four-stop cam selector clamped to the end post, inside the
        // existing rail collision. Preserve the full width of the sliding threshold.
        internal (BoxCollider,Transform,BoxCollider,BoxCollider,BoxCollider) FittingSelector()
        {
            Vector3 p=new(-3.72f,.916f,5.03f);
            foreach(int s in new[]{-1,1})
            {
                Vector3 q=p-.10f*X+s*.066f*Y;
                Tube(iron,q-.014f*Y,q+.014f*Y,.044f,18);
                Box(iron,q+.036f*X,new(.074f,.03f,.048f),.004f);
            }
            Box(iron,p-.019f*X,new(.076f,.206f,.262f),.021f);
            Box(ochre,p+.019f*X,new(.018f,.191f,.245f),.008f);
            foreach(int s in new[]{-1,1})
            foreach(int t in new[]{-1,1}) Stud(p+.027f*X+s*.073f*Y+t*.094f*Z,X,.006f);
            Tube(black,p+.028f*X,p+.035f*X,.084f,32);
            Tube(ivory,p+.035f*X,p+.039f*X,.078f,32);
            for(int i=0;i<4;i++)
            {
                var q=Quaternion.AngleAxis(90*i,X);
                Box(iron,p+.04f*X+q*(.067f*Y),new(.007f,.016f,.007f),.002f,q);
            }
            var selector=Finish("Балкон • выбор обстановки",coast,p);
            var hit=selector.gameObject.AddComponent<BoxCollider>();
            hit.center=.014f*X;
            hit.size=new(.134f,.206f,.262f);
            Tube(iron,p+.04f*X,p+.069f*X,.043f,24);
            Box(clay,p+.068f*X+.007f*Y,new(.025f,.094f,.028f),.006f);
            Box(ivory,p+.081f*X+.039f*Y,new(.002f,.021f,.004f));
            var pointer=Finish("Поворотная рукоятка",selector,p);
            // Finish expects positions relative to a zero parent. Its baked
            // vertices already have their local pivot subtracted.
            pointer.localPosition=Vector3.zero;

            var seat=bench.GetComponent<BoxCollider>();
            var back=bench.gameObject.AddComponent<BoxCollider>();
            back.center=seat.center+.496f*Y-.16f*Z;
            back.size=new(1.8f,.451f,.067f);
            var lantern=lamp.gameObject.AddComponent<BoxCollider>();
            lantern.center=new(-1.793f,.158f,3.82f);
            lantern.size=new(.198f,.316f,.198f);
            var pot=planter.gameObject.AddComponent<BoxCollider>();
            pot.center=new(-3.57f,.14f,3.96f);
            pot.size=new(.338f,.28f,.338f);
            return (hit,pointer,seat,lantern,pot);
        }
    }
}
