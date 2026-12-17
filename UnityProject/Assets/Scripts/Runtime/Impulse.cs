using UnityEngine;
using UnityEngine.Rendering;

namespace Mechatronka
{
    public sealed class Impulse
    {
        struct Packet
        {
            public Transform Object;
            public Vector3 Position, Direction;
            public float Time;
        }

        readonly Packet[] packets = new Packet[32];
        readonly Effects effects;
        readonly Soundscape sound;
        readonly Emitter emitter;
        readonly DroneSquadron squadron;
        readonly System.Action<Drone> impact;
        public readonly Capacitor Cells = new();

        public Impulse(Foundry f, Emitter emitter, DroneSquadron squadron, Effects effects, Soundscape sound, System.Action<Drone> impact)
        {
            this.effects = effects;
            this.sound = sound;
            this.emitter = emitter;
            this.squadron = squadron;
            this.impact = impact;
            var root = Foundry.Node("Impulse packet pool", null, Vector3.zero);
            for (int i = 0; i < packets.Length; i++)
            {
                var mesh = f.Box("Impulse " + i, root, f.Pulse, Vector3.zero, new(.21f, .21f, 4.6f));
                mesh.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                mesh.gameObject.SetActive(false);
                packets[i].Object = mesh;
            }
        }

        public bool TryPulse()
        {
            if (!Cells.TryPulse()) return false;
            var muzzle = emitter.Muzzle;
            for (int i = 0; i < packets.Length; i++)
            {
                if (packets[i].Time > 0) continue;
                ref var packet = ref packets[i];
                packet.Time = FlightPath.PulseLife;
                packet.Position = muzzle.position;
                packet.Direction = muzzle.forward;
                packet.Object.SetPositionAndRotation(packet.Position, muzzle.rotation);
                packet.Object.gameObject.SetActive(true);
                emitter.Kick();
                effects.Discharge(packet.Position, packet.Direction);
                sound.Shot();
                return true;
            }
            throw new System.InvalidOperationException("Impulse capacity does not match discharge timing.");
        }

        public void Step(float dt)
        {
            bool chargingBefore = Cells.Charging > 0;
            Cells.Tick(dt);
            if (chargingBefore && Cells.Charging <= 0) sound.Recharge();
            if (squadron.Active.Count > 0) Physics.SyncTransforms();
            for (int i = 0; i < packets.Length; i++)
            {
                ref var packet = ref packets[i];
                if (packet.Time <= 0) continue;
                float advance = FlightPath.PulseVelocity * Mathf.Min(dt, packet.Time);
                if (Physics.SphereCast(packet.Position, FlightPath.PulseRadius, packet.Direction, out var hit, advance, 1 << 8, QueryTriggerInteraction.Collide)
                    && squadron.Decode(hit.collider, out var drone))
                {
                    bool disabled = drone.Impact();
                    effects.Impact(hit.point, disabled);
                    sound.Hit(hit.point, disabled);
                    Retire(ref packet);
                    impact(drone);
                    continue;
                }
                packet.Time -= dt;
                if (packet.Time <= 0)
                {
                    Retire(ref packet);
                    continue;
                }
                packet.Position += packet.Direction * advance;
                packet.Object.position = packet.Position;
            }
        }

        public void Reset()
        {
            Cells.Reset();
            for (int i = 0; i < packets.Length; i++) Retire(ref packets[i]);
        }

        static void Retire(ref Packet packet)
        {
            packet.Time = 0;
            packet.Object.gameObject.SetActive(false);
        }
    }
}