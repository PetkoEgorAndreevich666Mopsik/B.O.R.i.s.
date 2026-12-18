using System;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

namespace BORis
{
    public sealed partial class MainMenu
    {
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
            history.text = $"{date}, {stamp:HH:mm}   ·   {Duration(data)} в игре";
        }

        Button Card(int slot, bool replace, UnityEngine.Events.UnityAction choose)
        {
            var card = ActionButton(sheet, $"Slot{slot}", null, choose);
            DrawCard(card, slot, saves[slot], notices[slot].Length > 0, replace ? "Заменить" : null);
            return card;
        }
    }
}
