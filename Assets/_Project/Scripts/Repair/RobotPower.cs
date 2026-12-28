namespace BORis
{
    // Evaluate the current connections. A local drive reading says nothing about
    // the upstream supply or the last measurement saved by the player.
    public readonly struct RobotPower
    {
        public bool Heart { get; }
        public bool HeadFeedPowered { get; }
        public bool HeadPowered { get; }
        public bool LegPowered { get; }
        public bool Awake { get; }
        public bool ArmPowered { get; }
        public bool DrivePowered { get; }

        public RobotPower(bool inputConnected, bool armConnected, bool driveReady, bool service,
            bool headConnected = true, bool legConnected = true, bool headBranchClosed = true)
        {
            Heart = inputConnected;
            // The socket interlock is supplied upstream of the removable plug.
            HeadFeedPowered = Heart && headBranchClosed;
            HeadPowered = HeadFeedPowered && headConnected;
            LegPowered = Heart && legConnected;
            Awake = HeadPowered && !service;
            ArmPowered = Heart && armConnected;
            DrivePowered = ArmPowered && driveReady;
        }
    }
}
