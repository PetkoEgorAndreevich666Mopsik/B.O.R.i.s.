using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace BORis
{
    public sealed class MainMenu : MonoBehaviour
    {
        [SerializeField] string workshopScene = "CoastalWorkshop";
        [SerializeField] OrderDefinition firstOrder;
        [SerializeField] Button newGameButton;
        [SerializeField] Button continueButton;
        [SerializeField] Button legacyButton;
        [SerializeField] Text status;
        bool starting;
        bool confirmReset;
        Vector2 lastPointer;
        string IntroductionSavePath => workshopScene == "CoastalWorkshop"
            ? WorkshopProgressStore.CoastalPath : WorkshopProgressStore.IntroductionPath;

        void Awake()
        {
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            lastPointer = Mouse.current?.position.ReadValue() ?? Vector2.zero;
            if (status != null) status.text = "";
            var introduction = new WorkshopProgressStore(IntroductionSavePath, 2);
            var legacy = new WorkshopProgressStore(WorkshopProgressStore.DefaultPath);
            if (continueButton != null)
            {
                continueButton.interactable = introduction.TryLoad(out WorkshopProgress progress, out string reason) && progress != null;
                if (reason.Length > 0 && status != null) status.text = reason;
            }
            if (legacyButton != null)
                legacyButton.gameObject.SetActive(legacy.TryLoad(out WorkshopProgress progress, out _)
                    && progress != null && !string.IsNullOrEmpty(progress.activeOrder));
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (newGameButton != null) gameObject.AddComponent<CleanerBench>().Bind(newGameButton);
#endif
        }

        void Update()
        {
            if (confirmReset && Keyboard.current?.escapeKey.wasPressedThisFrame == true)
            {
                confirmReset = false;
                ShowStatus("");
                newGameButton.GetComponentInChildren<Text>().text = "НОВАЯ ИГРА";
            }
            if (Mouse.current == null || newGameButton == null) return;
            Vector2 pointer = Mouse.current.position.ReadValue();
            if (pointer == lastPointer) return;
            lastPointer = pointer;
            var events = EventSystem.current;
            var selected = events != null ? events.currentSelectedGameObject : null;
            if (selected != null && selected.transform.IsChildOf(newGameButton.transform.parent))
                events.SetSelectedGameObject(null);
        }

        public void StartNewGame()
        {
            if (!CanEnter()) return;
            if (firstOrder == null || !firstOrder.IsValid)
            {
                ShowStatus("Новая игра недоступна: проверьте первый заказ.");
                return;
            }
            var store = new WorkshopProgressStore(IntroductionSavePath, 2);
            if (!confirmReset && (System.IO.File.Exists(store.FilePath) || System.IO.File.Exists(store.FilePath + ".bak")))
            {
                confirmReset = true;
                newGameButton.GetComponentInChildren<Text>().text = "НАЧАТЬ ЗАНОВО";
                ShowStatus("Заменить сохранение вступления? Esc — отменить.");
                return;
            }
            if (!store.TryReset(new WorkshopProgress
                { version = 2, nextOrder = firstOrder.OrderId, hasSolderingStation = true }, out string reason))
            {
                ShowStatus(reason);
                return;
            }
            EnterWorkshop(true);
        }

        public void ContinueIntroduction() => ContinueProfile(true);

        public void ContinueLegacyOrder() => ContinueProfile(false);

        void ContinueProfile(bool introduction)
        {
            if (!CanEnter(introduction)) return;
            var store = introduction
                ? new WorkshopProgressStore(IntroductionSavePath, 2)
                : new WorkshopProgressStore(WorkshopProgressStore.DefaultPath);
            if (!store.TryLoad(out WorkshopProgress progress, out string reason))
            {
                ShowStatus(reason);
                return;
            }
            if (progress == null || !introduction && string.IsNullOrEmpty(progress.activeOrder))
            {
                ShowStatus("Сохранение для продолжения недоступно.");
                return;
            }
            EnterWorkshop(introduction);
        }

        bool CanEnter(bool introduction = true)
        {
            if (starting) return false;
            if (Application.CanStreamedLevelBeLoaded(introduction ? workshopScene : "WorkshopPrototype")) return true;
            ShowStatus("Сцена мастерской недоступна.");
            return false;
        }

        void ShowStatus(string message)
        {
            if (status != null) status.text = message;
        }

        void EnterWorkshop(bool introduction)
        {
            starting = true;
            if (newGameButton != null) newGameButton.interactable = false;
            if (continueButton != null) continueButton.interactable = false;
            if (legacyButton != null) legacyButton.interactable = false;
            WorkshopSession.SelectMenuProfile(introduction);
            SceneManager.LoadSceneAsync(introduction ? workshopScene : "WorkshopPrototype");
        }

        public void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
