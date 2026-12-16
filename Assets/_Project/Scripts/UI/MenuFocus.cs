using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BORis
{
    // Mouse and keyboard share a single selection, including while the simulation is paused.
    public sealed class MenuFocus : MonoBehaviour, IPointerEnterHandler, IPointerUpHandler, IMoveHandler
    {
        internal int channel = -1;

        public void OnPointerEnter(PointerEventData e)
        {
            if (!e.dragging && e.delta.sqrMagnitude > 0 && GetComponent<Selectable>().IsInteractable())
                EventSystem.current.SetSelectedGameObject(gameObject);
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (channel >= 0 && e.button == PointerEventData.InputButton.Left) WorkshopMix.Preview(channel);
        }

        public void OnMove(AxisEventData e)
        {
            if (channel >= 0 && e.moveDir is MoveDirection.Left or MoveDirection.Right) WorkshopMix.Preview(channel);
        }
    }
}
