using System;

namespace Zizo.Reversi
{
    /*
    通常のリバーシに追加する特殊ルール。
    ReversiRules と CPU の探索に同じものを渡すと、そのルールで判定する（CPUもそのルールで先読みする）。
    省略した場合（null）や None を渡した場合は、特殊ルールなしの通常のリバーシになる。

    // 使い方（接地ルール）
    var options = new ReversiRuleOptions(mustGround: true);
    IReadOnlyList<ReversiPosition> moves = ReversiRules.GetLegalMoves(board, player: 0, options);
    ReversiTurn turn = ReversiRules.FindNextTurn(board, startPlayer: 0, playerCount: 2, options);
    ReversiSearchResult result = ReversiCpuSearcher.Search(board, player: 0, playerCount: 2, settings, options);

    // 注意
    ・対局中は、全ての呼び出しに同じものを渡すこと（一部だけ渡すと、打てる手やパスの判定が食い違う）
    ・作った後は変更できない（探索中に変わらないように）
    ・banishMode に ReversiBanishMode にない値を渡した場合は、例外を投げる
    */
    public sealed class ReversiRuleOptions
    {
        // 特殊ルールなし（null を渡した場合と同じ。null を避けたい時や、特殊ルールなしであることを明示したい時に使う）
        public static readonly ReversiRuleOptions None = new();

        // 接地ルール: 真下のマス（y が1大きいマス）が盤外・壁・石のいずれかのマスにしか置けない
        // 置ける条件（挟んで裏返せること）はそのままで、それに加えて接地していることが必要になる
        // 置いた後に真下の石がなくなっても、上の石はそのまま残る（落とさない）
        public bool MustGround { get; }

        // 消滅ルール: 挟んだ石の消し方（ReversiBanishMode を参照）。None の場合は消さない（全て裏返す）
        // 消えた石は空きマスになる。置いた石はそのまま残る。置ける条件（挟んで裏返せること）は変わらない
        // 連鎖ルールと一緒の時は、裏返った（消えずに残った）石から連鎖する（All の時は全て消えるため、連鎖しない）
        public ReversiBanishMode BanishMode { get; }

        // 落下ルール: 石を置いて裏返した（消した）後に、真下が空きマスの石を、盤外・壁・石の上まで落とす
        // 落とすのは盤面の全ての石。落ちた後に、裏返す判定はしない（連鎖しない）
        // 落ちた石は ReversiRules.PlaceStone() の falls で分かる
        public bool GravityFall { get; }

        // 少ない方が勝ちルール: 終局時に石の少ないプレイヤーほど上の順位になる（ReversiRules.GetPlayerResults() の順位が逆になる）
        // 打てる手や裏返し方は変わらない。CPUは石を少なくするように打つ
        public bool LessWin { get; }

        // ループ盤ルール: 盤面の上下・左右の端がつながっていて、端を越えて反対側の石と挟める（斜めも同じ）
        // 壁は越えられない。接地・落下の判定では、ループ盤でも一番下の行の下を地面とする（上下はつながらない）
        // 一手で裏返る石は、置く前の盤面で決まる（端を越えた結果、別の方向と同じ石を挟んでも、1回だけ裏返す）
        public bool LoopBoard { get; }

        // 連鎖ルール: 裏返った石を、新たに置いた石とみなして、さらに挟める石を裏返す。裏返る石がなくなるまで繰り返す
        // 置ける条件（置いたマスから挟んで裏返せること）は変わらない
        // 消滅ルールと一緒の時は、裏返った（消えずに残った）石から連鎖する（ReversiBanishMode.All の時は連鎖しない）
        // 落下ルールと一緒の時は、連鎖が終わってから石を落とす（落ちた後は連鎖しない）
        public bool RensaFlip { get; }

        public ReversiRuleOptions(
            bool mustGround = false,
            ReversiBanishMode banishMode = ReversiBanishMode.None,
            bool gravityFall = false,
            bool lessWin = false,
            bool loopBoard = false,
            bool rensaFlip = false
        )
        {
            if (!Enum.IsDefined(typeof(ReversiBanishMode), banishMode))
                throw new ArgumentOutOfRangeException(
                    nameof(banishMode),
                    "banishMode must be a defined ReversiBanishMode value"
                );

            MustGround = mustGround;
            BanishMode = banishMode;
            GravityFall = gravityFall;
            LessWin = lessWin;
            LoopBoard = loopBoard;
            RensaFlip = rensaFlip;
        }
    }
}
