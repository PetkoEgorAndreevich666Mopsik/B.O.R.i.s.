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
    public IEnumerator MasterWalksThenChangesHandsAndKeepsBrushContact()
    {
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
        var leftBoot = walk.Find("Left boot");
        var step = Time.captureDeltaTime;
        try
        {
            Time.captureDeltaTime = 1/30f;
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
            for (int i=0; i<3; i++) bench.UpdateView(Vector2.zero,1);
            yield return new WaitForSeconds(.6f);
            controls.ToggleBrush();
            PlayInput.Move(mouse,At(-.185f));
            yield return null;
            yield return null;
            Frame("hover");
            yield return PlayInput.Gesture(true,At(-.185f));
            var glove = benchHands.Find("Glove.R");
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
                Assert.That(controls.Brush.IsActive);
                var palm = glove.TransformPoint(0, -.034f, .08604f);
                Assert.That(Vector3.Distance(handle,palm),Is.LessThan(.003f), $"Brush pass {i}");
            }
            yield return PlayInput.Gesture(false);
            controls.ToggleBrush();
            yield return null;
            var screw = mira.Cover.Screws[0];
            var screwAt = (Vector2)view.WorldToScreenPoint(screw.transform.position);
            yield return PlayInput.Gesture(true,screwAt);
            for (int i=0;i<16;i++)
            {
                yield return null;
                Frame(i==4 ? "driver" : null);
            }
            Assert.That(controls.Screwdriver.IsTurning, Is.True);
            yield return PlayInput.Gesture(false);
            for (int i=0; i<10; ++i) { yield return null; Frame(); }
            PlayInput.Set(Keyboard.current.escapeKey,true);
            yield return null;
            PlayInput.Set(Keyboard.current.escapeKey,false);
            yield return new WaitForSeconds(.65f);
            Assert.That(controls.IsAtWorkbench,Is.False);
            Assert.That(walk.gameObject.activeInHierarchy);
            Assert.That(benchHands.gameObject.activeSelf,Is.False);
        }
        finally { Time.captureDeltaTime = step; }
    }
}
