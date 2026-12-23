using Anatawa12.AvatarOptimizer.API;

namespace AvatarAutoThumbnailer.EditorTools
{
    // 登録しておかないと、Avatar Optimizerが「未知のコンポーネント」と警告を出す。
    // アバターの動作には関係ないコンポーネントなので、依存関係は何も伝えなくていい
    [ComponentInformation(typeof(AutoThumbnailer))]
    class AvatarOptimizerSupport : ComponentInformation<AutoThumbnailer>
    {
        protected override void CollectDependency(AutoThumbnailer component, ComponentDependencyCollector collector)
        {
        }
    }
}
