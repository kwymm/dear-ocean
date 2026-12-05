using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DearOcean.EditorTools
{
    // Item pictures for the bag and the collection (the picked pop-up mockups show the items themselves, 2026-12-05):
    // each catalog item's finished model photographed once in the editor, saved as Resources/Thumbs/<id>.png.
    // Swimmers from the side (head to the right), the rest a little from above and to the side, as they sit in a tank.
    // The background is made transparent by shooting twice, on black and on white: alpha = 1 - (white - black).
    public static class ItemThumbnails
    {
        const int Size = 256;
        const string Dir = "Assets/_Game/Resources/Thumbs";
        // models that read better from elsewhere: the seahorse's side faces Z, a manta is a flat shape seen from above
        static readonly Dictionary<string, Vector3> Views = new Dictionary<string, Vector3>
        {
            ["other_seahorse"] = new Vector3(0.3f, 0.2f, 1f),
            ["fish_manta"] = new Vector3(0.7f, 1.3f, 0.4f),
        };

        [MenuItem("Dear Ocean/Item Thumbnails")]
        public static void Bake()
        {
            var config = RewardConfig.Parse(Resources.Load<TextAsset>("RewardConfig").text);
            var catalog = ItemCatalog.Parse(Resources.Load<TextAsset>("ItemCatalog").text, config);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.86f, 0.88f, 0.94f);
            RenderSettings.ambientEquatorColor = new Color(0.72f, 0.70f, 0.67f);
            RenderSettings.ambientGroundColor = new Color(0.42f, 0.38f, 0.34f);
            var key = new GameObject("Key").AddComponent<Light>();
            key.type = LightType.Directional;
            key.intensity = 1.5f;
            key.color = new Color(1f, 0.96f, 0.9f);
            var rim = new GameObject("Rim").AddComponent<Light>();
            rim.type = LightType.Directional;
            rim.intensity = 0.5f;
            rim.color = new Color(0.85f, 0.9f, 1f);

            var cam = new GameObject("Camera").AddComponent<Camera>();
            cam.orthographic = true;
            cam.allowHDR = false;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.nearClipPlane = 0.01f;
            cam.farClipPlane = 100f;
            var data = cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = false;
            data.renderShadows = false;
            var rt = new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 8 };
            cam.targetTexture = rt;

            Directory.CreateDirectory(Dir);
            int done = 0;
            foreach (var t in catalog.templates)
            {
                var prefab = ModelLibrary.Get(t.id);
                if (!prefab) { Debug.LogWarning($"[Thumbs] no model for {t.id}"); continue; }
                var root = new GameObject(t.id);
                ModelLibrary.Attach(prefab, root.transform, 1f, false, false, null);
                var b = Box(root);
                // swimmers face +Z: seen from +X their head is on the right; floor items face +Z (a tank turns them to the glass)
                var dir = (Views.TryGetValue(t.id, out var v) ? v : t.IsSwimmer ? new Vector3(1f, 0.28f, 0.32f) : new Vector3(0.5f, 0.55f, 1f)).normalized;
                cam.transform.position = b.center + dir * 20f;
                cam.transform.LookAt(b.center);
                // key light from above, a little left of the camera; a cool rim from behind
                key.transform.rotation = Quaternion.LookRotation(-(dir + Vector3.up * 1.2f - cam.transform.right * 0.6f));
                rim.transform.rotation = Quaternion.LookRotation(new Vector3(dir.x, -0.6f, dir.z));
                Frame(cam, b);
                var black = Shoot(cam, rt, Color.black);
                var white = Shoot(cam, rt, Color.white);
                var png = Combine(black, white);
                File.WriteAllBytes($"{Dir}/{t.id}.png", png.EncodeToPNG());
                Object.DestroyImmediate(black);
                Object.DestroyImmediate(white);
                Object.DestroyImmediate(png);
                Object.DestroyImmediate(root);
                done++;
            }
            cam.targetTexture = null;
            rt.Release();
            AssetDatabase.Refresh();
            foreach (var t in catalog.templates)
            {
                var im = AssetImporter.GetAtPath($"{Dir}/{t.id}.png") as TextureImporter;
                if (!im) continue;
                im.textureType = TextureImporterType.Sprite;
                im.alphaIsTransparency = true;
                im.mipmapEnabled = false;
                im.maxTextureSize = Size;
                im.SaveAndReimport();
            }
            Debug.Log($"[Thumbs] {done}/{catalog.templates.Count} item pictures in {Dir}");
        }

        static Bounds Box(GameObject root)
        {
            // the meshes themselves, as ModelLibrary.Attach measures them: a skinned renderer's bounds are padded for its motion
            Bounds? box = null;
            foreach (var r in root.GetComponentsInChildren<Renderer>())
            {
                var mesh = r is SkinnedMeshRenderer s ? s.sharedMesh : r.GetComponent<MeshFilter>()?.sharedMesh;
                if (!mesh) continue;
                var m = r.transform.localToWorldMatrix;
                var mb = mesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var p = m.MultiplyPoint3x4(mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1)));
                    if (box is Bounds bb) { bb.Encapsulate(p); box = bb; } else box = new Bounds(p, Vector3.zero);
                }
            }
            return box ?? new Bounds(Vector3.zero, Vector3.one);
        }

        // orthographic size from the box's eight corners as the camera sees them, centred, with a small margin
        static void Frame(Camera cam, Bounds b)
        {
            var tr = cam.transform;
            Vector2 min = Vector2.positiveInfinity, max = Vector2.negativeInfinity;
            for (int i = 0; i < 8; i++)
            {
                var c = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1));
                var v = tr.InverseTransformPoint(c);
                min = Vector2.Min(min, v);
                max = Vector2.Max(max, v);
            }
            var mid = (min + max) / 2;
            tr.position += tr.right * mid.x + tr.up * mid.y;
            cam.orthographicSize = Mathf.Max(max.x - min.x, max.y - min.y) / 2 * 1.08f;
        }

        static Texture2D Shoot(Camera cam, RenderTexture rt, Color bg)
        {
            cam.backgroundColor = bg;
            cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
            RenderTexture.active = prev;
            return tex;
        }

        static Texture2D Combine(Texture2D black, Texture2D white)
        {
            var b = black.GetPixels();
            var w = white.GetPixels();
            for (int i = 0; i < b.Length; i++)
            {
                float a = Mathf.Clamp01(1 - ((w[i].r - b[i].r) + (w[i].g - b[i].g) + (w[i].b - b[i].b)) / 3);
                b[i] = a < 0.004f ? Color.clear : new Color(Mathf.Clamp01(b[i].r / a), Mathf.Clamp01(b[i].g / a), Mathf.Clamp01(b[i].b / a), a);
            }
            var o = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            o.SetPixels(b);
            o.Apply();
            return o;
        }
    }
}
