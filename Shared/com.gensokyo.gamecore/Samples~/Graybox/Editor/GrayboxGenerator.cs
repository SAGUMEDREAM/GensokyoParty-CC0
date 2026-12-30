// SPDX-License-Identifier: CC0-1.0
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GP.BoardAuthoring;
using GP.Domain;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GP.Graybox
{
    public static class GrayboxGenerator
    {
        private const string SuggestedOutput = "Assets/GensokyoPartyM0Graybox";

        [MenuItem("Gensokyo Party/M0/Generate Graybox Scene")]
        public static void Generate()
        {
            string output = AssetDatabase.GenerateUniqueAssetPath(SuggestedOutput);
            if (Directory.Exists(output) || AssetDatabase.IsValidFolder(output))
                throw new InvalidOperationException($"Output already exists: {output}");
            string layoutPath = AssetDatabase.FindAssets("graybox-layout t:TextAsset", new[] { "Assets" })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Single(path => path.EndsWith("/graybox-layout.json", StringComparison.Ordinal));
            Layout data = BoardFixture.ReadJson<Layout>(layoutPath);
            BoardGraph board = BoardFixture.ReadBoard();
            var regionByNode = data.regions.SelectMany(region => region.nodes.Select(node => (node, region)))
                .ToDictionary(item => item.node, item => item.region, StringComparer.Ordinal);
            if (board.NodeIds.Count != 24 || data.regions.Length != 8 || regionByNode.Count != 16 ||
                regionByNode.Keys.Any(node => !board.NodeIds.Contains(node)) || data.regions.Sum(region => region.props) != 30 ||
                data.seats.Length != 6 || data.seats.Select(seat => seat.id).Distinct(StringComparer.Ordinal).Count() != 6)
                throw new FormatException("Graybox layout does not match M0 board and seat counts.");
            foreach (string color in data.regions.Select(region => region.color).Concat(data.seats.Select(seat => seat.color)))
                ReadColor(color);

            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null)
                throw new InvalidOperationException("The project's existing URP Lit shader is required.");
            string outputGuid = AssetDatabase.CreateFolder("Assets", Path.GetFileName(output));
            if (AssetDatabase.GUIDToAssetPath(outputGuid) != output)
                throw new InvalidOperationException($"Could not create output folder {output}.");

            Scene previous = SceneManager.GetActiveScene();
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            try
            {
                SceneManager.SetActiveScene(scene);
                var root = new GameObject("M0 Graybox").transform;
                var anchors = Group(root, "Nodes");
                var routes = Group(root, "Routes");
                var regions = Group(root, "Regions");
                var seats = Group(root, "2D Seats");
                Material ground = CreateMaterial(output, lit, "Terrain", new Color(0.25f, 0.34f, 0.29f));
                Material neutral = CreateMaterial(output, lit, "Landmark Tile", new Color(0.88f, 0.83f, 0.64f));
                Material road = CreateMaterial(output, lit, "Main Road", new Color(0.45f, 0.48f, 0.43f));
                Material shortcut = CreateMaterial(output, lit, "Shortcut", new Color(0.28f, 0.71f, 0.85f));
                var palette = data.regions.ToDictionary(region => region.id,
                    region => CreateMaterial(output, lit, region.id, ReadColor(region.color)), StringComparer.Ordinal);

                Primitive(root, "Board Ground", PrimitiveType.Cube, new Vector3(0, -0.28f, 0),
                    new Vector3(14.5f, 0.5f, 14.5f), ground);
                var positions = new Dictionary<string, Vector3>(StringComparer.Ordinal);
                for (int index = 0; index < board.NodeIds.Count; index++)
                {
                    string id = board.NodeIds[index];
                    Vector3 position = Perimeter(index);
                    positions.Add(id, position);
                    Material material = regionByNode.TryGetValue(id, out Region region) ? palette[region.id] : neutral;
                    Primitive(anchors, id, PrimitiveType.Cylinder, position + Vector3.up * 0.09f,
                        new Vector3(1.12f, 0.09f, 1.12f), material, keepCollider: true);
                }
                foreach (BoardEdge edge in board.Edges)
                {
                    Vector3 from = positions[edge.FromNodeId];
                    Vector3 to = positions[edge.ToNodeId];
                    var edgeGroup = Group(routes, edge.Id);
                    if (edge.Kind == EdgeKind.Main)
                        Segment(edgeGroup, "Road", from, to, 0.34f, road);
                    else
                    {
                        Vector3 bend = (from + to) * 0.36f;
                        Segment(edgeGroup, "From", from, bend, 0.18f, shortcut);
                        Segment(edgeGroup, "To", bend, to, 0.18f, shortcut);
                        Vector3 arrow = Vector3.Lerp(bend, to, 0.72f);
                        Vector3 reverse = (bend - to).normalized;
                        Vector3 flank = Vector3.Cross(reverse, Vector3.up) * 0.24f;
                        Segment(edgeGroup, "Arrow Left", arrow, arrow + reverse * 0.35f + flank, 0.13f, shortcut);
                        Segment(edgeGroup, "Arrow Right", arrow, arrow + reverse * 0.35f - flank, 0.13f, shortcut);
                    }
                }

                foreach (Region region in data.regions)
                {
                    var group = Group(regions, region.id);
                    for (int i = 0; i < region.props; i++)
                    {
                        float height = 0.45f + (i * 0.16f);
                        Vector3 position = new Vector3(region.x + (i % 2 - 0.5f) * 0.82f, height / 2,
                            region.z + (i / 2 - 0.5f) * 0.82f);
                        Primitive(group, $"Prop {i + 1}", i == 0 ? PrimitiveType.Cylinder : PrimitiveType.Cube,
                            position, new Vector3(0.64f, i == 0 ? height / 2 : height, 0.64f), palette[region.id]);
                    }
                }

                Camera camera = Group(root, "Board Camera").gameObject.AddComponent<Camera>();
                camera.orthographic = true;
                camera.orthographicSize = 9;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(0.10f, 0.16f, 0.17f);
                camera.transform.SetPositionAndRotation(new Vector3(0, 15, -17), Quaternion.Euler(41.42f, 0, 0));
                camera.gameObject.tag = "MainCamera";
                Light light = Group(root, "Key Light").gameObject.AddComponent<Light>();
                light.type = LightType.Directional;
                light.intensity = 1.3f;
                light.transform.rotation = Quaternion.Euler(47, -28, 0);

                for (int i = 0; i < data.seats.Length; i++)
                {
                    Seat seat = data.seats[i];
                    var token = Group(seats, seat.id);
                    token.SetPositionAndRotation(new Vector3((i - 2.5f) * 1.22f, 0.92f, 0.4f), camera.transform.rotation);
                    token.gameObject.AddComponent<SpriteRenderer>().sprite = CreateSprite(output, seat);
                }

                if (!EditorSceneManager.SaveScene(scene, output + "/M0Graybox.unity"))
                    throw new InvalidOperationException($"Could not save scene under {output}.");
                Debug.Log($"Saved M0 graybox under {output}.");
            }
            finally
            {
                if (previous.IsValid() && previous.isLoaded)
                    SceneManager.SetActiveScene(previous);
            }
        }

        private static Transform Group(Transform parent, string name)
        {
            var group = new GameObject(name).transform;
            group.SetParent(parent, false);
            return group;
        }

        private static Material CreateMaterial(string output, Shader shader, string name, Color color)
        {
            var material = new Material(shader) { name = name, color = color };
            AssetDatabase.CreateAsset(material, $"{output}/{name}.mat");
            return material;
        }

        private static GameObject Primitive(Transform parent, string name, PrimitiveType type, Vector3 position,
            Vector3 size, Material material, bool keepCollider = false)
        {
            GameObject item = GameObject.CreatePrimitive(type);
            item.name = name;
            item.transform.SetParent(parent, false);
            item.transform.localPosition = position;
            item.transform.localScale = size;
            item.GetComponent<Renderer>().sharedMaterial = material;
            if (!keepCollider)
                UnityEngine.Object.DestroyImmediate(item.GetComponent<Collider>());
            return item;
        }

        private static void Segment(Transform parent, string name, Vector3 from, Vector3 to, float width, Material material)
        {
            Vector3 direction = to - from;
            GameObject segment = Primitive(parent, name, PrimitiveType.Cube, (from + to) / 2,
                new Vector3(width, 0.026f, direction.magnitude), material);
            segment.transform.rotation = Quaternion.LookRotation(direction);
        }

        private static Vector3 Perimeter(int index)
        {
            int step = index % 6 * 2;
            switch (index / 6)
            {
                case 0: return new Vector3(-6 + step, 0, -6);
                case 1: return new Vector3(6, 0, -6 + step);
                case 2: return new Vector3(6 - step, 0, 6);
                default: return new Vector3(-6, 0, 6 - step);
            }
        }

        private static Sprite CreateSprite(string output, Seat seat)
        {
            const int size = 32;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
                { name = seat.id + " Texture", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            Color32 accent = ReadColor(seat.color);
            Color32 ink = new Color32(40, 31, 43, 255);
            Color32 face = new Color32(255, 222, 181, 255);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int head = (x - 16) * (x - 16) + (y - 21) * (y - 21);
                    int torso = (x - 16) * (x - 16) + (y - 8) * (y - 8);
                    Color32 shade = default;
                    if (torso <= 49) shade = torso >= 36 ? ink : accent;
                    if (head <= 81) shade = head >= 65 ? ink : y >= 24 ? accent : face;
                    if ((x == 13 || x == 19) && (y == 20 || y == 21)) shade = ink;
                    pixels[y * size + x] = shade;
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            AssetDatabase.CreateAsset(texture, $"{output}/{seat.id}.asset");
            Sprite sprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 20);
            sprite.name = seat.id;
            AssetDatabase.AddObjectToAsset(sprite, texture);
            EditorUtility.SetDirty(texture);
            AssetDatabase.SaveAssetIfDirty(texture);
            return sprite;
        }

        private static Color ReadColor(string hex) =>
            ColorUtility.TryParseHtmlString(hex, out Color color) ? color : throw new FormatException($"Invalid color: {hex}");

        [Serializable]
        private sealed class Layout
        {
            public Region[] regions = Array.Empty<Region>();
            public Seat[] seats = Array.Empty<Seat>();
        }

        [Serializable]
        private sealed class Region
        {
            public string id = "";
            public string[] nodes = Array.Empty<string>();
            public float x = 0;
            public float z = 0;
            public int props = 0;
            public string color = "";
        }

        [Serializable]
        private sealed class Seat
        {
            public string id = "";
            public string color = "";
        }
    }
}
