using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace BORis
{
    // First row: key, ru, then optional language codes. Missing translations fall back to Russian.
    public sealed class WorkshopSigns : MonoBehaviour
    {
        [SerializeField] TextAsset table;
        [SerializeField] string language = "ru";
        [SerializeField] Text[] signs;
        readonly Dictionary<string,string> translations = new();
        public string Read(string key) => translations.TryGetValue(key, out string value) ? value : key;

        void Awake() => SetLanguage(language);

        public void SetLanguage(string code)
        {
            language = code;
            translations.Clear();
            string[] rows = table.text.Split(new[] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);
            int column = Array.IndexOf(rows[0].Split('\t'), code);
            for (int i = 1; i < rows.Length; i++)
            {
                string[] cells = rows[i].Split('\t');
                if (cells.Length < 2) continue;
                translations.Add(cells[0], column > 0 && column < cells.Length && cells[column].Length > 0
                    ? cells[column] : cells[1]);
            }
            if (signs == null) return;
            foreach (var sign in signs) sign.text = Read(sign.name);
        }
    }
}
