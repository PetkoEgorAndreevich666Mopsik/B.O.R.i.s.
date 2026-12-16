using System;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

namespace BORis
{
    public sealed partial class MainMenu
    {
        static string Clock(WorkshopProgress data)
        {
            int minutes = (int)((data.coast.started ? data.coast.hour : 18.5f) * 60);
            return $"{minutes / 60:00}:{minutes % 60:00}";
        }

        static string Weather(WorkshopProgress data) =>
            data.coast.storm > .4f ? "Дождь" : data.coast.storm > .15f ? "Облачно" : "Ясно";

        static string DayAndWeather(WorkshopProgress data) =>
            $"День {Math.Max(1, data.day)}   ·   {Clock(data)}   ·   {Weather(data)}";

        static string Duration(WorkshopProgress data)
        {
            int minutes = (int)(data.playSeconds / 60);
            if (minutes == 0) return "менее минуты";
            return minutes < 60 ? $"{minutes} мин" : $"{minutes / 60} ч {minutes % 60:00} мин";
        }

        static string Activity(WorkshopProgress data)
        {
            if (data.nextOrder == "boris-introduction")
            {
                if (data.introductionRepair.spoken) return "Борис   ·   Первые шаги";
                if (data.introductionAtWorkbench) return data.introductionCoverParked
                    ? "Борис   ·   Корпус открыт" : "Борис   ·   На верстаке";
                if (data.visitorCalled || !string.IsNullOrEmpty(data.activeOrder)) return "Борис   ·   У окна";
                if (data.arrival.connected) return "Первая смена   ·   Терминал";
                if (data.arrival.unlocked) return "Первая смена   ·   Мастерская";
                return "Первая смена   ·   Прибытие";
            }
            string client = (string.IsNullOrEmpty(data.activeOrder) ? data.nextOrder : data.activeOrder) switch
            {
                "A-001" or "C" => "Мира", "B-001" => "Боб", "D-001" => "Алекс", "E-001" => "Саша", _ => "C-07"
            };
            if (data.parcelAtWindow) return client + "   ·   Посылка у окна";
            if (data.visitorCalled) return client + "   ·   У окна";
            if (string.IsNullOrEmpty(data.activeOrder)) return "Приём открыт   ·   Ждёт " + client;
            if (data.customer.location == CustomerLocation.Return) return client + "   ·   Выдача";
            if (data.customer.location == CustomerLocation.Reception) return client + "   ·   Заказ принят";
            return client + (data.activeOrder == "A-001" ? "   ·   Обслуживание" : "   ·   Ремонт");
        }

        void Summary(WorkshopProgress data)
        {
            divider.gameObject.SetActive(data != null);
            summary.text = activity.text = history.text = "";
            if (data == null) return;
            summary.text = DayAndWeather(data);
            activity.text = Activity(data);
            var stamp = data.savedUtcTicks > 0 ? new DateTime(data.savedUtcTicks, DateTimeKind.Utc).ToLocalTime()
                : File.GetLastWriteTime(WorkshopProfiles.PathFor(last));
            var date = stamp.Date == DateTime.Today ? "Сегодня" : stamp.ToString("dd.MM.yyyy");
            history.text = $"{date}   ·   {Duration(data)} в игре";
        }

        Button Card(int slot, bool replace, UnityEngine.Events.UnityAction choose)
        {
            var data = saves[slot];
            bool unavailable = data == null && notices[slot].Length != 0;
            var card = ActionButton(sheet, $"Slot{slot}", null, choose);
            Place(card, 112 + (slot - 1) * 480, 249, 392, 490);
            var root = card.transform;
            RectTransform mount = Frame(root, "PhotoMount", 0, 0, 392, 386);
            card.gameObject.AddComponent<MenuHighlight>().Bind(mount, true);
            if (data == null)
            {
                Box(mount, "Space", 0, 0, 392, 386, new Color(.2f, .27f, .2f, .28f));
                Outline(mount, 0, 0, 392, 386);
                Label(mount, "Symbol", unavailable ? "!" : "+", 0, 84, 392, 120, 96, Cream, false, TextAnchor.MiddleCenter);
                Label(mount, "SpaceLabel", unavailable ? "Запись недоступна" : "Свободное место",
                    0, 206, 392, 60, 24, Cream, true, TextAnchor.MiddleCenter);
            }
            else
            {
                var paper = Box(mount, "Print", 0, 0, 392, 386, Cream).rectTransform;
                var shadow = paper.gameObject.AddComponent<Shadow>();
                shadow.effectDistance = new Vector2(-5, -9);
                shadow.effectColor = new Color(.015f, .01f, 0, .38f);
                paper.localRotation = Quaternion.Euler(0, 0, slot == 2 ? -2 : 1.3f);
                var photo = Frame(paper, "Photo", 14, 14, 364, 230).gameObject.AddComponent<RawImage>();
                photo.raycastTarget = false;
                photo.texture = atmosphere.Photo(data);
                float crop = 364f / 230f * photo.texture.height / photo.texture.width;
                // Bring the key into focus for an open repair. Both prints stay on the
                // interior side of the shutters, even beside a post-introduction slot.
                photo.uvRect = data.introductionAtWorkbench
                    ? new Rect(.725f - crop * .29f, .265f, crop * .58f, .58f)
                    : new Rect((1f - crop) * .7f, 0, crop, 1);
                Box(paper, "Tag", 25, 26, 54, 38, Ink);
                Label(paper, "Number", $"{slot:00}", 25, 26, 54, 38, 23, Cream, true, TextAnchor.MiddleCenter);
                Label(paper, "Day", $"День {Math.Max(1, data.day)}", 26, 250, 170, 50, 30, Ink, true);
                Label(paper, "Clock", $"{Clock(data)}  ·  {Weather(data)}", 184, 250, 181, 50, 20, Ink, false, TextAnchor.MiddleRight);
                Label(paper, "Stats", $"Заказов {data.completedOrders}   ·   {Duration(data)}", 26, 302, 346, 32, 20, Ink);
                Label(paper, "Task", notices[slot].Length > 0 ? "Резервная копия" : Activity(data),
                    26, 335, 346, 36, 21, Ink, true);
            }
            var verb = unavailable ? "Повторить" : data == null ? "Новая игра" : replace ? "Заменить" : "Продолжить";
            card.targetGraphic = Label(root, "Action", verb, 0, 411, 392, 65, 29, Color.white, true, TextAnchor.MiddleCenter);
            card.colors = Palette();
            return card;
        }
    }
}
