namespace Zizo.Reversi
{
    /*
    落下ルール（ReversiRuleOptions.GravityFall）で、石が落ちた1回分の移動。
    ReversiRules.PlaceStone() の falls や、ReversiRules.ApplyGravity() の結果として返す。
    一覧は落とした順に並んでいる。同じ列では下の石から順に落とすため、前から順に盤面へ反映すれば、落ちた後の盤面になる。
    */
    public readonly struct ReversiStoneFall
    {
        // 落ちる前のマス
        public ReversiPosition From { get; }

        // 落ちた後のマス（From と同じ列で、From より下）
        public ReversiPosition To { get; }

        public ReversiStoneFall(ReversiPosition from, ReversiPosition to)
        {
            From = from;
            To = to;
        }

        // デバッグ用の文字表現。例: (3, 1) -> (3, 5)
        public override string ToString() => $"{From} -> {To}";
    }
}
