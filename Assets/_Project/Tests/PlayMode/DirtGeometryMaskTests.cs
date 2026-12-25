using System.Collections;
using System.Linq;
using System.Reflection;
using BORis;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public sealed class DirtGeometryMaskTests
{
    const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;

    [UnityTest]
    public IEnumerator ShortFlickUsesAn88By12MillimetreEdgeAndReversesWithoutTurningTheHandleOver()
    {
        yield return SceneManager.LoadSceneAsync("Assets/_Project/Scenes/RepairPrototype.unity");
        var robot = Object.FindAnyObjectByType<RobotRepair>();
        var brush = Object.FindAnyObjectByType<BrushTool>();
        // One texel per millimetre, an opaque patch, and no nearby props.
        GameObject panel = CreatePatchObject("Sweep gauge", false);
        panel.transform.position = Vector3.up * 20;
        panel.transform.localScale = new Vector3(.256f, .256f, .01f);
        panel.transform.SetParent(robot.transform, true);
        var patch = panel.GetComponent<DirtPatch>();
        SetPrivate(patch, "maskSize", Vector2.one);
        SetPrivate(patch, "patternMode", DirtPatternMode.FixedTexture);
        SetPrivate(patch, "dirtPatterns", new[] { Texture2D.whiteTexture });
        panel.SetActive(true);
        var camera = new GameObject("Brush gauge view").AddComponent<Camera>();
        camera.transform.position = panel.transform.position - Vector3.forward * .6f;
        Physics.SyncTransforms();
        Vector2 At(int mm) => camera.WorldToScreenPoint(panel.transform.position
            + Vector3.right * (mm * .001f) - Vector3.forward * .005f);
        int rate = Time.captureFramerate;
        try
        {
            Time.captureFramerate = 60;
            yield return null;
            Assert.That(brush.Begin(robot, camera, At(-5)), Is.True);
            brush.Drag(At(-5));
            Assert.That(patch.Cleanliness, Is.Zero);
            brush.Drag(At(5));
            Assert.That(brush.Target, Is.SameAs(patch));
            bool Clear(int x, int y) => patch.Mask.GetPixel(128 + x, 128 + y).a == 0;
            // A 10 mm flick reaches 6 mm past each end and 44 mm to either side.
            Assert.That(Clear(10, 43) && Clear(-11, -44), Is.True);
            Assert.That(Clear(11, 0) || Clear(-12, 0) || Clear(0, 44) || Clear(0, -45), Is.False);
            brush.Drag(At(90));
            Quaternion outbound = brush.transform.rotation;
            for (int x = 86; x >= -90; x -= 4)
            {
                yield return null;
                brush.Drag(At(x));
                Assert.That(Quaternion.Angle(brush.transform.rotation, outbound), Is.LessThan(20));
            }
            for (int x = -90; x <= 90; x++)
                Assert.That(Clear(x, 0), Is.True, $"Gap at {x} mm");
            brush.End();

            // Turn across the two untouched ends of the gauge. The edge
            // sweeps the same arc even if the OS batches the pointer events.
            float Crosswise(int y, int samples)
            {
                Vector2 Point(float mm) => camera.WorldToScreenPoint(panel.transform.position
                    + Vector3.up * (mm * .001f) - Vector3.forward * .005f);
                float before = patch.Cleanliness;
                Assert.That(brush.Begin(robot, camera, Point(y)), Is.True);
                for (int i = 1; i <= samples; ++i)
                    brush.Drag(Point(y + 10f * i / samples));
                brush.End();
                return patch.Cleanliness - before;
            }
            float batched = Crosswise(-91, 1);
            float fine = Crosswise(81, 30);
            Assert.That(fine, Is.Positive);
            Assert.That(batched / fine, Is.InRange(.96f, 1.04f));

            // Set a horizontal grip, then move along the edge without lifting.
            // Only the leading tufts reach beyond the original 44 mm strip.
            Assert.That(brush.Begin(robot, camera, At(30)), Is.True);
            brush.Drag(At(70));
            var wideEdge = brush.transform.right;
            brush.Drag(camera.WorldToScreenPoint(panel.transform.position
                + new Vector3(.07f, .025f, -.005f)));
            Assert.That(Vector3.Angle(wideEdge, brush.transform.right), Is.LessThan(16f));
            Assert.That(Clear(70, 60), Is.True, "The leading tufts must pick up dust in a groove.");
            Assert.That(Clear(92, 60) || Clear(48, 60), Is.False, "A sideways nudge cannot wipe a broad fan.");
        }
        finally
        {
            Time.captureFramerate = rate;
            brush.End();
            Object.Destroy(camera.gameObject);
            Object.Destroy(panel);
        }
    }

    [UnityTest]
    public IEnumerator DirtIsProjectedOnRobotMeshAndWorldStrokesEraseIt()
    {
        yield return SceneManager.LoadSceneAsync("Assets/_Project/Scenes/RepairPrototype.unity");
        yield return null;

        RobotRepair robot = Object.FindAnyObjectByType<RobotRepair>();
        Assert.That(robot, Is.Not.Null);
        DirtPatch[] patches = robot.GetComponentsInChildren<DirtPatch>(true);
        Assert.That(patches, Has.Length.EqualTo(3));

        DirtPatch outer = patches.Single(patch => patch.name == "OuterDirt");
        DirtPatch inner = patches.Single(patch => patch.name == "InnerDirt");
        DirtPatch frame = patches.Single(patch => patch.name == "FrameDirt");
        Assert.That(frame.ContainsSurfacePoint(frame.transform.TransformPoint(new Vector3(0f, 0f, .025f))), Is.True);
        Vector3 backFrom = frame.transform.TransformPoint(new Vector3(-.25f, 0f, .699f));
        Vector3 backTo = frame.transform.TransformPoint(new Vector3(.25f, 0f, .699f));
        Assert.That(frame.ContainsSurfacePoint(backFrom), Is.False,
            "The same projected patch must not reach the distant back wall of the body.");
        float frameBefore = frame.Cleanliness;
        Assert.That(frame.CleanStroke(backFrom, backTo, .1f), Is.Zero);
        Assert.That(frame.Cleanliness, Is.EqualTo(frameBefore));
        Vector3 frameNormal = frame.transform.localToWorldMatrix.inverse.transpose
            .MultiplyVector(Vector3.back).normalized;
        Vector3 bendAxis = Vector3.Cross(frameNormal, Vector3.up);
        if (bendAxis.sqrMagnitude < .0001f) bendAxis = Vector3.Cross(frameNormal, Vector3.right);
        Vector3 curvedNormal = Quaternion.AngleAxis(70f, bendAxis.normalized) * frameNormal;
        Assert.That(frame.AcceptsContact(curvedNormal), Is.True,
            "Frame dirt must remain cleanable across the rounded normals of the replacement body.");
        foreach (DirtPatch patch in new[] { outer, inner })
        {
            MeshRenderer proxy = patch.GetComponent<MeshRenderer>();
            Assert.That(proxy == null || !proxy.enabled, Is.True,
                $"{patch.name} must be an invisible brush collider, not a rectangular dirt renderer.");

            MeshFilter overlay = robot.GetComponentsInChildren<MeshFilter>(true)
                .Single(filter => filter.gameObject.name == patch.name + " Dirt Surface");
            MeshFilter visibleCover = overlay.transform.parent.GetComponent<MeshFilter>();
            Assert.That(visibleCover, Is.Not.Null);
            Assert.That(overlay.sharedMesh, Is.SameAs(visibleCover.sharedMesh),
                $"{patch.name} must be projected on the real cover mesh.");

            Vector3 from = patch.transform.TransformPoint(new Vector3(-.35f, 0f, 0f));
            Vector3 to = patch.transform.TransformPoint(new Vector3(.35f, 0f, 0f));
            int cleaned = patch.CleanStroke(from, to, .05f);
            Assert.That(cleaned, Is.GreaterThan(0), $"World-space brush stroke did not erase {patch.name}.");
            Assert.That(patch.Cleanliness, Is.GreaterThan(0f));
        }

        BrushTool brush = Object.FindAnyObjectByType<BrushTool>();
        Assert.That(brush, Is.Not.Null);
        var cameraObject = new GameObject("Dirt Brush Test Camera", typeof(Camera));
        Camera view = cameraObject.GetComponent<Camera>();
        // Cross the strip already cleared with the 100 mm helper. A repeat
        // along its centre is entirely inside it with the narrower brush.
        Vector3 worldFrom = outer.transform.TransformPoint(new Vector3(0f, -.25f, 0f));
        Vector3 worldTo = outer.transform.TransformPoint(new Vector3(0f, .25f, 0f));
        Vector3 outward = outer.transform.TransformDirection(Vector3.back).normalized;
        cameraObject.transform.SetPositionAndRotation(
            Vector3.Lerp(worldFrom, worldTo, .5f) + outward,
            Quaternion.LookRotation(-outward, outer.transform.up));
        Physics.SyncTransforms();

        float beforeBrush = outer.Cleanliness;
        Assert.That(brush.Begin(robot, view, view.WorldToScreenPoint(worldFrom)), Is.True);
        brush.Drag(view.WorldToScreenPoint(worldTo));
        Assert.That(brush.Target, Is.SameAs(outer));
        Assert.That(outer.Cleanliness, Is.GreaterThan(beforeBrush),
            "BrushTool must hit and erase OuterDirt through its invisible collider.");
        brush.End();
        Object.Destroy(cameraObject);
    }

    [UnityTest]
    public IEnumerator ProjectorSupportsArbitraryRotationAndTexturePatterns()
    {
        Texture2D emptyPattern = CreatePattern("Empty Dirt Pattern", Color.black);
        Texture2D fullPattern = CreatePattern("Full Dirt Pattern", Color.white);
        Texture2D[] patterns = { emptyPattern, fullPattern };

        GameObject fixedObject = CreatePatchObject("Rotated Fixed Dirt", false);
        DirtPatch fixedPatch = fixedObject.GetComponent<DirtPatch>();
        SetPrivate(fixedPatch, "projectionRotation", new Vector3(0f, 45f, 0f));
        SetPrivate(fixedPatch, "patternMode", DirtPatternMode.FixedTexture);
        SetPrivate(fixedPatch, "dirtPatterns", patterns);
        SetPrivate(fixedPatch, "fixedPatternIndex", 1);
        SetPrivate(fixedPatch, "patternChannel", DirtPatternChannel.Luminance);
        fixedObject.SetActive(true);
        yield return null;

        Assert.That(fixedPatch.ActivePattern, Is.SameAs(fullPattern));
        Vector3 rotatedNormal = Quaternion.Euler(0f, 45f, 0f) * Vector3.back;
        Assert.That(fixedPatch.AcceptsContact(rotatedNormal), Is.True);
        Assert.That(fixedPatch.AcceptsContact(Vector3.back), Is.False,
            "Contact filtering must follow Projection Rotation, not the original world axis.");

        Matrix4x4 projectorToWorld = fixedObject.transform.localToWorldMatrix
            * Matrix4x4.TRS(Vector3.zero, Quaternion.Euler(0f, 45f, 0f), Vector3.one);
        Vector3 from = projectorToWorld.MultiplyPoint3x4(new Vector3(-.25f, 0f, 0f));
        Vector3 to = projectorToWorld.MultiplyPoint3x4(new Vector3(.25f, 0f, 0f));
        Assert.That(fixedPatch.CleanStroke(from, to, .1f), Is.GreaterThan(0),
            "World-space cleaning must use the same rotated projector as rendering.");

        GameObject randomObjectA = CreatePatchObject("Random Dirt A", false);
        GameObject randomObjectB = CreatePatchObject("Random Dirt B", false);
        DirtPatch randomPatchA = ConfigureRandomPatch(randomObjectA, patterns, 1729);
        DirtPatch randomPatchB = ConfigureRandomPatch(randomObjectB, patterns, 1729);
        randomObjectA.SetActive(true);
        randomObjectB.SetActive(true);
        yield return null;

        Assert.That(randomPatchA.ActivePattern, Is.SameAs(randomPatchB.ActivePattern),
            "The same non-zero Pattern Seed must reproduce the same texture choice.");

        Object.Destroy(fixedObject);
        Object.Destroy(randomObjectA);
        Object.Destroy(randomObjectB);
        Object.Destroy(emptyPattern);
        Object.Destroy(fullPattern);
    }

    static GameObject CreatePatchObject(string objectName, bool active)
    {
        GameObject instance = GameObject.CreatePrimitive(PrimitiveType.Cube);
        instance.name = objectName;
        instance.SetActive(false);
        instance.AddComponent<DirtPatch>();
        instance.SetActive(active);
        return instance;
    }

    [UnityTest]
    public IEnumerator WarehouseDustCountsVisibleGrainsAndClearsTheFaintRemainder()
    {
        foreach (string name in new[] { "OuterDirt", "InnerDirt", "FrameDirt", "ShoulderSticker", "ShelfDirt", "PlinthDirt" })
        {
            // Runtime projectors opt in before Awake, the original three afterwards.
            bool active = name is "OuterDirt" or "InnerDirt" or "FrameDirt";
            GameObject instance = CreatePatchObject(name, active);
            var patch = instance.GetComponent<DirtPatch>();
            patch.ConfigureWarehouseDust();
            instance.SetActive(true);
            var overlay = instance.transform.GetChild(0).GetComponent<MeshRenderer>().sharedMaterial;
            Assert.That(overlay.GetFloat("_MatteDust"), Is.EqualTo(1), name);
            Assert.That(overlay.GetTexture("_DirtMask"), Is.SameAs(patch.Mask), name);
            var original = patch.Mask.GetPixels32();
            Assert.That(original.Select(p => p.a).Distinct().Count(), Is.GreaterThan(64), name);
            int total = original.Sum(p => p.a);
            Assert.That(patch.Cleanliness, Is.Zero, name);
            var start = new Vector2(.25f, .35f);
            Assert.That(patch.CleanStroke(start, start, .052f), Is.Zero, name);
            Assert.That(patch.CleanStroke(start, start + Vector2.up * .00038f, .052f), Is.Positive,
                name + " should still respond to short swipes at high frame rates");

            // A quarter-width swipe over the deposits must match their visible weight.
            var from = new Vector2(.25f, 0);
            var to = new Vector2(.25f, 1);
            Assert.That(patch.CleanStroke(from, to, .125f), Is.Positive, name);
            int left = patch.Mask.GetPixels32().Sum(p => p.a);
            Assert.That(left, Is.GreaterThan(0), name);
            Assert.That(patch.Cleanliness, Is.EqualTo(1f - (float)left / total).Within(.00001f), name);
            patch.ConfigureWarehouseDust();
            Assert.That(patch.CleanStroke(from, to, .125f), Is.Zero, "Reconfiguration restored " + name);

            // Visible deposits between the old and new cutoffs must still require a stroke.
            int size = patch.Mask.width;
            int boundary = size;
            int residual = 0;
            var after = patch.Mask.GetPixels32();
            float almostClean = 0;
            while (residual < total * .075f && boundary > 0)
            {
                boundary--;
                for (int y = 0; y < size; y++) residual += after[y * size + boundary].a;
                if (residual <= total * .05f) almostClean = .5f * boundary / size;
            }
            Assert.That(residual, Is.InRange(total / 20 + 1, total / 10), name);
            float radius = .5f * boundary / size;
            patch.CleanStroke(new Vector2(radius, 0), new Vector2(radius, 1), radius);
            Assert.That(patch.IsClean, Is.False, name);
            Assert.That(patch.Cleanliness, Is.InRange(.9f, .95f), name);
            Assert.That(patch.Mask.GetPixels32().Sum(p => p.a), Is.EqualTo(residual), name);
            patch.CleanStroke(new Vector2(almostClean, 0), new Vector2(almostClean, 1), almostClean);
            Assert.That(patch.IsClean, Is.True, name);
            Assert.That(patch.Mask.GetPixels32().All(p => p.a == 0), Is.True, name);
            Object.Destroy(instance);
        }
        yield return null;
    }

    static DirtPatch ConfigureRandomPatch(GameObject instance, Texture2D[] patterns, int seed)
    {
        DirtPatch patch = instance.GetComponent<DirtPatch>();
        SetPrivate(patch, "patternMode", DirtPatternMode.RandomTexture);
        SetPrivate(patch, "dirtPatterns", patterns);
        SetPrivate(patch, "patternChannel", DirtPatternChannel.Luminance);
        SetPrivate(patch, "patternSeed", seed);
        return patch;
    }

    static Texture2D CreatePattern(string textureName, Color color)
    {
        var texture = new Texture2D(4, 4, TextureFormat.RGBA32, false, true) { name = textureName };
        texture.SetPixels(Enumerable.Repeat(color, 16).ToArray());
        texture.Apply(false, false);
        return texture;
    }

    static void SetPrivate<T>(DirtPatch patch, string fieldName, T value)
    {
        FieldInfo field = typeof(DirtPatch).GetField(fieldName, PrivateInstance);
        Assert.That(field, Is.Not.Null, $"DirtPatch.{fieldName} was not found.");
        field.SetValue(patch, value);
    }

}
