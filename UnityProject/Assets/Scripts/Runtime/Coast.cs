using UnityEngine;
using UnityEngine.Rendering;
using System;

namespace Mechatronka
{
    public sealed class Coast
    {
        public static readonly Vector3 EmitterLocation = new(0, 1.05f, 0);
        public static readonly Vector3 OperatorLocation = new(0, 3.65f, -4.65f);
        readonly Foundry f;
        readonly Transform root;
        readonly System.Random random = new(615);
        readonly Transform radar;
        readonly Transform wind;
        Material sky;

        public Coast(Foundry foundry)
        {
            f = foundry;
            root = Foundry.Node("Kite Cape / district 07", null, Vector3.zero);
            Lighting();
            Terrain();
            Platform();
            Hangar(new(-23, -.25f, 19), -14, "07");
            Hangar(new(29, -.25f, 12), 17, "02");
            Hangar(new(38, -1.05f, -23), 0, "03");
            Tower(new(22, -.36f, 35), 17);
            Tower(new(-27, -.2f, -11), 11);
            radar = Radar(new(-35, -.2f, 29));
            wind = WindDisplay(new(12, 0, 22));
            for (int i = 0; i < 8; i++)
            {
                float x = (i % 4 - 1.5f) * 1.75f;
                float z = i < 4 ? 0 : 2.85f;
                Cargo(new Vector3(12 + x, .02f, -7 + z), i % 3 == 0 ? f.Copper : f.Steel, i % 2 == 0);
            }
        }

        void Lighting()
        {
            sky = f.Own(new Material(Resources.Load<Shader>("Visuals/CoastalSky")));
            RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Foundry.Hex(0x96b3d7);
            RenderSettings.ambientEquatorColor = Foundry.Hex(0x647e94);
            RenderSettings.ambientGroundColor = Foundry.Hex(0x4d4c5b);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = Foundry.Hex(0x849bb1);
            RenderSettings.fogDensity = .0028f;
            var sun = Foundry.Node("Last light", root, Vector3.zero).gameObject.AddComponent<Light>();
            Vector3 sunlight = new Vector3(-.46f, .16f, .87f).normalized;
            sun.transform.rotation = Quaternion.LookRotation(-sunlight);
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = .75f;
            sun.color = Foundry.Hex(0xffc695);
            sun.intensity = 1.4f;
            RenderSettings.sun = sun;
            sky.SetVector("_SunDirection", sunlight);
            QualitySettings.shadowDistance = 62;
            QualitySettings.shadowCascades = 2;
            QualitySettings.antiAliasing = 4;
        }

        void Terrain()
        {
            f.Box("Sea / animated wave field", root, f.Water, new(0, -9, 0), new(2600, 1, 2600))
                .GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            var coast = Foundry.Node("Volcanic headland", root, new(0, -5, 0));
            var shelf = f.Prism("Headland outline", new Vector2[] {
                new(-64,-67),new(-73,11),new(-55,40),new(-36,56),new(-3,52),new(23,56),new(58,36),new(65,-12),new(88,-64)
            }, 8);
            f.Part("Cliff footprint", coast, shelf, f.Rock, Vector3.zero, Vector3.one);
            f.Part("Station plateau", coast, shelf, f.Concrete, new(0, .78f, 0), new(.905f, 1, .9f));
            for (int i = 0; i < 83; i++)
            {
                float a = i * 2 * Mathf.PI / 83;
                var direction = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
                var pos = new Vector3(direction.x * 55, -1 + Range(-5, 3), direction.z * 48 - 4);
                var ridge = f.Drum("Lava column", coast, i % 6 == 0 ? f.Snow : f.Rock, pos,
                    new(Range(2.5f, 7), Range(2, 9), Range(2.5f, 8)));
                ridge.localRotation = Quaternion.Euler(Range(-28, 28), Range(0, 360), Range(-28, 28));
            }
            f.Combine(coast);
            for (int sector = 0; sector < 11; sector++)
            {
                float heading = -153 + sector * 28;
                Vector3 center = Quaternion.Euler(0, heading, 0) * new Vector3(0, -12, Range(210, 735));
                var mass = Foundry.Node("Island ridge " + sector, root, center);
                if (Mathf.Abs(heading) < 14) continue;
                for (int m = 0; m < 6; m++)
                {
                    var mountain = f.Part("Fast erosion ridge", mass, Mountain((sector + m) % 5), m % 3 == 0 ? f.Snow : f.Rock,
                        new((m - 2.5f) * Range(28, 51), -9, Range(-46, 48)), new(Range(31, 78), Range(24, 112), Range(41, 112)));
                    mountain.localRotation = Quaternion.Euler(0, Range(0, 360), 0);
                }
                f.Combine(mass, false);
            }
        }

        readonly Mesh[] mountainMeshes = new Mesh[5];
        Mesh Mountain(int type)
        {
            if (mountainMeshes[type]) return mountainMeshes[type];
            const int count = 17;
            const int rings = 5;
            var positions = new Vector3[count * rings + 1];
            var faces = new int[count * (rings - 1) * 6 + count * 3];
            var randomPath = new System.Random(947 + type);
            for (int ring = 0; ring < rings; ring++)
            for (int i = 0; i < count; i++)
            {
                float a = i * Mathf.PI * 2 / count;
                float radius = new[] { 1.2f, .92f, .62f, .37f, .14f }[ring] * (.76f + (float)randomPath.NextDouble() * .4f);
                float height = ring == 0 ? 0 : (ring + (float)randomPath.NextDouble() * .85f) / rings;
                positions[ring * count + i] = new Vector3(Mathf.Cos(a) * radius + ring * .037f, height, Mathf.Sin(a) * radius);
            }
            positions[^1] = new Vector3(.24f, 1, -.018f);
            int cursor = 0;
            for (int ring = 0; ring < rings; ring++)
            for (int i = 0; i < count; i++)
            {
                int here = i + ring * count, next = (i + 1) % count + ring * count;
                faces[cursor++] = here;
                faces[cursor++] = ring == rings - 1 ? positions.Length - 1 : here + count;
                faces[cursor++] = next;
                if (ring == rings - 1) continue;
                faces[cursor++] = next;
                faces[cursor++] = here + count;
                faces[cursor++] = next + count;
            }
            var mesh = f.Own(new Mesh { name = "Basalt summit " + type, vertices = positions, triangles = faces });
            mesh.RecalculateNormals();
            mountainMeshes[type] = mesh;
            return mesh;
        }

        void Platform()
        {
            var platform = Foundry.Node("Operator terrace and lighting", root, Vector3.zero);
            f.Drum("Generator terrace", platform, f.Concrete, new(0, .22f, 0), new(22, 1.64f, 20));
            f.Drum("Fire resistant decking", platform, f.Steel, new(0, .95f, 0), new(20.5f, .21f, 18.7f));
            f.Drum("Transfer zone", platform, f.Road, new(0, 1.05f, 0), new(12.5f, .065f, 12.5f));
            f.Box("Emergency stairs", platform, f.Concrete, new(0, .08f, -10.2f), new(6, .95f, 3.4f));
            for (int i = 0; i < 4; i++)
                f.Box("Stair tread", platform, f.Edge, new(0, .22f + .22f * i, -11.3f + .45f * i), new(6.4f, .11f, .52f));
            for (int i = 0; i < 36; i++)
            {
                float a = i * 10;
                var quaternion = Quaternion.Euler(0, a, 0);
                var marker = f.Box("Deck signal", platform, i % 4 == 0 ? f.Teal : f.Copper,
                    quaternion * new Vector3(0, 1.09f, 6.1f), new(i % 4 == 0 ? .55f : .36f, .025f, .14f));
                marker.localRotation = quaternion;
                if (i <= 12 || i >= 24) continue;
                marker = f.Box("Barrier post", platform, f.Dark, quaternion * new Vector3(0, 1.61f, 9), new(.12f, 1.1f, .13f));
                marker.localRotation = quaternion;
                marker = f.Box("Barrier light", platform, f.Beacon, quaternion * new Vector3(0, 2.16f, 9), new(.18f, .075f, .17f));
                marker.localRotation = quaternion;
            }
            for (int i = 0; i < 22; i++)
            {
                float z = 11 + 1.4f * i;
                f.Box("Access road", platform, f.Road, new(0, -.14f, z), new(11, .28f, 1.4f));
                if (i % 2 == 0) f.Box("Road marking", platform, f.Edge, new(0, .014f, z), new(.12f, .025f, .95f));
                foreach (int side in new[] { -1, 1 })
                    f.Box("Threshold light", platform, f.Teal, new(side * 5.25f, .06f, z), new(.12f, .07f, .21f));
            }
            f.Combine(platform);
        }

        void Hangar(Vector3 position, float yaw, string code)
        {
            var bay = Foundry.Node("Maintenance hangar " + code, root, position);
            bay.localRotation = Quaternion.Euler(0, yaw, 0);
            f.Box("Foundation", bay, f.Concrete, new(0, .25f, 0), new(15.5f, .5f, 14.5f));
            f.Box("Body", bay, f.Steel, new(0, 2.65f, 0), new(14, 4.8f, 13));
            f.Box("Operator entrance", bay, f.Dark, new(0, 2.36f, -6.52f), new(8.95f, 3.65f, .15f));
            for (int i = 0; i < 20; i++)
                f.Box("Door louver", bay, i % 5 == 0 ? f.Edge : f.Steel, new(0, .68f + i * .175f, -6.62f), new(8.8f, .039f, .06f));
            foreach (int side in new[] { -1, 1 })
            {
                f.Box("Service corridor", bay, f.Dark, new(side * 7.6f, 1.25f, -.5f), new(1.4f, 2.5f, 8));
                f.Box("Roof slab", bay, f.Concrete, new(side * 3.6f, 5.77f, 0), new(7.7f, .25f, 13.7f)).localRotation = Quaternion.Euler(0, 0, -side * 11);
                f.Box("Recessed warning band", bay, f.Copper, new(side * 5.23f, 3.83f, -6.58f), new(.99f, .17f, .14f));
                f.Box("Entrance light", bay, f.Teal, new(side * 5.27f, 1.09f, -6.62f), new(1.3f, .085f, .105f));
                for (int i = 0; i < 10; i++)
                    f.Box("Vertical siding", bay, i % 3 == 0 ? f.Edge : f.Dark, new(side * 7.04f, 2.7f, -6.3f + i * 1.36f), new(.09f, 4.4f, .074f));
            }
            f.Box("Fascia", bay, f.Edge, new(0, 4.6f, -6.6f), new(14.25f, .3f, .23f));
            var label = Foundry.Node("Bay number", bay, new(5.2f, 2.7f, -6.64f)).gameObject.AddComponent<TextMesh>();
            label.text = code;
            label.fontSize = 90;
            label.characterSize = .23f;
            label.anchor = TextAnchor.MiddleCenter;
            label.color = Foundry.Hex(0x9ac5ca);
            f.Combine(bay);
        }

        void Tower(Vector3 position, float height)
        {
            var tower = Foundry.Node("Signal tower", root, position);
            foreach (int x in new[] { -1, 1 })
            foreach (int z in new[] { -1, 1 })
            {
                f.Bar(tower, f.Dark, new(x * 1.8f, 0, z * 1.8f), new(x * .52f, height, z * .52f), .18f);
                for (int i = 0; i < 5; i++)
                {
                    float y = height * i / 5, next = height * (i + 1) / 5;
                    float r = 1.8f - i * .256f, s = r - .256f;
                    f.Bar(tower, f.Steel, new(x * r, y, z * r), new(-x * s, next, z * s), .075f);
                    f.Bar(tower, f.Edge, new(x * s, next, z * s), new(x * s, next, -z * s), .095f);
                }
            }
            f.Box("Light platform", tower, f.Steel, new(0, height, 0), new(3.7f, .3f, 3.7f));
            f.Box("Operators shelter", tower, f.Glass, new(0, height + .8f, 0), new(2.9f, 1.45f, 2.8f));
            f.Box("Roof", tower, f.Dark, new(0, height + 1.62f, 0), new(3.45f, .3f, 3.45f));
            f.Bar(tower, f.Edge, new(0, height + 1.6f, 0), new(0, height + 4, 0), .085f);
            f.Drum("Marker", tower, f.Beacon, new(0, height + 4.04f, 0), new(.28f, .2f, .28f));
            f.Box("Floodlight", tower, f.Teal, new(0, height - .46f, -1.83f), new(1.1f, .28f, .11f));
            f.Combine(tower);
        }

        Transform Radar(Vector3 position)
        {
            var pedestal = Foundry.Node("Coastal communications", root, position);
            f.Drum("Aggregate base", pedestal, f.Concrete, new(0, .65f, 0), new(7, 1.4f, 7));
            f.Drum("Azimuth housing", pedestal, f.Steel, new(0, 2.33f, 0), new(3, 2.85f, 3));
            f.Drum("Azimuth collar", pedestal, f.Edge, new(0, 3.7f, 0), new(3.5f, .4f, 3.5f));
            f.Combine(pedestal);
            var turn = Foundry.Node("Slow antenna turntable", pedestal, new(0, 4, 0));
            f.Box("Feed enclosure", turn, f.Copper, new(0, 1, .49f), new(1.2f, 1.75f, .86f));
            f.Box("Phased array", turn, f.Dark, new(0, 2.57f, 0), new(6.6f, 3.75f, .42f));
            for (int y = 0; y < 7; y++)
            for (int x = 0; x < 13; x++)
                f.Box("Array tile", turn, (x + y) % 9 == 0 ? f.Teal : f.Steel,
                    new((x - 6) * .47f, 1.1f + y * .48f, -.28f), new(.39f, .4f, .14f));
            f.Box("Light rail", turn, f.Beacon, new(0, 4.4f, -.28f), new(3.1f, .08f, .12f));
            f.Combine(turn);
            return turn;
        }

        Transform WindDisplay(Vector3 position)
        {
            var pole = Foundry.Node("Wind gauge", root, position);
            f.Drum("Mast", pole, f.Edge, new(0, 2.9f, 0), new(.18f, 5.8f, .18f));
            var pivot = Foundry.Node("Rotor", pole, new(0, 5.78f, 0));
            for (int i = 0; i < 3; i++)
            {
                var arm = Quaternion.Euler(0, 120 * i, 0) * Vector3.forward;
                f.Bar(pivot, f.Edge, Vector3.zero, arm * .74f, .065f);
                f.Drum("Cup", pivot, f.Copper, arm * .74f, new(.34f, .17f, .34f));
            }
            return pivot;
        }

        void Cargo(Vector3 position, Material accent, bool rotate)
        {
            var load = Foundry.Node("Reinforced field container", root, position);
            if (rotate) load.localRotation = Quaternion.Euler(0, 90, 0);
            f.Box("Cargo shell", load, accent, new(0, .66f, 0), new(1.42f, 1.35f, 1.69f));
            foreach (float side in new[] { -1f, 1f })
                f.Box("Rail", load, f.Dark, new(side * .71f, .71f, 0), new(.095f, 1.42f, 1.72f));
            f.Box("Latch", load, f.Edge, new(0, .72f, -.87f), new(.38f, .21f, .06f));
            f.Combine(load);
        }

        public void Animate(float dt)
        {
            radar.Rotate(0, 9 * dt, 0);
            wind.Rotate(0, 94 * dt, 0);
        }

        float Range(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());
    }
}
