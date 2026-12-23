using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace AvatarAutoThumbnailer.EditorTools
{
    /// <summary>
    /// アバターを複製して撮影する。シーンに置いてあるアバターには触らない
    /// </summary>
    public static class AutoThumbnailerShot
    {
        const int Width = 1200;
        const int Height = 900;

        // 正方形で撮って、上の余白を70px切り落とす
        const int ShotSize = 1200;
        const int CropTop = 70;

        // この高さに頭があるアバターで構図を決めた。ほかのアバターは比率で合わせる
        const float BaseHeadHeight = 1.1847f;

        static Color32[] lastCutout;
        static int lastOwner;

        public static Texture2D Take(AutoThumbnailer settings)
        {
            var activeRoots = settings.gameObject.scene.GetRootGameObjects().Where(g => g.activeSelf).ToList();
            var ambientMode = RenderSettings.ambientMode;
            var ambientLight = RenderSettings.ambientLight;
            var temporaryObjects = new List<GameObject>();

            // NDMFのプレビューが動いたままだと警告が大量に出る
            AddPreviewDisableCount(1);
            try
            {
                foreach (var root in activeRoots)
                {
                    root.SetActive(false);
                }

                var avatar = Object.Instantiate(settings.gameObject);
                temporaryObjects.Add(avatar);
                avatar.transform.SetParent(null);
                avatar.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                avatar.SetActive(true);

                // 撮影には要らない。残しておくと、変換するツールに知らない部品だと警告されることがある
                Object.DestroyImmediate(avatar.GetComponent<AutoThumbnailer>());

                ApplyNdmf(avatar);

                var animator = avatar.GetComponent<Animator>();
                if (!animator || !animator.isHuman)
                {
                    throw new Exception("Humanoidのアバターではないので撮影できません。");
                }
                AutoThumbnailerPose.Apply(avatar, animator, settings);

                var baked = new GameObject("Baked");
                temporaryObjects.Add(baked);
                BakeMeshes(avatar, baked.transform);

                foreach (var renderer in avatar.GetComponentsInChildren<Renderer>().Concat(baked.GetComponentsInChildren<Renderer>()))
                {
                    if (renderer.enabled) PrepareRenderer(renderer, settings);
                }

                foreach (var light in avatar.GetComponentsInChildren<Light>())
                {
                    light.enabled = false;
                }
                temporaryObjects.Add(CreateLight());

                var camera = CreateCamera();
                temporaryObjects.Add(camera.gameObject);

                var head = animator.GetBoneTransform(HumanBodyBones.Head).position;
                var cutout = Shoot(camera, head, settings);
                CheckResult(cutout);

                lastCutout = cutout;
                lastOwner = settings.GetInstanceID();
                return Compose(cutout, settings);
            }
            finally
            {
                foreach (var temporary in temporaryObjects)
                {
                    Object.DestroyImmediate(temporary);
                }
                foreach (var root in activeRoots)
                {
                    if (root) root.SetActive(true);
                }

                RenderSettings.ambientMode = ambientMode;
                RenderSettings.ambientLight = ambientLight;
                AddPreviewDisableCount(-1);
            }
        }

        /// <summary>最後に撮った画像の背景だけを変える。まだ撮っていなければnull</summary>
        public static Texture2D RepaintBackground(AutoThumbnailer settings)
        {
            if (lastCutout == null || lastOwner != settings.GetInstanceID()) return null;
            return Compose(lastCutout, settings);
        }

        static GameObject CreateLight()
        {
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.55f, 0.55f, 0.58f);

            var light = new GameObject("Light").AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 0.9f;
            light.transform.rotation = Quaternion.Euler(25, 195, 0);
            return light.gameObject;
        }

        static Camera CreateCamera()
        {
            var camera = new GameObject("Camera").AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.nearClipPlane = 0.05f;
            camera.fieldOfView = 17;
            camera.aspect = 1;
            camera.allowHDR = false;
            return camera;
        }

        static Color32[] Shoot(Camera camera, Vector3 head, AutoThumbnailer settings)
        {
            var scale = head.y / BaseHeadHeight;
            var direction = Quaternion.Euler(0, settings.angle, 0) * Vector3.forward;

            Color32[] cutout = null;
            for (var i = 0; i < 8; i++)
            {
                var target = head + Vector3.up * (settings.height - 0.1f + i * 0.025f) * scale;
                var distance = 2.9f * scale * (1 + i * 0.08f) / Mathf.Max(0.1f, settings.zoom);

                camera.transform.position = target + direction * distance;
                camera.transform.LookAt(target);
                cutout = MakeCutout(Render(camera, Color.black), Render(camera, Color.white));

                // 耳や帽子が上にはみ出すなら、少し引いて撮り直す
                if (!settings.autoFit || !IsTouchingTop(cutout)) break;
            }

            return cutout;
        }

        static Color32[] Render(Camera camera, Color background)
        {
            var target = new RenderTexture(ShotSize, ShotSize, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 8 };
            var texture = new Texture2D(ShotSize, ShotSize, TextureFormat.RGB24, false);
            var previous = RenderTexture.active;
            try
            {
                camera.backgroundColor = background;
                camera.targetTexture = target;
                camera.Render();

                RenderTexture.active = target;
                texture.ReadPixels(new Rect(0, 0, ShotSize, ShotSize), 0, 0);
                return texture.GetPixels32();
            }
            finally
            {
                RenderTexture.active = previous;
                camera.targetTexture = null;
                target.Release();
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(texture);
            }
        }

        // 透過で描くとアルファがおかしくなるシェーダーがあるので、黒背景と白背景の差から透明度を出す
        static Color32[] MakeCutout(Color32[] onBlack, Color32[] onWhite)
        {
            var result = new Color32[onBlack.Length];
            for (var i = 0; i < result.Length; i++)
            {
                var b = onBlack[i];
                var w = onWhite[i];

                var alpha = Mathf.Clamp(255 - (w.r - b.r + w.g - b.g + w.b - b.b) / 3, 0, 255);
                if (alpha == 0) continue;

                result[i] = new Color32(
                    (byte)Mathf.Min(255, b.r * 255 / alpha),
                    (byte)Mathf.Min(255, b.g * 255 / alpha),
                    (byte)Mathf.Min(255, b.b * 255 / alpha),
                    (byte)alpha);
            }

            return result;
        }

        static bool IsTouchingTop(Color32[] cutout)
        {
            const int margin = 20;

            var count = 0;
            for (var y = CropTop; y < CropTop + margin; y++)
            {
                for (var x = 0; x < ShotSize; x++)
                {
                    if (cutout[(ShotSize - 1 - y) * ShotSize + x].a > 128) count++;
                }
            }

            return count > 10;
        }

        static void CheckResult(Color32[] cutout)
        {
            var visible = 0;
            var magenta = 0;
            foreach (var pixel in cutout)
            {
                if (pixel.a <= 128) continue;

                visible++;
                if (pixel.r > 245 && pixel.g < 10 && pixel.b > 245) magenta++;
            }

            if (visible < cutout.Length / 50)
            {
                throw new Exception("アバターがほとんど写っていません。");
            }
            if (magenta > visible / 50)
            {
                throw new Exception("シェーダーエラーでピンク色に写っています。Unityを再起動してみてください。");
            }
        }

        static Texture2D Compose(Color32[] cutout, AutoThumbnailer settings)
        {
            var shadowColor = new Color(0.2f, 0.267f, 0.4f);
            var shadow = settings.shadow ? MakeShadow(cutout) : null;
            var background = AutoThumbnailerBackground.Draw(settings, Width, Height);

            var pixels = new Color32[Width * Height];
            for (var y = 0; y < Height; y++)
            {
                // Texture2Dは下の行から並んでいる
                var shotY = ShotSize - 1 - (y + CropTop);

                for (var x = 0; x < Width; x++)
                {
                    var color = background[y * Width + x];

                    if (shadow != null)
                    {
                        var shadowY = Mathf.Min(ShotSize - 1, shotY + 12);
                        color = Color.Lerp(color, shadowColor, shadow[shadowY * ShotSize + x] / 3f);
                    }

                    Color avatar = cutout[shotY * ShotSize + x];
                    color = Color.Lerp(color, avatar, avatar.a);
                    color.a = 1;
                    pixels[(Height - 1 - y) * Width + x] = color;
                }
            }

            var image = new Texture2D(Width, Height, TextureFormat.RGB24, false) { hideFlags = HideFlags.HideAndDontSave };
            image.SetPixels32(pixels);
            image.Apply();
            return image;
        }

        static float[] MakeShadow(Color32[] cutout)
        {
            var shadow = cutout.Select(c => c.a / 255f).ToArray();
            for (var i = 0; i < 3; i++)
            {
                Blur(shadow, 1, ShotSize);
                Blur(shadow, ShotSize, 1);
            }

            return shadow;
        }

        // 1方向のぼかし。3回重ねるとガウスぼかしに近くなる
        static void Blur(float[] values, int step, int lineStep)
        {
            const int radius = 21;

            var line = new float[ShotSize];
            for (var n = 0; n < ShotSize; n++)
            {
                var start = n * lineStep;
                for (var i = 0; i < ShotSize; i++)
                {
                    line[i] = values[start + i * step];
                }

                float sum = 0;
                for (var i = 0; i <= radius; i++)
                {
                    sum += line[i];
                }

                for (var i = 0; i < ShotSize; i++)
                {
                    values[start + i * step] = sum / (radius * 2 + 1);
                    if (i + radius + 1 < ShotSize) sum += line[i + radius + 1];
                    if (i - radius >= 0) sum -= line[i - radius];
                }
            }
        }

        // Skinned Mesh Rendererのままだと、ポーズを変えた直後の形で写らないことがある
        static void BakeMeshes(GameObject avatar, Transform parent)
        {
            foreach (var skinned in avatar.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (!skinned.sharedMesh || !skinned.enabled) continue;

                var mesh = new Mesh();
                skinned.BakeMesh(mesh, true);

                var baked = new GameObject(skinned.name);
                baked.transform.SetParent(parent, true);
                baked.transform.SetPositionAndRotation(skinned.transform.position, skinned.transform.rotation);
                baked.transform.localScale = skinned.transform.lossyScale;
                baked.AddComponent<MeshFilter>().sharedMesh = mesh;
                baked.AddComponent<MeshRenderer>().sharedMaterials = skinned.sharedMaterials;

                skinned.enabled = false;
            }
        }

        static void PrepareRenderer(Renderer renderer, AutoThumbnailer settings)
        {
            var materials = renderer.sharedMaterials;
            if (IsGizmoSphere(renderer, materials) || (settings.hideNames != null && settings.hideNames.Contains(renderer.name)))
            {
                renderer.enabled = false;
                return;
            }

            for (var i = 0; i < materials.Length; i++)
            {
                if (!materials[i]) continue;

                // 元のマテリアルを書き換えないようにコピーして使う
                var material = new Material(materials[i]);
                materials[i] = material;

                // リアル影（PCSS）のシェーダーは暗く写ってしまうので、普通のlilToonに戻す
                var shader = FindNormalLilToon(material.shader.name);
                if (shader)
                {
                    var renderQueue = material.renderQueue;
                    material.shader = shader;
                    material.renderQueue = renderQueue;
                }

                if (material.HasProperty("_LightMaxLimit"))
                {
                    material.SetFloat("_LightMaxLimit", 1f);
                }
            }

            renderer.sharedMaterials = materials;
        }

        // ギミックの位置確認用に置かれている小さな球
        static bool IsGizmoSphere(Renderer renderer, Material[] materials)
        {
            return renderer.name == "Sphere"
                && materials.Length > 0
                && materials[0]
                && materials[0].shader.name == "Standard"
                && renderer.bounds.size.magnitude < 0.1f;
        }

        /// <summary>PCSS版lilToonに対応する普通のlilToonを探す。PCSS版でなければnull</summary>
        public static Shader FindNormalLilToon(string shaderName)
        {
            const string prefix = "PCSS4lilToon/";

            var index = shaderName.IndexOf(prefix, StringComparison.Ordinal);
            if (index < 0) return null;

            var type = shaderName.Substring(index + prefix.Length).Replace("/", "");
            if (type.StartsWith("lilToon")) type = type.Substring("lilToon".Length);
            if (type == "") type = "Opaque";

            var shader = Shader.Find("Hidden/lilToon" + type);
            if (!shader) shader = Shader.Find("_lil/lilToon" + type);
            if (!shader) shader = Shader.Find(type == "Opaque" ? "lilToon" : "Hidden/lilToon" + type.Replace("Opaque", ""));
            return shader;
        }

        // Modular Avatarなどを使っているアバターはここで変換する。NDMFが入っていなければ何もしない
        static void ApplyNdmf(GameObject avatar)
        {
            var process = FindType("nadena.dev.ndmf.AvatarProcessor")?.GetMethod("ProcessAvatar", new[] { typeof(GameObject) });
            process?.Invoke(null, new object[] { avatar });
        }

        static void AddPreviewDisableCount(int value)
        {
            var property = FindType("nadena.dev.ndmf.preview.NDMFPreview")?.GetProperty("DisablePreviewDepth");
            if (property == null) return;

            property.SetValue(null, Mathf.Max(0, (int)property.GetValue(null) + value));
        }

        /// <summary>TexTransToolの初期化が終わっているか。入っていなければtrue</summary>
        public static bool IsTexTransToolReady()
        {
            const BindingFlags flags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

            var field = FindType("net.rs64.TexTransCoreEngineForUnity.ComputeObjectUtility")?.GetField("UStdHolder", flags);
            return field == null || field.GetValue(null) != null;
        }

        static Type FindType(string fullName)
        {
            return AppDomain.CurrentDomain.GetAssemblies()
                .Select(assembly => assembly.GetType(fullName))
                .FirstOrDefault(type => type != null);
        }
    }
}
