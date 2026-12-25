using UnityEngine;

namespace BORis
{
    // Angles in degrees. With the clutch open the rotor coasts independently
    // of the motor. Only the loaded run reveals a loose belt.
    public sealed class CleanerDrive
    {
        public enum Fault { None, Snag, Slip }

        public Fault Condition { get; private set; }
        public bool Parked { get; private set; }
        public bool Tensioned { get; private set; }
        public float Angle { get; private set; }
        float released;

        public void Unwind(float fraction)
        {
            if (Condition != Fault.Snag) return;
            released = Mathf.Clamp01(fraction);
            if (released == 1) Condition = Fault.None;
        }
        public float Speed { get; private set; }
        public float PulleyAngle { get; private set; }
        public float MotorSpeed { get; private set; }

        public void Reset(Fault fault)
        {
            Condition = fault;
            released = 0;
            Parked = Tensioned = false;
            Angle = Speed = PulleyAngle = MotorSpeed = 0;
        }

        public void ToggleBrush()
        {
            Speed = 0;
            Parked = !Parked;
        }

        public void FinishPull()
        {
            if (Parked && Condition == Fault.Snag) Condition = Fault.None;
        }

        public void Tighten()
        {
            Tensioned = true;
            if (Condition == Fault.Slip) Condition = Fault.None;
        }

        public void Turn(float degrees, float dt)
        {
            if (Condition == Fault.Snag)
            {
                float limit = 17 + released * 105;
                Angle = Mathf.Clamp(Angle + degrees * (.16f + .71f * released), -limit, limit);
                Speed = 0;
                return;
            }
            Angle += degrees;
            float target = Mathf.Clamp(degrees / Mathf.Max(.006f, dt), -650, 650);
            Speed = Mathf.Lerp(Speed, target, 1f - Mathf.Exp(-25 * dt));
        }

        public void Advance(float dt, bool held, bool motor, bool load)
        {
            bool snag = Condition == Fault.Snag;
            MotorSpeed = Mathf.MoveTowards(MotorSpeed, motor ? snag ? 46 : 256 : 0, dt * 820);
            PulleyAngle += MotorSpeed * dt;
            if (held || Parked) return;
            if (snag)
            {
                float tug = motor ? Mathf.Sin(PulleyAngle * Mathf.Deg2Rad * 10) * 7f : 0;
                Angle = Mathf.Lerp(Angle, tug, 1 - Mathf.Exp(-(16 - released * 12) * dt));
                return;
            }

            if (motor)
            {
                float fraction = load && Condition == Fault.Slip ? .14f : 1;
                Speed = Mathf.MoveTowards(Speed, MotorSpeed * fraction, dt * 820);
                Angle += Speed * dt;
            }
            else
            {
                // Integrate exponential friction exactly for both low and high frame rates.
                float decay = Mathf.Exp(-1.65f * dt);
                Angle += Speed * (1 - decay) / 1.65f;
                Speed *= decay;
            }
        }
    }
}
