using UnityEngine;

namespace BORis
{
    // One metre-scale model for the belt, carrying, the reversible bench and dispatch.
    // RobotRepair remains the order handle and owns the two workshop trays.
    public sealed class ZhuzhaCustomer : MonoBehaviour
    {
        public ZhuzhaRig Rig { get; private set; }
        internal ZhuzhaSweep Trial { get; private set; }
        public Vector3 Center { get; private set; }
        public Vector3 LineTip => Rig.LineTip;
        public string Pick(Ray ray, out Vector3 point) => display.Pick(ray, out point);

        WorkshopSession session;
        Workbench bench;
        ZhuzhaDisplay display;
        Transform screws, discs;
        Vector3 contact;
        bool controlled;
        float flipped, travel;
        float arrival = -1;
        Mesh spill;
        Transform sand;

        public static void Prepare(RobotRepair robot, WorkshopSession session, Workbench bench, GameObject model)
        {
            if (robot.TryGetComponent<ZhuzhaCustomer>(out _)) return;
            var customer = robot.gameObject.AddComponent<ZhuzhaCustomer>();
            customer.session = session;
            customer.bench = bench;
            customer.Center = bench.transform.Find("ServiceMat").TransformPoint(0, .5f, .04f);
            customer.contact = robot.transform.InverseTransformPoint(customer.Center);
            customer.PrepareHandle();

            var instance = (GameObject)Instantiate(model, robot.gameObject.scene);
            customer.Rig = new ZhuzhaRig(instance.transform);
            customer.display = new ZhuzhaDisplay(instance.transform);
            // The test belongs to the order, so the prepared surface survives
            // closing the bench camera, reopening it and loading a checkpoint.
            customer.Trial = new ZhuzhaSweep(instance.transform,bench.transform,customer.Center);
            customer.Control(false);
            // A restored job has already reached the conveyor, even when the robot
            // itself is on the workbench. Keep its spill for the send-off.
            if (session.ActiveRobot == robot && session.Transport)
                customer.Arrive(session.Transport.Reception, true);
        }

        void PrepareHandle()
        {
            var tray = transform.Find("CoverTray");
            discs = tray.Find("BlenderTray");
            screws = transform.Find("ScrewTray");
            // Leave a straight lane across the service mat for both test passes.
            screws.localPosition = new Vector3(.75f, screws.localPosition.y, -.22f);
            foreach (var part in GetComponentsInChildren<Renderer>(true))
            {
                bool fastenerTray = part.transform.parent == screws &&
                    part.name is "Bottom" or "FrontRim" or "BackRim" or "LeftRim" or "RightRim";
                part.forceRenderingOff = !fastenerTray && !part.transform.IsChildOf(tray);
            }
            discs.Find("CoverTrayModel/BlenderMesh").GetComponent<MeshRenderer>().enabled = true;

            // Match walking-mode clicks to the short chassis, including the front discs.
            // On the bench the picker intersects the actual meshes down to the screw slot.
            foreach (var c in GetComponentsInChildren<Collider>(true))
                if (!c.transform.IsChildOf(tray) && !c.transform.IsChildOf(screws)) c.enabled = false;
            var body = gameObject.AddComponent<BoxCollider>();
            body.center = contact + new Vector3(0, .235f, .061f);
            body.size = new Vector3(.56f, .452f, .545f);
            var front = gameObject.AddComponent<BoxCollider>();
            front.center = contact + new Vector3(0, .081f, -.236f);
            front.size = new Vector3(.56f, .149f, .208f);
        }

        internal void RestoreOn(RobotRepair robot) => Prepare(robot, session, bench, session.ActiveOrder.ServiceModel);

        internal void Position(Transform destination)
        {
            if (destination)
                transform.position += destination.position - transform.TransformPoint(contact);
            Control(false);
        }

        public void Control(bool active)
        {
            controlled = active;
            if (active) return;
            arrival = -1;
            travel = 0;
            var state = session.ZhuzhaState;
            var saved = state?.Capture() ?? default;
            Pose(saved.left, saved.right, saved.inverted ? 1 : 0, saved.leftOpen ? 1 : 0, saved.rightOpen ? 1 : 0);
            Rig.SetLine(state?.Removed ?? 0);
            Rig.Spin(0, 0);
            saved.parts.Apply(bench.transform,Rig,saved.left,saved.right);
            Rig.Run(0, 0);
            Rig.Roll(0);
            Trial.Show(isActiveAndEnabled && bench.RobotOnTable);
            Trial.Restore(saved.sand);
            if (bench.RobotOnTable)
            {
                if (saved.sand.drawerOpen) Rig.PullDrawer(1,false);
                if (saved.sand.stage != ZhuzhaSandProgress.Stage.Packed)
                {
                    Rig.Root.position += bench.transform.forward * ZhuzhaSweep.Park;
                    Rig.Roll(ZhuzhaSweep.Park);
                }
            }
            Rig.SetEyes(0, 0, state?.Finished == true ? 1 : 0);
            LateUpdate();
        }

        public void Pose(float left, float right, float inversion, float belt = 0, float? rightBelt = null)
        {
            flipped = Mathf.Clamp01(inversion);
            var flip = Quaternion.Euler(0, 0, 180 * flipped);
            // Lift the broadest part of the shell clear of the mat before rolling
            // over. Inverted, two rubber blocks carry the rim above the folded handle.
            float reach = Mathf.Lerp(.300f, .152f, flipped);
            float lift = .235f + .023f * flipped + reach * Mathf.Sin(Mathf.PI * flipped);
            var offset = Vector3.up * lift - flip * Vector3.up * .235f;
            Rig.Root.SetPositionAndRotation(Center + bench.transform.rotation * offset, bench.transform.rotation * flip);
            Rig.Service(screws, discs, left, right, flipped > .5f, belt, rightBelt ?? belt);
        }

        // A small patch stays on the conveyor when the customer is picked up.
        // Each return to the window uses the same piece of belt.
        internal void Arrive(Transform platform, bool restored = false)
        {
            if (!sand)
            {
                var grains = new MiraMesh();
                var random = new System.Random(703);
                float Roll() => (float)random.NextDouble();
                for (int i = 0; i < 100; i++)
                {
                    float r = 2 + Roll() * 6;
                    float x = (Roll() + Roll() - 1) * 93;
                    float z = (Roll() + Roll() - 1) * 31;
                    grains.Turn(MiraMesh.Finish.Mask, x, z, 5, (r, 0), (r * .24f, r * .88f));
                }
                var paint = display.Surface("Spill", new Color(1, .76f, .42f));
                sand = new GameObject("Песок с причала").transform;
                sand.SetParent(platform, false);
                spill = grains.Build(sand, "Песчинки", new[] { paint });
            }
            arrival = restored ? 1.4f : 0;
            Spill(restored ? 1 : 0, 0);
        }

        void Spill(float drop, float swept)
        {
            if (!sand) return;
            sand.localPosition = Vector3.Lerp(new Vector3(.16f, -.005f + .048f * (1 - drop * drop), -.305f - .043f * drop),
                new Vector3(0, .004f, -.195f), swept);
            sand.localScale = Vector3.one * (drop * (1 - swept));
        }

        // The free disc coasts; the snagged one recoils before a second, shorter try.
        void Greeting()
        {
            float t = arrival;
            if (t < .34f && t + Time.deltaTime >= .34f)
                WorkshopAudio.Play(WorkshopSound.HingeMotion, .19f, Rig.Node("BrushL").position);
            float drop = Mathf.Clamp01(t / .27f);
            Spill(drop, 0);
            float turn = Mathf.InverseLerp(.28f, .96f, t);
            float jerk = Mathf.Sin(Mathf.PI * Mathf.InverseLerp(.28f, .48f, t))
                       + .58f * Mathf.Sin(Mathf.PI * Mathf.InverseLerp(.61f, .76f, t));
            Rig.Spin(16 * jerk, -Mathf.SmoothStep(0, 360, turn));
            Rig.SetEyes(0, Mathf.SmoothStep(0, 1, drop), 0);
            Shift(.021f * Mathf.Sin(Mathf.PI * turn));
            arrival = t < 1.4f ? t + Time.deltaTime : -1;
        }

        internal void Farewell(float t)
        {
            // Move both discs onto the original spill before drawing it under the roller.
            float approach = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.07f,.53f,t));
            float back = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.62f,.92f,t));
            float move = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.04f, .82f, t));
            float sweep = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.31f, .63f, t));
            Spill(1, sweep);
            Rig.Spin(360 * move, -360 * move);
            Rig.Run(540 * move, 1080 * move);
            Shift(-.085f * (approach-back));
            Rig.SetEyes(0, 1 - sweep, sweep);
        }

        void Shift(float offset)
        {
            travel = offset;
            Rig.Roll(offset);
        }

        void LateUpdate()
        {
            if (Rig == null || !Rig.Root || !bench || !session) return;
            if (!controlled && !bench.RobotOnTable)
            {
                if (session.Window == null || session.Window.Phase != ServiceWindowPhase.Departing)
                {
                    if (arrival >= 0) Greeting();
                    else
                    {
                        float blink = Mathf.Clamp01(1 - Mathf.Abs(Mathf.Repeat(Time.time, 3.6f) - 2) * 11);
                        Rig.SetEyes(blink, session.ZhuzhaState == null ? .4f : 0, session.ZhuzhaState?.Finished == true ? 1 : 0);
                    }
                }
                Rig.Root.SetPositionAndRotation(transform.TransformPoint(contact + Vector3.forward * travel), transform.rotation);
            }
            if (session.Transport && session.Transport.IsCarrying) display.Hide();
            else if (flipped > 0) display.Ground(Center, bench.transform.rotation, flipped >= .85f);
            else display.Ground(Rig.Root.position, Rig.Root.rotation, false);
        }

        void OnEnable()
        {
            Trial?.Show(bench && bench.RobotOnTable);
            if (Rig != null && Rig.Root) Rig.Root.gameObject.SetActive(true);
            if (sand) sand.gameObject.SetActive(true);
        }

        void OnDisable()
        {
            Trial?.Show(false);
            if (Rig != null && Rig.Root) Rig.Root.gameObject.SetActive(false);
            if (sand) sand.gameObject.SetActive(false);
            display?.Hide();
        }

        void OnDestroy()
        {
            Trial?.Dispose();
            display?.Dispose();
            Rig?.Dispose();
            if (Rig != null && Rig.Root) ZhuzhaDisplay.Release(Rig.Root.gameObject);
            if (sand) ZhuzhaDisplay.Release(sand.gameObject);
            ZhuzhaDisplay.Release(spill);
        }
    }
}
