using UnityEngine;
using UnityEngine.Rendering;

namespace Mechatronka
{
    public sealed class Effects
    {
        struct Particle
        {
            public Transform Object;
            public MeshRenderer Renderer;
            public Vector3 Velocity;
            public float Life, Duration, Size, Spin;
            public bool Cloud;
        }

        readonly Particle[] particles = new Particle[92];
        readonly Foundry f;
        readonly System.Random rng = new(1648);
        int next;

        public Effects(Foundry foundry)
        {
            f = foundry;
            var root = Foundry.Node("Reusable sparks and atmosphere", null, Vector3.zero);
            for (int i = 0; i < particles.Length; i++)
            {
                var part = f.Drum("Particle " + i, root, f.Spark, Vector3.zero, Vector3.one);
                var renderer = part.GetComponent<MeshRenderer>();
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                part.gameObject.SetActive(false);
                particles[i].Object = part;
                particles[i].Renderer = renderer;
            }
        }

        public void Discharge(Vector3 origin, Vector3 direction)
        {
            Spawn(origin, direction * 2.5f, f.Pulse, .074f, .92f, false);
            for (int i = 0; i < 4; i++)
            {
                Spawn(origin, direction * 8 + Noise(4), f.Pulse, Range(.1f, .27f), Range(.10f, .24f), false);
                if (i < 2) Spawn(origin, direction * 2.1f + Vector3.up + Noise(1), f.Smoke, .58f, .32f, true);
            }
        }

        public void Impact(Vector3 origin, bool disabled)
        {
            Spawn(origin, Vector3.up * .9f, disabled ? f.Spark : f.Pulse, .13f, disabled ? 3.1f : 1.1f, false);
            for (int i = 0; i < (disabled ? 15 : 5); i++)
            {
                Spawn(origin, Noise(disabled ? 16 : 7), f.Spark, Range(.22f, .85f), Range(.17f, .58f), false);
                if (disabled && i % 3 == 0)
                    Spawn(origin + Noise(1.2f), Noise(2.4f) + Vector3.up * 2, f.Smoke, Range(1, 2.7f), Range(.82f, 2.05f), true);
            }
            if (disabled)
                for (int i = 0; i < 4; i++)
                    Spawn(origin + Noise(1.2f), Noise(4), f.Steel, Range(1.15f, 1.8f), Range(.3f, .95f), false);
        }

        public void Vapor(Vector3 position)
        {
            Spawn(position, new Vector3(1, 1.45f, .85f), f.Smoke, 2.4f, .55f, true);
        }

        void Spawn(Vector3 position, Vector3 velocity, Material material, float duration, float size, bool cloud)
        {
            ref Particle p = ref particles[next];
            next = (next + 1) % particles.Length;
            p.Life = p.Duration = duration;
            p.Velocity = velocity;
            p.Size = size;
            p.Cloud = cloud;
            p.Spin = Range(-190, 190);
            p.Renderer.sharedMaterial = material;
            p.Object.SetPositionAndRotation(position, Quaternion.Euler(Noise(180)));
            p.Object.localScale = Vector3.one * size;
            p.Object.gameObject.SetActive(true);
        }

        public void Step(float dt)
        {
            for (int i = 0; i < particles.Length; i++)
            {
                ref Particle p = ref particles[i];
                if (p.Life <= 0) continue;
                p.Life -= dt;
                if (p.Life <= 0)
                {
                    p.Object.gameObject.SetActive(false);
                    continue;
                }
                p.Object.position += p.Velocity * dt;
                if (!p.Cloud) p.Velocity += Vector3.down * 6.8f * dt;
                float u = p.Life / p.Duration;
                float scale = p.Size * (p.Cloud ? Mathf.Sin(u * Mathf.PI) * (1.9f - u) : .23f + .77f * u);
                p.Object.localScale = new Vector3(scale * 1.11f, scale * (p.Cloud ? .78f : .66f), scale);
                p.Object.Rotate(p.Spin * dt, p.Spin * dt * .3f, 0);
            }
        }

        Vector3 Noise(float strength) => new(Range(-strength, strength), Range(-strength, strength), Range(-strength, strength));
        float Range(float low, float high) => Mathf.Lerp(low, high, (float)rng.NextDouble());
    }

    public sealed class Soundscape
    {
        readonly AudioSource local, coast, distant;
        readonly AudioClip pulse, impact, disable, recharge, clear, warning, test;
        readonly Foundry art;
        const int Rate = 22050;
        const string VolumeKey = "Mechatronka.masterVolume";

        public float Volume { get; private set; }

        public Soundscape(Foundry art, Vector3 station)
        {
            this.art = art;
            Volume = Mathf.Clamp01(PlayerPrefs.GetFloat(VolumeKey, 1));
            AudioListener.volume = Volume;
            local = Source("Station foley", station, 0);
            distant = Source("Contact impact", station, .55f);
            distant.maxDistance = 165;
            distant.minDistance = 21;
            coast = Source("Gulf / ambient field", station, 0);
            coast.clip = Create("Sea and cable hum", 6.4f, (t, noise, smooth) => {
                float wave = .57f + .21f * Mathf.Cos(t * Mathf.PI * 2 / 6.4f) + .14f * Mathf.Sin(t * Mathf.PI * 4 / 6.4f);
                return wave * (.19f * smooth + .032f * noise) + .027f * Mathf.Sin(2 * Mathf.PI * 40 * t);
            }, true);
            coast.loop = true;
            coast.volume = .16f;
            coast.Play();
            pulse = Create("Impulse discharge", .49f, (t, n, s) =>
                Mathf.Exp(-t * 11) * (.34f * n + .48f * Mathf.Sin(2 * Mathf.PI * (151 * t - 118 * t * t)) + .12f * s)
                + .22f * Mathf.Sin(2 * Mathf.PI * (745 * t - 610 * t * t)) * Mathf.Exp(-t * 24)
                + .16f * Mathf.Sin(2 * Mathf.PI * 1720 * t) * Mathf.Exp(-t * 75));
            impact = Create("Shield hit", .21f, (t, n, s) => Mathf.Exp(-t * 25) * (.35f * n + .5f * Mathf.Sin(t * 2470)));
            disable = Create("Drone overload", 1.09f, (t, n, s) => Mathf.Exp(-t * 5) * (.23f * n + .52f * s + .35f * Mathf.Sin(t * 296 - t * t * 116)));
            recharge = Create("Charge accepted", .52f, (t, n, s) => Mathf.Sin(Mathf.PI * t / .52f) * (.12f * s + .25f * Mathf.Sin(t * 1347 + 990 * t * t)));
            clear = Create("Status confirmed", .73f, (t, n, s) => Mathf.Exp(-t * 2.6f) *
                (.27f * Mathf.Sin(t * 1644) + (t > .18f ? .19f * Mathf.Sin((t - .18f) * 2461) : 0)));
            warning = Create("Alert", .55f, (t, n, s) => Mathf.Exp(-t * 4) * .25f * Mathf.Sin(t * 1938 + Mathf.Sin(t * 58) * .9f));
            test = Create("Volume test", .42f, (t, n, s) =>
                Mathf.Sin(Mathf.PI * t / .42f) * (.6f * Mathf.Sin(t * 2400) + .25f * Mathf.Sin(t * 3600)));
        }

        public void SetVolume(float volume)
        {
            Volume = Mathf.Clamp01(volume);
            AudioListener.volume = Volume;
            PlayerPrefs.SetFloat(VolumeKey, Volume);
        }

        public void SaveVolume() => PlayerPrefs.Save();
        public void TestVolume() => local.PlayOneShot(test, .68f);
        public void Shot() => local.PlayOneShot(pulse, .87f);
        public void Recharge() => local.PlayOneShot(recharge, .70f);
        public void Confirm() => local.PlayOneShot(clear, .64f);
        public void Warn() => local.PlayOneShot(warning, .72f);
        public void Hit(Vector3 position, bool destroyed)
        {
            distant.transform.position = position;
            distant.PlayOneShot(destroyed ? disable : impact, destroyed ? .85f : .67f);
        }

        static AudioSource Source(string name, Vector3 position, float stereo)
        {
            var source = Foundry.Node(name, null, position).gameObject.AddComponent<AudioSource>();
            source.spatialBlend = stereo;
            source.playOnAwake = false;
            return source;
        }

        AudioClip Create(string title, float duration, System.Func<float, float, float, float> generate, bool loop = false)
        {
            var clip = art.Own(AudioClip.Create(title, Mathf.RoundToInt(Rate * duration), 1, Rate, false));
            var samples = new float[clip.samples];
            var random = new System.Random(title.Length * 319);
            float smooth = 0, peak = 0;
            for (int i = 0; i < samples.Length; i++)
            {
                float t = (float)i / Rate;
                float noise = (float)(random.NextDouble() * 2 - 1);
                smooth = smooth * .94f + noise * .06f;
                float edge = Mathf.Clamp01(Mathf.Min(t * (loop ? 10 : 900), (duration - t) * 16));
                samples[i] = generate(t, noise, smooth) * edge;
                peak = Mathf.Max(peak, Mathf.Abs(samples[i]));
            }
            if (peak > 0)
                for (int i = 0; i < samples.Length; i++)
                    samples[i] *= .86f / peak;
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
