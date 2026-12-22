using System;
using UnityEngine;

namespace BORis
{
    [Serializable]
    public struct ZhuzhaProgress : IEquatable<ZhuzhaProgress>
    {
        public int version, left, right;
        public float removed;
        public bool inverted, sawFault, finished;
        public bool lineSeen, checkedFree, leftOpen, rightOpen, started;
        public float yaw, pitch, zoom;
        public Vector3 focus;
        public string cleanL, cleanR;
        public ZhuzhaPartsProgress parts;
        public ZhuzhaSandProgress sand;

        // Unity serializes missing string fields as empty strings on round trip.
        public bool Equals(ZhuzhaProgress other) => Matches(other);
        public override bool Equals(object other) => other is ZhuzhaProgress value && Equals(value);
        public override int GetHashCode() => HashCode.Combine(version,left,right,removed,inverted,finished,parts,sand);
        internal bool Matches(ZhuzhaProgress other) =>
            version == other.version && left == other.left && right == other.right &&
            removed == other.removed && inverted == other.inverted &&
            sawFault == other.sawFault && finished == other.finished &&
            lineSeen == other.lineSeen && checkedFree == other.checkedFree &&
            leftOpen == other.leftOpen && rightOpen == other.rightOpen && started == other.started &&
            yaw == other.yaw && pitch == other.pitch && zoom == other.zoom && focus.Equals(other.focus) &&
            (cleanL ?? "") == (other.cleanL ?? "") && (cleanR ?? "") == (other.cleanR ?? "") &&
            parts.Equals(other.parts) && sand.Equals(other.sand);
    }

    public sealed class ZhuzhaBenchState
    {
        ZhuzhaProgress progress;
        public ref ZhuzhaPartsProgress Parts => ref progress.parts;
        public ref ZhuzhaSandProgress Sand => ref progress.sand;
        public int Left => progress.left;
        public int Right => progress.right;
        public bool Inverted => progress.inverted;
        public bool Complete => Left == 0 && Right == 0 && Parts.ThreadsTight;
        public float Removed => progress.removed;
        public bool Fixed => Removed == 1;
        public bool SawFault => progress.sawFault;
        public bool LineSeen => progress.lineSeen;
        internal bool NeedsTweezers { get; set; }
        internal bool AwaitingTool => LineSeen && !Fixed && Left == 3 && NeedsTweezers;
        public bool CheckedFree => progress.checkedFree;
        public bool Finished => progress.finished;
        public bool Ready => Finished && Sand.ReadyForDispatch;
        public string Goal => Ready ? "Отнесите Жужу к окну выдачи"
            : Finished ? "Уберите настил и задвиньте ящик"
            : Fixed && !Complete ? "Установите снятые детали"
            : Fixed ? Inverted ? "Проверьте вращение и поставьте Жужу на колёса" : "Проверьте уборку на песке"
            : AwaitingTool ? "Получите пинцет для снятия лески"
            : LineSeen && Left == 3 ? "Освободите вал"
            : !Complete ? "Осмотрите детали привода"
            : SawFault ? "Выясните, что мешает вращению" : "Почему на дорожке остаётся песок?";

        public ZhuzhaProgress Capture() => progress;

        public static bool TryRestore(ZhuzhaProgress p, out ZhuzhaBenchState state)
        {
            state = null;
            if (p.version == 0 && !p.Matches(default) || p.version < 0 || p.version > 2 ||
                p.left is < 0 or > 3 || p.right is < 0 or > 3 ||
                !(p.removed >= 0 && p.removed <= 1) ||
                !p.inverted && (p.left != 0 || p.right != 0 || p.leftOpen || p.rightOpen) ||
                p.removed > 0 && (!p.sawFault || p.removed < 1 && p.left != 3) ||
                p.finished && (p.inverted || p.removed != 1) ||
                p.checkedFree && p.removed != 1 ||
                !(Mathf.Abs(p.yaw) <= 180 && Mathf.Abs(p.pitch) <= 90 &&
                    (p.zoom == 0 || p.zoom is >= .128f and <= 1.15f) && p.focus.sqrMagnitude < 5) ||
                p.sand.stage == ZhuzhaSandProgress.Stage.Clean && !p.finished ||
                p.finished && p.sand.stage is not (ZhuzhaSandProgress.Stage.Clean or ZhuzhaSandProgress.Stage.Packed) ||
                p.cleanL?.Length > 4096 || p.cleanR?.Length > 4096 ||
                !p.parts.Valid(p.left,p.right) || !p.sand.Valid() || p.inverted && !p.sand.ReadyForDispatch) return false;
            if (p.removed > 0) p.lineSeen = true;
            state = new ZhuzhaBenchState { progress = p };
            return true;
        }

        internal void SaveView(float yaw,float pitch,float zoom,Vector3 focus)
        {
            progress.version = 2;
            progress.started = true;
            progress.yaw = yaw;
            progress.pitch = pitch;
            progress.zoom = zoom;
            progress.focus = focus;
        }

        internal void SaveLid(bool lhs, bool open)
        {
            if (lhs) progress.leftOpen = open;
            else progress.rightOpen = open;
        }

        internal string Dirt(bool lhs) => lhs ? progress.cleanL : progress.cleanR;
        internal void SetDirt(bool lhs,string value)
        {
            if (lhs) progress.cleanL = value;
            else progress.cleanR = value;
        }

        public bool TryFlip()
        {
            if (!Complete || Finished || progress.leftOpen || progress.rightOpen || !Sand.ReadyForDispatch) return false;
            progress.version = 2;
            progress.inverted = !Inverted;
            return true;
        }

        public void ObserveFault()
        {
            progress.version = 2;
            if (Fixed) progress.checkedFree = true;
            else progress.sawFault = true;
        }

        public void ObserveLine()
        {
            progress.version = 2;
            if (Left == 3 && !Fixed) progress.lineSeen = true;
        }

        public bool TryRemove(bool left)
        {
            if (!Inverted || (left ? Left : Right) >= 3) return false;
            if (left) progress.left++;
            else progress.right++;
            return true;
        }

        public bool TryInstall(bool left)
        {
            if (!Inverted || (left ? Left : Right) == 0 || left && Removed > 0 && !Fixed) return false;
            if (left) progress.left--;
            else progress.right--;
            return true;
        }

        public bool Pull(float fraction)
        {
            if (NeedsTweezers || Left != 3 || Fixed || !(fraction > 0 && fraction <= 1)) return false;
            ObserveLine();
            ObserveFault();
            progress.removed = Math.Min(1, Removed + fraction);
            return true;
        }

        public bool TrySweep()
        {
            if (Inverted || !Complete) return false;
            ObserveFault();
            return progress.finished = Fixed;
        }
    }
}
