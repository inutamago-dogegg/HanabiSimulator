using System.Collections.Generic;

namespace Hanabi.UI
{
    public sealed class UiText
    {
        readonly Dictionary<string, string> words = new()
        {
            ["book"] = "花火帳",
            ["photo"] = "撮る",
            ["settings"] = "設定",
            ["first"] = "何もしなくて大丈夫。そのうち上がる。",
            ["empty"] = "まだ一発も上がっていない。",
            ["close"] = "閉じる",
            ["saved"] = "写真をしまった（{0}）",
            ["failed"] = "写真を保存できなかった。",
            ["master"] = "全体の音",
            ["fireworks"] = "花火の音",
            ["ambience"] = "川と虫の音",
            ["reduce"] = "点滅を抑える",
            ["quiet"] = "大きな音を抑える",
            ["shake"] = "画面の揺れ",
            ["names"] = "花火の名前を出す",
            ["full"] = "全画面",
            ["clear"] = "花火帳を白紙にする",
            ["confirm"] = "花火帳を白紙にします。元には戻せません。",
            ["erase"] = "はい",
            ["cancel"] = "いいえ",
            ["firstDay"] = "初めて見た日 {0:yyyy年M月d日}　{1}回見た",
            ["debug"] = "種 {0}　次まで {1:0.0}秒　{2}　{3:0} fps",
        };

        public string this[string id] => words.TryGetValue(id, out string word) ? word : id;
    }
}
