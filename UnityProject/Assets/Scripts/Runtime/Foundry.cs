using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Mechatronka
{
    public sealed class Foundry
    {
        public readonly Material Steel, Edge, Dark, Concrete, Copper, Teal, Beacon, Glass, Road, Rock, Snow, Pulse, Spark, Smoke, Water;
        readonly Mesh cube, drum;
        readonly Dictionary<string, Mesh> meshCache = new();
        readonly List<Object> generatedAssets = new();

        public Foundry()
        {
            cube = Primitive(PrimitiveType.Cube);
            drum = Lathe("Machined drum", new Vector2(-.5f, .43f), new Vector2(-.42f, .5f),
                new Vector2(.42f, .5f), new Vector2(.5f, .43f));
            Steel = Surface("Enamel / Deep petrol", 0x24404a, .52f, .43f);
            Edge = Surface("Machined aluminum", 0x7c9a9f, .56f, .6f);
            Dark = Surface("Black anodized aluminum", 0x101a25, .35f, .38f);
            Concrete = Surface("Weathered aggregate", 0x677983, .07f, .21f, true);
            Copper = Surface("Oxide orange", 0xb35939, .4f, .5f);
            Teal = Surface("Signal / Aqua", 0x46e3ec, 0, .45f, emission: 1.35f);
            Beacon = Surface("Signal / Amber", 0xffaa52, 0, .42f, emission: 1.35f);
            Glass = Surface("Blue optical glass", 0x214e71, .64f, .87f);
            Road = Surface("Asphalt", 0x29353e, .02f, .21f, true);
            Rock = Surface("Coast basalt", 0x465459, .04f, .19f, true);
            Snow = Surface("Weathered mineral", 0x8096a4, .04f, .23f, true);
            Pulse = Surface("Impulse cyan", 0x74f7ff, 0, .5f, emission: 2.25f);
            Spark = Surface("Impulse amber", 0xff683b, 0, .4f, emission: 1.7f);
            Smoke = Surface("Ash", 0x747687, 0, .1f);
            Water = Own(new Material(Resources.Load<Shader>("Visuals/Water")) { name = "Choppy coastal water" });
        }

        internal T Own<T>(T asset) where T : Object
        {
            generatedAssets.Add(asset);
            return asset;
        }

        internal void Release()
        {
            foreach (var asset in generatedAssets) Object.Destroy(asset);
            generatedAssets.Clear();
        }

        public static Color Hex(int rgb, float a = 1) => new(
            ((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, a);

        Material Surface(string name, int hex, float metal, float gloss, bool grit = false, float emission = 0)
        {
            var shader = Resources.Load<Shader>("Visuals/Alloy");
            var color = Hex(hex);
            var material = new Material(shader) { name = name, color = color, enableInstancing = true };
            material.SetFloat("_Grit", grit ? 1 : 0);
            material.SetFloat("_Metallic", metal);
            material.SetFloat("_Glossiness", gloss);
            if (emission > 0)
            {
                material.SetColor("_EmissionColor", color * emission);
            }
            return Own(material);
        }

        public static Transform Node(string name, Transform parent, Vector3 position)
        {
            var node = new GameObject(name).transform;
            if (parent) node.SetParent(parent, false);
            node.localPosition = position;
            return node;
        }

        static Mesh Primitive(PrimitiveType type)
        {
            var obj = GameObject.CreatePrimitive(type);
            var mesh = obj.GetComponent<MeshFilter>().sharedMesh;
            obj.SetActive(false);
            Object.Destroy(obj);
            return mesh;
        }

        public Transform Part(string name, Transform parent, Mesh mesh, Material material, Vector3 position, Vector3 scale)
        {
            var node = Node(name, parent, position);
            node.localScale = scale;
            node.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            node.gameObject.AddComponent<MeshRenderer>().sharedMaterial = material;
            return node;
        }

        public Transform Box(string name, Transform parent, Material material, Vector3 position, Vector3 scale) =>
            Part(name, parent, cube, material, position, scale);

        public Transform Drum(string name, Transform parent, Material material, Vector3 position, Vector3 scale) =>
            Part(name, parent, drum, material, position, scale);

        public void Bar(Transform parent, Material material, Vector3 from, Vector3 to, float width, bool round = false)
        {
            var diff = to - from;
            var part = round ? Drum("Tube", parent, material, (from + to) / 2, new Vector3(width, diff.magnitude, width))
                : Box("Brace", parent, material, (from + to) / 2, new Vector3(width, diff.magnitude, width));
            part.localRotation = Quaternion.FromToRotation(Vector3.up, diff.normalized);
        }

        public Mesh Lathe(string name, params Vector2[] profile)
        {
            if (meshCache.TryGetValue(name, out var cached)) return cached;
            var vertices = new List<Vector3>();
            var indices = new List<int>();
            const int sides = 32;
            for (int ring = 0; ring < profile.Length; ring++)
            for (int side = 0; side < sides; side++)
            {
                float theta = side * Mathf.PI * 2 / sides;
                vertices.Add(new Vector3(Mathf.Cos(theta) * profile[ring].y, profile[ring].x, Mathf.Sin(theta) * profile[ring].y));
                if (ring == 0) continue;
                int low = (ring - 1) * sides + side;
                int next = (ring - 1) * sides + (side + 1) % sides;
                indices.AddRange(new[] { low, low + sides, next, next, low + sides, next + sides });
            }
            int bottom = vertices.Count;
            vertices.Add(new Vector3(0, profile[0].x, 0));
            vertices.Add(new Vector3(0, profile[^1].x, 0));
            for (int side = 0; side < sides; side++)
            {
                int next = (side + 1) % sides;
                int top = (profile.Length - 1) * sides;
                indices.AddRange(new[] { bottom, side, next, bottom + 1, top + next, top + side });
            }
            return SaveMesh(name, vertices, indices);
        }

        public Mesh Prism(string name, Vector2[] polygon, float thickness)
        {
            if (meshCache.TryGetValue(name, out var cached)) return cached;
            var vertices = new List<Vector3>();
            var indices = new List<int>();
            float signed = 0;
            for (int i = 0; i < polygon.Length; i++)
            {
                Vector2 a = polygon[i], b = polygon[(i + 1) % polygon.Length];
                signed += a.x * b.y - b.x * a.y;
            }
            if (signed > 0) System.Array.Reverse(polygon);
            foreach (float level in new[] { -thickness / 2, thickness / 2 })
            foreach (var p in polygon) vertices.Add(new Vector3(p.x, level, p.y));
            int n = polygon.Length;
            for (int i = 1; i < n - 1; i++)
                indices.AddRange(new[] { 0, i + 1, i, n, n + i, n + i + 1 });
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                indices.AddRange(new[] { i, j, i + n, i + n, j, j + n });
            }
            return SaveMesh(name, vertices, indices);
        }

        Mesh SaveMesh(string name, List<Vector3> vertices, List<int> triangles)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            meshCache.Add(name, mesh);
            return Own(mesh);
        }

        public void Combine(Transform parent, bool castShadows = true)
        {
            var byMaterial = new Dictionary<Material, List<CombineInstance>>();
            foreach (var filter in parent.GetComponentsInChildren<MeshFilter>())
            {
                var mesh = filter.sharedMesh;
                if (filter.transform == parent || !mesh || !mesh.isReadable) continue;
                var renderer = filter.GetComponent<MeshRenderer>();
                if (!renderer || !renderer.enabled) continue;
                var surfaces = renderer.sharedMaterials;
                for (int submesh = 0; submesh < mesh.subMeshCount; submesh++)
                {
                    var material = submesh < surfaces.Length ? surfaces[submesh] : Steel;
                    if (!material) material = Steel;
                    if (!byMaterial.TryGetValue(material, out var list))
                        byMaterial.Add(material, list = new List<CombineInstance>());
                    list.Add(new CombineInstance {
                        mesh = mesh, subMeshIndex = submesh,
                        transform = parent.worldToLocalMatrix * filter.transform.localToWorldMatrix
                    });
                }
                filter.gameObject.SetActive(false);
                Object.Destroy(filter.gameObject);
            }
            foreach (var group in byMaterial)
            {
                var mesh = new Mesh { name = parent.name + " / " + group.Key.name, indexFormat = IndexFormat.UInt32 };
                Own(mesh);
                mesh.CombineMeshes(group.Value.ToArray());
                var part = Part(group.Key.name, parent, mesh, group.Key, Vector3.zero, Vector3.one);
                var renderer = part.GetComponent<MeshRenderer>();
                renderer.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                renderer.lightProbeUsage = LightProbeUsage.Off;
            }
        }
    }
}
