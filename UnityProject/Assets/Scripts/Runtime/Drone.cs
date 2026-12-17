using System.Collections.Generic;
using UnityEngine;

namespace Mechatronka
{
    public sealed class Drone
    {
        public DroneKind Kind { get; }
        public Transform Transform { get; }
        public readonly Collider Hitbox;
        public bool Alive { get; private set; }
        public int Integrity { get; private set; }
        public int MaxIntegrity => FlightPath.Integrity(Kind);
        public string Callsign => Kind == DroneKind.Atlas ? "АТЛАС" : Kind == DroneKind.Wasp ? "ОСА" : "СТРИЖ";
        public Vector3 Position => Transform.position;
        public float Threat => progress;
        FlightPath path;
        float progress, bankPhase;
        bool practice;
        Transform[] rotors;

        public Drone(Foundry f, Transform parent, DroneKind kind)
        {
            Kind = kind;
            Transform = Foundry.Node("Drone / " + kind, parent, Vector3.zero);
            var model = Foundry.Node("Airframe", Transform, Vector3.zero);
            float size = FlightPath.Scale(kind);
            model.localScale = Vector3.one * size;
            if (!LoadAirframe(model))
            {
                Build(f, model);
                f.Combine(model);
            }
            var hit = Transform.gameObject.AddComponent<SphereCollider>();
            hit.radius = FlightPath.HitRadius(kind);
            hit.isTrigger = true;
            Transform.gameObject.layer = 8;
            Hitbox = hit;
            Transform.gameObject.SetActive(false);
        }

        bool LoadAirframe(Transform model)
        {
            var source = Resources.Load<GameObject>("Visuals/Airframes/" + Kind);
            if (!source) return false;

            var body = Object.Instantiate(source, model, false);
            body.name = Kind + " airframe";
            var renderers = body.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
            {
                Object.Destroy(body);
                return false;
            }

            if (Kind == DroneKind.Atlas)
            {
                Transform ramp = null;
                foreach (var part in body.GetComponentsInChildren<Transform>())
                    if (part.name == "cargo-shuttle_ramp") ramp = part;
                if (ramp) ramp.localRotation *= Quaternion.Euler(126, 0, 0);
            }
            if (Kind == DroneKind.Swift)
            {
                var moving = new List<Transform>();
                foreach (var part in body.GetComponentsInChildren<Transform>())
                    if (part.name.StartsWith("space-drone_rotor_", System.StringComparison.Ordinal)) moving.Add(part);
                rotors = moving.ToArray();
            }

            var bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
            float span = Mathf.Max(bounds.size.x, bounds.size.z);
            float scale = 4.6f * model.lossyScale.x / Mathf.Max(span, .01f);
            body.transform.localScale *= scale;
            body.transform.localPosition = -model.InverseTransformPoint(bounds.center) * scale;
            return true;
        }

        void Build(Foundry f, Transform model)
        {
            bool atlas = Kind == DroneKind.Atlas, wasp = Kind == DroneKind.Wasp;
            var hull = f.Lathe("Hull " + Kind, new Vector2(-1.95f, .22f), new(-1.47f, .52f),
                new(-.36f, atlas ? .79f : .55f), new(.78f, .48f), new(1.75f, .23f), new(2.23f, .083f));
            f.Part("Fuselage", model, hull, wasp ? f.Copper : f.Steel, Vector3.zero, new(1, 1, .69f))
                .localRotation = Quaternion.Euler(90, 0, 0);
            var wingWidth = atlas ? 3.55f : wasp ? 2.78f : 2.49f;
            foreach (int side in new[] { -1, 1 })
            {
                var shape = f.Prism("Composite wing " + Kind + side, new Vector2[] {
                    new(0, 1.4f), new(side * wingWidth * .72f, atlas ? .15f : -.77f),
                    new(side * wingWidth, -.95f), new(side * (wingWidth - .16f), -1.63f),
                    new(side * .8f, -1.51f), new(0, -1.3f)
                }, atlas ? .24f : .17f);
                f.Part("Composite wing", model, shape, atlas ? f.Dark : f.Steel, new(0, -.06f, 0), Vector3.one);
                float engineX = side * (atlas ? 1.75f : wasp ? 1.47f : .58f);
                var nacelle = f.Lathe("Nacelle " + Kind, new Vector2(-.62f, .26f), new(-.44f, .36f),
                    new(.53f, .31f), new(.92f, .2f));
                f.Part("Field drive", model, nacelle, f.Dark, new(engineX, .06f, -.97f), new(1, 1, .93f))
                    .localRotation = Quaternion.Euler(90, 0, 0);
                f.Drum("Exhaust", model, f.Spark, new(engineX, .06f, -1.61f), new(.42f, .078f, .42f))
                    .localRotation = Quaternion.Euler(90, 0, 0);
                f.Box("Position light", model, f.Beacon, new(side * (wingWidth - .2f), .08f, -1.23f), new(.22f, .1f, .33f));
                f.Box("Panel line", model, f.Copper, new(side * (wingWidth - .65f), .077f, -1.19f), new(.32f, .038f, .36f));
                if (atlas || wasp)
                {
                    var tail = f.Prism("Tailplane " + Kind + side, new Vector2[] {
                        new(0,-.8f), new(.6f,-1.2f), new(.58f,-1.84f), new(0,-1.58f)
                    }, .12f);
                    f.Part("Tail fin", model, tail, f.Edge, new(engineX, .15f, 0), Vector3.one)
                        .localRotation = Quaternion.Euler(0, 0, 61 * side);
                }
            }
            f.Box("Sensor aperture", model, f.Beacon, new(0, .29f, 1.24f), new(.4f, .13f, .46f)).localRotation = Quaternion.Euler(8, 0, 0);
            f.Box("Optical compartment", model, f.Glass, new(0, .22f, .84f), new(.55f, .26f, .82f));
        }

        public void Launch(int wave, int index, bool training)
        {
            path = new FlightPath(Kind, wave, index, training);
            progress = 0;
            bankPhase = index * 1.31f + wave * .72f;
            practice = training;
            Integrity = MaxIntegrity;
            Alive = true;
            Transform.SetPositionAndRotation(PositionAt(0), Quaternion.LookRotation(-Convert(path.Bearing)));
            Transform.gameObject.SetActive(true);
        }

        Vector3 PositionAt(float t) => Convert(path.Sample(t));

        static Vector3 Convert(System.Numerics.Vector3 value) => new(value.X, value.Y, value.Z);

        public bool Step(float dt)
        {
            progress += dt / path.Duration;
            var before = Position;
            var next = PositionAt(progress);
            Vector3 travel = next - before;
            if (travel.sqrMagnitude > .000001f)
            {
                float roll = 25 * Mathf.Sin(progress * 10 + bankPhase);
                var tilt = Quaternion.LookRotation(travel) * Quaternion.Euler(0, 0, roll);
                Transform.rotation = Quaternion.Slerp(Transform.rotation, tilt, 1 - Mathf.Exp(-dt * 5.7f));
            }
            Transform.position = next;
            if (rotors != null)
                for (int i = 0; i < rotors.Length; i++)
                    rotors[i].Rotate(0, (i % 3 == 0 ? -1 : 1) * 1650 * dt, 0);
            return !practice && progress >= 1;
        }

        public bool Impact()
        {
            if (!Alive) return false;
            return --Integrity <= 0;
        }

        public void Retire()
        {
            Alive = false;
            Transform.gameObject.SetActive(false);
        }
    }

    public sealed class DroneSquadron
    {
        readonly List<Drone> active = new(5);
        readonly List<Drone> reserve = new(12);
        readonly Dictionary<Collider, Drone> byHitbox = new();
        public IReadOnlyList<Drone> Active => active;

        public DroneSquadron(Foundry f)
        {
            var container = Foundry.Node("Drone storage", null, Vector3.zero);
            foreach (DroneKind type in System.Enum.GetValues(typeof(DroneKind)))
            for (int i = 0; i < 4; i++)
            {
                var drone = new Drone(f, container, type);
                reserve.Add(drone);
                byHitbox.Add(drone.Hitbox, drone);
            }
        }

        public void Launch(DroneKind type, int wave, int index, bool practice = false)
        {
            var drone = reserve.Find(item => item.Kind == type && !item.Alive);
            if (drone == null) throw new System.InvalidOperationException("Drone capacity does not match wave scheduling.");
            drone.Launch(wave, index, practice);
            active.Add(drone);
        }

        public bool Decode(Collider collider, out Drone drone) => byHitbox.TryGetValue(collider, out drone) && drone.Alive;

        public void Step(float dt, System.Action<Drone> breach)
        {
            for (int i = active.Count - 1; i >= 0; i--)
                if (active[i].Step(dt)) breach(active[i]);
        }

        public void Remove(Drone drone)
        {
            drone.Retire();
            active.Remove(drone);
        }

        public void Clear()
        {
            foreach (Drone drone in active) drone.Retire();
            active.Clear();
        }
    }
}