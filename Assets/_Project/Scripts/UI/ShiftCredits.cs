using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace BORis
{
    internal sealed class ShiftCredits : MenuPage
    {
        GameObject overlay;
        bool stay, leaving;
        CursorLockMode previousLock;
        bool previousCursor;
        WorkshopSession session;
        Text message;

        internal IEnumerator Show(WorkshopSession owner, EveningFerry ferry)
        {
            session = owner;
            previousLock = Cursor.lockState;
            previousCursor = Cursor.visible;
            overlay = new GameObject("SaveCanvas", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(CanvasGroup));
            overlay.transform.SetParent(transform, false);
            var canvas = overlay.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 22000;
            var scaler = overlay.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new(1600, 900);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            var curtain = Box(canvas.transform, "Evening", 0, 0, 0, 0, new Color(.024f, .081f, .095f));
            curtain.rectTransform.anchorMin = Vector2.zero;
            curtain.rectTransform.anchorMax = Vector2.one;
            curtain.raycastTarget = true;
            var shade = overlay.GetComponent<CanvasGroup>();
            yield return Fade(shade, 0, 1, 1.45f);
            ferry.RunToPier();
            yield return new WaitForSeconds(1.45f);

            var page = Frame(canvas.transform, "FirstShift", 0, 0, 1600, 900);
            Center(page);
            Fit(page);
            var ink = page.gameObject.AddComponent<CanvasGroup>();
            ink.interactable = false;
            Mark(page);
            Label(page, "Edition", "Д Е М О В Е Р С И Я", 1120, 85, 360, 34, 17, Muted, true, TextAnchor.MiddleRight);
            Label(page, "EndingTitle", "B.O.R.i.S.", 111, 178, 850, 131, 108, Cream, true);
            Label(page, "Chapter", "Первая смена завершена", 116, 318, 820, 70, 47, Gold);
            Label(page, "Team", string.Join("     /     ", Authors), 118, 425, 890, 46, 21, Muted);
            Label(page, "Thanks", "Спасибо, что снова открылись.", 116, 515, 834, 58, 33, Cream);
            Label(page, "Signature", "Мира, Боб и Жужа", 118, 580, 600, 44, 24, Muted);
            Box(page, "Receipt", 1020, 194, 460, 421, Ink);
            Box(page, "Rule", 1020, 194, 460, 4, Gold);
            Label(page, "Summary", "И Т О Г И    С М Е Н Ы", 1060, 223, 374, 44, 19, Gold, true);
            void Row(int y, string title, string value)
            {
                Label(page, title, title, 1060, y, 230, 44, 24, Muted);
                Label(page, "Value", value, 1275, y, 165, 44, 24, Cream, true, TextAnchor.MiddleRight);
            }
            Row(286, "Заказов сдано", owner.CompletedOrders.ToString());
            Row(337, "Роботов в строю", (owner.CompletedOrders + 1).ToString());
            Row(388, "Выручка", owner.GrossIncome + " ед.");
            Row(439, "Расходы", (owner.PartsCost + owner.EquipmentCost) + " ед.");
            Box(page, "Total", 1060, 508, 380, 1, Muted);
            Row(533, "В мастерской", Duration(new WorkshopProgress { playSeconds = owner.PlaySeconds }));

            var keep = Control(page, "StayInWorkshop", 97, 713, 417, 54, () => stay = true);
            var menu = Control(page, "ReturnToTitle", 548, 713, 380, 54, ReturnToTitle);
            Style(keep, "Остаться в мастерской", 29);
            Style(menu, "В главное меню", 29);
            Link(keep, menu, menu, menu, menu);
            Link(menu, keep, keep, keep, keep);
            message = Label(page, "Error", "", 112, 776, 1350, 64, 22, Gold);
            yield return Fade(ink, 0, 1, 2.65f);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            ink.interactable = true;
            Focus(keep);
            while (!stay)
            {
                if (!leaving && Keyboard.current?.escapeKey.wasPressedThisFrame == true) stay = true;
                yield return null;
            }
            ink.interactable = false;
            EventSystem.current?.SetSelectedGameObject(null);
            Cursor.lockState = previousLock;
            Cursor.visible = previousCursor;
            yield return Fade(shade, 1, 0, .65f);
            Destroy(overlay);
        }

        void ReturnToTitle()
        {
            if (leaving) return;
            if (!session.TrySaveNow(out var reason, true)) { message.text = reason; return; }
            leaving = true;
            SceneManager.LoadSceneAsync("main_menu");
        }

        static IEnumerator Fade(CanvasGroup group, float from, float to, float seconds)
        {
            for (float t = 0; t < seconds; t += Time.deltaTime)
            {
                group.alpha = Mathf.SmoothStep(from, to, t / seconds);
                yield return null;
            }
            group.alpha = to;
        }
    }
}
