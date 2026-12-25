using BORis;
using NUnit.Framework;
using Response = BORis.MiraBenchState.Response;

public sealed class MiraControllerTests
{
    static MiraBenchState RemoveA(bool secondCase = false)
    {
        var bench = new MiraBenchState(secondCase);
        for (int i = 0; i < 4; i++) Assert.That(bench.ToggleBolt(i), Is.Null);
        Assert.That(bench.ToggleCover(), Is.Null);
        Assert.That(bench.TogglePlug(0), Is.Null);
        Assert.That(bench.Move(0, 2), Is.Null);
        return bench;
    }

    static void ExposeBoard(MiraBenchState bench, int slot)
    {
        Assert.That(bench.BeginService(slot), Is.Null);
        Assert.That(bench.ToggleClip(1), Is.Null);
        Assert.That(bench.ToggleClip(0), Is.Null);
        Assert.That(bench.ToggleLid(), Is.Null);
        Assert.That(bench.ToggleBoard(), Is.Null);
    }

    static void Reassemble(MiraBenchState bench)
    {
        Assert.That(bench.ToggleBoard(), Is.Null);
        Assert.That(bench.ToggleLid(), Is.Null);
        Assert.That(bench.ToggleClip(0), Is.Null);
        Assert.That(bench.ToggleClip(1), Is.Null);
        Assert.That(bench.EndService(), Is.Null);
    }

    [Test]
    public void OnlyParkedBlocksCanBeServicedAndBenchIsReservedUntilReturn()
    {
        var bench = new MiraBenchState();
        foreach (int slot in new[] { -1, 0, 1, 2, 3, 5 })
            Assert.That(bench.BeginService(slot), Is.Not.Null);
        Assert.That(bench.ServiceSlot, Is.EqualTo(-1));
        Assert.That(bench.ServiceBlock, Is.EqualTo(-1));
        Assert.That(bench.ToggleClip(0), Is.Not.Null);
        Assert.That(bench.ToggleBoard(), Is.Not.Null);
        Assert.That(bench.EndService(), Is.Not.Null);
        Assert.That(bench.BeginService(4), Is.Null);
        Assert.That(bench.ToggleBolt(0), Is.Not.Null);
        Assert.That(bench.CanTest(3), Is.Not.Null);
        Assert.That(bench.Move(4, 2), Is.Not.Null);
        Assert.That(bench.EndService(), Is.Null);
        Assert.That(bench.CanTest(3), Is.Null);
        Assert.That(bench.BoltCount, Is.EqualTo(4));

        bench = RemoveA();
        ExposeBoard(bench, 2);
        Assert.That(bench.BeginService(4), Is.Not.Null);
        Assert.That(bench.ServiceSlot, Is.EqualTo(2));
        Assert.That(bench.ServiceBlock, Is.Zero);
        Assert.That(bench.Move(2, 0), Is.Not.Null);
        Assert.That(bench.Move(4, 3), Is.Not.Null);
        Assert.That(bench.TogglePlug(1), Is.Not.Null);
        Assert.That(bench.CanTest(2), Is.Not.Null);
        Reassemble(bench);
        Assert.That(bench.CanTest(2), Is.Null);
        Assert.That(bench.PlaceOf(0), Is.EqualTo(2));
        Assert.That(bench.PlaceOf(2), Is.EqualTo(4));
    }

    [Test]
    public void BothClipsLidAndBoardHaveToBeHandledInOrder()
    {
        var bench = RemoveA();
        Assert.That(bench.BeginService(2), Is.Null);
        Assert.That(bench.ToggleLid(), Is.Not.Null);
        Assert.That(bench.ToggleClip(0), Is.Null);
        Assert.That(bench.Unlatched(0), Is.True);
        Assert.That(bench.ToggleLid(), Is.Not.Null);
        Assert.That(bench.ToggleClip(1), Is.Null);
        Assert.That(bench.ToggleBoard(), Is.Not.Null);
        Assert.That(bench.ToggleLid(), Is.Null);
        Assert.That(bench.LidOff, Is.True);
        Assert.That(bench.EndService(), Is.Not.Null);
        Assert.That(bench.ToggleClip(1), Is.Not.Null);
        Assert.That(bench.Solder(5, 0), Is.Not.Null);
        Assert.That(bench.Seam, Is.Zero);
        Assert.That(bench.ToggleBoard(), Is.Null);
        Assert.That(bench.BoardOut, Is.True);
        Assert.That(bench.ToggleLid(), Is.Not.Null);
        Assert.That(bench.EndService(), Is.Not.Null);
        Assert.That(bench.ToggleBoard(), Is.Null);
        Assert.That(bench.ToggleLid(), Is.Null);
        Assert.That(bench.ToggleClip(0), Is.Null);
        Assert.That(bench.EndService(), Is.Not.Null);
        Assert.That(bench.ToggleClip(1), Is.Null);
        Assert.That(bench.EndService(), Is.Null);
        Assert.That(bench.ServiceSlot, Is.EqualTo(-1));
    }

    [Test]
    public void PartialSeamFollowsAThroughSwapAndOnlyLastSectorRestoresBothArms()
    {
        var bench = RemoveA();
        ExposeBoard(bench, 2);
        Assert.That(bench.DamagedPin, Is.EqualTo(5));
        Assert.That(bench.Solder(4, 0), Is.Not.Null);
        Assert.That(bench.Solder(5, -1), Is.Not.Null);
        Assert.That(bench.Solder(5, 12), Is.Not.Null);
        Assert.That(bench.Seam, Is.Zero);
        for (int i = 11; i > 0; i--) Assert.That(bench.Solder(5, i), Is.Null);
        Assert.That(bench.Solder(5, 1), Is.Null);
        Assert.That(bench.Seam, Is.EqualTo(0xffe));
        Reassemble(bench);

        Assert.That(bench.TogglePlug(1), Is.Null);
        Assert.That(bench.Move(1, 0), Is.Null);
        Assert.That(bench.Move(2, 1), Is.Null);
        Assert.That(bench.TogglePlug(0), Is.Null);
        Assert.That(bench.TogglePlug(1), Is.Null);
        Assert.That(bench.Test(0, true), Is.EqualTo(Response.Ok));
        Assert.That(bench.Test(1, true), Is.EqualTo(Response.Silent));
        Assert.That(bench.TogglePlug(1), Is.Null);
        Assert.That(bench.Move(1, 3), Is.Null);
        ExposeBoard(bench, 3);
        Assert.That(bench.Seam, Is.EqualTo(0xffe));
        Assert.That(bench.Solder(5, 0), Is.Null);
        Assert.That(bench.Seam, Is.EqualTo(0xfff));
        Assert.That(bench.DamagedPin, Is.EqualTo(-1));
        Reassemble(bench);

        Assert.That(bench.Move(3, 1), Is.Null);
        Assert.That(bench.TogglePlug(1), Is.Null);
        Assert.That(bench.ToggleCover(), Is.Null);
        for (int i = 0; i < 4; i++) Assert.That(bench.ToggleBolt(i), Is.Null);
        Assert.That(bench.Complete, Is.True);
        Assert.That(bench.CanTest(3), Is.Null);
        Assert.That(bench.Test(0, true), Is.EqualTo(Response.Ok));
        Assert.That(bench.Test(1, true), Is.EqualTo(Response.Ok));
        Assert.That(new MiraBenchState().Test(0, true), Is.EqualTo(Response.Silent));
    }

    [Test]
    public void HealthyBoardsRejectSolderAndInspectionDoesNotCureShoulderCutout()
    {
        var bench = RemoveA(secondCase: true);
        Assert.That(bench.TogglePlug(1), Is.Null);
        Assert.That(bench.Move(1, 3), Is.Null);
        for (int slot = 2; slot <= 4; slot++)
        {
            ExposeBoard(bench, slot);
            Assert.That(bench.DamagedPin, Is.EqualTo(-1));
            Assert.That(bench.Solder(-1, 0), Is.Not.Null);
            Assert.That(bench.Solder(5, 0), Is.Not.Null);
            Assert.That(bench.Seam, Is.EqualTo(0xfff));
            Reassemble(bench);
        }
        Assert.That(bench.Move(2, 0), Is.Null);
        Assert.That(bench.Move(3, 1), Is.Null);
        Assert.That(bench.TogglePlug(0), Is.Null);
        Assert.That(bench.TogglePlug(1), Is.Null);
        Assert.That(bench.Test(0, false), Is.EqualTo(Response.Ok));
        Assert.That(bench.Test(0, true), Is.EqualTo(Response.Cutout));
        Assert.That(bench.Test(1, true), Is.EqualTo(Response.Ok));
    }
}
