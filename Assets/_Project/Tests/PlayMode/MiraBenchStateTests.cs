using BORis;
using NUnit.Framework;
using Response = BORis.MiraBenchState.Response;

public sealed class MiraBenchStateTests
{
    static void RemoveLid(MiraBenchState bench)
    {
        for (int i = 3; i >= 0; i--)
            Assert.That(bench.ToggleBolt(i), Is.Null);
        Assert.That(bench.ToggleCover(), Is.Null);
    }

    [Test]
    public void OnlySecuredOrRemovedLidAllowsTest()
    {
        var bench = new MiraBenchState();
        Assert.That(bench.Complete, Is.True);
        Assert.That(bench.CanTest(3), Is.Null);
        Assert.That(bench.TogglePlug(0), Is.Not.Null);
        Assert.That(bench.Move(0, 2), Is.Not.Null);
        for (int i = 0; i < 4; i++)
        {
            Assert.That(bench.ToggleCover(), Is.Not.Null);
            Assert.That(bench.ToggleBolt(i), Is.Null);
            Assert.That(bench.Bolted(i), Is.False);
            Assert.That(bench.BoltCount, Is.EqualTo(3 - i));
            Assert.That(bench.CanTest(3), Is.Not.Null);
        }
        Assert.That(bench.ToggleCover(), Is.Null);
        Assert.That(bench.Open, Is.True);
        Assert.That(bench.ToggleBolt(0), Is.Not.Null);
        Assert.That(bench.BoltCount, Is.Zero);
        Assert.That(bench.CanTest(3), Is.Null);
        Assert.That(bench.ToggleCover(), Is.Null);
        for (int i = 3; i >= 0; i--)
        {
            Assert.That(bench.Complete, Is.False);
            Assert.That(bench.CanTest(1), Is.Not.Null);
            Assert.That(bench.ToggleBolt(i), Is.Null);
        }
        Assert.That(bench.Complete, Is.True);
        Assert.That(bench.CanTest(1), Is.Null);
    }

    [TestCase(0)]
    [TestCase(1)]
    public void DisconnectedSideBlocksAssemblyButLeavesOtherArmAvailable(int side)
    {
        var bench = new MiraBenchState();
        RemoveLid(bench);
        Assert.That(bench.CanLift(side), Is.Not.Null);
        Assert.That(bench.Move(side, 3), Is.Not.Null);
        Assert.That(bench.TogglePlug(side), Is.Null);
        Assert.That(bench.CanTest(1 << side), Is.Not.Null);
        Assert.That(bench.CanTest(3), Is.Not.Null);
        Assert.That(bench.ToggleCover(), Is.Not.Null);
        Assert.That(bench.CanPlace(side, 3), Is.Null);
        Assert.That(bench.At(side), Is.EqualTo(side));
        Assert.That(bench.Move(side, 3), Is.Null);
        Assert.That(bench.TogglePlug(side), Is.Not.Null);
        Assert.That(bench.ToggleCover(), Is.Not.Null);
        Assert.That(bench.CanTest(1 << (1 - side)), Is.Null);
        Assert.That(bench.Move(3, 4), Is.Not.Null);
        Assert.That(bench.Move(3, -1), Is.Not.Null);
        Assert.That(bench.Move(side, 2), Is.Not.Null);
        Assert.That(bench.At(side), Is.EqualTo(-1));
        Assert.That(bench.PlaceOf(side), Is.EqualTo(3));
        Assert.That(bench.PlaceOf(2), Is.EqualTo(4));
        Assert.That(bench.Move(3, side), Is.Null);
        Assert.That(bench.ToggleCover(), Is.Not.Null);
        Assert.That(bench.TogglePlug(side), Is.Null);
        Assert.That(bench.ToggleCover(), Is.Null);
    }

    [Test]
    public void SilentArmFollowsBlockThroughSwapAndRecoversWithSpare()
    {
        var bench = new MiraBenchState();
        Assert.That(bench.Test(0, false), Is.EqualTo(Response.Silent));
        Assert.That(bench.Test(1, false), Is.EqualTo(Response.Ok));
        RemoveLid(bench);
        Assert.That(bench.TogglePlug(0), Is.Null);
        Assert.That(bench.TogglePlug(1), Is.Null);
        Assert.That(bench.Move(0, 2), Is.Null);
        Assert.That(bench.Move(1, 3), Is.Null);
        Assert.That(bench.Move(2, 1), Is.Null);
        Assert.That(bench.Move(3, 0), Is.Null);
        Assert.That(bench.TogglePlug(1), Is.Null);
        Assert.That(bench.TogglePlug(0), Is.Null);
        Assert.That(bench.CanTest(3), Is.Null);
        Assert.That(bench.Test(0, true), Is.EqualTo(Response.Ok));
        Assert.That(bench.Test(1, true), Is.EqualTo(Response.Silent));

        Assert.That(bench.TogglePlug(1), Is.Null);
        Assert.That(bench.Move(1, 2), Is.Null);
        Assert.That(bench.Move(4, 1), Is.Null);
        Assert.That(bench.Move(2, 4), Is.Null);
        Assert.That(bench.TogglePlug(1), Is.Null);
        Assert.That(bench.ToggleCover(), Is.Null);
        for (int i = 0; i < 4; i++) Assert.That(bench.ToggleBolt(i), Is.Null);
        Assert.That(bench.CanTest(3), Is.Null);
        Assert.That(bench.Test(0, true), Is.EqualTo(Response.Ok));
        Assert.That(bench.Test(1, true), Is.EqualTo(Response.Ok));
        Assert.That(bench.PlaceOf(0), Is.EqualTo(4));
    }

    [Test]
    public void HighCutoutStaysOnLeftAfterDirectSocketTransfer()
    {
        var bench = new MiraBenchState(secondCase: true);
        Assert.That(bench.Test(0, true), Is.EqualTo(Response.Cutout));
        Assert.That(bench.Test(1, true), Is.EqualTo(Response.Ok));
        RemoveLid(bench);
        Assert.That(bench.TogglePlug(0), Is.Null);
        Assert.That(bench.TogglePlug(1), Is.Null);
        Assert.That(bench.Move(1, 2), Is.Null);
        Assert.That(bench.Move(0, 1), Is.Null);
        Assert.That(bench.Move(2, 0), Is.Null);
        Assert.That(bench.TogglePlug(0), Is.Null);
        Assert.That(bench.TogglePlug(1), Is.Null);
        Assert.That(bench.CanTest(3), Is.Null);
        Assert.That(bench.Test(0, true), Is.EqualTo(Response.Cutout));
        Assert.That(bench.Test(1, true), Is.EqualTo(Response.Ok));
        Assert.That(bench.Test(0, false), Is.EqualTo(Response.Ok));
        Assert.That(bench.Test(1, false), Is.EqualTo(Response.Ok));
    }
}
