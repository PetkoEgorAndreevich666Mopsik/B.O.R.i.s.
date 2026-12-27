using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using Part = BORis.BobBenchState.Part;
using GearKind = BORis.BobBenchState.GearKind;
using Cue = BORis.BobBenchAudio.Cue;

namespace BORis
{
    public sealed partial class BobBench
    {
        enum Destination { Mount, Rest, Mat }
        Transform item;
        Fixture heldDish;
        Part heldPart;
        GearKind heldWheel;
        Pose mount, rest;
        bool canMount, canRest;
        internal Vector3? CarryContact => carry?.Contact;
        internal Vector3? GripPosition => carry?.GripPosition;

        static Pose Location(Transform node) => new(node.position,node.rotation);

        void TakeDish(Fixture dish)
        {
            if (service) { Say("Поднимите опору рычагом у колёс"); return; }
            if (dish == Fixture.Tray && (Table.cup || Table.meal))
            { Say("Сначала уберите посуду с подноса"); return; }
            if (dish != Fixture.Tray && !Table.tray)
            { Say("Сначала передайте Бобу поднос"); return; }
            (mount,rest,canRest) = dish switch
            {
                Fixture.Cup => (rig.CupSeat,rig.CupHome,Table.cup),
                Fixture.Meal => (rig.MealSeat,rig.MealHome,Table.meal),
                _ => (rig.TraySeat,rig.TrayHome,Table.tray)
            };
            canMount = !canRest;
            BeginCarry(rig.Node(dish.ToString()),dish);
        }

        void TakeSpare()
        {
            mount = Location(rig.Node("Drive"));
            rest = Location(rig.StockDrive);
            canMount = OnPad && !OpenLid;
            canRest = false;
            if (!canMount) Say("Для замены закрепите закрытый привод на стенде");
            BeginCarry(rig.StockDrive,Fixture.Spare);
        }

        void TakePart(Part part,GearKind kind)
        {
            // Sample both sockets from the actual assembled rig. This also keeps
            // the target aligned when the stand or workbench is rotated.
            var node = part == Part.Gear ? rig.Wheel(kind) : rig.Node(part.ToString());
            Pose(part,0,kind);
            mount = Location(node);
            Pose(part,1,kind);
            rest = Location(node);
            Pose();
            canMount = State.Off(part) && State.Blocked(part) == null;
            canRest = part == Part.Gear ? !State.Replacement && State.Installed == kind || Table.Parked(part,kind) :
                !State.Off(part) || Table.Parked(part);
            buyingGear = !Demo && part == Part.Gear && kind == GearKind.New && canMount && !State.GearUsed;
            // The socket ghosts belong to the seated panel. Esc calls Pose()
            // and restores them without changing the saved assembly.
            rig.PoseScrewHeads(part);
            BeginCarry(node,Fixture.None,part,kind);
        }

        void BeginCarry(Transform node,Fixture fixture, Part part = Part.None,GearKind kind = GearKind.Empty)
        {
            DropDriver();
            contextHint = null;
            item = node;
            heldDish = fixture;
            heldPart = part;
            heldWheel = kind;
            carry.Begin(node, pointer, buttonHeld: Mouse.current.leftButton.isPressed);
        }

        void CancelCarry()
        {
            carry.Cancel();
            buyingGear = false;
            Pose();
        }

        void MovePart(Vector2 at,bool rotate,Vector2 delta,float scroll,bool pressed,bool released)
        {
            carry.Tick(at,rotate,delta,scroll);
            float radius = heldDish switch
            {
                Fixture.Tray => .12f,
                Fixture.Cup or Fixture.Meal => .055f,
                _ => heldPart is Part.Gear or Part.Low ? .06f : .095f
            };
            if (canMount) carry.Target((int)Destination.Mount,mount,radius);
            if (canRest) carry.Target((int)Destination.Rest,rest,radius);
            if (!carry.Released(pressed,released)) return;
            var where = (Destination)carry.Selected;
            Pose target;
            if (where == Destination.Mount) target = mount;
            else if (where == Destination.Rest) target = rest;
            else if (heldPart is Part.Vest or Part.Skirt or Part.Low or Part.Belt or Part.Drive or Part.DriveLid or Part.Gear
                && carry.TryTable(rest.rotation,out target,rig.Root)) where = Destination.Mat;
            else
            {
                CancelCarry();
                if (carry.Contact.HasValue) Say("Здесь не хватает места для детали", 1.5f);
                return;
            }
            carry.Finish();
            buyingGear = false;
            Run(Place(where,target));
        }

        IEnumerator Place(Destination where, Pose target)
        {
            var start = Location(item);
            bool install = where == Destination.Mount;
            bool steel = where == Destination.Rest && heldPart is Part.Vest or Part.Skirt;
            float length = Vector3.Distance(start.position,target.position);
            float duration = Mathf.Clamp(.13f+length*.12f,.14f,.42f);
            var other = rig.Node("Drive");
            for (float t=0;t<1;t+=Dt/duration)
            {
                float u = Ease(t);
                // The steel seat arrests the drop sharply. On the mat the
                // last millimetres ease out with the rest of the movement.
                var arc = Vector3.up*(Mathf.Min(.14f,length*.22f)*Mathf.Sin((steel ? t : u)*Mathf.PI));
                item.SetPositionAndRotation(Vector3.Lerp(start.position,target.position,u)+arc,
                    Quaternion.Slerp(start.rotation,target.rotation,u));
                if (heldDish == Fixture.Spare)
                    other.position = Vector3.Lerp(mount.position,rest.position,u)+arc-transform.right*.12f*Mathf.Sin(u*Mathf.PI);
                yield return null;
            }
            switch (heldDish)
            {
                case Fixture.Tray: Table.tray = install; break;
                case Fixture.Cup: Table.cup = install; break;
                case Fixture.Meal: Table.meal = install; break;
                case Fixture.Spare:
                    State.ExchangeDrive();
                    turn = 0;
                    break;
                default:
                    if (heldPart == Part.Gear)
                    {
                        // Inspecting or parking a spare never purchases it.
                        if (install || !State.Replacement && heldWheel == State.Installed)
                        {
                            State.SwapGear(install ? heldWheel : GearKind.Empty);
                            turn = 0;
                        }
                        Table.Forget(heldPart,heldWheel);
                        if (where == Destination.Mat) Table.Place(heldPart,transform,target,heldWheel);
                    }
                    else
                    {
                        if (State.Off(heldPart) == install) State.Toggle(heldPart);
                        Table.Forget(heldPart);
                        if (where == Destination.Mat) Table.Place(heldPart,transform,target);
                        if (heldPart == Part.Drive)
                        {
                            Table.onStand = where == Destination.Rest;
                            if (!OnPad) Table.closeUp = false;
                        }
                    }
                    break;
            }
            Commit();
            if (heldDish == Fixture.Cup) sound.Play(Cue.Cup);
            else if (heldDish == Fixture.Meal) sound.Play(Cue.Meal);
            else if (heldPart == Part.Gear) sound.Play(Cue.Gear);
            else if (heldPart == Part.Belt) sound.Play(Cue.Belt);
            else if (install) WorkshopAudio.Play(WorkshopSound.PartInstall,.23f,target.position);
            else if (where == Destination.Mat || steel) WorkbenchCarry.Land(target.position,steel);
            else WorkshopAudio.Play(heldPart == Part.Drive ? WorkshopSound.ModuleOnMat : WorkshopSound.LidInTray,
                .23f,target.position);
            if (heldPart == Part.Drive && OnPad)
            {
                WorkshopAudio.Play(WorkshopSound.LatchSnap,.16f,target.position);
                Say("Привод закреплён. Нажмите на кнопку стенда для проверки.");
            }
        }
    }
}
