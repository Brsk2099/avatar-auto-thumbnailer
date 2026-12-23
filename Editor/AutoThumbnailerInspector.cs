using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using VRC.SDK3.Avatars.Components;

namespace AvatarAutoThumbnailer.EditorTools
{
    [CustomEditor(typeof(AutoThumbnailer))]
    public class AutoThumbnailerInspector : Editor
    {
        static readonly string[] PoseNames = GetDisplayNames(typeof(PosePreset));
        static readonly string[] BackgroundNames = GetDisplayNames(typeof(BackgroundPreset));

        static bool showCamera;
        static bool showOthers;

        Texture2D preview;
        string previewPath;
        DateTime previewTime;

        bool needsShot;
        double repaintTime;

        AutoThumbnailer Target => (AutoThumbnailer)target;

        static string[] GetDisplayNames(Type enumType)
        {
            return enumType.GetFields(BindingFlags.Public | BindingFlags.Static)
                .Select(f => f.GetCustomAttribute<InspectorNameAttribute>().displayName)
                .ToArray();
        }

        void OnDisable()
        {
            if (repaintTime > 0) RepaintBackground();
            if (preview) DestroyImmediate(preview);
        }

        public override bool RequiresConstantRepaint()
        {
            return AutoThumbnailerRunner.Busy || repaintTime > 0;
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            var file = AutoThumbnailerRunner.GetFilePath(Target);
            var hasFile = File.Exists(file);
            var canEdit = !AutoThumbnailerRunner.Busy && !EditorApplication.isPlayingOrWillChangePlaymode;

            if (!Target.GetComponent<VRCAvatarDescriptor>())
            {
                EditorGUILayout.HelpBox("VRC Avatar Descriptorと同じオブジェクトに付けてください。", MessageType.Warning);
            }

            if (hasFile) DrawPreview(file);
            DrawStatus();

            using (new EditorGUI.DisabledScope(!canEdit))
            {
                DrawButtons(file, hasFile);
                DrawPose();
                DrawBackground();
                DrawCamera();
                DrawOthers(file, hasFile);

                EditorGUILayout.Space();
                var updateOnUpload = serializedObject.FindProperty("updateOnUpload");
                updateOnUpload.boolValue = EditorGUILayout.ToggleLeft("アップロードしたら、サムネも自動で更新する", updateOnUpload.boolValue);
            }

            serializedObject.ApplyModifiedProperties();

            if (repaintTime > 0 && canEdit && EditorApplication.timeSinceStartup > repaintTime)
            {
                RepaintBackground();
            }
        }

        void DrawPreview(string file)
        {
            var time = File.GetLastWriteTime(file);
            if (previewPath != file || previewTime != time)
            {
                if (!preview)
                {
                    preview = new Texture2D(2, 2) { hideFlags = HideFlags.HideAndDontSave };
                }

                preview.LoadImage(File.ReadAllBytes(file));
                previewPath = file;
                previewTime = time;
                needsShot = false;
            }

            GUI.DrawTexture(GUILayoutUtility.GetAspectRect(4f / 3f), preview, ScaleMode.ScaleToFit);
        }

        void DrawStatus()
        {
            var status = AutoThumbnailerRunner.Status;
            if (needsShot)
            {
                EditorGUILayout.HelpBox("「サムネを撮り直す」を押すと、変更した設定で撮影します。", MessageType.Info);
            }
            else if (status != "")
            {
                EditorGUILayout.HelpBox(status, status.StartsWith("失敗") ? MessageType.Error : MessageType.Info);
            }
        }

        void DrawButtons(string file, bool hasFile)
        {
            if (GUILayout.Button("サムネを撮り直す", GUILayout.Height(28)))
            {
                serializedObject.ApplyModifiedProperties();
                repaintTime = 0;
                AutoThumbnailerRunner.RequestShot(Target);
            }

            var uploaded = !string.IsNullOrEmpty(AutoThumbnailerRunner.GetBlueprintId(Target));
            using (new EditorGUI.DisabledScope(!hasFile || needsShot || !uploaded))
            {
                if (GUILayout.Button("VRChatのサムネを差し替える", GUILayout.Height(28)) &&
                    EditorUtility.DisplayDialog("Avatar Auto Thumbnailer", "VRChatに登録されているサムネを、この画像に差し替えますか？", "差し替える", "やめる"))
                {
                    if (repaintTime > 0) RepaintBackground();
                    AutoThumbnailerRunner.PublishFromButton(Target, file);
                }
            }
        }

        void DrawPose()
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("ポーズ", EditorStyles.boldLabel);

            EditorGUI.BeginChangeCheck();
            DrawChoices("pose", PoseNames, 3);
            if (Target.pose == PosePreset.Custom)
            {
                DrawField("poseClip", "アニメーション");
                DrawField("poseTime", "使う場面（0〜1）");
            }
            if (EditorGUI.EndChangeCheck()) needsShot = true;
        }

        void DrawBackground()
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("背景", EditorStyles.boldLabel);

            EditorGUI.BeginChangeCheck();
            DrawChoices("background", BackgroundNames, 4);
            if (Target.background == BackgroundPreset.CustomColor)
            {
                DrawField("centerColor", "中央の色");
                DrawField("edgeColor", "外側の色");
            }
            if (Target.background == BackgroundPreset.Image)
            {
                DrawField("backgroundImage", "画像");
            }
            DrawField("shadow", "影をつける");

            if (EditorGUI.EndChangeCheck())
            {
                // 色を選んでいる間ずっと描き直すと重いので、少し待つ
                repaintTime = EditorApplication.timeSinceStartup + 0.3;
            }
        }

        void DrawCamera()
        {
            EditorGUILayout.Space();
            showCamera = EditorGUILayout.Foldout(showCamera, "カメラ", true);
            if (!showCamera) return;

            EditorGUI.BeginChangeCheck();
            DrawField("angle", "角度");
            DrawField("zoom", "ズーム");
            DrawField("height", "高さ");
            DrawField("autoFit", "頭が切れないように引く");
            if (EditorGUI.EndChangeCheck()) needsShot = true;
        }

        void DrawOthers(string file, bool hasFile)
        {
            showOthers = EditorGUILayout.Foldout(showOthers, "そのほか", true);
            if (!showOthers) return;

            EditorGUI.BeginChangeCheck();
            DrawField("hideNames", "写さない物の名前");
            if (EditorGUI.EndChangeCheck()) needsShot = true;

            if (hasFile && GUILayout.Button("保存先のフォルダを開く"))
            {
                EditorUtility.RevealInFinder(file);
            }
        }

        void DrawField(string propertyName, string label)
        {
            EditorGUILayout.PropertyField(serializedObject.FindProperty(propertyName), new GUIContent(label), true);
        }

        void DrawChoices(string propertyName, string[] names, int columns)
        {
            var property = serializedObject.FindProperty(propertyName);
            var rows = Mathf.CeilToInt(names.Length / (float)columns);
            var selected = GUILayout.SelectionGrid(property.enumValueIndex, names, columns, GUILayout.Height(24 * rows));
            if (selected != property.enumValueIndex)
            {
                property.enumValueIndex = selected;
            }
        }

        void RepaintBackground()
        {
            repaintTime = 0;
            if (target && !AutoThumbnailerRunner.RepaintBackground(Target))
            {
                needsShot = true;
            }
        }
    }
}
