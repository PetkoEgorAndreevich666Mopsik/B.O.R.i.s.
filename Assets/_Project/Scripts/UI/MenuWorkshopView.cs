using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace BORis
{
    // CoastalWorkshop can also be loaded additively behind the title screen.
    // Disarm gameplay before any input action, audio listener or save store starts.
    [DefaultExecutionOrder(-10000)]
    public sealed class MenuWorkshopView : MonoBehaviour
    {
        [SerializeField] InteractionController player;
        [SerializeField] GameObject input, ambience;
        [SerializeField] Transform threshold;
        WorkshopSession session;
        MenuAtmosphere menu;
        Camera view;
        Transform head;
        Light bounce;
        AsyncOperation loading;
        public bool Ready { get; private set; }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        public bool TryCameraMove { get; set; }
#endif

        void Awake()
        {
            menu = FindAnyObjectByType<MenuAtmosphere>();
            if (!menu || menu.Snapshot == null || menu.View != null || SceneManager.GetActiveScene() == gameObject.scene)
            {
                enabled = false;
                return;
            }
            session = GetComponent<WorkshopSession>();
            session.enabled = false;
            session.Window.enabled = false;
            GetComponent<WorkshopDebugPanel>().enabled = false;
            player.gameObject.SetActive(false);
            ambience.SetActive(false);
            input.SetActive(false);
            menu.View = this;
        }

        void Start()
        {
            // Additive loading keeps the menu active. Match the workshop's sky and
            // lights without replacing the active scene or taking the player's camera.
            var title = menu.gameObject.scene;
            SceneManager.SetActiveScene(gameObject.scene);
            var sun = RenderSettings.sun;
            var sky = RenderSettings.skybox;
            var mode = RenderSettings.ambientMode;
            var light = RenderSettings.ambientLight;
            var reflection = RenderSettings.reflectionIntensity;
            SceneManager.SetActiveScene(title);
            RenderSettings.sun = sun;
            RenderSettings.skybox = sky;
            RenderSettings.ambientMode = mode;
            RenderSettings.ambientLight = light;
            RenderSettings.reflectionIntensity = reflection;

            if (!session.StageMenu(menu.Snapshot) || session.Companion == null) return;
            head = session.Companion.TalkAnchor;
            view = Camera.main;
            view.CopyFrom(player.GetComponent<PlayerController>().View);
            view.fieldOfView = 48;
            var body = session.Companion.InspectionPivot;
            body.rotation = Quaternion.Euler(0, -21f, 0);
            var eye = body.position + new Vector3(.04f, .47f, -2.82f);
            var focus = body.position + new Vector3(-.84f, -.08f, 0);
            view.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(focus - eye));
            if (session.Opening.Capture().windowLight)
            {
                bounce = new GameObject("Counter reflection").AddComponent<Light>();
                bounce.transform.SetParent(transform, false);
                bounce.transform.position = body.position + new Vector3(-1.14f, .97f, -1.04f);
                bounce.color = new Color(1f, .74f, .47f);
                bounce.range = 3.8f;
                bounce.intensity = 2.1f;
            }
            Ready = true;
        }

        void Update()
        {
            if (!Ready || head == null || loading != null) return;
            // A quiet look from the receiving counter back to the room.
            float t = Mathf.Repeat(Time.unscaledTime, 9.5f);
            float turn = Mathf.SmoothStep(0, 1, (t - 3.6f) / .87f) - Mathf.SmoothStep(0, 1, (t - 8f) / .68f);
            head.localRotation = Quaternion.Euler(2 - 11 * turn + .9f * Mathf.Sin(t * 1.98f), 19 - 36 * turn, -3 + 4 * turn);
        }

        internal void Enter(AsyncOperation operation)
        {
            loading = operation;
            loading.allowSceneActivation = false;
            bool move = false;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            // Both candidates remain available for measurement until the player build.
            move = TryCameraMove || Keyboard.current?.shiftKey.isPressed == true;
#endif
            StartCoroutine(Transition(move));
        }

        IEnumerator Transition(bool move)
        {
            var from = new Pose(view.transform.position, view.transform.rotation);
            var target = player.GetComponent<PlayerController>().View;
            var destination = threshold.TransformPoint(target.transform.localPosition);
            var looking = head.localRotation;
            if (move) StartCoroutine(session.Companion.Walk.FaceWorkshopFromMenu());
            var group = menu.gameObject.AddComponent<CanvasGroup>();
            group.interactable = false;
            var veil = new GameObject("Transition", typeof(RectTransform)).AddComponent<Image>();
            veil.rectTransform.SetParent(menu.transform, false);
            veil.rectTransform.anchorMin = Vector2.zero;
            veil.rectTransform.anchorMax = Vector2.one;
            veil.rectTransform.offsetMin = veil.rectTransform.offsetMax = Vector2.zero;
            float duration = move ? 1.24f : .23f;
            for (float elapsed = 0; elapsed < duration; elapsed += Time.unscaledDeltaTime)
            {
                float t = Mathf.SmoothStep(0, 1, elapsed / duration);
                if (move)
                {
                    group.alpha = 1f - Mathf.SmoothStep(0, 1, elapsed / .22f);
                    view.transform.SetPositionAndRotation(Vector3.Lerp(from.position, destination, t),
                        Quaternion.Slerp(from.rotation, threshold.rotation, t));
                    view.fieldOfView = Mathf.Lerp(48, target.fieldOfView, t);
                    head.localRotation = Quaternion.Slerp(looking, Quaternion.Euler(3, 0, 0), t);
                    if (bounce) bounce.intensity = 2.1f * (1 - t);
                }
                veil.color = new Color(.01f, .018f, .018f, move ? 0 : t);
                yield return null;
            }
            if (move)
            {
                view.transform.SetPositionAndRotation(destination, threshold.rotation);
                view.fieldOfView = target.fieldOfView;
            }
            else veil.color = Color.black;
            loading.allowSceneActivation = true;
        }

        void OnDisable()
        {
            if (loading != null && !loading.isDone) loading.allowSceneActivation = true;
        }
    }
}
