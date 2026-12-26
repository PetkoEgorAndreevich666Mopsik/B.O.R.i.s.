#if UNITY_EDITOR
using System.Collections;
using BORis;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public sealed class WorkbenchCarryTests
{
    const string Toggle = "BORis.Input.ToggleHold";
    Transform bench, item;
    Camera eye;
    WorkbenchCarry hand;
    int oldToggle;

    [SetUp]
    public void SetUp()
    {
        oldToggle = PlayerPrefs.GetInt(Toggle, -1);
        PlayerPrefs.SetInt(Toggle, 0);
        bench = new GameObject("Carry test").transform;
        bench.SetPositionAndRotation(new Vector3(72, 1, 75), Quaternion.Euler(0, 24, 0));
        var mat = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
        mat.name = "ServiceMat";
        mat.SetParent(bench, false);
        mat.localScale = new Vector3(2, .04f, 1);
        item = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
        item.SetParent(bench, false);
        item.localScale = new Vector3(.18f, .06f, .12f);
        item.localPosition = new Vector3(-.5f, .05f, 0);
        bench.gameObject.AddComponent<Workbench>();
        eye = new GameObject("Eye").AddComponent<Camera>();
        eye.enabled = false;
        eye.transform.SetParent(bench, false);
        eye.transform.localPosition = Vector3.up * 2;
        eye.transform.localRotation = Quaternion.Euler(90, 0, 0);
        eye.pixelRect = new Rect(0, 0, 960, 540);
        hand = new WorkbenchCarry(bench, eye);
        Physics.SyncTransforms();
    }

    [TearDown]
    public void TearDown()
    {
        if (oldToggle == -1) PlayerPrefs.DeleteKey(Toggle);
        else PlayerPrefs.SetInt(Toggle, oldToggle);
        hand?.Cancel();
        if (bench) Object.DestroyImmediate(bench.gameObject);
    }

    Vector2 Pixel(float x) => eye.WorldToScreenPoint(bench.TransformPoint(x, .02f, 0));

    [TestCase(0)]
    [TestCase(1)]
    public void DragAndTwoClicksChooseNearestOfferedSocket(int toggle)
    {
        PlayerPrefs.SetInt(Toggle, toggle);
        var start = (Vector2)eye.WorldToScreenPoint(item.position);
        hand.Begin(item, start);
        hand.Tick(start, false, Vector2.zero, 0);
        Assert.That(hand.Released(true, false), Is.False);
        if (toggle == 1) Assert.That(hand.Released(false, true), Is.False);
        hand.Tick(Pixel(.5f), false, Vector2.zero, 0);
        hand.Target(1, new Pose(bench.TransformPoint(.45f, .02f, 0), bench.rotation));
        hand.Target(2, new Pose(bench.TransformPoint(.5f, .02f, 0), bench.rotation));
        Assert.That(hand.Selected, Is.EqualTo(2));
        Assert.That(hand.Released(toggle == 1, toggle == 0), Is.True);
        hand.Finish();
        Assert.That(hand.Active, Is.False);
        Assert.That(hand.Selected, Is.EqualTo(-1));
    }

    static readonly int[] HoldModes = { 0, 1 };

    [UnityTest]
    public IEnumerator GripFollowsTheSamePointThroughLiftAndReturn([ValueSource(nameof(HoldModes))] int mode)
    {
        PlayerPrefs.SetInt(Toggle, mode);
        var corner = new Vector3(.45f, .5f, 0);
        Vector2 Grip() => eye.WorldToScreenPoint(item.TransformPoint(corner));
        hand.Begin(item, Grip());
        if (mode == 1) hand.Released(false, true);
        foreach (var to in new[] { Pixel(.32f), Pixel(-.31f) })
        {
            for (float elapsed = 0; elapsed < .5f; elapsed += Time.deltaTime)
            {
                hand.Tick(to, false, Vector2.zero, 0);
                Assert.IsFalse(hand.Released(false, false));
                yield return null;
            }
            Assert.Less(Vector2.Distance(Grip(), to), 1f);
        }
    }

    [UnityTest]
    public IEnumerator SecondClickModeFollowsPointerBetweenSockets()
    {
        PlayerPrefs.SetInt(Toggle, 1);
        var start = (Vector2)eye.WorldToScreenPoint(item.position);
        hand.Begin(item, start);
        hand.Tick(start, false, Vector2.zero, 0);
        Assert.That(hand.Released(false, true), Is.False);
        var halfway = Pixel(.32f);
        for (float elapsed = 0; elapsed < .35f; elapsed += Time.deltaTime)
        {
            hand.Tick(halfway, false, Vector2.zero, 0);
            Assert.That(hand.Released(false, false), Is.False);
            yield return null;
        }
        Assert.That(hand.Selected, Is.EqualTo(-1));
        Assert.That(Vector2.Distance(eye.WorldToScreenPoint(item.position), halfway), Is.LessThan(12f));
    }

    [UnityTest]
    public IEnumerator ClickInspectsWithStationaryCameraAndCancelRestoresPart()
    {
        var initial = new Pose(item.position, item.rotation);
        var camera = new Pose(eye.transform.position, eye.transform.rotation);
        var start = (Vector2)eye.WorldToScreenPoint(item.position);
        hand.Begin(item, start);
        hand.Tick(start, false, Vector2.zero, 0);
        Assert.That(hand.Released(false, true), Is.False);
        yield return null;
        hand.Tick(start, true, new Vector2(120, 50), 1);
        hand.Released(false, false);
        Assert.That(Quaternion.Angle(item.rotation, initial.rotation), Is.GreaterThan(10f));
        Assert.That(eye.transform.position, Is.EqualTo(camera.position));
        Assert.That(Quaternion.Angle(eye.transform.rotation, camera.rotation), Is.LessThan(.1f));
        var inspection = new Pose(item.position, item.rotation);
        item.SetPositionAndRotation(initial.position, initial.rotation);
        hand.Apply();
        Assert.That(Vector3.Distance(item.position, inspection.position), Is.LessThan(.0001f));
        Assert.That(Quaternion.Angle(item.rotation, inspection.rotation), Is.LessThan(.1f));
        hand.Cancel();
        Assert.That(Vector3.Distance(item.position, initial.position), Is.LessThan(.0001f));
        Assert.That(Quaternion.Angle(item.rotation, initial.rotation), Is.LessThan(.1f));
    }

    [Test]
    public void RaisedSupportCanCaptureTrayFromAnAlmostHorizontalView()
    {
        eye.transform.localPosition = new Vector3(0, .92f, -1.8f);
        eye.transform.localRotation = Quaternion.Euler(4, 0, 0);
        Pose seat = new(bench.TransformPoint(-.36f, .8f, 0), bench.rotation);
        var start = (Vector2)eye.WorldToScreenPoint(item.position);
        hand.Begin(item, start);
        hand.Tick(eye.WorldToScreenPoint(seat.position), false, Vector2.zero, 0);
        hand.Target(1, seat);
        Assert.That(hand.Selected, Is.EqualTo(1));
        Assert.That(hand.Released(false, true), Is.True);
    }

    [Test]
    public void FullFootprintMustFitOnRotatedMatAndAvoidNeighbour()
    {
        hand.Begin(item, eye.WorldToScreenPoint(item.position));
        hand.Tick(Pixel(.42f), false, Vector2.zero, 0);
        Assert.That(hand.TryTable(bench.rotation, out Pose target), Is.True);
        Assert.That(bench.InverseTransformPoint(target.position).y, Is.EqualTo(.056f).Within(.001f));
        var obstacle = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
        obstacle.SetParent(bench, false);
        obstacle.localPosition = new Vector3(.52f, .06f, 0);
        obstacle.localScale = Vector3.one * .06f;
        Physics.SyncTransforms();
        Assert.That(hand.TryTable(bench.rotation, out _), Is.False);
        hand.Tick(Pixel(.97f), false, Vector2.zero, 0);
        Assert.That(hand.TryTable(bench.rotation, out _), Is.False);
    }
}
#endif
