using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using Stage = BORis.ZhuzhaSandProgress.Stage;

namespace BORis
{
    [System.Serializable]
    public struct ZhuzhaSandProgress
    {
        public enum Stage { Packed, Placed, Ready, Stripe, Clean }
        public Stage stage;
        public bool drawerOpen, emptied;
        public float collected;

        public bool ReadyForDispatch => stage == Stage.Packed && !drawerOpen;
        public bool Valid() => (uint)stage <= (uint)Stage.Clean &&
            (!drawerOpen || stage == Stage.Packed) && collected >= 0 && collected <= 1;
        public float Load => collected == 0 && !emptied ? .2f : collected;
    }

    public sealed partial class ZhuzhaBench
    {
        ZhuzhaSweep sweep;
        WorkbenchCarry sandHand;
        bool sandMoving;
        Transform sandItem, drawerGrip;
        Pose extendedDrawer;
        float folding;
        Stage? drawnStage;
        static readonly string[] drawerParts =
            { "Drawer", "DrawerLatch", "SandPile", "InletFlap", "OutletFront", "OutletRear" };

        public Vector3 TrayHome => sweep.TrayHome;
        public Vector3 TinHome => sweep.TinHome;
        public Vector3 TrayPlace => sweep.TrayPlace;
        internal bool CarryingSand => sandHand != null && sandHand.Active;
        bool CanFlipSand => State.Sand.ReadyForDispatch;
        bool Deployed => State.Sand.stage != Stage.Packed;

        string SandGoal => State.Sand.drawerOpen ? "Задвиньте ящик за ручку." : State.Sand.stage switch
        {
            Stage.Placed => "Возьмите банку справа и насыпьте песок на настил.",
            Stage.Ready => "Нажмите треугольник для проверки уборки.",
            Stage.Stripe or Stage.Clean => "Уберите настил на место справа.",
            _ => "Разложите складной настил перед Жужей."
        };

        string SandHint => CarryingSand ? sandItem == drawerGrip
            ? State.Sand.Load > 0 ? "К банке • высыпать песок       К направляющим • задвинуть" : "Вернуть ящик на направляющие"
            : sandItem == sweep.Tray && Deployed ? "Уберите настил на место справа." : SandGoal
            : hover switch
            {
                "TrialTray" => Deployed ? "Сложить настил" : "Настил для проверки",
                "SandTin" => "Банка с песком",
                "DrawerLatch" when State.Sand.drawerOpen => "Задвинуть ящик",
                "Drawer" or "DrawerLatch" or "SandPile" or "OutletFront" or "OutletRear" =>
                    State.Sand.drawerOpen ? "Взять ящик" : "Выдвинуть ящик",
                _ => null
            };

        void SetupSand()
        {
            sweep = customer.Trial;
            sweep.Show(true);
            sandHand = new WorkbenchCarry(transform, view);
            PoseSand();
        }

        string PickSand(Ray ray, float maxDistance) => sweep?.Pick(ray, maxDistance);

        void PoseSand()
        {
            if (sweep == null || sandMoving || CarryingSand) return;
            if (Deployed) PositionForTrial(ZhuzhaSweep.Park);
            if (State.Sand.drawerOpen) rig.PullDrawer(1,false);
            if (drawnStage == State.Sand.stage) return;
            if (!Deployed) rig.Roll(0);
            sweep.Restore(State.Sand);
            drawnStage = State.Sand.stage;
        }

        void PositionForTrial(float travel)
        {
            rig.Root.position = customer.Center + transform.forward * travel;
            rig.Roll(travel);
        }

        void CancelSand()
        {
            sandHand?.Cancel();
            if (sweep == null) return;
            ReleaseDrawer();
            sandItem = null;
            testing = sweeping = sandMoving = false;
            drawnStage = null;
            sweep.Empty(0);
            PoseSand();
        }

        void DisposeSand()
        {
            CancelSand();
            sweep = null;
        }

        bool HandleSand(Mouse mouse, Keyboard keys)
        {
            if (CarryingSand)
            {
                if (keys.rKey.wasPressedThisFrame) sandHand.Align();
                MoveSand(mouse);
                return true;
            }
            if (!mouse.leftButton.wasPressedThisFrame || mouse.rightButton.isPressed) return false;
            if (hover is not ("TrialTray" or "SandTin" or "Drawer" or "DrawerLatch" or "SandPile"
                or "OutletFront" or "OutletRear")) return false;
            if (motor || State.Inverted) { Say("Сначала поставьте Жужу на колёса."); return true; }

            if (hover == "TrialTray")
            {
                if (State.Sand.drawerOpen) { Say(SandGoal); return true; }
                sandItem = sweep.Tray;
                folding = Deployed ? 1 : 0;
                // The folded footprint fits the shelf. Folding begins as the
                // tray leaves the mat, and is reversible until released.
                sweep.Fold(0);
                sweep.Clear();
            }
            else if (hover == "SandTin")
            {
                if (State.Sand.stage != Stage.Placed) { Say(SandGoal); return true; }
                sandItem = sweep.Tin;
            }
            else
            {
                if (Deployed) { Say("Сначала уберите настил."); return true; }
                if (!State.Sand.drawerOpen || hover == "DrawerLatch")
                {
                    AnimateSand(SlideDrawer(!State.Sand.drawerOpen));
                    return true;
                }
                TakeDrawer();
                sandItem = drawerGrip;
            }
            drawnStage = null;
            sandHand.Begin(sandItem, pointer, buttonHeld: Mouse.current.leftButton.isPressed);
            return true;
        }

        void MoveSand(Mouse mouse)
        {
            if (OverPaper)
            {
                if (SettingsMenu.ToggleHoldEnabled ? mouse.leftButton.wasPressedThisFrame : mouse.leftButton.wasReleasedThisFrame)
                    CancelSand();
                return;
            }
            bool tray = sandItem == sweep.Tray;
            bool drawer = sandItem == drawerGrip;
            if (tray && folding > 0)
            {
                folding = Mathf.MoveTowards(folding,0,Dt/.29f);
                sweep.Fold(Ease(folding));
            }
            sandHand.Tick(pointer,mouse.rightButton.isPressed,mouse.delta.ReadValue(),mouse.scroll.ReadValue().y);
            if (drawer)
            {
                sandHand.Target(0,extendedDrawer,.14f);
                if (State.Sand.Load > 0) sandHand.Target(1,new Pose(TinHome + transform.up*.09f,transform.rotation),.15f);
            }
            else if (tray)
                sandHand.Target(0,new Pose(Deployed ? TrayHome : TrayPlace,transform.rotation),.23f);
            else
                sandHand.Target(0,new Pose(TrayPlace + transform.forward*.198f,transform.rotation),.34f);

            if (!sandHand.Released(mouse.leftButton.wasPressedThisFrame,mouse.leftButton.wasReleasedThisFrame)) return;
            int target = sandHand.Selected;
            if (target < 0) { CancelSand(); return; }
            sandHand.Finish();
            if (drawer) AnimateSand(ReturnDrawer(target == 1));
            else if (tray) AnimateSand(PlaceTray(!Deployed));
            else AnimateSand(PourSand());
        }

        void AnimateSand(IEnumerator action)
        {
            sandMoving = true;
            Run(FinishSand(action));
        }

        IEnumerator FinishSand(IEnumerator action)
        {
            yield return action;
            sandMoving = false;
            sandItem = null;
            drawnStage = null;
            Commit();
        }

        IEnumerator SetDown(Transform item, Pose goal)
        {
            var start = new Pose(item.position,item.rotation);
            float length = Vector3.Distance(start.position,goal.position);
            float lift = Mathf.Min(.68f,length*.68f);
            float duration = Mathf.Clamp(.14f+length*.22f,.16f,.46f);
            for (float t=0;t<1;t+=Dt/duration)
            {
                float u = Ease(t);
                var pos = Vector3.Lerp(start.position,goal.position,u) + Vector3.up * (lift*Mathf.Sin(Mathf.PI*u));
                item.SetPositionAndRotation(pos, Quaternion.Slerp(start.rotation,goal.rotation,u));
                yield return null;
            }
            item.SetPositionAndRotation(goal.position,goal.rotation);
        }

        IEnumerator PlaceTray(bool deploy)
        {
            if (!deploy)
            {
                for (;folding>0;folding-=Dt/.29f)
                {
                    sweep.Fold(Ease(folding));
                    yield return null;
                }
                sweep.Fold(0);
            }
            yield return SetDown(sweep.Tray,new Pose(deploy ? TrayPlace : TrayHome,transform.rotation));
            WorkshopAudio.Play(WorkshopSound.ModuleOnMat,.23f,sweep.Tray.position);
            for (float t=0;t<1;t+=Dt/.72f)
            {
                PositionForTrial(ZhuzhaSweep.Park * (deploy ? Ease(t) : 1-Ease(t)));
                yield return null;
            }
            PositionForTrial(deploy ? ZhuzhaSweep.Park : 0);
            if (deploy)
            {
                WorkshopAudio.Play(WorkshopSound.HingeMotion,.2f,sweep.Tray.position);
                for (float t=0;t<1;t+=Dt/.45f)
                {
                    sweep.Fold(Ease(t));
                    yield return null;
                }
                sweep.Fold(1);
                WorkshopAudio.Play(WorkshopSound.BoardOnSupports,.2f,sweep.Tray.position);
            }
            State.Sand.stage = deploy ? Stage.Placed : Stage.Packed;
        }

        IEnumerator PourSand()
        {
            yield return SetDown(sweep.Tin,sweep.PourPose(0));
            for (float t=0;t<1;t+=Dt/2.4f)
            {
                sweep.Sprinkle(t);
                yield return null;
            }
            sweep.Sprinkle(1);
            yield return SetDown(sweep.Tin,new Pose(TinHome,transform.rotation));
            WorkshopAudio.Play(WorkshopSound.ModuleOnMat,.16f,TinHome);
            State.Sand.stage = Stage.Ready;
        }

        void StartPass()
        {
            if (State.Sand.stage != Stage.Ready) { Say(SandGoal); return; }
            AnimateSand(SandPass());
        }

        IEnumerator SandPass()
        {
            testing = true;
            WorkshopAudio.Play(WorkshopSound.TestStart,.22f,bench.TestButton.transform.position);
            bool jam = left.Condition != CleanerDrive.Fault.None;
            float initial = State.Sand.Load;
            for (float t=0;t<1;t+=Dt/4.1f)
            {
                sweeping = t < .59f;
                PositionForTrial(sweep.Pass(t,jam,initial));
                yield return null;
            }
            PositionForTrial(sweep.Pass(1,jam,initial));
            testing = sweeping = false;
            bool passed = State.TrySweep();
            State.Sand.stage = passed ? Stage.Clean : Stage.Stripe;
            State.Sand.collected = Mathf.Min(1,initial+(passed ? .48f : .32f));
            WorkshopAudio.Play(passed ? WorkshopSound.RepairComplete : WorkshopSound.TestFailed,.19f,rig.Root.position);
            Say(passed ? "«Ни одной полоски! Осталось прибрать у окна.»" : "На настиле осталась полоса песка.",4);
        }

        IEnumerator SlideDrawer(bool open)
        {
            WorkshopAudio.Play(WorkshopSound.LatchSnap,.17f,rig.Node("DrawerLatch").position);
            for (float t=0;t<1;t+=Dt/.52f)
            {
                rig.PullDrawer(open ? t : 1-t,false);
                yield return null;
            }
            rig.PullDrawer(open ? 1 : 0,false);
            State.Sand.drawerOpen = open;
        }

        // The imported drawer is made of independent meshes. Carry it as
        // a single part until it is seated on the rails again.
        void TakeDrawer()
        {
            drawerGrip = new GameObject("Ящик Жужи").transform;
            drawerGrip.SetParent(transform,false);
            drawerGrip.SetPositionAndRotation(rig.Node("Drawer").position,rig.Root.rotation);
            extendedDrawer = new Pose(drawerGrip.position,drawerGrip.rotation);
            foreach (string name in drawerParts) rig.Node(name).SetParent(drawerGrip,true);
        }

        void ReleaseDrawer()
        {
            if (!drawerGrip) return;
            // Also undo a partial tip on Esc before returning meshes to the rig.
            drawerGrip.SetPositionAndRotation(extendedDrawer.position,extendedDrawer.rotation);
            foreach (string name in drawerParts)
            {
                var piece = rig.Node(name);
                if (piece) piece.SetParent(rig.Root,true);
            }
            Destroy(drawerGrip.gameObject);
            drawerGrip = null;
        }

        IEnumerator ReturnDrawer(bool empty)
        {
            if (empty)
            {
                var tilt = transform.rotation * Quaternion.Euler(-116,0,0);
                var lip = TinHome + Vector3.up * .237f;
                yield return SetDown(drawerGrip,new Pose(lip - tilt * new Vector3(0,.052f,-.1f),tilt));
                for (float t=0;t<1;t+=Dt/.68f)
                {
                    sweep.Load((1-Ease(t))*State.Sand.Load);
                    sweep.Empty(t);
                    yield return null;
                }
                sweep.Load(0);
                sweep.Empty(1);
            }
            yield return SetDown(drawerGrip,extendedDrawer);
            ReleaseDrawer();
            if (empty)
            {
                State.Sand.emptied = true;
                State.Sand.collected = 0;
                WorkshopAudio.Play(WorkshopSound.ModuleOnMat,.16f,extendedDrawer.position);
            }
            else yield return SlideDrawer(false);
        }
    }
}
