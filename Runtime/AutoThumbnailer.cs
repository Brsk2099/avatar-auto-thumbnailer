using UnityEngine;

namespace AvatarAutoThumbnailer
{
    public enum PosePreset
    {
        [InspectorName("待機（アバター標準）")] Idle,
        [InspectorName("まっすぐ立つ")] Stand,
        [InspectorName("ピース")] Peace,
        [InspectorName("両手ピース")] DoublePeace,
        [InspectorName("手を振る")] Wave,
        [InspectorName("ほっぺに手")] Cheeks,
        [InspectorName("腰に手")] Hips,
        [InspectorName("手を後ろに")] Behind,
        [InspectorName("自分のアニメーション")] Custom,
    }

    public enum BackgroundPreset
    {
        [InspectorName("スタジオ")] Studio,
        [InspectorName("ホワイト")] White,
        [InspectorName("ピンク")] Pink,
        [InspectorName("ミント")] Mint,
        [InspectorName("ラベンダー")] Lavender,
        [InspectorName("夕焼け")] Sunset,
        [InspectorName("星空")] Night,
        [InspectorName("水玉")] Dots,
        [InspectorName("ストライプ")] Stripe,
        [InspectorName("キラキラ")] Bokeh,
        [InspectorName("好きな色")] CustomColor,
        [InspectorName("好きな画像")] Image,
    }

    // IEditorOnlyなので、アップロードされるアバターには残らない
    [DisallowMultipleComponent]
    [AddComponentMenu("Avatar Auto Thumbnailer")]
    public class AutoThumbnailer : MonoBehaviour, VRC.SDKBase.IEditorOnly
    {
        public bool updateOnUpload = true;

        public PosePreset pose = PosePreset.Idle;
        public AnimationClip poseClip;
        [Range(0, 1)] public float poseTime;

        public BackgroundPreset background = BackgroundPreset.Studio;
        public Color centerColor = new Color32(0xf4, 0xf7, 0xfc, 255);
        public Color edgeColor = new Color32(0xb9, 0xc8, 0xdf, 255);
        public Texture2D backgroundImage;
        public bool shadow = true;

        [Range(-60, 60)] public float angle = 14f;
        [Range(0.5f, 2.5f)] public float zoom = 1f;
        [Range(-0.6f, 0.3f)] public float height;
        public bool autoFit = true;

        public string[] hideNames = { "LightHandle" };
    }
}
