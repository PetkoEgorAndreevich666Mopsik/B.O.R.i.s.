using UnityEngine;

namespace BORis
{
    [RequireComponent(typeof(AudioSource))]
    public sealed class WeldingTool : RepairTool
    {
        BorisMount target;
        Camera view;
        AudioSource hiss;
        Transform[] sparks;
        int mask;
        Vector2 previous;
        float previousT;

        public override bool IsActive => target != null;
        public bool Contact { get; private set; }
        public BorisMount Target => target;

        internal void Build(BorisMount model)
        {
            hiss = GetComponent<AudioSource>();
            hiss.playOnAwake = false;
            hiss.loop = true;
            WorkshopMix.Set(hiss, .12f);
            hiss.clip = Resources.Load<AudioClip>("WorkshopSounds/WeldLoop");
            var ink = new Color(.13f, .18f, .23f);
            var gold = new Color(1f, .55f, .12f);
            void Ring(float height, float width, float length, Color color) =>
                model.Piece(transform, "Torch", new(0, height, 0), new(width, length * .5f, width), color, PrimitiveType.Cylinder);
            Ring(.044f, .025f, .088f, gold);
            Ring(.108f, .058f, .062f, ink);
            Ring(.145f, .069f, .02f, gold);
            Ring(.218f, .047f, .13f, ink);
            sparks = new Transform[5];
            for (int i = 0; i < sparks.Length; i++)
                sparks[i] = model.Piece(transform, "Spatter", Vector3.zero, new(.005f, .021f, .005f),
                    new Color(3f, 1.65f, .3f)).transform;
            gameObject.SetActive(false);
        }

        internal void Begin(BorisMount joint, Camera camera, Vector2 pointer)
        {
            if (joint == null || !joint.Seated || joint.Welded || camera == null) return;
            gameObject.SetActive(true);
            target = joint;
            view = camera;
            mask = ~(1 << camera.transform.root.gameObject.layer);
            Drag(pointer);
            if (!Contact) End();
        }

        bool Hit(Vector2 pointer, out RaycastHit hit) =>
            Physics.Raycast(view.ScreenPointToRay(pointer), out hit, Reach, mask, QueryTriggerInteraction.Ignore)
            && target.IsSocket(hit.collider);

        public override void Drag(Vector2 pointer)
        {
            if (!IsActive || view == null || !target.Seated || target.Welded) { End(); return; }
            bool connected = Contact;
            Contact = Hit(pointer, out var hit);
            Vector3 side = view.transform.right;
            Vector3 up = view.transform.up;
            transform.rotation = Quaternion.LookRotation(-view.transform.forward, (side - up * .55f).normalized);
            if (!Contact)
            {
                Ray ray = view.ScreenPointToRay(pointer);
                transform.position = ray.GetPoint(Mathf.Max(.08f, Vector3.Distance(ray.origin, target.Seam.position) - .18f));
                StopEffects();
                return;
            }

            float t = target.Fraction(hit.point);
            transform.position = target.Point(t) - target.Seam.forward * .014f;
            if (connected)
            {
                // Both endpoints can be visible on opposite sides of an obstruction.
                int samples = Mathf.CeilToInt(Mathf.Abs(t - previousT) * 24f);
                for (int j = 1; j < samples; j++)
                    if (!Hit(Vector2.Lerp(previous, pointer, (float)j / samples), out _))
                    {
                        connected = false;
                        break;
                    }
                if (connected) target.Stroke(previousT, t);
                if (target.Welded) { End(); return; }
            }
            previous = pointer;
            previousT = t;
            if (!hiss.isPlaying && hiss.clip != null) hiss.Play();
            for (int i = 0; i < sparks.Length; i++)
            {
                var spark = sparks[i];
                float age = Mathf.Repeat(Time.unscaledTime * 6f + .38f * i, 1f);
                Vector3 direction = (up - side * (.2f + .45f * i)).normalized;
                spark.gameObject.SetActive(age < .83f);
                spark.up = direction;
                spark.position = transform.position + direction * (.021f + .106f * age) - up * (.05f * age * age);
            }
        }

        void StopEffects()
        {
            if (hiss != null) hiss.Stop();
            if (sparks != null)
                foreach (var spark in sparks) spark.gameObject.SetActive(false);
        }

        public override void End()
        {
            target = null;
            view = null;
            Contact = false;
            StopEffects();
            gameObject.SetActive(false);
        }

        void OnDisable()
        {
            if (IsActive) End();
        }
    }
}
