using Game.Core;

namespace Game.Combat
{
    /// <summary>One seal (passive) in the catalogue. <see cref="cost"/> = seal slots it takes.</summary>
    public class SealDef
    {
        public readonly string id, name;
        public readonly int cost;
        public SealDef(string id, string name, int cost) { this.id = id; this.name = name; this.cost = cost; }
        /// <summary>IconSet id of this seal's own picture (Art/Icons/seal_&lt;id&gt;.png); falls back to "seal".</summary>
        public string Icon => "seal_" + id;
    }

    /// <summary>
    /// Shared game data (prototype data.ts): talisman element names and the
    /// seal catalogue. Slots start at 3, so not everything fits. Strings are shown in game as is.
    /// </summary>
    public static class Seals
    {
        public static readonly SealDef[] All =
        {
            new("perfectTwo", "정확한 튕겨내기", 2),
            new("chain", "연쇄 봉인", 2),
            new("longSeal", "긴 봉인", 1),
            new("recover", "부적 회수", 1),
            new("slowBurn", "느린 불씨", 1),
            new("bloodPrice", "피의 값", 1),
            new("windCut", "칼바람", 2),
            new("thirdCut", "세 번째 베기", 1),
            new("swift", "날랜 발", 1),
            new("barrier", "결계", 2),
            new("wideParryLowHp", "벼랑 끝", 1),
        };

        /// <summary>Seal by id, or null.</summary>
        public static SealDef ById(string id)
        {
            foreach (var s in All) if (s.id == id) return s;
            return null;
        }

        public static string ElementName(Element el) => el switch
        {
            Element.Fire => "불 부적",
            Element.Bind => "묶음 부적",
            Element.Wind => "바람 부적",
            Element.Shadow => "그림자 부적",
            _ => "봉인 부적",
        };
    }
}
