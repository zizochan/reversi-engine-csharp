using NUnit.Framework;

namespace Zizo.Reversi.Tests
{
    public class ReversiEvaluatorTests
    {
        private const int PlayerCount = 2;
        private const int RootPlayer = 0;

        private static double EvaluateTerminal(ReversiBoard board, bool lessWin)
        {
            var settings = new ReversiCpuSettings();
            return CreateEvaluator(board, settings, lessWin)
                .EvaluateTerminal(CreateSearchBoard(board, settings), RootPlayer);
        }

        // 石数だけで評価する（位置・着手可能数の重みを0にする）
        private static double EvaluateByStonesOnly(ReversiBoard board, bool lessWin)
        {
            var settings = new ReversiCpuSettings
            {
                OpeningPositionWeight = 0,
                OpeningMobilityWeight = 0,
                OpeningStoneWeight = 1,
                EndingPositionWeight = 0,
                EndingMobilityWeight = 0,
                EndingStoneWeight = 1,
            };
            return CreateEvaluator(board, settings, lessWin)
                .Evaluate(CreateSearchBoard(board, settings), RootPlayer);
        }

        private static ReversiEvaluator CreateEvaluator(
            ReversiBoard board,
            ReversiCpuSettings settings,
            bool lessWin
        ) =>
            new ReversiEvaluator(
                new ReversiBoardGeometry(board, settings),
                settings,
                PlayerCount,
                lessWin
            );

        private static ReversiSearchBoard CreateSearchBoard(
            ReversiBoard board,
            ReversiCpuSettings settings
        ) =>
            new ReversiSearchBoard(
                board.CopyCells(),
                new ReversiBoardGeometry(board, settings),
                PlayerCount,
                options: null
            );

        // 終局した盤面で、相手より石が少ない場合、通常は負け・少ない方が勝ちルールでは勝ちになる
        [Test]
        public void EvaluateTerminal_FewerStonesWins_OnlyWithLessWin()
        {
            ReversiBoard board = ReversiTestHelper.CreateBoard("0111");

            Assert.Less(EvaluateTerminal(board, lessWin: false), 0);
            Assert.Greater(EvaluateTerminal(board, lessWin: true), 0);
        }

        // 終局した盤面で石数が同じなら、どちらのルールでも引き分け（0）
        [Test]
        public void EvaluateTerminal_ReturnsZero_WhenStoneCountsAreEqual(
            [Values(false, true)] bool lessWin
        )
        {
            ReversiBoard board = ReversiTestHelper.CreateBoard("0011");

            Assert.AreEqual(0, EvaluateTerminal(board, lessWin));
        }

        // 終局していない盤面でも、少ない方が勝ちルールでは石が少ない方を良い盤面とする
        [Test]
        public void Evaluate_PrefersFewerStones_OnlyWithLessWin()
        {
            ReversiBoard board = ReversiTestHelper.CreateBoard("0.111...");

            Assert.Less(EvaluateByStonesOnly(board, lessWin: false), 0);
            Assert.Greater(EvaluateByStonesOnly(board, lessWin: true), 0);
        }
    }
}
