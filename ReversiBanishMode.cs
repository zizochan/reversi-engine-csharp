namespace Zizo.Reversi
{
    /*
    消滅ルール（ReversiRuleOptions.BanishMode）で、挟んだ石の消し方。
    消えた石は空きマスになる。置いた石はそのまま残る。どの消し方でも、置ける条件（挟んで裏返せること）は変わらない。
    ループ盤ルールで、別の方向でも同じ石を挟んだ場合、その石は先に調べた方向で裏返す（消す）。
    そのため Adjacent / Random では、後の方向で消す石がその石に当たると、その方向では石が消えない。
    どの消し方でも、一手ごとに石が1個増えて1個以上消えるため、盤面の石は増えない（空きマスが埋まらず、対局が終わらないことがある）。
    必要に応じて、手番の数の上限（ReversiTurnOrder の endTurnNumber）と組み合わせること。

    // 使い方
    var options = new ReversiRuleOptions(banishMode: ReversiBanishMode.Adjacent);
    */
    public enum ReversiBanishMode
    {
        // 消さない（全て裏返す。通常のリバーシ）
        None,

        // 挟んだ石を全て消す（裏返さない）
        All,

        // 挟んだ石のうち、挟む側の石（置いた石）の隣の1個だけを消し、残りは裏返す（方向ごとに1個）
        Adjacent,

        // 挟んだ石のうち、ランダムな1個だけを消し、残りは裏返す（方向ごとに1個）
        // どれが消えるかは、置く前の盤面と置くマスから決まる（同じ盤面で同じ手を打てば、必ず同じ石が消える）
        // そのため、CPUの先読みや ReversiRules.GetBanishPositions() の結果は、実際に置いた結果と食い違わない
        Random,
    }
}
