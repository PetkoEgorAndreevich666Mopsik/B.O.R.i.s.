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
        public bool Playing { get; private set; }
        public Collider Pendant { get; private set; }
        public Vector3 Button => plunger.position;
        internal Vector3 Contact => plunger.TransformPoint(0,-.012f,.0155f);

        internal void Prepare(WorkshopOpening controls)
        {
            opening = controls;
            // Use the original serialized control for both the master and Boris.
            var plate = controls.transform.Find("Opening controls/Curtain pull housing");
            Pendant = plate.Find("Curtain pull").GetComponent<Collider>();
            plunger = plate.Find("Rocker");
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
        }

        float recoil;
        bool motorRunning;

        internal void PressSwitch()
        {
            recoil = .23f;
            motorRunning = true;
            WorkshopMix.Set(motor,.24f);
            if (motor.clip) motor.Play();
        }

        void LateUpdate()
        {
            if (!opening || !plunger || Playing || AudioListener.pause || Time.timeScale == 0) return;
            if (recoil > 0)
            {
                recoil = Mathf.Max(0, recoil - Time.deltaTime);
                float push = Ease(recoil, 0, .13f) - Ease(recoil, .17f, .23f);
                plunger.localPosition = Vector3.forward * (.05f - .009f * push);
            }
            if (!motorRunning || recoil > 0) return;
            if (opening.CurtainProgress > 0 && opening.CurtainProgress < 1) return;
            if (WorkshopMix.Fade(motor,0,Time.deltaTime*2.6f) > 0) return;
            motor.Stop();
            motorRunning = false;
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
            var close = Button + new Vector3(-1.93f, .48f, -2.22f);
            var closeRotation = Quaternion.LookRotation(Button + new Vector3(-.59f, -.18f, -.20f) - close);
            // Cross the centre of the pane at z=3 before the first letters appear.
            var sea = new Vector3(.1f, 2.38f, 3.74f);
            var horizon = Quaternion.Euler(-3.9f, -4f, 0);
            const float seaLens = 34f;
            var rest = shoulder.localRotation;
            var look = head.localRotation;
            Vector3 button = Button;
            // Roll the wrist parallel to the switch face so both toes make
            // contact. Follow the 9 mm stroke through the body, feet planted.
            var walk = body.GetComponentInParent<BorisWalk>();
            var stance = body.position;
            var aim = Quaternion.Inverse(body.rotation) *
                Quaternion.FromToRotation(BorisWalk.SwitchToe, Contact - shoulder.position);
            void Reach(float reach, float press)
            {
                // Shift weight back while the lower finger swings past the
                // button lip, then bring both toes flush before depressing it.
                float back = .30f*reach*reach*reach*(1-reach);
                Vector3 stroke = Vector3.right * (.009f * press);
                plunger.position = button + stroke;
                walk.LeanIntoSwitch(stance + stroke - Vector3.right*back);
                shoulder.localRotation = Quaternion.Slerp(rest,aim,reach);
            }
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
                Reach(Ease(t, 0, .66f),Ease(t, .66f, .79f));
                yield return null;
            }
            Reach(1,1);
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
            bool atRest = false;
            for (float t = 0f; t < 15.3f; t += Time.deltaTime)
            {
                float fadeOut = Ease(t, 11.15f, 12.5f);
                ink.a = Ease(t, 3.87f, 4.95f) - fadeOut;
                title.color = ink;
                ink.a = Ease(t, 7.28f, 8.31f) - fadeOut;
                credit.color = ink;
                if (!atRest)
                {
                    Reach(1-Ease(t,.31f,1.12f),1-Ease(t,.17f,.31f));
                    atRest = t >= 1.12f;
                }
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
            var window = player.GetComponent<InteractionController>().Session.Window;
            var plugView = window.transform.TransformPoint(.61f, 1.46f, 2.82f);
            float connection = 0;
            for (float t = 0f; !walk.AtCounter; t += Time.deltaTime)
            {
                float back = Ease(t, 0, 2.58f);
                float settle = Ease(t, 3.67f, 7.26f);
                var pos = Vector3.Lerp(Vector3.Lerp(from.position, overMat, back), end, settle);
                pos.y = Mathf.Lerp(pos.y, 2.36f, 4 * settle * (1 - settle));
                if (walk.RepairingTerminal) connection += Time.deltaTime;
                float detail = Ease(connection, 0, .78f) - Ease(connection, 1.5f, 2.15f);
                pos = Vector3.Lerp(pos, plugView, detail);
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
