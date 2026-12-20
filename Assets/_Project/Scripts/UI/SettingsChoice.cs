using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BORis
{
    // The whole row is a target. The left chevron steps backwards.
    public sealed class SettingsChoice : Button
    {
        internal Action<int> Step;

        public override void OnMove(AxisEventData e)
        {
            if (e.moveDir is MoveDirection.Left or MoveDirection.Right)
            {
                Step(e.moveDir == MoveDirection.Left ? -1 : 1);
                e.Use();
            }
            else base.OnMove(e);
        }

        public override void OnPointerClick(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left) return;
            var rect = (RectTransform)transform;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, e.position, e.pressEventCamera, out var p)
                && (rect.rect.width < 600 ? p.x is > -49 and < 4 : p.x is > 39 and < 118)) Step(-1);
            else base.OnPointerClick(e);
        }
    }
}
