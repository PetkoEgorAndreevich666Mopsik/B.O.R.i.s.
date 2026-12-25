using BORis;
using NUnit.Framework;
using Gear = BORis.BobBenchState.GearKind;
using Load = BORis.BobBenchState.Load;
using Part = BORis.BobBenchState.Part;

public sealed class BobBenchStateTests
{
    static readonly Part[] ToPlug =
    {
        Part.StudLow, Part.StudTop, Part.Vest, Part.StudL, Part.StudR, Part.Skirt, Part.Plug
    };

    static readonly Part[] ToStand =
    {
        Part.Tension, Part.Belt, Part.Low, Part.DriveB, Part.DriveA, Part.Drive
    };

    static void Remove(BobBenchState bench, params Part[] parts)
    {
        foreach (Part part in parts)
        {
            Assert.That(bench.Blocked(part), Is.Null, part.ToString());
            Assert.That(bench.Toggle(part), Is.Null, part.ToString());
            Assert.That(bench.Off(part), Is.True, part.ToString());
            Assert.That(bench.Complete, Is.False);
            Assert.That(bench.Test(Load.Meal), Is.Not.Null);
            Assert.That(bench.Finished, Is.False);
        }
    }

    static void Return(BobBenchState bench, params Part[] parts)
    {
        for (int i = parts.Length - 1; i >= 0; i--)
        {
            Assert.That(bench.Toggle(parts[i]), Is.Null, parts[i].ToString());
            Assert.That(bench.Off(parts[i]), Is.False, parts[i].ToString());
        }
    }

    [TestCase(false)]
    [TestCase(true)]
    public void OnlyMealRevealsFaultAndRepeatingTestDoesNotRepairIt(bool slip)
    {
        var bench = new BobBenchState(slip);
        Assert.That(bench.Complete, Is.True);
        Assert.That(bench.Fixed, Is.False);
        Assert.That(bench.Test(Load.Empty), Is.Null);
        Assert.That(bench.Fails(Load.Empty), Is.False);
        Assert.That(bench.Test(Load.Cup), Is.Null);
        Assert.That(bench.Fails(Load.Cup), Is.False);
        Assert.That(bench.SawFault, Is.False);
        Assert.That(bench.Test(Load.Meal), Is.Null);
        Assert.That(bench.Fails(Load.Meal), Is.True);
        Assert.That(bench.SawFault, Is.True);
        Assert.That(bench.Test(Load.Meal), Is.Null);
        Assert.That(bench.Finished, Is.False);
    }

    [Test]
    public void GearCanBeRepairedBeforeFirstTrayTestAndConfirmedAfterAssembly()
    {
        var bench = new BobBenchState();
        Assert.That(bench.Spin(), Is.Not.Null);
        Assert.That(bench.SwapGear(Gear.Empty), Is.Not.Null);
        Remove(bench, ToPlug);
        Remove(bench, ToStand);
        Assert.That(bench.Spin(), Is.Null);
        Assert.That(bench.TestedDrive, Is.True);
        Assert.That(bench.Installed, Is.EqualTo(Gear.Worn));
        Remove(bench, Part.DriveLid);
        Assert.That(bench.Spin(), Is.Not.Null);
        Assert.That(bench.Toggle(Part.Drive), Is.Not.Null);
        Assert.That(bench.Toggle(Part.Gear), Is.Not.Null);
        Assert.That(bench.SwapGear(Gear.New), Is.Not.Null);
        Assert.That(bench.SwapGear(Gear.Empty), Is.Null);
        Assert.That(bench.Off(Part.Gear), Is.True);
        Assert.That(bench.TestedDrive, Is.False);
        Assert.That(bench.SwapGear(Gear.Empty), Is.Not.Null);
        Assert.That(bench.Toggle(Part.DriveLid), Is.Not.Null);
        Assert.That(bench.SwapGear(Gear.New), Is.Null);
        Return(bench, Part.DriveLid);
        Assert.That(bench.Spin(), Is.Null);
        Assert.That(bench.Installed, Is.EqualTo(Gear.New));
        Assert.That(bench.SawFault, Is.False);
        Assert.That(bench.Test(Load.Meal), Is.Not.Null);
        Return(bench, ToStand);
        Return(bench, ToPlug);
        ConfirmMeal(bench);
    }

    [Test]
    public void RefittingWornGearAndTensioningBeltStillLeavesStall()
    {
        var bench = new BobBenchState();
        Remove(bench, ToPlug);
        Remove(bench, ToStand);
        Remove(bench, Part.DriveLid);
        Assert.That(bench.SwapGear(Gear.Empty), Is.Null);
        Assert.That(bench.SwapGear(Gear.Worn), Is.Null);
        Return(bench, Part.DriveLid);
        Return(bench, ToStand);
        Return(bench, ToPlug);
        Assert.That(bench.Test(Load.Meal), Is.Null);
        Assert.That(bench.Fails(Load.Meal), Is.True);
        Assert.That(bench.Finished, Is.False);
    }

    [Test]
    public void SlipNeedsRollerReturnedWithBeltInPlaceAndPlugOut()
    {
        var bench = new BobBenchState(true);
        Remove(bench, ToPlug);
        Return(bench, ToPlug);
        Assert.That(bench.Test(Load.Meal), Is.Null);
        Assert.That(bench.SawFault, Is.True);
        Remove(bench, ToPlug);
        Remove(bench, Part.Tension);
        Assert.That(bench.Aligned, Is.False);
        Assert.That(bench.Toggle(Part.Plug), Is.Not.Null);
        Return(bench, Part.Tension);
        Assert.That(bench.Aligned, Is.True);
        Assert.That(bench.TestedDrive, Is.False);
        Return(bench, ToPlug);
        ConfirmMeal(bench);
    }

    [Test]
    public void GoodDriveOnStandLeavesSlipUntilReassembled()
    {
        var bench = new BobBenchState(true);
        Remove(bench, ToPlug);
        Remove(bench, ToStand);
        Assert.That(bench.ExchangeDrive(), Is.Not.Null);
        Assert.That(bench.Spin(), Is.Null);
        Assert.That(bench.TestedDrive, Is.True);
        Assert.That(bench.Installed, Is.EqualTo(Gear.New));
        Remove(bench, Part.DriveLid);
        Assert.That(bench.SwapGear(Gear.Empty), Is.Null);
        Assert.That(bench.SwapGear(Gear.Worn), Is.Not.Null);
        Assert.That(bench.SwapGear(Gear.New), Is.Null);
        Assert.That(bench.GearUsed, Is.False);
        Assert.That(bench.Fixed, Is.False);
        Return(bench, Part.DriveLid);
        Return(bench, ToStand);
        Assert.That(bench.Aligned, Is.True);
        Return(bench, ToPlug);
        ConfirmMeal(bench);
    }

    [Test]
    public void WholeDriveExchangeRequiresClosedHousingAndLeavesOriginalIntact()
    {
        var bench = new BobBenchState();
        Assert.That(bench.ExchangeDrive(), Is.Not.Null);
        Remove(bench, ToPlug);
        Remove(bench, ToStand);
        Remove(bench, Part.DriveLid);
        Assert.That(bench.ExchangeDrive(), Is.Not.Null);
        Return(bench, Part.DriveLid);
        Assert.That(bench.Spin(), Is.Null);
        Assert.That(bench.ExchangeDrive(), Is.Null);
        Assert.That(bench.Replacement, Is.True);
        Assert.That(bench.TestedDrive, Is.False);
        Assert.That(bench.Installed, Is.EqualTo(Gear.New));
        Assert.That(bench.Toggle(Part.DriveLid), Is.Not.Null);
        Assert.That(bench.SwapGear(Gear.Empty), Is.Not.Null);
        Assert.That(bench.ExchangeDrive(), Is.Null);
        Assert.That(bench.TestedDrive, Is.True);
        Assert.That(bench.Installed, Is.EqualTo(Gear.Worn));
        Assert.That(bench.Fixed, Is.False);
        Assert.That(bench.ExchangeDrive(), Is.Null);
        Assert.That(bench.GearUsed, Is.False);
        Return(bench, ToStand);
        Return(bench, ToPlug);
        ConfirmMeal(bench);
    }

    [Test]
    public void SwitchingBackAfterReloadKeepsOriginalRepairAndUsageHistory()
    {
        var bench = new BobBenchState();
        Remove(bench, ToPlug);
        Remove(bench, ToStand);
        Remove(bench, Part.DriveLid);
        Assert.That(bench.SwapGear(Gear.Empty), Is.Null);
        Assert.That(bench.SwapGear(Gear.New), Is.Null);
        Return(bench, Part.DriveLid);
        Assert.That(bench.ExchangeDrive(), Is.Null);
        Assert.That(bench.Spin(), Is.Null);

        Assert.That(BobBenchState.TryRestore(bench.Save(), false, out var restored), Is.True);
        Assert.That(restored.Replacement, Is.True);
        Assert.That(restored.TestedDrive, Is.True);
        Assert.That(restored.ExchangeDrive(), Is.Null);
        Assert.That(restored.TestedDrive, Is.False);
        Assert.That(restored.Replacement, Is.False);
        Assert.That(restored.Fixed, Is.True);
        Remove(restored, Part.DriveLid);
        Assert.That(restored.SwapGear(Gear.Empty), Is.Null);
        Assert.That(restored.SwapGear(Gear.Worn), Is.Null);
        Assert.That(restored.GearUsed, Is.True);
        Assert.That(restored.Fixed, Is.False);
    }

    [Test]
    public void LegacyReplacementStillNeedsMealDespitePassingOldArmTest()
    {
        var bench = BobBenchState.FromLegacy(new CustomerRepair
        {
            location = CustomerLocation.Return,
            assembly = new IntroductionRepair
            {
                drive = IntroductionDrive.Replacement, tested = true,
                replacementTest = DriveTestResult.Smooth, armObservation = ArmObservation.FullMovement
            }
        });
        Assert.That(bench.Replacement, Is.True);
        Assert.That(bench.GearUsed, Is.False);
        Assert.That(bench.TestedDrive, Is.True);
        ConfirmMeal(bench);
    }

    [Test]
    public void LegacyDisassemblyPreservesAccessAndLooseScrews()
    {
        var repair = new CustomerRepair { location = CustomerLocation.Workbench };
        repair.assembly.inserted = 4;
        var bench = BobBenchState.FromLegacy(repair);
        Assert.That(bench.Off(Part.Vest), Is.True);
        Assert.That(bench.Off(Part.StudR), Is.True);
        Assert.That(bench.Off(Part.StudL), Is.False);
        Assert.That(bench.Off(Part.Skirt), Is.False);
        repair.coverParked = true;
        repair.assembly = new IntroductionRepair { disconnected = true, removed = 32 };
        bench = BobBenchState.FromLegacy(repair);
        Assert.That(bench.Off(Part.DriveA), Is.False);
        Assert.That(bench.Off(Part.DriveB), Is.True);
        Assert.That(bench.Off(Part.Low), Is.True);
        repair.assembly = new IntroductionRepair { disconnected = true, drive = IntroductionDrive.Empty };
        bench = BobBenchState.FromLegacy(repair);
        Assert.That(bench.Off(Part.Drive), Is.True);
        Assert.That(bench.Replacement, Is.False);
        Assert.That(bench.ExchangeDrive(), Is.Null);
        Return(bench, ToStand);
        Return(bench, ToPlug);
        ConfirmMeal(bench);
    }

    static void ConfirmMeal(BobBenchState bench)
    {
        Assert.That(bench.Complete, Is.True);
        Assert.That(bench.Fixed, Is.True);
        Assert.That(bench.Test(Load.Cup), Is.Null);
        Assert.That(bench.Finished, Is.False);
        Assert.That(bench.Test(Load.Meal), Is.Null);
        Assert.That(bench.Fails(Load.Meal), Is.False);
        Assert.That(bench.Finished, Is.True);
        Assert.That(bench.Toggle(Part.Drive), Is.Not.Null);
        Assert.That(bench.Finished, Is.True);
        Remove(bench, Part.StudTop);
        Return(bench, Part.StudTop);
        Assert.That(bench.Finished, Is.False);
        Assert.That(bench.Test(Load.Meal), Is.Null);
        Assert.That(bench.Finished, Is.True);
    }

    [Test]
    public void CoversNeedBothFastenersAndRemovedPartsCannotLoseTheirSupport()
    {
        var bench = new BobBenchState(true);
        Remove(bench, Part.StudTop);
        Assert.That(bench.Toggle(Part.Vest), Is.Not.Null);
        Remove(bench, Part.StudLow, Part.Vest, Part.StudR);
        Assert.That(bench.Toggle(Part.StudLow), Is.Not.Null);
        Assert.That(bench.Toggle(Part.Vest), Is.Not.Null);
        Assert.That(bench.Toggle(Part.Skirt), Is.Not.Null);
        Remove(bench, Part.StudL, Part.Skirt);
        Assert.That(bench.Toggle(Part.StudL), Is.Not.Null);
        Assert.That(bench.Toggle(Part.Tension), Is.Not.Null);
        Remove(bench, Part.Plug);
        Assert.That(bench.Toggle(Part.Skirt), Is.Not.Null);
        Assert.That(bench.Toggle(Part.Belt), Is.Not.Null);
        Remove(bench, Part.Tension, Part.Belt);
        Assert.That(bench.Toggle(Part.Tension), Is.Not.Null);
        Assert.That(bench.Aligned, Is.False);
        Remove(bench, Part.Low, Part.DriveA);
        Assert.That(bench.Toggle(Part.Low), Is.Not.Null);
        Assert.That(bench.Toggle(Part.Drive), Is.Not.Null);
        Remove(bench, Part.DriveB, Part.Drive);
        Assert.That(bench.Toggle(Part.DriveA), Is.Not.Null);
        Return(bench, ToStand);
        Return(bench, ToPlug);
        ConfirmMeal(bench);
    }

    [TestCase(false)]
    [TestCase(true)]
    public void ResumeAcrossEmptyAxleStandAndFinalMeal(bool slip)
    {
        var bench = new BobBenchState(slip);
        Assert.That(bench.Test(Load.Meal), Is.Null);
        Remove(bench, ToPlug);
        Remove(bench, ToStand);
        Remove(bench, Part.DriveLid);
        Assert.That(bench.SwapGear(Gear.Empty), Is.Null);

        bench = BobBenchState.Restore(bench.Save(), slip);
        Assert.That(bench.Off(Part.Gear), Is.True);
        Assert.That(bench.Off(Part.DriveLid), Is.True);
        Assert.That(bench.SawFault, Is.True);
        Assert.That(bench.Aligned, Is.EqualTo(!slip));
        Assert.That(bench.SwapGear(Gear.New), Is.Null);
        Return(bench, Part.DriveLid);
        Assert.That(bench.Spin(), Is.Null);

        bench = BobBenchState.Restore(bench.Save(), slip);
        Assert.That(bench.TestedDrive, Is.True);
        Assert.That(bench.Installed, Is.EqualTo(Gear.New));
        Return(bench, ToStand);
        Return(bench, ToPlug);
        ConfirmMeal(bench);
        bench = BobBenchState.Restore(bench.Save(), slip);
        Assert.That(bench.Finished, Is.True);
        Assert.That(bench.Complete, Is.True);
        Assert.That(bench.Fixed, Is.True);
    }

    [TestCase(false)]
    [TestCase(true)]
    public void InvalidOrForeignSaveResetsOnlyRequestedCase(bool slip)
    {
        var bench = new BobBenchState(slip);
        Remove(bench, Part.StudLow);
        string saved = bench.Save();
        Assert.That(BobBenchState.Restore(saved, slip).Off(Part.StudLow), Is.True);
        Assert.That(BobBenchState.Restore(saved, !slip).Save(), Is.EqualTo(new BobBenchState(!slip).Save()));
        string clean = new BobBenchState(slip).Save();
        foreach (string invalid in new[] { null, "", "{", "{}", saved.Replace("\"version\":1", "\"version\":2"),
                     saved.Replace("\"removed\":[2]", "\"removed\":[2,3]"),
                     saved.Replace("\"finished\":false", "\"finished\":true") })
        {
            Assert.That(BobBenchState.TryRestore(invalid, slip, out var reset), Is.False);
            Assert.That(reset.Save(), Is.EqualTo(clean));
        }
        Assert.That(bench.Off(Part.StudLow), Is.True);
    }

    [Test]
    public void OldOpenGearboxReopensOnTheStandWithoutNewLayoutFields()
    {
        var state = new BobBenchState();
        BobOrderTests.PutOnStand(state);
        Assert.That(state.Toggle(Part.DriveLid),Is.Null);
        string profile = state.Save();
        string old = profile.Substring(0,profile.IndexOf(",\"layoutVersion\"",System.StringComparison.Ordinal))+"}";
        Assert.That(BobBenchState.TryRestore(old,false,out var loaded),Is.True);
        Assert.That(loaded.table.onStand && loaded.Off(Part.DriveLid),Is.True);
        Assert.That(loaded.table.raised || loaded.table.tray,Is.False);
    }

    [Test]
    public void APartialHeadBlocksReassemblyAndInvalidatesTheMeal()
    {
        var state = new BobBenchState();
        BobOrderTests.PutOnStand(state);
        Assert.That(state.ExchangeDrive(),Is.Null);
        BobOrderTests.Reassemble(state);
        Assert.That(state.Test(Load.Meal),Is.Null);
        Assert.That(state.Finished,Is.True);
        state.SetThread(Part.StudTop,.43f);
        Assert.That(state.Finished || state.Complete,Is.False);
        Assert.That(state.Test(Load.Meal),Is.Not.Null);
        Assert.That(BobBenchState.TryRestore(state.Save(),false,out var loaded),Is.True);
        Assert.That(loaded.threads[(int)Part.StudTop],Is.EqualTo(.43f).Within(.0001f));
        state.table.raised = true;
        Assert.That(BobBenchState.TryRestore(state.Save(),false,out _),Is.False);
    }
}
