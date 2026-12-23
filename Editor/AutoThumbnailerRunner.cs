using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using VRC.Core;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3A.Editor;
using VRC.SDKBase.Editor;
using VRC.SDKBase.Editor.Api;
using Object = UnityEngine.Object;

namespace AvatarAutoThumbnailer.EditorTools
{
    [InitializeOnLoad]
    public static class AutoThumbnailerRunner
    {
        const string ToolName = "Avatar Auto Thumbnailer";

        // スクリプトの再読み込みをまたぐので SessionState に置いておく
        const string PendingKey = "AutoThumbnailer.Pending";
        const string ReloadedKey = "AutoThumbnailer.Reloaded";

        static double nextCheckTime;
        static double waitStartTime;

        public static string Status { get; private set; } = "";
        public static bool Busy { get; private set; }

        public static string FolderPath
        {
            get
            {
                var projectFolder = Directory.GetParent(Application.dataPath).FullName;
                return Path.Combine(projectFolder, "AvatarThumbnails");
            }
        }

        static AutoThumbnailerRunner()
        {
            EditorApplication.update += Update;
            ObjectFactory.componentWasAdded += OnComponentAdded;
            VRCSdkControlPanel.OnSdkPanelEnable += OnSdkPanelEnable;
        }

        static void OnComponentAdded(Component component)
        {
            if (component is AutoThumbnailer)
            {
                Request("added:" + component.GetInstanceID());
            }
        }

        static void OnSdkPanelEnable(object sender, EventArgs e)
        {
            if (!VRCSdkControlPanel.TryGetBuilder<IVRCSdkAvatarBuilderApi>(out var builder)) return;

            builder.OnSdkUploadSuccess -= OnUploadSuccess;
            builder.OnSdkUploadSuccess += OnUploadSuccess;
        }

        static void OnUploadSuccess(object sender, string blueprintId)
        {
            // Quest版は見た目が違うことが多いので、PC版のときだけ
            if (!IsWindowsTarget()) return;

            var thumbnailer = FindInScene(blueprintId, t => t.updateOnUpload);
            if (thumbnailer)
            {
                Request("uploaded:" + blueprintId);
            }
        }

        public static string GetBlueprintId(AutoThumbnailer thumbnailer)
        {
            var pipeline = thumbnailer.GetComponent<PipelineManager>();
            return pipeline ? pipeline.blueprintId : "";
        }

        public static string GetFilePath(AutoThumbnailer thumbnailer)
        {
            var fileName = string.Concat(thumbnailer.name.Split(Path.GetInvalidFileNameChars()));

            var id = GetBlueprintId(thumbnailer);
            if (!string.IsNullOrEmpty(id))
            {
                fileName += "_" + id.Substring(0, Math.Min(13, id.Length));
            }

            return Path.Combine(FolderPath, fileName + ".png");
        }

        public static void RequestShot(AutoThumbnailer thumbnailer)
        {
            Request("shot:" + thumbnailer.GetInstanceID());
        }

        static void Request(string pending)
        {
            SessionState.SetString(PendingKey, pending);
            SessionState.EraseBool(ReloadedKey);
            waitStartTime = EditorApplication.timeSinceStartup;
            nextCheckTime = waitStartTime + 1;
            Status = "準備中…";
        }

        static async void Update()
        {
            if (Busy || EditorApplication.timeSinceStartup < nextCheckTime) return;
            nextCheckTime = EditorApplication.timeSinceStartup + 1;

            var pending = SessionState.GetString(PendingKey, "");
            if (pending == "" || IsEditorBusy()) return;

            var separator = pending.IndexOf(':');
            var reason = pending.Substring(0, separator);
            var target = pending.Substring(separator + 1);

            AutoThumbnailer thumbnailer;
            if (reason == "uploaded")
            {
                if (!IsWindowsTarget() || IsUploading()) return;
                thumbnailer = FindInScene(target);
            }
            else
            {
                thumbnailer = EditorUtility.InstanceIDToObject(int.Parse(target)) as AutoThumbnailer;
            }

            if (!thumbnailer)
            {
                SessionState.EraseString(PendingKey);
                return;
            }

            if (!AutoThumbnailerShot.IsTexTransToolReady())
            {
                WaitForTexTransTool(thumbnailer);
                return;
            }

            SessionState.EraseString(PendingKey);
            Busy = true;
            try
            {
                var file = Shoot(thumbnailer);
                if (file == null) return;

                if (reason == "uploaded")
                {
                    await Publish(thumbnailer, file, false);
                }
                else if (reason == "added" && !string.IsNullOrEmpty(GetBlueprintId(thumbnailer)) && AskPublish(thumbnailer))
                {
                    await Publish(thumbnailer, file, true);
                }
            }
            catch (Exception e)
            {
                ReportError(e, thumbnailer);
            }
            finally
            {
                Busy = false;
            }
        }

        static bool AskPublish(AutoThumbnailer thumbnailer)
        {
            var message =
                $"「{thumbnailer.name}」のサムネを撮りました。\n" +
                "VRChatに登録されているサムネを、この画像に差し替えますか？\n\n" +
                "今のサムネは AvatarThumbnails/_old に残します。\n" +
                "「あとで」にしても、次にPC版をアップロードしたときに差し替わります（Inspectorでオフにできます）。";

            return EditorUtility.DisplayDialog(ToolName, message, "差し替える", "あとで");
        }

        // TexTransToolの初期化が起動時に走らないことがある。そのまま撮ると見た目が崩れるので、
        // しばらく待ってもダメならスクリプトを読み込み直す
        static void WaitForTexTransTool(AutoThumbnailer thumbnailer)
        {
            if (waitStartTime == 0)
            {
                waitStartTime = EditorApplication.timeSinceStartup;
            }

            Status = "TexTransToolの準備を待っています…";
            if (EditorApplication.timeSinceStartup - waitStartTime < 15) return;

            if (!SessionState.GetBool(ReloadedKey, false))
            {
                SessionState.SetBool(ReloadedKey, true);
                EditorUtility.RequestScriptReload();
                return;
            }

            SessionState.EraseString(PendingKey);
            Status = "TexTransToolの準備が終わりませんでした。Unityを再起動してみてください。";
            Debug.LogWarning($"[{ToolName}] {Status}", thumbnailer);
        }

        /// <summary>撮影してPNGに保存する。失敗したらnull</summary>
        public static string Shoot(AutoThumbnailer thumbnailer)
        {
            try
            {
                if (!thumbnailer.GetComponent<VRCAvatarDescriptor>())
                {
                    throw new Exception("VRC Avatar Descriptorと同じオブジェクトに付けてください。");
                }
                if (!IsWindowsTarget())
                {
                    throw new Exception("ビルド対象をPC（Windows）にしてから撮影してください。");
                }

                EditorUtility.DisplayProgressBar(ToolName, "撮影しています…", 0.5f);

                var file = GetFilePath(thumbnailer);
                Save(AutoThumbnailerShot.Take(thumbnailer), file);

                if (string.IsNullOrEmpty(GetBlueprintId(thumbnailer)))
                {
                    // 初回アップロードのサムネ欄に入れておく
                    AvatarBuilderSessionState.AvatarThumbPath = file;
                }

                Status = "撮影しました " + DateTime.Now.ToString("HH:mm");
                return file;
            }
            catch (Exception e)
            {
                ReportError(e, thumbnailer);
                return null;
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        /// <summary>背景だけ描き直す。まだ撮影していなければfalse</summary>
        public static bool RepaintBackground(AutoThumbnailer thumbnailer)
        {
            var image = AutoThumbnailerShot.RepaintBackground(thumbnailer);
            if (!image) return false;

            Save(image, GetFilePath(thumbnailer));
            return true;
        }

        static void Save(Texture2D image, string file)
        {
            Directory.CreateDirectory(FolderPath);
            File.WriteAllBytes(file, image.EncodeToPNG());
            Object.DestroyImmediate(image);
        }

        public static async void PublishFromButton(AutoThumbnailer thumbnailer, string file)
        {
            if (Busy) return;

            Busy = true;
            try
            {
                await Publish(thumbnailer, file, true);
            }
            catch (Exception e)
            {
                ReportError(e, thumbnailer);
            }
            finally
            {
                Busy = false;
            }
        }

        // サムネの画像だけを差し替える。アバター本体や名前、公開設定には触らない
        static async Task Publish(AutoThumbnailer thumbnailer, string file, bool force)
        {
            var id = GetBlueprintId(thumbnailer);
            if (string.IsNullOrEmpty(id))
            {
                throw new Exception("まだアップロードされていないアバターです。");
            }

            Status = "VRChatに接続しています…";
            await WaitForLogin();

            var avatar = await VRCApi.GetAvatar(id, true);
            if (avatar.AuthorId != APIUser.CurrentUser.id)
            {
                throw new Exception("自分のアバターではないので差し替えできません。");
            }

            var current = await VRCApi.GetImage(avatar.ImageUrl, true);
            var image = new Texture2D(2, 2);
            image.LoadImage(File.ReadAllBytes(file));
            try
            {
                // 光る服などは撮るたびに少し変わるので、自動更新のときは小さな差を無視する
                var threshold = force ? 0.02f : 1.5f;
                if (Difference(current, image) < threshold)
                {
                    Status = "VRChatのサムネは最新です";
                    return;
                }

                Backup(current, file);

                Status = "サムネを送信しています…";
                await VRCApi.UpdateAvatarImage(id, avatar, file);

                Status = "VRChatのサムネを差し替えました " + DateTime.Now.ToString("HH:mm");
                Debug.Log($"[{ToolName}] {avatar.Name}: {Status}");
            }
            finally
            {
                Object.DestroyImmediate(image);
                Object.DestroyImmediate(current);
            }
        }

        static async Task WaitForLogin()
        {
            if (APIUser.IsLoggedIn) return;

            // SDKの画面を開くと、保存されているログイン情報でログインされる
            EditorApplication.ExecuteMenuItem("VRChat SDK/Show Control Panel");
            for (var i = 0; i < 30 && !APIUser.IsLoggedIn; i++)
            {
                await Task.Delay(1000);
            }

            if (!APIUser.IsLoggedIn)
            {
                throw new Exception("VRChat SDKの画面でログインしてから、もう一度試してください。");
            }
        }

        static void Backup(Texture2D image, string file)
        {
            var folder = Path.Combine(FolderPath, "_old");
            Directory.CreateDirectory(folder);

            var name = Path.GetFileNameWithoutExtension(file) + DateTime.Now.ToString("_yyyyMMdd_HHmmss") + ".png";
            File.WriteAllBytes(Path.Combine(folder, name), image.EncodeToPNG());
        }

        // 縮小して比べた色の差の平均（0〜255）
        static float Difference(Texture2D a, Texture2D b)
        {
            const int width = 120;
            const int height = 90;

            double total = 0;
            for (var y = 0; y < height; y++)
            {
                for (var x = 0; x < width; x++)
                {
                    var u = (x + 0.5f) / width;
                    var v = (y + 0.5f) / height;
                    var p = a.GetPixelBilinear(u, v);
                    var q = b.GetPixelBilinear(u, v);
                    total += Math.Abs(p.r - q.r) + Math.Abs(p.g - q.g) + Math.Abs(p.b - q.b);
                }
            }

            return (float)(total / (width * height * 3) * 255);
        }

        static AutoThumbnailer FindInScene(string blueprintId, Func<AutoThumbnailer, bool> condition = null)
        {
            return Resources.FindObjectsOfTypeAll<AutoThumbnailer>().FirstOrDefault(t =>
                t.gameObject.scene.IsValid() &&
                GetBlueprintId(t) == blueprintId &&
                (condition == null || condition(t)));
        }

        static bool IsWindowsTarget()
        {
            return EditorUserBuildSettings.activeBuildTarget == BuildTarget.StandaloneWindows64;
        }

        static bool IsEditorBusy()
        {
            return EditorApplication.isCompiling
                || EditorApplication.isUpdating
                || EditorApplication.isPlayingOrWillChangePlaymode
                || BuildPipeline.isBuildingPlayer;
        }

        static bool IsUploading()
        {
            if (IsMultiPlatformBuilding()) return true;
            if (!VRCSdkControlPanel.TryGetBuilder<IVRCSdkAvatarBuilderApi>(out var builder)) return false;

            return builder.UploadState != SdkUploadState.Idle || builder.BuildState != SdkBuildState.Idle;
        }

        // PC・Quest・iOSをまとめてアップロードしている途中か（SDKの外からは直接見えない）
        static bool IsMultiPlatformBuilding()
        {
            const BindingFlags flags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

            var type = AppDomain.CurrentDomain.GetAssemblies()
                .SelectMany(GetTypesSafely)
                .FirstOrDefault(t => t.Name == "VRCMultiPlatformBuild");
            var state = type?.GetProperty("MPBState", flags);

            return state != null && state.GetValue(null).ToString() != "Idle";
        }

        static Type[] GetTypesSafely(Assembly assembly)
        {
            try
            {
                return assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException)
            {
                return Type.EmptyTypes;
            }
        }

        static void ReportError(Exception e, Object context)
        {
            while (e.InnerException != null)
            {
                e = e.InnerException;
            }

            Status = "失敗: " + e.Message;
            Debug.LogError($"[{ToolName}] {e}", context);
        }
    }
}
