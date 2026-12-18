using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace BORis
{
    public sealed class MenuAtmosphere : MonoBehaviour
    {
        RawImage image, shade;
        Texture2D gradient;
        AspectRatioFitter fit;
        AudioSource music;
        AudioClip breakers, motors;
        float gain, exposure, exitGain = 1, previewGain = 1;
        internal WorkshopProgress Snapshot { get; private set; }
        internal MenuWorkshopView View { get; set; }
        internal bool Live => showRoom && View != null && View.Ready;
        AsyncOperation staging;
        bool showRoom;

        public void Bind(Canvas canvas)
        {
            var root = new GameObject("MenuBackdrop", typeof(RectTransform)).GetComponent<RectTransform>();
            Fill(root, canvas.transform);
            root.SetAsFirstSibling();
            image = Layer("Illustration", root);
            fit = image.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            // Keep the case tag and Boris in the right third on narrow screens.
            image.rectTransform.pivot = new Vector2(.68f, .5f);
            shade = Layer("ReadingShade", root);
            gradient = new Texture2D(128, 64, TextureFormat.RGBA32, false)
                { name = "Menu shading", wrapMode = TextureWrapMode.Clamp };
            shade.texture = gradient;
            music = root.gameObject.AddComponent<AudioSource>();
            music.playOnAwake = false;
            music.loop = true;
            music.clip = Resources.Load<AudioClip>("WorkshopSounds/BeforeTheShift");
            StartMusic();
        }

        void OnEnable()
        {
            // The editor's F9 rig disables the whole menu canvas, including its source.
            if (music && !music.isPlaying) StartMusic();
        }

        void StartMusic()
        {
            gain = 0;
            ApplyGain();
            music.Play();
        }

        static RawImage Layer(string name, Transform parent)
        {
            var layer = new GameObject(name, typeof(RectTransform)).AddComponent<RawImage>();
            Fill(layer.rectTransform, parent);
            layer.raycastTarget = false;
            return layer;
        }

        static void Fill(RectTransform rect, Transform parent)
        {
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        // The shift clock starts before the curtains open. Only the saved order
        // transition can unlock either view of the coast, independently per slot.
        static string Picture(WorkshopProgress data)
        {
            if (data == null || string.IsNullOrEmpty(data.nextOrder) || data.nextOrder == "boris-introduction")
                return "case";
            return data.coast.started && data.coast.hour < 17f && data.coast.storm <= .4f ? "morning" : "room";
        }

        public static Texture SlotPhoto(WorkshopProgress data) => Resources.Load<Texture2D>("Menu/" + Picture(data));

        public void Show(WorkshopProgress data, bool mat = false)
        {
            string view = mat ? "mat" : Picture(data);
            bool opened = view is "morning" or "room";
            if (opened && Snapshot == null && gameObject.scene.name == "main_menu"
                && Application.CanStreamedLevelBeLoaded("CoastalWorkshop"))
            {
                Snapshot = data;
                // Prepare the room without playing its sea and machinery under the score.
                (breakers, motors) = CoastalSurf.CreateLoops();
                staging = SceneManager.LoadSceneAsync("CoastalWorkshop", LoadSceneMode.Additive);
            }
            showRoom = opened && Snapshot != null && data.savedUtcTicks == Snapshot.savedUtcTicks
                && data.activeInstance == Snapshot.activeInstance && data.nextOrder == Snapshot.nextOrder;
            var texture = Resources.Load<Texture2D>("Menu/" + view);
            if (texture == image.texture) return;
            // Replace immediately, then fade up. A cross-fade could show another slot's coast.
            image.texture = texture;
            fit.aspectRatio = (float)texture.width / texture.height;
            Shade(view);
            exposure = 0f;
            image.color = Color.black;
        }

        void Shade(string view)
        {
            // Screen-space ramps stay under the text even when the artwork is cropped.
            var (edge, knee, end, bottom, height) = view switch
            {
                "mat"     => (.43f, .14f, 1f, .63f, .33f),
                "morning" => (.96f, .87f, .57f, .57f, .21f),
                "room"    => (.91f, .68f, .49f, .39f, .24f),
                _         => (.94f, .73f, .50f, .35f, .20f)
            };
            float pivot = view == "mat" ? .7f : .2f;
            bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
            for (int y = 0; y < gradient.height; y++)
            {
                float vertical = bottom * Mathf.Clamp01(1f - y / ((gradient.height - 1) * height));
                for (int x = 0; x < gradient.width; x++)
                {
                    float u = x / (float)(gradient.width - 1);
                    float horizontal = u < pivot ? Mathf.Lerp(edge, knee, u / pivot)
                        : Mathf.Lerp(knee, 0f, (u - pivot) / (end - pivot));
                    float light = (1f - vertical) * (1f - horizontal);
                    float alpha = 1f - (linear ? light * light : light);
                    gradient.SetPixel(x, y, new Color(.028f, .075f, .075f, alpha));
                }
            }
            gradient.Apply(false);
        }

        void Update()
        {
            if (image == null) return;
            // Fade from black once. Blending the illustration and the real room
            // would show a second Boris until the camera comes up.
            if (exposure < 1f && (!showRoom || Live || staging == null || staging.isDone))
            {
                exposure = Mathf.MoveTowards(exposure, 1f, Mathf.Min(Time.unscaledDeltaTime, .05f) / .32f);
                image.color = Color.Lerp(Color.black, Live ? Color.clear : Color.white, Mathf.SmoothStep(0, 1, exposure));
            }
            float target = WorkshopMix.PreviewPlaying ? .2f : 1f;
            if (gain < 1f || previewGain != target)
            {
                float dt = Mathf.Min(Time.unscaledDeltaTime, .05f);
                gain = Mathf.MoveTowards(gain, 1f, dt * .8f);
                previewGain = Mathf.MoveTowards(previewGain, target, dt * (target < previewGain ? 8f : 2f));
                ApplyGain();
            }
        }

        internal void FadeOut(float progress)
        {
            exitGain = 1 - progress;
            ApplyGain();
        }

        void ApplyGain()
        {
            float level = .115f * Mathf.SmoothStep(0, 1, gain) * previewGain * exitGain;
            WorkshopMix.Set(music, level, WorkshopMix.Channel.Music);
        }

        internal void HandOffSurf(CoastalSurf coast)
        {
            coast.SetLoops(breakers, motors);
            breakers = motors = null;
        }

        public void Click(bool paper = false)
        {
            WorkshopAudio.Play(WorkshopSound.UiClick, .17f);
            if (paper) WorkshopAudio.Play(WorkshopSound.PaperLift, .26f);
        }

        void OnDestroy()
        {
            Destroy(gradient);
            Destroy(breakers);
            Destroy(motors);
        }
    }
}
