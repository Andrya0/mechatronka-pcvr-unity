using System;

namespace Mechatronka
{
    public enum Phase { Tutorial, Countdown, Wave, Report, Victory, Defeat }
    public enum DroneKind { Swift, Wasp, Atlas }

    public sealed class Servo
    {
        readonly float maxSpeed, acceleration, braking, min, max;
        readonly bool circular;
        public float Position { get; private set; }
        public float Speed { get; private set; }

        public Servo(float maxSpeed, float acceleration, float braking, float min, float max, bool circular)
        {
            this.maxSpeed = maxSpeed;
            this.acceleration = acceleration;
            this.braking = braking;
            this.min = min;
            this.max = max;
            this.circular = circular;
        }

        public static float Wrap(float value) => value - 360 * (float)Math.Floor((value + 180) / 360);

        public void Step(float target, float dt)
        {
            if (dt <= 0) return;
            target = circular ? Wrap(target) : Math.Clamp(target, min, max);
            float error = circular ? Wrap(target - Position) : target - Position;
            float desired = Math.Sign(error) * Math.Min(maxSpeed, (float)Math.Sqrt(2 * braking * Math.Abs(error)));
            float rate = Math.Sign(Speed) != Math.Sign(desired) || Math.Abs(desired) < Math.Abs(Speed)
                ? braking : acceleration;
            Speed += Math.Clamp(desired - Speed, -rate * dt, rate * dt);
            float step = Speed * dt;
            if (Math.Sign(step) == Math.Sign(error) && Math.Abs(step) >= Math.Abs(error))
            {
                step = error;
                Speed = 0;
            }
            Position += step;
            if (circular) Position = Wrap(Position);
            else if (Position < min || Position > max)
            {
                Position = Math.Clamp(Position, min, max);
                Speed = 0;
            }
        }
    }

    public sealed class Mission
    {
        static readonly DroneKind S = DroneKind.Swift, W = DroneKind.Wasp, A = DroneKind.Atlas;
        static readonly DroneKind[][] roster =
        {
            new[] { S, S, S, S },
            new[] { S, W, S, W, S, W },
            new[] { W, S, A, S, W, W, S },
            new[] { S, A, W, S, A, W, S, W, W },
            new[] { A, S, W, A, W, S, A, W, S, W, A }
        };
        public static int WaveCount => roster.Length;
        public Phase Phase { get; private set; } = Phase.Tutorial;
        public int Wave { get; private set; } = 1;
        public int Base { get; private set; } = 100;
        public int Shots { get; private set; }
        public int Hits { get; private set; }
        public int Kills { get; private set; }
        public int Score { get; private set; }
        public int WaveKills { get; private set; }
        public int WaveBreaches { get; private set; }
        public int Remaining => Phase == Phase.Wave ? roster[Wave - 1].Length - spawned + Active : 0;
        public int Active { get; private set; }
        public float Time { get; private set; }
        public float Countdown { get; private set; }
        public float Accuracy => Shots == 0 ? 0 : 100f * Hits / Shots;
        int spawned;
        float untilSpawn;

        public void Begin()
        {
            if (Phase != Phase.Tutorial && Phase != Phase.Report) return;
            if (Phase == Phase.Report) Wave++;
            spawned = Active = WaveKills = WaveBreaches = 0;
            Countdown = 3;
            untilSpawn = 0;
            Phase = Phase.Countdown;
        }

        public void Tick(float dt, Action<DroneKind, int> spawn)
        {
            if (Phase == Phase.Countdown)
            {
                Countdown -= dt;
                if (Countdown <= 0) Phase = Phase.Wave;
                return;
            }
            if (Phase != Phase.Wave) return;
            Time += dt;
            if (spawned >= roster[Wave - 1].Length || Active >= 4) return;
            untilSpawn -= dt;
            if (untilSpawn > 0) return;
            int index = spawned++;
            Active++;
            untilSpawn = Math.Max(1.65f, 4.8f - Wave * .58f);
            spawn(roster[Wave - 1][index], index);
        }

        public void RecordShot() { if (Phase == Phase.Wave) Shots++; }
        public void RecordHit() { if (Phase == Phase.Wave) Hits++; }

        public void Resolve(DroneKind type, bool disabled)
        {
            if (Phase != Phase.Wave || Active == 0) return;
            Active--;
            if (disabled)
            {
                Kills++;
                WaveKills++;
                Score += type == A ? 400 : type == W ? 220 : 120;
            }
            else
            {
                WaveBreaches++;
                Base = Math.Max(0, Base - (type == A ? 24 : type == W ? 15 : 10));
            }
            if (Base == 0) Phase = Phase.Defeat;
            else if (Remaining == 0)
            {
                Score += WaveBreaches == 0 ? 250 : 0;
                if (Wave == WaveCount)
                {
                    Score += Base * 5;
                    Phase = Phase.Victory;
                }
                else Phase = Phase.Report;
            }
        }
    }

    public sealed class Capacitor
    {
        public const int Capacity = 24;
        public const float ChargeTime = 1.55f;
        public int Cells { get; private set; } = Capacity;
        public float Charging { get; private set; }
        float cooldown;
        public void Tick(float dt)
        {
            cooldown = Math.Max(0, cooldown - dt);
            if (Charging <= 0) return;
            Charging = Math.Max(0, Charging - dt);
            if (Charging == 0) Cells = Capacity;
        }

        public void Recharge()
        {
            if (Cells < Capacity && Charging <= 0) Charging = ChargeTime;
        }

        public bool TryPulse()
        {
            if (Charging > 0 || cooldown > 0 || Cells == 0) return false;
            Cells--;
            cooldown = .13f;
            if (Cells == 0) Recharge();
            return true;
        }

        public void Reset()
        {
            Cells = Capacity;
            Charging = cooldown = 0;
        }
    }
}