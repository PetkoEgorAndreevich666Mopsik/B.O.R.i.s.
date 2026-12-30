using UnityEngine;
using UnityEngine.InputSystem;
using Cue = BORis.BobBenchAudio.Cue;

namespace BORis
{
    public sealed partial class ZhuzhaBench
    {
        TweezersTool tweezers;
        BrushTool cleaningBrush;
        Collider[] brushHandles;
        ZhuzhaDiscDirt dirtL, dirtR;
        Vector2 gripOffset, gripCursor;
        bool caught, assisted;
        float assistStart, assistTime;

        internal bool Brushing => cleaningBrush && cleaningBrush.IsSelected;
        internal RepairTool HeldTool => Brushing ? cleaningBrush : UsingTweezers ? tweezers : null;
        internal bool TweezersAvailable => tweezers != null;
        internal bool CanSelectTool => bound && !Busy && !journal && !motor && !ToolActive && !TurningDriver &&
            !CarryingPart && !CarryingSand && !flipping && !orbiting && hand == 0 && beltSide == 0;
        string ToolSupplyHint => session.TweezersOrdered ? "Заберите пинцет у окна" : "Пинцет в магазине терминала";
        internal bool UsingTweezers => tweezers && tweezers.IsSelected;
        internal bool ToolSelected => Brushing || UsingTweezers;
        internal bool ToolActive => cleaningBrush && cleaningBrush.IsActive || tweezers && tweezers.IsActive;
        bool OverTip => hover == "LineL" && State.Left == 3 && !State.Fixed &&
            Vector2.Distance(pointer, view.WorldToScreenPoint(rig.LineTip)) <= 10 * GameplaySettings.BenchScale(1080, 710);

        string ToolHint
        {
            get
            {
                if (ToolActive) return "";
                if (hover == "Tweezers") return UsingTweezers ? "Положить пинцет" : "Пинцет";
                if (hover == "CleaningBrush") return "Щётка для чистки";
                if (Brushing && (hover == "BrushL" && State.Left == 3 || hover == "BrushR" && State.Right == 3))
                    return RepairHUD.ShowControlHints ? "ЛКМ · смести песок" : "";
                if (hover != "LineL" || !State.LineSeen) return "";
                if (!TweezersAvailable) return ToolSupplyHint;
                if (!UsingTweezers) return RepairHUD.ShowControlHints ? "Леска · 3 взять пинцет" : "Леска";
                if (!RepairHUD.ShowControlHints) return "Леска";
                if (!OverTip) return "Подцепите свободный конец";
                return GameplaySettings.EasyLine ? "ЛКМ или E · снять один виток" : "ЛКМ · потянуть за конец";
            }
        }

        void SetupTools()
        {
            cleaningBrush = bench.GetComponentInChildren<BrushTool>(true);
            brushHandles = cleaningBrush.GetComponentsInChildren<Collider>(true);
            tweezers = session.BenchTweezers;
            dirtL = new ZhuzhaDiscDirt(bench.Robot, rig, true, State.Dirt(true));
            dirtR = new ZhuzhaDiscDirt(bench.Robot, rig, false, State.Dirt(false));
            AlignTools();
        }

        void AlignTools()
        {
            // The dirt stays on the fibres through pickup, inspection and
            // seating. Only expose its cleaning collider on a loose disc.
            dirtL?.Align(rig, State.Inverted, Brushing && State.Left == 3);
            dirtR?.Align(rig, State.Inverted, Brushing && State.Right == 3);
        }

        void DisposeTools()
        {
            StowTool();
            tweezers = null;
            dirtL?.Dispose();
            dirtR?.Dispose();
            dirtL = dirtR = null;
        }

        string PickTool(Ray ray, float maxDistance)
        {
            if (tweezers && tweezers.Hit(ray, maxDistance)) return "Tweezers";
            foreach (var target in brushHandles)
                if (target.enabled && target.gameObject.activeInHierarchy && target.Raycast(ray, out _, maxDistance))
                    return "CleaningBrush";
            return null;
        }

        // End a stroke without losing the tool or the length already freed.
        void ReleaseTool()
        {
            bool save = false;
            if (tweezers && tweezers.IsActive)
            {
                caught = assisted = false;
                tweezers.End();
                save = true;
            }
            if (cleaningBrush && cleaningBrush.IsActive)
            {
                cleaningBrush.End();
                save |= dirtL.Save(State);
                save |= dirtR.Save(State);
            }
            if (save && session) session.CommitZhuzha();
        }

        void StowTool()
        {
            ReleaseTool();
            if (Brushing) cleaningBrush.Select(null);
            if (UsingTweezers) tweezers.Select(null);
        }

        internal void ToggleTool(bool takeBrush)
        {
            if (motor) { Say("Сначала остановите привод."); return; }
            if (!CanSelectTool) return;
            if (!takeBrush && !TweezersAvailable) { Say(ToolSupplyHint); return; }
            bool putBack = takeBrush ? Brushing : UsingTweezers;
            DropDriver();
            StowTool();
            if (putBack) return;
            var aim = OverPaper ? (Vector2)view.ViewportToScreenPoint(new Vector3(.56f,.43f)) : pointer;
            if (takeBrush)
            {
                cleaningBrush.Select(view);
                cleaningBrush.FollowPointer(aim);
                AlignTools();
            }
            else
            {
                tweezers.Take(view);
                tweezers.Hover(aim,rig.LineTip);
            }
        }

        bool HandleTools(Mouse mouse, Keyboard keys)
        {
            bool click = mouse.leftButton.wasPressedThisFrame;
            if (ToolActive)
            {
                bool stop = SettingsMenu.ToggleHoldEnabled ? click : !mouse.leftButton.isPressed;
                if (mouse.rightButton.isPressed || OverPaper || stop && !assisted) ReleaseTool();
                else if (Brushing) cleaningBrush.Drag(pointer);
                else if (assisted) AdvanceTurn();
                else PullLine();
                return true;
            }

            // A UI press is delivered on release. Keep the outgoing tool at
            // the workpiece while the mouse travels over the tool slots.
            if (Brushing && !OverPaper) cleaningBrush.FollowPointer(pointer);
            if (UsingTweezers && !OverPaper)
            {
                if (OverTip) tweezers.At(rig.LineTip, false);
                else tweezers.Hover(pointer,rig.LineTip);
            }
            if (keys.digit1Key.wasPressedThisFrame || keys.digit3Key.wasPressedThisFrame)
            {
                ToggleTool(keys.digit1Key.wasPressedThisFrame);
                return true;
            }
            bool easyKey = UsingTweezers && OverTip && GameplaySettings.EasyLine && keys.eKey.wasPressedThisFrame;
            if ((!easyKey && !click) || OverPaper || mouse.rightButton.isPressed) return false;

            if (hover is "CleaningBrush" or "Tweezers")
            {
                ToggleTool(hover == "CleaningBrush");
                return true;
            }
            if (!TweezersAvailable && hover == "LineL" && State.AwaitingTool)
            {
                Say(ToolSupplyHint);
                return true;
            }
            if (UsingTweezers && hover == "LineL" && State.Left == 3 && !State.Fixed)
            {
                if (!State.LineSeen) { State.ObserveLine(); session.CommitZhuzha(); }
                if (!OverTip) { Say("Захватите свободный конец."); return true; }
                gripOffset = (Vector2)view.WorldToScreenPoint(rig.LineTip) - pointer;
                gripCursor = pointer;
                assisted = GameplaySettings.EasyLine;
                assistStart = State.Removed;
                assistTime = 0;
                tweezers.At(rig.LineTip, true);
                tools.Play(Cue.Tick);
                return true;
            }
            if (Brushing)
            {
                if (hover == "BrushL" && State.Left != 3 || hover == "BrushR" && State.Right != 3)
                { Say("Для чистки снимите диск."); return true; }
                // Also allow starting a stroke in a gap between tufts.
                if ((hover is "BrushL" or "BrushR" or null) && (State.Left == 3 || State.Right == 3))
                {
                    Vector3 eye = view.transform.position;
                    float reach = Mathf.Max(dirtL.ReachFrom(eye), dirtR.ReachFrom(eye));
                    if (cleaningBrush.Begin(bench.Robot, view, pointer, reach, sand: true) && cleaningBrush.Target)
                        return true;
                    cleaningBrush.End();
                    if (hover != null) return true;
                }
            }
            if (ToolSelected) StowTool();
            return false;
        }

        // The accessible gesture still requires the tip in the jaws. Only
        // the continuous motion is replaced, a third of the coil at a time.
        void AdvanceTurn()
        {
            assistTime = Mathf.Min(1, assistTime + Dt / .48f);
            float target = Mathf.Min(1, assistStart + 1f / 3f);
            if (target > .99999f) target = 1;
            Vector3 axis = rig.Node("SpindleL").position;
            FreeLine(Mathf.Lerp(assistStart, target, Ease(assistTime)), rig.LineTip - axis);
            if (assistTime == 1 && tweezers.IsActive) ReleaseTool();
        }

        void PullLine()
        {
            if ((pointer - gripCursor).sqrMagnitude < .01f) return;
            gripCursor = pointer;
            Vector3 normal = rig.Root.up;
            var ray = view.ScreenPointToRay(pointer + gripOffset);
            if (!new Plane(normal, rig.LineTip).Raycast(ray, out float distance)) return;
            Vector3 anchor = rig.LineLead;
            Vector3 offset = Vector3.ProjectOnPlane(ray.GetPoint(distance) - anchor, normal);
            float length = offset.magnitude;
            if (length <= State.Removed * ZhuzhaRig.LineReach + .0005f) return;

            // Pulling back across the post traps the line. Moving to either
            // side of the post clears it; turning/slack alone frees no wire.
            Vector3 post = Vector3.ProjectOnPlane(rig.Node("SpindleL").position - anchor, normal);
            float along = Mathf.Clamp(Vector3.Dot(post, offset) / offset.sqrMagnitude, 0, 1);
            if ((post - offset * along).sqrMagnitude < .017f * .017f)
            {
                if (!caught)
                {
                    caught = true;
                    tools.Play(Cue.Belt);
                    Say("Леска зацепилась. Потяните в сторону от вала.", 1.6f);
                }
                return;
            }
            caught = false;
            FreeLine(Mathf.Min(1, length / ZhuzhaRig.LineReach), offset);
        }

        void FreeLine(float fraction, Vector3 direction)
        {
            if (!State.Pull(fraction - State.Removed)) return;
            left.Unwind(State.Removed);
            rig.SetLine(State.Removed, direction);
            tweezers.At(rig.LineTip, true);
            if (!State.Fixed) return;
            tools.Play(Cue.Plug);
            StowTool();
        }
    }
}
