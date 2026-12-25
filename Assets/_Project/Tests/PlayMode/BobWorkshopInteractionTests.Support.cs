#if UNITY_EDITOR
using System.Collections;
using System.IO;
using BORis;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

public sealed partial class BobWorkshopInteractionTests
{
    IEnumerator BobFrame(string name)
    {
        var directory = System.Environment.GetEnvironmentVariable("BORIS_BOB_CAPTURE");
        if (string.IsNullOrWhiteSpace(directory)) yield break;
        Assert.That(Path.IsPathRooted(directory), Is.True, "Use an absolute external capture path");
        Directory.CreateDirectory(directory);
        var hint = System.Array.Find(Object.FindObjectsByType<UnityEngine.UI.Text>(FindObjectsInactive.Include),
            t => t.name == "Hint");
        Assert.That(hint, Is.Not.Null);
        // Let the presentation layer consume the new state before rendering.
        yield return null;
        MainMenuFlowTests.SaveFrame(player.View,hint,name,true,directory: directory);
        yield return null;
    }

    Vector2 BenchPoint(Vector3 world, string label)
    {
        var pixel = player.View.WorldToScreenPoint(world);
        Assert.That(pixel.z > 0 && player.View.pixelRect.Contains(pixel), Is.True,
            $"{label} at {world} projects outside the bench view to {pixel}");
        return pixel;
    }

    IEnumerator ClickWorld(Vector3 point, string label = null)
    {
        yield return PlayInput.Click(BenchPoint(point,label));
        yield return new WaitUntil(() => (!repair || !repair.Busy) && !player.IsReturning,
            System.TimeSpan.FromSeconds(8), () => Assert.Fail("Bench did not settle after click on " + (label ?? point.ToString())));
    }

    IEnumerator MoveDish(BobServiceRig rig, string name, Pose target)
    {
        var item = rig.Node(name);
        Vector3 grip = name switch
        {
            "Tray" => new Vector3(-.08f,.012f,-.045f),
            "Cup" => Vector3.up*.056f,
            _ => Vector3.up*.095f
        };
        yield return ClickWorld(item.TransformPoint(grip),name);
        yield return ClickWorld(target.position,name+" seat");
        Assert.That(Vector3.Distance(item.position,target.position),Is.LessThan(.005f),name+" not seated");
        Assert.That(Vector3.Dot(item.up,Vector3.up),Is.GreaterThan(.999f),name+" tilted");
    }

    IEnumerator SetUpTray(BobServiceRig rig)
    {
        var table = session.BobState.table;
        Assert.That(table.raised, Is.False);
        Assert.That(Vector3.Distance(rig.Root.position,bench.transform.TransformPoint(BobServiceRig.BenchLocal)),
            Is.LessThan(.001f), "The robot must still be lying on the workbench");
        yield return ClickWorld(rig.Lever.position,"cradle handle");
        Assert.That(table.raised, Is.True);
        Assert.That(Quaternion.Angle(bench.transform.rotation,rig.Root.rotation),Is.InRange(5f,24f));
        Assert.That(bench.transform.InverseTransformPoint(rig.Root.position).y, Is.GreaterThan(1.1f));
        Assert.That(Vector3.Distance(rig.Node("Tray").position,rig.TrayHome.position),Is.LessThan(.001f));
        yield return MoveDish(rig,"Tray",rig.TraySeat);
        Assert.That(table.tray, Is.True);
    }

    IEnumerator PutAwayTray(BobServiceRig rig)
    {
        var table = session.BobState.table;
        if (table.meal) yield return MoveDish(rig,"Meal",rig.MealHome);
        if (table.cup) yield return MoveDish(rig,"Cup",rig.CupHome);
        yield return MoveDish(rig,"Tray",rig.TrayHome);
        Assert.That(table.tray || table.meal || table.cup, Is.False);
        yield return ClickWorld(rig.Lever.position,"cradle handle");
        Assert.That(table.raised, Is.False);
        Assert.That(Quaternion.Angle(bench.transform.rotation,rig.Root.rotation),Is.EqualTo(60f).Within(.1f));
    }

    IEnumerator TestPhysicalTray(BobServiceRig rig, bool slips, string capture)
    {
        var tray = rig.Node("Tray");
        float rest = tray.position.y, peak = 0;
        yield return PlayInput.Click(BenchPoint(bench.TestButton.bounds.center,"physical test button"));
        Assert.That(repair.Busy, Is.True, "The triangle must start a test");
        float deadline = Time.realtimeSinceStartup+12;
        bool captured = false;
        while (repair.Busy)
        {
            Assert.That(Time.realtimeSinceStartup, Is.LessThan(deadline));
            Assert.That(Vector3.Dot(tray.up,Vector3.up), Is.GreaterThan(.999f));
            peak = Mathf.Max(peak,tray.position.y-rest);
            if (!captured && (slips ? session.BobState.SawFault : peak > .20f))
            {
                captured = true;
                yield return BobFrame(capture);
            }
            yield return null;
        }
        Assert.That(peak,slips ? Is.InRange(.07f,.16f) : Is.InRange(.17f,.26f));
        Assert.That(tray.position.y,Is.EqualTo(rest).Within(.005f));
    }

    [UnityTest]
    public IEnumerator LeverAndPhysicalLoadsReproduceASlipOnTheBench()
    {
        yield return EnterWithFasteners();
        PlayerPrefs.SetInt(HoldMode,1);
        var state = session.BobState;
        var rig = session.ActiveRobot.GetComponent<BobCustomer>().Rig;
        var head = rig.Node("Head").GetComponent<Renderer>();
        BenchPoint(head.bounds.center+Vector3.up*head.bounds.extents.y,"top of head");
        yield return BobFrame("support-01-repair");
        yield return SetUpTray(rig);
        yield return BobFrame("support-02-empty");
        yield return TestPhysicalTray(rig,false,"support-03-lift");
        Assert.That(state.SawFault || state.Finished,Is.False);
        yield return MoveDish(rig,"Cup",rig.CupSeat);
        Assert.That(state.table.cup, Is.True);
        yield return TestPhysicalTray(rig,false,"support-04-cup");
        Assert.That(state.SawFault || state.Finished,Is.False);
        yield return MoveDish(rig,"Meal",rig.MealSeat);
        Assert.That(state.table.meal && state.table.cup, Is.True);
        yield return ClickWorld(rig.Lever.position,"loaded support");
        Assert.That(state.table.raised, Is.True,"Do not lower a loaded tray");
        yield return BobFrame("support-05-meal");
        yield return TestPhysicalTray(rig,true,"support-06-slip");
        Assert.That(state.SawFault, Is.True);
        Assert.That(state.Finished || session.IsRepairComplete, Is.False);
        Assert.That(BobBenchState.TryRestore(state.Save(),false,out var saved),Is.True);
        Assert.That(saved.table.raised && saved.table.tray && saved.table.cup && saved.table.meal,Is.True);
        yield return PutAwayTray(rig);
        yield return BobFrame("support-07-return");
    }
}
#endif
