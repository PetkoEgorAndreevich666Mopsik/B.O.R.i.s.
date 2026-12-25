using System;
using System.IO;
using UnityEngine;

namespace BORis
{
    // Keep the selection next to its saves. Test runs and editor previews have their own roots.
    public static class WorkshopProfiles
    {
        public const int Count = 3;
        public static string LegacyPath => Path.ChangeExtension(WorkshopProgressStore.DefaultPath, "coastal.json");
        static string Selection => Path.ChangeExtension(LegacyPath, "selected");

        public static string PathFor(int slot)
        {
            if (slot < 1 || slot > Count) throw new ArgumentOutOfRangeException(nameof(slot));
            return Path.ChangeExtension(LegacyPath, $"slot{slot}.json");
        }

        public static bool Occupied(string path) =>
            File.Exists(path) || File.Exists(path + ".bak") || File.Exists(path + ".bak2");

        public static int LastSlot
        {
            get
            {
                try
                {
                    if (File.Exists(Selection) && int.TryParse(File.ReadAllText(Selection), out int slot)
                        && slot >= 1 && slot <= Count && Occupied(PathFor(slot))) return slot;
                }
                catch (Exception error) when (FileError(error)) { Debug.LogWarning(error.Message); }
                int best = 1;
                long latest = -1;
                for (int i = 1; i <= Count; i++)
                {
                    var store = new WorkshopProgressStore(PathFor(i), 2);
                    if (store.TryLoad(out var data, out _) && data != null && data.savedUtcTicks > latest)
                    {
                        latest = data.savedUtcTicks;
                        best = i;
                    }
                }
                return best;
            }
        }

        internal static string CurrentPath => !Occupied(PathFor(1)) && !File.Exists(Selection) && Occupied(LegacyPath)
            ? LegacyPath : PathFor(LastSlot);

        public static bool TryMigrate(out string reason)
        {
            reason = "";
            string target = PathFor(1);
            if (Occupied(target) || !Occupied(LegacyPath)) return true;
            var old = new WorkshopProgressStore(LegacyPath, 2);
            if (!old.TryLoad(out var data, out reason) || data == null) return false;
            try
            {
                // Copy the validated snapshot, including fields unknown to this build.
                // Publish the primary last. A missing primary can also be read from its backup.
                string source = old.LoadedPath;
                File.Copy(source, target + ".tmp", true);
                File.Copy(source, target + ".bak");
                File.Move(target + ".tmp", target);
                return true;
            }
            catch (Exception error) when (FileError(error))
            {
                reason = "Не удалось перенести мастерскую. Исходная запись сохранена.";
                Debug.LogWarning(error.Message);
                return false;
            }
        }

        static bool FileError(Exception error) => error is IOException || error is UnauthorizedAccessException;

        public static bool TrySelect(int slot, out string reason) => TryEnter(slot, null, out reason);

        internal static bool TryEnter(int slot, WorkshopProgress fresh, out string reason)
        {
            var store = new WorkshopProgressStore(PathFor(slot), 2);
            if (!store.TryLoad(out var data, out reason)) return false;
            if (data == null && fresh == null) { reason = "Запись не найдена."; return false; }
            try
            {
                // Do not replace a playthrough if selection itself is locked or unwritable.
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(Selection)));
                if (Directory.Exists(Selection)) throw new IOException("Selection path is a directory");
                if (File.Exists(Selection))
                    using (new FileStream(Selection, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { }
                File.WriteAllText(Selection + ".tmp", slot.ToString());
                if (fresh != null && !store.TryReset(fresh, out reason)) return false;
                if (File.Exists(Selection)) File.Replace(Selection + ".tmp", Selection, null);
                else File.Move(Selection + ".tmp", Selection);
                return true;
            }
            catch (Exception error) when (FileError(error))
            {
                reason = "Не удалось запомнить выбор мастерской. Повторите попытку.";
                Debug.LogWarning(error.Message);
                return false;
            }
        }
    }
}
