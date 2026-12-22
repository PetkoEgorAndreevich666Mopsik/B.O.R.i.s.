using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace BORis
{
    // All coordinates here belong to C-07. The older workshop keeps its direct walk.
    public sealed class CoastReveal : MonoBehaviour
    {
        WorkshopOpening opening;
        Transform plunger;
        AudioSource theme, motor;
        Text title, credit;
        Image fade;
        Mesh beacon;
        public bool Playing { get; private set; }
        public Collider Pendant { get; private set; }
        public Vector3 Button => plunger.position;

        internal void Prepare(WorkshopOpening controls, Material paint)
        {
            opening = controls;
            // The wall rocker is behind the calibration counter. A hanging
            // duplicate on the track lets the repaired arm actually reach it.
            var steel = new Color(.13f, .17f, .18f);
            var amber = new Color(.98f, .56f, .11f);
            const float x = 2.57f;
            const float z = 2.19f;
            Part("Switch bracket", new(x, 3.85f, 2.36f), new(.09f, .06f, .44f), steel);
            Part("Switch lead", new(x, 2.63f, z), new(.021f, 2.46f, .021f), steel);
            Pendant = Part("Curtain pendant", new(x, 1.32f, z), new(.18f, .29f, .1f), steel, true);
            Part("Safety rim", new(x, 1.32f, z - .054f), new(.165f, .25f, .016f), amber);
            plunger = Part("Rocker", new(x, 1.32f, z - .075f), new(.14f, .17f, .04f), steel).transform;
            for (int sign = -1; sign <= 1; sign += 2)
            for (int tip = -1; tip <= 1; tip += 2)
            {
                var chevron = Part("Open", new(x + sign * .035f, 1.32f + tip * .014f, z - .096f),
                    new(.014f, .048f, .006f), new Color(1, .94f, .84f)).transform;
                chevron.SetParent(plunger, true);
                chevron.localRotation = Quaternion.Euler(0, 0, tip * sign * 45);
            }
            motor = Pendant.gameObject.AddComponent<AudioSource>();
            motor.clip = Resources.Load<AudioClip>("WorkshopSounds/CurtainMotor");
            motor.spatialBlend = .74f;
            motor.minDistance = 2;
            WorkshopMix.Set(motor, .24f);
            motor.playOnAwake = false;
            if (opening.AwaitingBoris)
            {
                theme = gameObject.AddComponent<AudioSource>();
                theme.clip = Resources.Load<AudioClip>("WorkshopSounds/FirstLight");
                WorkshopMix.Set(theme, .26f, WorkshopMix.Channel.Music);
                theme.playOnAwake = false;
            }
            var coast = FindAnyObjectByType<CoastalWeather>();
            var water = coast != null ? coast.transform.Find("Ocean frontage/Sea") : null;
            if (water != null) beacon = HarbourLight.Create(water.GetComponent<Renderer>());

            Collider Part(string label, Vector3 position, Vector3 size, Color tint, bool active = false)
            {
                var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
                part.name = label;
                part.transform.SetParent(transform, false);
                part.transform.position = position;
                part.transform.localScale = size;
                var surface = part.GetComponent<Renderer>();
                surface.sharedMaterial = paint;
                var block = new MaterialPropertyBlock();
                block.SetColor("_BaseColor", tint);
                surface.SetPropertyBlock(block);
                var collider = part.GetComponent<Collider>();
                collider.enabled = active;
                return collider;
            }
        }

        void OnDestroy()
        {
            if (beacon != null) Destroy(beacon);
        }

        internal void RunMotor()
        {
            if (motor.clip != null) motor.Play();
            if (theme != null && theme.clip != null) theme.Play();
        }

        static Text TitleLine(Canvas canvas, string name, string text, float centre, float height, int size, FontStyle style)
        {
            var line = new GameObject(name, typeof(RectTransform)).AddComponent<Text>();
            line.transform.SetParent(canvas.transform, false);
            line.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            line.fontStyle = style;
            line.text = text;
            line.raycastTarget = false;
            line.alignment = TextAnchor.MiddleCenter;
            line.resizeTextForBestFit = true;
            line.resizeTextMinSize = 14;
            line.resizeTextMaxSize = size;
            line.rectTransform.anchorMin = new Vector2(.24f, centre - height * .5f);
            line.rectTransform.anchorMax = new Vector2(.76f, centre + height * .5f);
            line.rectTransform.offsetMin = line.rectTransform.offsetMax = Vector2.zero;
            line.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(1, -2);
            return line;
        }

        internal IEnumerator Open(PlayerController player, Transform body, Transform head, Transform shoulder)
        {
            Playing = true;
            var view = player.View;
            var camera = view.transform;
            var eye = camera.localPosition;
            var fov = view.fieldOfView;
            var canvas = player.GetComponentInChildren<InteractionReticle>(true).canvas.rootCanvas;
            // The player can leave the bench during the descent. Use a cut
            // from the corridor rather than dragging the lens through a wall.
            bool inCorridor = player.transform.position.z < opening.EntryDoor.transform.position.z + .25f;
            var rotation = camera.localRotation;
            if (inCorridor)
            {
                fade = new GameObject("Corridor cut", typeof(RectTransform)).AddComponent<Image>();
                fade.transform.SetParent(canvas.transform, false);
                fade.raycastTarget = false;
                fade.rectTransform.anchorMin = Vector2.zero;
                fade.rectTransform.anchorMax = Vector2.one;
                fade.rectTransform.offsetMin = fade.rectTransform.offsetMax = Vector2.zero;
                yield return Fade(true);
                var from = new Vector3(1.26f, 1.83f, -.86f);
                camera.SetPositionAndRotation(from, Quaternion.LookRotation(body.position - from));
                yield return Fade(false);
            }
            var initial = new Pose(camera.position, camera.rotation);
            var close = new Vector3(Button.x - 1.19f, 1.74f, .32f);
            var closeRotation = Quaternion.LookRotation(Button + new Vector3(.18f, -.13f, -.12f) - close);
            // Cross the centre of the pane at z=3 before the first letters appear.
            var sea = new Vector3(.1f, 2.38f, 3.74f);
            var horizon = Quaternion.Euler(-3.9f, -4f, 0);
            const float seaLens = 34f;
            var rest = shoulder.localRotation;
            var look = head.localRotation;
            Vector3 button = Button;
            // End of the parallel jaws, in the shoulder's unscaled frame.
            Vector3 jaw = new(.16f + 1.03f * .38f, -.09f, 0);
            var aim = Quaternion.FromToRotation(jaw, body.InverseTransformDirection(button - shoulder.position));
            var glance = Quaternion.Euler(-8f, -22f, 0);
            for (float t = 0f; t < 1.6f; t += Time.deltaTime)
            {
                float u = Ease(t, 0, 1.6f);
                var position = Vector3.Lerp(initial.position, close, u);
                // Clear the empty tool rack on the approach from the doorway.
                position.y = Mathf.Lerp(position.y, 2.17f, 4 * u * (1 - u));
                camera.SetPositionAndRotation(position,
                    Quaternion.Slerp(initial.rotation, closeRotation, u));
                view.fieldOfView = Mathf.Lerp(fov, 45f, u);
                head.localRotation = Quaternion.Slerp(look, glance, Ease(t, .65f, 1.31f));
                yield return null;
            }

            WorkshopAudio.Play(WorkshopSound.BorisServo, .24f, shoulder.position);
            for (float t = 0f; t < .8f; t += Time.deltaTime)
            {
                shoulder.localRotation = Quaternion.Slerp(rest, aim, Ease(t, 0, .76f));
                yield return null;
            }
            shoulder.localRotation = aim;
            opening.RevealCoast();
            if (!title)
            {
                title = TitleLine(canvas, "Coast title", "B.O.R.i.S.", .735f, .21f, 124, FontStyle.Bold);
                credit = TitleLine(canvas, "Coast credit", "created by THE BOIZ", .615f, .08f, 36, FontStyle.Normal);
            }
            var weather = FindAnyObjectByType<CoastalWeather>();
            bool dusk = weather != null && weather.Hour > 19.65f;
            Color green = new(.065f, .183f, .18f), paper = new(1f, .95f, .81f);
            Color ink = dusk ? paper : green;
            Color shade = dusk ? green : paper;
            shade.a = .52f;
            title.GetComponent<Shadow>().effectColor = credit.GetComponent<Shadow>().effectColor = shade;
            title.gameObject.SetActive(true);
            credit.gameObject.SetActive(true);
            // FirstLight starts on the switch. Leave the horizon clear for the final decay.
            for (float t = 0f; t < 15.3f; t += Time.deltaTime)
            {
                float fadeOut = Ease(t, 11.15f, 12.5f);
                ink.a = Ease(t, 3.87f, 4.95f) - fadeOut;
                title.color = ink;
                ink.a = Ease(t, 7.28f, 8.31f) - fadeOut;
                credit.color = ink;
                var press = Ease(t, 0f, .07f) - Ease(t, .22f, .41f);
                plunger.position = button + Vector3.forward * (.017f * press);
                shoulder.localRotation = Quaternion.Slerp(aim, rest, Ease(t, .23f, 1.12f));
                head.localRotation = Quaternion.Slerp(glance, Quaternion.Euler(4, -17, 0), Ease(t, .59f, 1.46f));
                float u = Ease(t, .27f, 4.18f);
                var through = Vector3.Lerp(close, sea, u) + Vector3.back * (7f * u * (1f - u));
                through += Vector3.forward * (.32f * Ease(t, 3f, 14.8f));
                camera.SetPositionAndRotation(through, LevelPan(closeRotation, horizon, Ease(t, .23f, 3.47f)));
                view.fieldOfView = Mathf.Lerp(45f, seaLens, Ease(t, 1.25f, 4.35f))
                    + 12f * (Ease(t, .24f, 1.48f) - Ease(t, 1.48f, 3.77f));
                yield return null;
            }
            title.gameObject.SetActive(false);
            credit.gameObject.SetActive(false);
            head.localRotation = look;
            StartCoroutine(ReturnView(player, body, new Pose(eye, rotation), fov));
        }

        IEnumerator ReturnView(PlayerController player, Transform body, Pose home, float fov)
        {
            var view = player.View;
            var camera = view.transform;
            var from = new Pose(camera.position, camera.rotation);
            var lens = view.fieldOfView;
            var bench = body.GetComponentInParent<Workbench>();
            bool atBench = bench != null && bench.IsOccupied;
            var walk = body.GetComponentInParent<BorisWalk>();
            Vector3 eye = home.position;
            if (atBench)
            {
                eye = bench.StandingEye;
                fov = bench.StandingFieldOfView;
            }
            // Hold above the cleared mat until the helper passes the parts rack.
            // Release the camera early if the player needs to move out of his way.
            var overMat = new Vector3(.34f, 2.24f, -.25f);
            var end = fade != null ? new Vector3(-2.72f, 1.67f, -5.48f) : player.transform.TransformPoint(eye);
            float connection = 0;
            for (float t = 0f; !walk.AtCounter; t += Time.deltaTime)
            {
                float back = Ease(t, 0, 2.58f);
                float settle = Ease(t, 3.67f, 7.26f);
                var pos = Vector3.Lerp(Vector3.Lerp(from.position, overMat, back), end, settle);
                pos.y = Mathf.Lerp(pos.y, 2.36f, 4 * settle * (1 - settle));
                if (walk.RepairingTerminal) connection += Time.deltaTime;
                float detail = Ease(connection, 0, .78f) - Ease(connection, 1.5f, 2.15f);
                pos = Vector3.Lerp(pos, new Vector3(-2.48f, 1.46f, -2.16f), detail);
                var aim = Quaternion.LookRotation(Vector3.Lerp(body.position, walk.TerminalContact, detail * .74f) - pos);
                camera.SetPositionAndRotation(pos, LevelPan(from.rotation, aim, Ease(t, .97f, 2.7f)));
                view.fieldOfView = Mathf.Lerp(lens, fov, Ease(t, 0, 2.5f));
                if (walk.WaitingForPlayer) break;
                yield return null;
            }
            if (fade != null)
            {
                yield return Fade(true);
                player.ReturnView(eye, home.rotation, false, fov);
                yield return Fade(false);
                Destroy(fade.gameObject);
                fade = null;
            }
            else if (!atBench)
            {
                var facing = player.FaceOnReturn(eye, body.position);
                player.ReturnView(eye, facing, walk.WaitingForPlayer, fov);
            }
            Playing = false;
        }

        IEnumerator Fade(bool toBlack)
        {
            Color tint = Color.black;
            for (float t = 0; t < .31f; t += Time.deltaTime)
            {
                float amount = Ease(t, 0, .31f);
                tint.a = toBlack ? amount : 1 - amount;
                fade.color = tint;
                yield return null;
            }
            fade.color = toBlack ? Color.black : Color.clear;
        }

        static Quaternion LevelPan(Quaternion from, Quaternion to, float t)
        {
            Vector3 a = from.eulerAngles, b = to.eulerAngles;
            return Quaternion.Euler(Mathf.LerpAngle(a.x, b.x, t), Mathf.LerpAngle(a.y, b.y, t), 0);
        }

        static float Ease(float t, float start, float end) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, end, t));
    }
}
