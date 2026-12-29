using UnityEngine;
using UnityEngine.SceneManagement;

namespace BORis
{
    // CoastalWorkshop can also be loaded additively behind the title screen.
    // Disarm gameplay before any input action, audio listener or save store starts.
    [DefaultExecutionOrder(-10000)]
    public sealed class MenuWorkshopView : MonoBehaviour
    {
        [SerializeField] InteractionController player;
        [SerializeField] GameObject input, ambience;
        WorkshopSession session;
        MenuAtmosphere menu;
        Camera view;
        Light bounce;
        float poseStart, framedAspect;
        Vector3 anchor;
        public bool Ready { get; private set; }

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
            // Unparented actors and props must belong to the room after the title unloads.
            bool staged;
            try { staged = session.StageMenu(menu.Snapshot); }
            finally { SceneManager.SetActiveScene(title); }
            RenderSettings.sun = sun;
            RenderSettings.skybox = sky;
            RenderSettings.ambientMode = mode;
            RenderSettings.ambientLight = light;
            RenderSettings.reflectionIntensity = reflection;

            if (!staged || session.Companion == null) return;
            view = Camera.main;
            view.CopyFrom(player.GetComponent<PlayerController>().View);
            view.fieldOfView = 48;
            session.Companion.Walk.BeginMenuPose();
            poseStart = Time.unscaledTime;
            anchor = session.Companion.InspectionPivot.position;
            FrameCounter();
            if (session.Opening.Capture().windowLight)
            {
                bounce = new GameObject("Counter reflection").AddComponent<Light>();
                bounce.transform.SetParent(transform, false);
                bounce.transform.position = anchor + session.Window.transform.TransformDirection(1.04f, .97f, -1.14f);
                bounce.color = new Color(1f, .74f, .47f);
                bounce.range = 3.8f;
                bounce.intensity = 2.1f;
                // Catch the edge of the raised hand against the dark window frame.
                var rim = new GameObject("Window reflection").AddComponent<Light>();
                rim.transform.SetParent(bounce.transform, false);
                rim.transform.position = anchor + session.Window.transform.TransformDirection(.12f, .72f, 1.66f);
                rim.color = new Color(.68f, .84f, 1f);
                rim.range = 1.65f;
                rim.intensity = .85f;
            }
            Ready = true;
        }

        void FrameCounter()
        {
            // Reframe a resized window from the planted stance, never from a moving shoulder.
            framedAspect = view.aspect;
            var window = session.Window.transform;
            var eye = anchor + window.TransformDirection(2.82f, .47f, .04f);
            float offset = Mathf.Lerp(-.45f, -.84f, Mathf.InverseLerp(1.25f, 1.7f, framedAspect));
            var focus = anchor + window.TransformDirection(0, -.08f, offset);
            view.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(focus - eye));
        }

        void Update()
        {
            if (!Ready) return;
            if (!Mathf.Approximately(view.aspect, framedAspect)) FrameCounter();
            session.Companion.Walk.PoseInMenu(Time.unscaledTime - poseStart);
        }

        internal AsyncOperation Resume(WorkshopProgressStore store, WorkshopProgress data)
        {
            Ready = false;
            enabled = false;
            session.Companion.Walk.EndMenuPose();
            if (bounce) Destroy(bounce.gameObject);
            var title = menu.gameObject.scene;
            SceneManager.SetActiveScene(gameObject.scene);
            menu.HandOffSurf(ambience.GetComponent<CoastalSurf>());
            // Release the menu camera, listener and event system before activating theirs.
            foreach (var root in title.GetRootGameObjects()) root.SetActive(false);
            player.gameObject.SetActive(true);
            input.SetActive(true);
            ambience.GetComponent<WorkshopAmbience>().FadeInFromMenu();
            ambience.SetActive(true);
            session.ResumeMenu(store, data, player.GetComponent<PlayerController>());
            session.Window.enabled = true;
            GetComponent<WorkshopDebugPanel>().enabled = true;
            return SceneManager.UnloadSceneAsync(title);
        }
    }
}
