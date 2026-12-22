using BORis;
using NUnit.Framework;

public sealed class ZhuzhaBenchStateTests
{
    [Test]
    public void OpeningTheHubDoesNotReportAnUnobservedFault()
    {
        var s = new ZhuzhaBenchState();
        Assert.That(s.TryFlip(), Is.True);
        for (int n=0;n<3;n++) Assert.That(s.TryRemove(true),Is.True);
        Assert.That(s.SawFault || s.LineSeen || s.CheckedFree,Is.False);
        StringAssert.DoesNotContain("леск",s.Goal);
        Assert.That(ZhuzhaBenchState.TryRestore(s.Capture(),out var restored),Is.True);
        restored.ObserveLine();
        Assert.That(restored.LineSeen && !restored.SawFault,Is.True);
        Assert.That(restored.Pull(1),Is.True);
        Assert.That(restored.CheckedFree,Is.False);
        restored.ObserveFault();
        Assert.That(restored.CheckedFree,Is.True);
    }

    [Test]
    public void OldSavesWorkButNeverRestoreAnImpossibleAssemblyOrCamera()
    {
        var saved = new ZhuzhaProgress { version=1, inverted=true, left=3, sawFault=true, removed=.35f };
        Assert.That(ZhuzhaBenchState.TryRestore(saved,out var s) && s.LineSeen,Is.True);
        saved.zoom = float.NaN;
        Assert.That(ZhuzhaBenchState.TryRestore(saved,out _),Is.False);
        saved.zoom = 1;
        saved.parts.leftThread = .4f;
        Assert.That(ZhuzhaBenchState.TryRestore(saved,out _),Is.False);
        saved.parts.leftThread = 0;
        saved.sand.drawerOpen = true;
        Assert.That(ZhuzhaBenchState.TryRestore(saved,out _),Is.False);
    }

    [Test]
    public void BothTraysHaveIndependentSeatsAndTheBrushCannotPinLooseLine()
    {
        Assert.That(ZhuzhaBenchState.TryRestore(default, out var state), Is.True);
        Assert.That(state.TryRemove(true) || state.Pull(1), Is.False);
        Assert.That(state.TryFlip(), Is.True);
        for (int i = 1; i <= 3; i++)
        {
            Assert.That(state.TryRemove(false), Is.True);
            Assert.That(state.TryRemove(true), Is.True);
            Assert.That(state.Left, Is.EqualTo(i));
            Assert.That(state.Right, Is.EqualTo(i));
            Assert.That(state.TryFlip() || state.TrySweep(), Is.False);
        }
        Assert.That(state.TryRemove(true) || state.TryRemove(false), Is.False);
        Assert.That(state.Pull(1f / 3), Is.True);
        Assert.That(ZhuzhaBenchState.TryRestore(state.Capture(), out var loaded), Is.True);
        Assert.That(loaded.TryInstall(true), Is.False);
        Assert.That(loaded.TryInstall(false), Is.True);
        Assert.That(loaded.Pull(1), Is.True);
        for (int i = 0; i < 3; i++) Assert.That(loaded.TryInstall(true), Is.True);
        Assert.That(loaded.TryFlip() || loaded.TrySweep(), Is.False);
        for (int i = 0; i < 2; i++) Assert.That(loaded.TryInstall(false), Is.True);
        Assert.That(loaded.TrySweep() || loaded.Finished, Is.False);
        Assert.That(loaded.TryFlip() && loaded.TrySweep(), Is.True);
        Assert.That(loaded.Finished && !loaded.TryFlip(), Is.True);
    }

    [Test]
    public void SnagRelaxesWithEachTurn()
    {
        var shaft = new CleanerDrive();
        float previous = 0;
        for (int i = 0; i <= 3; i++)
        {
            shaft.Reset(CleanerDrive.Fault.Snag);
            shaft.Unwind(i / 3f);
            shaft.Turn(80, .05f);
            Assert.That(shaft.Angle, Is.GreaterThan(previous));
            previous = shaft.Angle;
            shaft.Advance(.1f, false, false, false);
            if (i < 3) Assert.That(shaft.Angle, Is.LessThan(previous));
            else Assert.That(shaft.Angle, Is.GreaterThan(previous));
        }
    }

    [Test]
    public void InvalidCheckpointsCannotFinishTheJob()
    {
        var p = new ZhuzhaProgress { version = 1, inverted = true, left = 3, sawFault = true };
        foreach (float length in new[] { float.NaN, float.PositiveInfinity, -1, 1.01f })
        {
            p.removed = length;
            Assert.That(ZhuzhaBenchState.TryRestore(p, out _), Is.False);
        }
        p.removed = .25f;
        p.left = 2;
        Assert.That(ZhuzhaBenchState.TryRestore(p, out _), Is.False);
        p.removed = 1;
        p.finished = true;
        Assert.That(ZhuzhaBenchState.TryRestore(p, out _), Is.False);
        p.inverted = false;
        Assert.That(ZhuzhaBenchState.TryRestore(p, out _), Is.False);
    }
}
