using System.Collections;
using System.Linq;
using BORis;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.UI;

public sealed partial class MiraServiceTests
{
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
            Assert.That(skin.sharedMesh.blendShapeCount, Is.EqualTo(side=="Glove.L" ? 4 : 3));
            if (side=="Glove.L") Assert.That(skin.sharedMesh.GetBlendShapeName(3), Is.EqualTo("Brace"));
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
            Vector3 brushDock = controls.Brush.transform.TransformPoint(0,.143f,.061f);
            Vector3 driverDock = controls.Screwdriver.transform.TransformPoint(0,.222f,0);
            controls.ToggleBrush();
            var glove = benchHands.Find("Glove.R");
            var other = benchHands.Find("Glove.L");
            var chest = benchHands.Find("Workbench · chest");
            var elbow = glove.Find("Rolled sleeve/Elbow");
            var upright = new Pose(chest.position,chest.rotation);
            var steady = new Pose(view.transform.position,view.transform.rotation);
            var free = other.position;
            float turn = 0, shift = 0, brace = 0;
            float Gap(Transform hand, Vector3 dock) =>
                Vector3.Distance(hand.TransformPoint(0,-.034f,.086f),dock);
            float touch = float.PositiveInfinity;
            for (int i=0;i<28;++i)
            {
                // Keep the pointer on the very same spot on the panel while
                // the inspection view settles, also without a frame recorder.
                PlayInput.Move(mouse,At(-.185f));
                yield return null;
                touch = Mathf.Min(touch,Gap(glove,brushDock));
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
                var palm = glove.TransformPoint(0, -.034f, .08604f);
                Assert.That(Vector3.Distance(handle,palm),Is.LessThan(.003f), $"Brush pass {i}");
            }
            var planted = new Pose(glove.position,glove.rotation);
            yield return PlayInput.Gesture(false);
            Assert.That(Vector3.Distance(glove.position,planted.position),Is.LessThan(.045f),"Bristle lift");
            Assert.That(Quaternion.Angle(glove.rotation,planted.rotation),Is.LessThan(18),"Wrist rolled on release");
            yield return new WaitForSeconds(.25f);
            controls.ToggleBrush();
            touch = float.PositiveInfinity;
            for (int i=0;i<27;++i)
            {
                yield return null;
                touch = Mathf.Min(touch,Gap(glove,brushDock));
                Frame(i==5 ? "return" : i==12 ? "seat" : i==18 ? "release" : null);
            }
            Assert.That(touch,Is.LessThan(.005f),"Brush released before reaching its clip");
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
                    Assert.That(Gap(glove,handle), Is.LessThan(.006f), $"Driver changed hands at frame {i}");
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
            yield return new WaitUntil(() => screw.IsRemoved, System.TimeSpan.FromSeconds(2),
                () => Assert.Fail("Held screw did not come free"));
            Assert.That(controls.Screwdriver.IsTurning,Is.False);
            yield return PlayInput.Gesture(false);
            touch = float.PositiveInfinity;
            for (int i=0; i<28; ++i)
            {
                yield return null;
                touch = Mathf.Min(touch,Gap(glove,driverDock));
                Frame(i==12 ? "driver-seat" : null);
            }
            Assert.That(touch,Is.LessThan(.006f),"Driver released before reaching its cup");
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
