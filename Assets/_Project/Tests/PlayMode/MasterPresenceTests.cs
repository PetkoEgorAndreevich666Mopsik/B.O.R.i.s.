using System.Collections;
using System.Linq;
using BORis;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.UI;

// Sample the actual sleeve bones every frame of a return at 30 Hz. A flip
// below the frame can be invisible to both the grip and the seat checks.
internal sealed class ArmReturnProbe
{
    readonly Transform eye, forearm, elbow;
    Vector3 lastUpper;
    float lastFlex;
    public float DeepestBend { get; private set; }

    public ArmReturnProbe(Camera camera, Transform glove)
    {
        eye = camera.transform;
        forearm = glove.Find("Rolled sleeve");
        elbow = forearm.Find("Elbow");
        // A fixed joint alone cannot catch an extra half metre of cloth
        // continuing behind it. Check the authored cap as well as the bones.
        var cloth = forearm.GetComponent<SkinnedMeshRenderer>().sharedMesh;
        Assert.That(-cloth.bounds.min.z,Is.InRange(.63f,.72f),"Sleeve continues beyond the shoulder");
        lastUpper = eye.InverseTransformDirection(elbow.forward);
        lastFlex = Vector3.Angle(forearm.forward,elbow.forward);
    }

    public void Sample(float maxFlexStep = 20f)
    {
        var upper = eye.InverseTransformDirection(elbow.forward);
        var flex = Vector3.Angle(forearm.forward,elbow.forward);
        var hinge = elbow.TransformPoint(0,0,-.285f);
        var shoulder = elbow.TransformPoint(0,0,-.630f);
        Assert.That(Vector3.Distance(forearm.position,hinge),Is.EqualTo(.285f).Within(.001f));
        Assert.That(Vector3.Distance(hinge,shoulder),Is.EqualTo(.345f).Within(.001f));
        Assert.That(Vector3.Angle(forearm.parent.forward,forearm.forward),Is.LessThan(23.1f));
        Assert.That(Mathf.Abs(Vector3.Dot(forearm.parent.right,forearm.forward)),
            Is.LessThan(.28f),"Excessive sideways wrist bend");
        Assert.That(Vector3.Angle(lastUpper,upper),Is.LessThan(20f),"Shoulder flipped on return");
        Assert.That(Mathf.Abs(flex-lastFlex),Is.LessThan(maxFlexStep),"Elbow snapped on return");
        lastUpper = upper;
        lastFlex = flex;
        DeepestBend = Mathf.Max(DeepestBend,flex);
    }
}

// Sample after MasterPresence. A coroutine resumed between Update and
// LateUpdate would measure the capsule moving under last frame's pose.
[DefaultExecutionOrder(1900)]
public sealed class MasterStrideProbe : MonoBehaviour
{
    public Transform left, right;
    Vector3 previousLeft, previousRight;
    public float Slide { get; private set; }
    public float FloorError { get; private set; }
    public int Transfers { get; private set; }
    bool plantedLeft, plantedRight;

    float Clearance(Transform boot, ref Vector3 previous, bool planted)
    {
        var at = boot.position;
        if (!Physics.Raycast(at,Vector3.down,out var hit,.45f,~(1 << gameObject.layer),
            QueryTriggerInteraction.Ignore)) return float.PositiveInfinity;
        float gap = hit.distance - .102f;
        if (planted && gap <= .001f)
            Slide = Mathf.Max(Slide,Vector3.ProjectOnPlane(at - previous,Vector3.up).magnitude);
        previous = at;
        return gap;
    }

    void LateUpdate()
    {
        if (!left || !left.gameObject.activeInHierarchy)
        {
            plantedLeft = plantedRight = false;
            return;
        }
        float l = Clearance(left,ref previousLeft,plantedLeft);
        float r = Clearance(right,ref previousRight,plantedRight);
        FloorError = float.IsInfinity(l) || float.IsInfinity(r) ? float.PositiveInfinity
            : Mathf.Max(FloorError,Mathf.Abs(Mathf.Min(l,r)));
        if (plantedLeft != plantedRight && l <= .001f && r <= .001f) ++Transfers;
        plantedLeft = l <= .001f;
        plantedRight = r <= .001f;
    }
}

public sealed partial class MiraServiceTests
{
    static readonly int[] WalkingRates = { 30, 60, 120 };

    [UnityTest]
    public IEnumerator MasterRestsChangesSupportAndEntersTheBenchInStride([ValueSource(nameof(WalkingRates))] int fps)
    {
        using var preferences = new SettingsSnapshot();
        var player = Object.FindAnyObjectByType<PlayerController>();
        var controls = player.GetComponent<InteractionController>();
        var walk = player.transform.Find("Master · walking");
        var work = player.transform.Find("Master · workbench");
        var left = walk.Find("Glove.L");
        var right = walk.Find("Glove.R");
        var capsule = player.GetComponent<CharacterController>();
        var camera = player.View;
        var eye = camera.transform.localPosition;
        var keys = Keyboard.current;
        var step = Time.captureDeltaTime;
        try
        {
            Time.captureDeltaTime = 1f/fps;
            capsule.enabled = false;
            player.transform.SetPositionAndRotation(bench.transform.TransformPoint(0,capsule.skinWidth,-3.65f),
                bench.transform.rotation);
            capsule.enabled = true;
            MainMenuFlowTests.LookAt(player,camera.transform.position + player.transform.forward*.18f - Vector3.up);
            yield return new WaitForSeconds(.55f);
            var probe = player.gameObject.AddComponent<MasterStrideProbe>();
            probe.left = walk.Find("Left boot");
            probe.right = walk.Find("Right boot");
            var first = probe.left.position;
            var second = probe.right.position;
            Assert.That(left.localPosition.z - right.localPosition.z,Is.GreaterThan(.04f));
            foreach (var hand in new[] { left, right })
                Assert.That(hand.GetComponent<SkinnedMeshRenderer>().GetBlendShapeWeight(0),Is.InRange(5f,43f));
            yield return new WaitForSeconds(4.1f);
            Assert.That(right.localPosition.z - left.localPosition.z,Is.GreaterThan(.04f));
            Assert.That(Vector3.Distance(first,probe.left.position),Is.LessThan(.001f));
            Assert.That(Vector3.Distance(second,probe.right.position),Is.LessThan(.001f));

            var l = new ArmReturnProbe(camera,left);
            var r = new ArmReturnProbe(camera,right);
            for (int i=0; i<60; ++i)
            {
                if (i is 0 or 33) PlayInput.Set(keys.dKey,true);
                if (i is 10 or 43) PlayInput.Set(keys.dKey,false);
                if (i is 12 or 32) PlayInput.Set(keys.aKey,i==12);
                // The same input times at all rates, with no skipped poses.
                for (int tick=0; tick<fps/30; ++tick)
                {
                    yield return null;
                    l.Sample();
                    r.Sample();
                    Assert.That(camera.transform.localPosition,Is.EqualTo(eye));
                }
            }
            Assert.That(probe.Transfers,Is.GreaterThan(7));
            Assert.That(probe.Slide,Is.LessThan(.003f),"A planted boot slid without lifting first");
            Assert.That(probe.FloorError,Is.LessThan(.002f),"No sole seated on the actual floor");
            PlayInput.Set(keys.wKey,true);
            for (int i=0; i<8*fps/30; ++i)
            {
                MainMenuFlowTests.LookAt(player,mira.InspectionPivot.position);
                yield return null;
            }
            Assert.That(Mathf.Max(probe.left.localPosition.y,probe.right.localPosition.y),Is.GreaterThan(.115f));
            yield return PlayInput.Click();
            PlayInput.Set(keys.wKey,false);
            Assert.That(controls.IsAtWorkbench && work.gameObject.activeSelf && !walk.gameObject.activeSelf);
            yield return new WaitForSeconds(.9f);
            controls.ExitWorkbench();
            yield return new WaitForSeconds(.8f);
            Assert.That(walk.gameObject.activeSelf && !work.gameObject.activeSelf);
            Assert.That(camera.transform.localPosition,Is.EqualTo(eye));
        }
        finally
        {
            Time.captureDeltaTime = step;
        }
    }

    [UnityTest]
    public IEnumerator MasterTrayReversesWithoutDroppingTheHandleAndClearsOnExit()
    {
        using var preferences = new SettingsSnapshot();
        GameplaySettings.BenchMotion = 0;
        var player = Object.FindAnyObjectByType<PlayerController>();
        var controls = player.GetComponent<InteractionController>();
        var step = Time.captureDeltaTime;
        try
        {
            Time.captureDeltaTime = 1/30f;
            yield return EnterBenchWithClick(player);
            var hand = player.transform.Find("Master · workbench/Glove.R");
            var brush = controls.Brush;
            var dock = new Pose(brush.transform.position,brush.transform.rotation);
            var meshes = brush.GetComponentsInChildren<MeshRenderer>();
            Assert.That(meshes,Is.Not.Empty);
            PlayInput.Move(Mouse.current,player.View.WorldToScreenPoint(mira.InspectionPivot.position));
            yield return null;
            // Abort the initial empty reach, change our mind during the
            // lift, then interrupt the return before the clip is reached.
            for (int i=0; i<65; ++i)
            {
                var before = hand.position;
                if (i is 0 or 4 or 8 or 24 or 27 or 46 or 50) controls.ToggleBrush();
                yield return null;
                Assert.That(Vector3.Distance(before,hand.position),Is.LessThan(.45f), $"Discontinuity {i}");
                if (i==2 || i==22 || i==48)
                    Assert.That(meshes.Any(m=>m.forceRenderingOff),Is.True,$"Double image {i}");
            }
            Assert.That(controls.BrushSelected,Is.True);
            MainMenuFlowTests.AssertBenchCamera(player.View,0);
            Assert.That(meshes.All(m=>!m.forceRenderingOff),Is.True);
            controls.ToggleBrush();
            yield return null;
            yield return null;
            PlayInput.Set(Keyboard.current.escapeKey,true);
            yield return null;
            PlayInput.Set(Keyboard.current.escapeKey,false);
            yield return new WaitForSeconds(.7f);
            Assert.That(controls.IsAtWorkbench,Is.False);
            Assert.That(Vector3.Distance(brush.transform.position,dock.position),Is.LessThan(.001f));
            Assert.That(Quaternion.Angle(brush.transform.rotation,dock.rotation),Is.LessThan(.1f));
            Assert.That(meshes.All(m=>!m.forceRenderingOff),Is.True);
            Assert.That(brush.GetComponentsInChildren<Collider>().All(c=>c.enabled),Is.True);
        }
        finally { Time.captureDeltaTime = step; }
    }

    [UnityTest]
    public IEnumerator MasterWalksThenChangesHandsAndKeepsBrushContact()
    {
        using var preferences = new SettingsSnapshot();
        GameplaySettings.BenchMotion = 100;
        var player = Object.FindAnyObjectByType<PlayerController>();
        var controls = player.GetComponent<InteractionController>();
        var walk = player.transform.Find("Master · walking");
        var benchHands = player.transform.Find("Master · workbench");
        var hint = Object.FindObjectsByType<Text>(FindObjectsInactive.Include).Single(t => t.name == "Hint");
        var view = player.View;
        var mouse = Mouse.current;
        var folder = System.Environment.GetEnvironmentVariable("BORIS_MASTER_FRAMES");
        int index = 0;
        void Frame(string label = null)
        {
            if (label != null) MainMenuFlowTests.SaveFrame(view, hint, "master-" + label);
            if (!string.IsNullOrEmpty(folder))
                MainMenuFlowTests.SaveFrame(view, hint, $"work-{index++:D4}", directory:folder);
        }

        Assert.That(walk.gameObject.activeInHierarchy);
        Assert.That(benchHands.gameObject.activeSelf,Is.False);
        Assert.That(walk.GetComponentsInChildren<Collider>(true),Is.Empty);
        Assert.That(benchHands.GetComponentsInChildren<Collider>(true),Is.Empty);
        foreach (var side in new[] {"Glove.L","Glove.R"})
        {
            var skin = walk.Find(side).GetComponent<SkinnedMeshRenderer>();
            var work = benchHands.Find(side).GetComponent<SkinnedMeshRenderer>();
            Assert.That(work.sharedMesh,Is.SameAs(skin.sharedMesh));
            Assert.That(work.rootBone,Is.Not.SameAs(skin.rootBone));
            var shapes = new[] { "Guide", "Drive", "Hook", "Sweep", "Regrip", "Iron", "Aim", "Spring", "Press", "BrushHold" };
            int startSlot = side == "Glove.L" ? 4 : 3;
            Assert.That(skin.sharedMesh.blendShapeCount, Is.EqualTo(16));
            for (int i=0; i<shapes.Length; i++)
                Assert.That(skin.sharedMesh.GetBlendShapeName(startSlot+i),Is.EqualTo(shapes[i]));
            Assert.That(skin.sharedMesh.GetBlendShapeName(side=="Glove.L" ? 3 : 13),Is.EqualTo("Brace"));
            Assert.That(skin.sharedMesh.GetBlendShapeName(14),Is.EqualTo("Edge"));
            Assert.That(skin.sharedMesh.GetBlendShapeName(15),Is.EqualTo("Panel"));
            Assert.That(skin.sharedMesh.uv2.Length,Is.EqualTo(skin.sharedMesh.vertexCount));
            Assert.That(skin.sharedMesh.colors32.Any(c=>c.a < 200),Is.True,"Stale contact bake");
            if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
                Assert.That(skin.sharedMaterials.All(m=>m.shader && m.shader.isSupported),Is.True);
        }
        var leftBoot = walk.Find("Left boot");
        var step = Time.captureDeltaTime;
        try
        {
            Time.captureDeltaTime = 1/30f;
#if UNITY_EDITOR
            var movie = System.Environment.GetEnvironmentVariable("BORIS_MASTER_MOVIE");
            // Match the headless Game view to the actual 1280x720 capture.
            if (!string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("BORIS_MASTER_STUDY")))
                view.aspect = 16f/9f;
            if (!string.IsNullOrEmpty(movie))
                player.gameObject.AddComponent<MasterPhotography>().Record(view, hint, movie);
#endif
            var capsule = player.GetComponent<CharacterController>();
            capsule.enabled = false;
            player.transform.position = bench.transform.TransformPoint(0,.035f,-2.75f);
            capsule.enabled = true;
            player.transform.rotation = bench.transform.rotation;
            var eye = view.transform.localPosition;
            MainMenuFlowTests.LookAt(player,view.transform.position + player.transform.forward*.18f - Vector3.up);
            yield return new WaitForSeconds(.25f);
            Assert.That(walk.gameObject.activeInHierarchy);
            Frame("down");
            var foot = leftBoot.position;
            float lift = 0;
            for (int i=0; i<43; i++)
            {
                if (i==6) PlayInput.Set(Keyboard.current.wKey,true);
                if (i==16) PlayInput.Set(Keyboard.current.wKey,false);
                if (i==23) PlayInput.Set(Keyboard.current.sKey,true);
                if (i==32) PlayInput.Set(Keyboard.current.sKey,false);
                yield return null;
                lift = Mathf.Max(lift,leftBoot.localPosition.y);
                Frame(i==12 ? "stride" : null);
            }
            Assert.That(Vector3.Distance(leftBoot.position,foot) > .05f || lift > .115f);
            Assert.That(view.transform.localPosition,Is.EqualTo(eye));
            // Aim from the last actual step. Keep the approach, the hand-off
            // between rigs, and the camera settle in the same uninterrupted shot.
            var start = view.transform.forward;
            for (int i=1; i<=27; ++i)
            {
                Vector3 towards = (mira.InspectionPivot.position-view.transform.position).normalized;
                var direction = Vector3.Slerp(start,towards,Mathf.SmoothStep(0,1,i/27f));
                MainMenuFlowTests.LookAt(player,view.transform.position+direction);
                yield return null;
                Frame();
            }
            yield return PlayInput.Click();
            for (int i=0; i<42; ++i)
            {
                yield return null;
                Assert.That(walk.gameObject.activeSelf && benchHands.gameObject.activeSelf, Is.False);
                Frame();
            }
            Assert.That(controls.IsAtWorkbench);
            Assert.That(walk.gameObject.activeSelf,Is.False);
            Assert.That(benchHands.gameObject.activeInHierarchy);
            PlayerPrefs.SetInt(HoldModeKey,0);
            Frame("rest");
            var panel = mira.DirtPatches[0].transform;
            Vector2 At(float x) => view.WorldToScreenPoint(panel.position + panel.right*x - panel.up*.067f);
            // Keep the full handle in frame even in a narrow Game view.
            // Zoom moves the robot towards the eye, not the lens.
            for (int i=0; i<15; ++i)
            {
                bench.UpdateView(new Vector2(-2.4f,-6f),i==6 || i==12 ? 1 : 0);
                yield return null;
            }
            // The bench settles in unscaled time. At 30 recorded frames/s
            // simulated time can outrun the camera on a fast headless run.
            yield return new WaitUntil(() => bench.IsFocused && !controls.IsViewMoving,
                System.TimeSpan.FromSeconds(3), () => Assert.Fail("Workbench camera did not settle"));
            PlayInput.Move(mouse,At(-.185f));
            yield return null;
            yield return null;
            Vector3 brushDock = controls.Brush.transform.TransformPoint(0,.104f,.061f);
            Vector3 brushAxis = controls.Brush.transform.up;
            Vector3 driverDock = controls.Screwdriver.transform.TransformPoint(0,.222f,0);
            controls.ToggleBrush();
            var glove = benchHands.Find("Glove.R");
            var other = benchHands.Find("Glove.L");
            var helper = other.GetComponent<SkinnedMeshRenderer>();
            float Support() => helper.GetBlendShapeWeight(helper.sharedMesh.GetBlendShapeIndex("Brace"));
            var chest = benchHands.Find("Workbench · chest");
            var elbow = glove.Find("Rolled sleeve/Elbow");
            var upright = new Pose(chest.position,chest.rotation);
            var steady = new Pose(view.transform.position,view.transform.rotation);
            var free = other.position;
            float turn = 0, shift = 0, brace = 0;
            float Gap(Transform hand, Vector3 dock) =>
                Vector3.Distance(hand.TransformPoint(0,-.034f,.086f),dock);
            float BrushGap() => Gap(glove,brushDock);
            var leather = glove.GetComponent<SkinnedMeshRenderer>();
            float Weight(string shape) => leather.GetBlendShapeWeight(leather.sharedMesh.GetBlendShapeIndex(shape));
            bool caughtHandle = false;
            var pickup = new ArmReturnProbe(view,glove);
            float touch = float.PositiveInfinity;
            for (int i=0;i<28;++i)
            {
                // Keep the pointer on the very same spot on the panel while
                // the inspection view settles, also without a frame recorder.
                PlayInput.Move(mouse,At(-.185f));
                yield return null;
                pickup.Sample();
                touch = Mathf.Min(touch,BrushGap());
                if (BrushGap()<.005f && Weight("BrushHold")>95f)
                {
                    caughtHandle = true;
                    Assert.That(Vector3.Angle(glove.forward,brushAxis),Is.InRange(114f,116f));
                }
                if (!caughtHandle) Assert.That(Weight("Sweep"),Is.Zero,"Pressed before taking the handle");
                if (i < 12)
                {
                    turn = Mathf.Max(turn,Quaternion.Angle(upright.rotation,chest.rotation));
                    shift = Mathf.Max(shift,Vector3.Dot(chest.position-upright.position,view.transform.right));
                    brace = Mathf.Max(brace,Vector3.Distance(free,other.position));
                }
                Assert.That(elbow.localScale,Is.EqualTo(Vector3.one));
                Assert.That(Vector3.Distance(steady.position,view.transform.position),Is.LessThan(.0001f));
                Assert.That(Quaternion.Angle(steady.rotation,view.transform.rotation),Is.LessThan(.05f));
                if (i==9) MainMenuFlowTests.AssertBenchCamera(view,1);
                Frame(i==4 ? "approach" : i==9 ? "grasp" : i==14 ? "lift" : null);
            }
            Assert.That(touch,Is.LessThan(.005f),"Right hand must reach the parked brush");
            Assert.That(caughtHandle,Is.True,"Lifted the brush before wrapping the handle");
            float hoverGrip = Weight("Sweep");
            Assert.That(hoverGrip,Is.InRange(70f,95f),"The grip should be relaxed above the mat");
            Assert.That(turn,Is.GreaterThan(5f),"Torso stayed upright");
            Assert.That(shift,Is.GreaterThan(.04f),"Shoulders did not move towards the rack");
            Assert.That(brace,Is.GreaterThan(.025f),"The idle hand did not take any weight");
            var hover = new Pose(glove.position,glove.rotation);
            // Press in place. Reprojecting the cursor through the temporary
            // screenshot target can move the pointer in a headless Game view.
            var aim = mouse.position.ReadValue();
            yield return PlayInput.Gesture(true);
            Assert.That(Vector3.Distance(glove.position,hover.position),Is.LessThan(.045f),
                $"Bristle touchdown, pointer {aim} -> {mouse.position.ReadValue()}, wrist {hover.position} -> {glove.position}");
            Assert.That(Quaternion.Angle(glove.rotation,hover.rotation),Is.LessThan(18),"Wrist rolled at touchdown");
            float firmest = 0;
            float minBend = 180, maxBend = 0;
            var sweep = new ArmReturnProbe(view,glove);
            Vector3? supportPoint = null;
            for (int i=0; i<66; i++)
            {
                float x = -.185f + Mathf.Min(i,90-i)*.008f;
                PlayInput.Move(mouse,At(x));
                yield return null;
                // Check the same rendered frame. The next Update can already
                // move the bristles again before this coroutine resumes.
                var handle = controls.Brush.transform.TransformPoint(0,.104f,.061f);
                yield return null;
                Frame(i==27 ? "brush" : i==49 ? "reverse" : null);
#if UNITY_EDITOR
                if (i==27) MasterPhotography.ToolDetail(view,hint,"brush",false);
#endif
                Assert.That(controls.Brush.IsActive);
                sweep.Sample();
                if (i >= 12)
                {
                    Assert.That(Support(),Is.GreaterThan(98f),"Lost the supporting palm during a stroke");
                    var local = mira.InspectionPivot.InverseTransformPoint(other.position);
                    supportPoint ??= local;
                    Assert.Less(Vector3.Distance(supportPoint.Value,local),.002f,"Brace slid on a reversal");
                }
                var bend = Vector3.Angle(elbow.parent.forward,elbow.forward);
                minBend = Mathf.Min(minBend,bend);
                maxBend = Mathf.Max(maxBend,bend);
                firmest = Mathf.Max(firmest,Weight("Sweep"));
                var palm = glove.TransformPoint(0, -.034f, .08604f);
                Assert.That(Vector3.Distance(handle,palm),Is.LessThan(.003f), $"Brush pass {i}");
            }
            Assert.That(firmest,Is.GreaterThan(hoverGrip+10),"No pressure on the wood during a pass");
            Assert.That(minBend,Is.GreaterThan(18f),"Elbow locked across the cover");
            Assert.That(maxBend-minBend,Is.GreaterThan(9f),"Elbow did not fold on the inward pass");
            var planted = new Pose(glove.position,glove.rotation);
            yield return PlayInput.Gesture(false);
            Assert.That(Vector3.Distance(glove.position,planted.position),Is.LessThan(.045f),"Bristle lift");
            Assert.That(Quaternion.Angle(glove.rotation,planted.rotation),Is.LessThan(18),"Wrist rolled on release");
            yield return new WaitForSeconds(.25f);
            controls.ToggleBrush();
            var brushReturn = new ArmReturnProbe(view,glove);
            bool seatedHandle = false;
            touch = float.PositiveInfinity;
            for (int i=0;i<27;++i)
            {
                yield return null;
                brushReturn.Sample();
                touch = Mathf.Min(touch,BrushGap());
                if (BrushGap()<.005f && Weight("BrushHold")>95f) seatedHandle = true;
                Frame(i==5 ? "return" : i==12 ? "seat" : i==18 ? "release" : null);
            }
            Assert.That(touch,Is.LessThan(.005f),"Brush released before reaching its clip");
            Assert.That(seatedHandle,Is.True,"Lost grip before seating the brush");
            Assert.That(Support(), Is.Zero,"The free hand stayed planted after putting down the brush");
            Assert.That(Weight("BrushHold")+Weight("Sweep")+Weight("Hook"),Is.Zero,"Grip persisted after release");
            var screw = mira.Cover.Screws[0];
            var screwAt = (Vector2)view.WorldToScreenPoint(screw.transform.position);
            // Deliberately work across the centre. The hand closest to the
            // parked handle must keep it even when the screw is on the left.
            Assert.That(view.WorldToViewportPoint(driverDock).x, Is.GreaterThan(.5f));
            Assert.That(view.WorldToViewportPoint(screw.transform.position).x, Is.LessThan(.5f));
            Assert.That(Gap(glove,driverDock), Is.LessThan(Gap(other,driverDock)),
                "The right palm must start closer to the driver's cup");
            var sound = controls.Screwdriver.GetComponent<AudioSource>();
            var seated = screw.Tightness;
            yield return PlayInput.Gesture(true,screwAt);
            touch = float.PositiveInfinity;
            bool heldAcrossCentre = false;
            float regrip = 0;
            for (int i=0;i<20;i++)
            {
                // Match the handle in Update to the wrist posed in LateUpdate.
                // During pickup the logical driver is already at the slot.
                bool turning = screw.Tightness < seated;
                var handle = controls.Screwdriver.transform.TransformPoint(0,.222f,0);
                yield return null;
                if (i <= 8)
                {
                    Assert.That(screw.Tightness,Is.EqualTo(seated),"Thread moved during pickup");
                    Assert.That(sound.isPlaying,Is.False,"Driver sound before contact");
                }
                touch = Mathf.Min(touch,Gap(glove,driverDock));
                Assert.That(Gap(other,driverDock),Is.GreaterThan(.006f),"The far hand reached across to the cup");
                if (turning)
                {
                    Assert.That(Support(),Is.GreaterThan(95f),"Driver turned before the panel was braced");
                    regrip = Mathf.Max(regrip,Weight("Regrip"));
                    Assert.That(Weight("Drive")+Weight("Regrip"),Is.EqualTo(100f).Within(.1f),
                        "Lost the driver during a turn");
                    Assert.That(Gap(glove,handle), Is.LessThan(.006f), $"Driver changed hands at frame {i}");
                    Assert.That(Vector3.Angle(glove.forward,controls.Screwdriver.transform.up),Is.InRange(112f,118f),
                        "The wrist should keep axial pressure while rolling the handle.");
                    heldAcrossCentre |= view.WorldToViewportPoint(handle).x < .5f;
                }
                Frame(i==6 ? "driver-grasp" : i==18 ? "driver" : null);
#if UNITY_EDITOR
                if (i == 18) MasterPhotography.Study(view, hint, controls.Screwdriver.transform, benchHands);
#endif
            }
            Assert.That(touch,Is.LessThan(.006f),"Right hand must reach the parked driver");
            Assert.That(heldAcrossCentre, Is.True, "The right hand never carried the driver to the left");
            Assert.That(controls.Screwdriver.IsTurning, Is.True);
            Assert.That(screw.Tightness,Is.LessThan(seated),"Blade did not engage");
            Assert.That(sound.isPlaying,Is.True);
            yield return new WaitUntil(() =>
                {
                    regrip = Mathf.Max(regrip,Weight("Regrip"));
                    return screw.IsRemoved;
                }, System.TimeSpan.FromSeconds(2),
                () => Assert.Fail("Held screw did not come free"));
            Assert.That(regrip,Is.GreaterThan(30),"Fingers did not unload between turns");
            Assert.That(controls.Screwdriver.IsTurning,Is.False);
            yield return PlayInput.Gesture(false);
            var driverReturn = new ArmReturnProbe(view,glove);
            touch = float.PositiveInfinity;
            for (int i=0; i<28; ++i)
            {
                yield return null;
                driverReturn.Sample();
                touch = Mathf.Min(touch,Gap(glove,driverDock));
                Frame(i==12 ? "driver-seat" : null);
            }
            Assert.That(touch,Is.LessThan(.006f),"Driver released before reaching its cup");
            Assert.That(Support(),Is.Zero,"Support persisted on the released screw");
            var pendant = GameObject.Find("Work light")?.GetComponent<Renderer>();
            PlayInput.Set(Keyboard.current.escapeKey,true);
            yield return null;
            if (pendant && player.IsReturning) Assert.That(pendant.forceRenderingOff,Is.True);
            PlayInput.Set(Keyboard.current.escapeKey,false);
            yield return new WaitForSeconds(.65f);
            if (pendant) Assert.That(pendant.forceRenderingOff,Is.False);
            Assert.That(controls.IsAtWorkbench,Is.False);
            Assert.That(walk.gameObject.activeInHierarchy);
            Assert.That(benchHands.gameObject.activeSelf,Is.False);
        }
        finally
        {
            Time.captureDeltaTime = step;
#if UNITY_EDITOR
            if (view && !string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("BORIS_MASTER_STUDY")))
                view.ResetAspect();
#endif
        }
    }
}
