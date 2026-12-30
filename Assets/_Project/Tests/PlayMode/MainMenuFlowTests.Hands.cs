using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public sealed partial class MainMenuFlowTests
{
    [UnityTest]
    public IEnumerator BothHandsCarryBorisCoverAndBraceWhileUnplugging()
    {
        yield return OpenCoverTrial(15);
        var hands = coverPlayer.transform.Find("Master · workbench");
        var left = hands.Find("Glove.L").GetComponent<SkinnedMeshRenderer>();
        var right = hands.Find("Glove.R").GetComponent<SkinnedMeshRenderer>();
        float Weight(SkinnedMeshRenderer hand, string shape)
        {
            int index = hand.sharedMesh.GetBlendShapeIndex(shape);
            Assert.That(index, Is.GreaterThanOrEqualTo(0), $"{hand.name} missing {shape}");
            return hand.GetBlendShapeWeight(index);
        }
        void CheckEdge(SkinnedMeshRenderer hand, float x)
        {
            Vector3 wrist = lid.transform.InverseTransformPoint(hand.transform.position);
            Assert.That(wrist.x, Is.EqualTo(x).Within(.006f), hand.name);
            Assert.That(wrist.y, Is.EqualTo(-.204f).Within(.006f), hand.name);
            Assert.That(Weight(hand, "Panel"), Is.GreaterThan(98f), hand.name);
            CheckPanelContact(hand,lid.transform);
        }
        void CheckReleased()
        {
            Assert.That(Weight(left, "Edge"), Is.LessThan(1f));
            Assert.That(Weight(right, "Edge"), Is.LessThan(1f));
            Assert.That(Weight(left, "Panel"), Is.LessThan(1f));
            Assert.That(Weight(right, "Panel"), Is.LessThan(1f));
            Assert.That(Weight(left, "Brace"), Is.LessThan(1f));
        }

        float step = Time.captureDeltaTime;
        try
        {
            Time.captureDeltaTime = 1f / 30;
            yield return new WaitForSeconds(.35f);
            var grip = SurfaceGrip(eye, lid);
            var anchor = lid.InstallationAnchor;
            yield return PlayInput.Gesture(true, ScreenAt(lid.transform.position));
            yield return new WaitForSeconds(.48f);
            Assert.AreSame(lid, coverInput.HeldPart);
            CheckEdge(left, -.426f);
            CheckEdge(right, .426f);

            yield return DragTo(ScreenAt(anchor.TransformPoint(grip + new Vector3(0, -.165f, -.082f))), 30);
            yield return new WaitForSeconds(.24f);
            Assert.False(lid.IsInstalled);
            Assert.AreSame(lid, coverInput.HeldPart);
            CheckEdge(left, -.426f);
            CheckEdge(right, .426f);

            var carry = hands.gameObject.AddComponent<PanelContactProbe>();
            carry.Observe(lid,left,right);
            yield return PlayInput.Gesture(false);
            Assert.IsNull(coverInput.HeldPart);
            Assert.True(lid.IsStowing);
            Assert.That(Weight(left, "Panel"), Is.GreaterThan(50f));
            Assert.That(Weight(right, "Panel"), Is.GreaterThan(50f));
            yield return new WaitForSeconds(.85f);
            Assert.True(lid.IsSupported && !lid.IsStowing && !lid.IsInstalled);
            Assert.That(carry.Samples,Is.GreaterThan(8));
            Assert.That(carry.WorstGap,Is.LessThan(.0015f),"Both hands must stay on the rolling lip");
            Assert.That(carry.BodyGap,Is.GreaterThan(.015f),"Lid or fingers crossed the open drive");
            Object.Destroy(carry);
            Assert.Less(Vector3.Distance(lid.transform.position, lid.TrayAnchor.position), .15f);
            CheckReleased();

            var connector = boris.Connector;
            Assert.True(connector.IsConnected);
            yield return DragTo(ScreenAt(connector.transform.Find("Plug").position), 12);
            Assert.AreSame(connector, coverInput.PointedConnector);
            int press = Time.frameCount;
            yield return PlayInput.Click();
            // Sample the sustained grip, including the frames consumed by the click.
            while (Time.frameCount - press < 10) yield return null;
            Assert.False(connector.IsConnected, coverInput.Feedback);
            Assert.That(Weight(left, "Brace"), Is.GreaterThan(50f));
            Assert.That(Weight(right, "Edge"), Is.GreaterThan(50f));
            CheckDriveContact(left,boris.InstalledDrive.transform);
            yield return new WaitForSeconds(.6f);
            Assert.False(connector.IsConnected);
            CheckReleased();
        }
        finally { Time.captureDeltaTime = step; }
    }

    static void CheckPanelContact(SkinnedMeshRenderer hand, Transform lid)
    {
        var posed = new Mesh();
        try
        {
            hand.BakeMesh(posed);
            var local = lid.worldToLocalMatrix * hand.localToWorldMatrix;
            float thumb = 1, index = 1, little = 1;
            float clearance = 1, top = -1;
            foreach (var v in posed.vertices)
            {
                var p = local.MultiplyPoint3x4(v);
                float edge = Mathf.Abs(p.x)-.4f;
                float front = -.040f-p.z;
                clearance = Mathf.Min(clearance,Mathf.Max(edge,front));
                if (edge < -.018f) thumb = Mathf.Min(thumb,front);
                if (front > -.005f || front < -.08f) continue;
                top = Mathf.Max(top,p.y);
                if (p.y > -.075f) index = Mathf.Min(index,edge);
                if (p.y < -.085f) little = Mathf.Min(little,edge);
            }
            Assert.Greater(clearance,-.0005f,"Leather cuts through the panel");
            Assert.Less(top,-.020f,"Fingers in the guide channel");
            Assert.Less(thumb,.0015f,"Thumb off the face");
            Assert.Less(index,.0015f,"Upper fingers off the side wall");
            Assert.Less(little,.0015f,"Lower fingers off the side wall");
        }
        finally { Object.Destroy(posed); }
    }

    static void CheckDriveContact(SkinnedMeshRenderer hand, Transform drive)
    {
        var core = drive.Find("DriveCore");
        var screw = drive.Find("DriveScrew1");
        var shaft = drive.Find("DriveShaft");
        float front = core.localPosition.z - .5f*core.localScale.z;
        float gap = float.PositiveInfinity, screwDistance = float.PositiveInfinity;
        float shaftDistance = float.PositiveInfinity;
        var glove = new Mesh();
        try
        {
            hand.BakeMesh(glove);
            var toDrive = drive.worldToLocalMatrix*hand.localToWorldMatrix;
            foreach (var vertex in glove.vertices)
            {
                Vector3 p = toDrive.MultiplyPoint3x4(vertex);
                var delta = p-core.localPosition;
                if (Mathf.Abs(delta.x) < .5f*core.localScale.x && Mathf.Abs(delta.y) < .5f*core.localScale.y)
                    gap = Mathf.Min(gap,front-p.z);
                screwDistance = Mathf.Min(screwDistance,((Vector2)(p-screw.localPosition)).magnitude);
                shaftDistance = Mathf.Min(shaftDistance,((Vector2)(p-shaft.localPosition)).magnitude);
            }
        }
        finally { Object.Destroy(glove); }
        Assert.That(gap,Is.InRange(-.001f,.004f),"Glove must rest on the front of the raised motor core");
        Assert.Greater(screwDistance,.036f,"Glove overlaps the top screw");
        Assert.Greater(shaftDistance,.5f*shaft.localScale.x,"Thumb overlaps the spindle");
    }
}

// Sample after both the stow coroutine and the workbench IK, in the same frame.
[DefaultExecutionOrder(1900)]
public sealed class PanelContactProbe : MonoBehaviour
{
    public int Samples { get; private set; }
    public float WorstGap { get; private set; }
    public float BodyGap { get; private set; } = 1;
    BORis.RepairPart cover;
    SkinnedMeshRenderer[] gloves;
    Mesh leather;

    public void Observe(BORis.RepairPart lid, params SkinnedMeshRenderer[] hands)
    {
        leather = new Mesh();
        cover = lid;
        gloves = hands;
    }

    void LateUpdate()
    {
        if (!cover || !cover.IsStowing) return;
        Samples++;
        var lid = cover.transform;
        var socket = cover.InstallationAnchor;
        float Clearance(Vector3 world)
        {
            var p = Quaternion.Inverse(socket.rotation)*(world-socket.position);
            return Mathf.Max(Mathf.Max(Mathf.Abs(p.x)-.45f,Mathf.Abs(p.y)-.36f),-p.z);
        }
        foreach (var hand in gloves)
        {
            hand.BakeMesh(leather);
            float gap = 1;
            foreach (var v in leather.vertices)
            {
                var world = hand.transform.TransformPoint(v);
                var p = lid.InverseTransformPoint(world);
                float edge = Mathf.Max(Mathf.Abs(p.x)-.4f,Mathf.Abs(p.y)-.31f);
                gap = Mathf.Min(gap,Mathf.Max(edge,Mathf.Abs(p.z)-.04f));
                BodyGap = Mathf.Min(BodyGap,Clearance(world));
            }
            WorstGap = Mathf.Max(WorstGap,Mathf.Abs(gap));
        }
        for (int x=-10;x<=10;x++)
            for (int y=-1;y<=1;y++)
                for (int z=-1;z<=1;z+=2)
                    BodyGap = Mathf.Min(BodyGap,Clearance(lid.TransformPoint(.04f*x,.31f*y,.04f*z)));
    }

    void OnDestroy() => Object.Destroy(leather);
}
