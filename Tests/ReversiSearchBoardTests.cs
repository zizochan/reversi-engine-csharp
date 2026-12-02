using System.Linq;
using NUnit.Framework;

namespace Zizo.Reversi.Tests
{
    public class ReversiSearchBoardTests
    {
        private const int PlayerCount = 3;

        private static ReversiBoard CreateThreePlayerBoard() =>
            ReversiTestHelper.CreateBoard(
                "#......#",
                "........",
                "...012..",
                "..2.01..",
                "..120...",
                "........",
                "#......#"
            );

        // 石に隣接した空きマスが少なく、合法手を石に隣接した空きマスだけから集める広さの盤面
        private static ReversiBoard CreateLargeThreePlayerBoard() =>
            ReversiTestHelper.CreateBoard(
                "#............#",
                "..............",
                "..............",
                "..............",
                "..............",
                "......012.....",
                ".....2.01.....",
                ".....120......",
                "..............",
                "..............",
                "..............",
                "..............",
                "#............#"
            );

        private static (ReversiSearchBoard searchBoard, ReversiBoardGeometry geometry) Prepare(
            ReversiBoard board,
            ReversiRuleOptions options = null
        )
        {
            int[] cells = board.CopyCells();
            var geometry = new ReversiBoardGeometry(board, new ReversiCpuSettings(), options);
            return (new ReversiSearchBoard(cells, geometry, PlayerCount, options), geometry);
        }

        // 差分で更新した値が、盤面全体を数え直した値と一致する
        private static void AssertMatchesRecount(
            ReversiSearchBoard searchBoard,
            ReversiBoardGeometry geometry
        )
        {
            int[] cells = searchBoard.Cells;
            Assert.AreEqual(
                cells.Count(cell => cell == ReversiBoard.Empty),
                searchBoard.EmptyCount
            );

            var moveBuffer = new int[cells.Length];
            var moveCounts = new int[PlayerCount];
            searchBoard.CountMovesOfAllPlayers(moveCounts);
            for (int player = 0; player < PlayerCount; player++)
            {
                int[] playerCells = geometry
                    .PlayableCells.Where(cell => cells[cell] == player)
                    .ToArray();
                Assert.AreEqual(playerCells.Length, searchBoard.StoneCounts[player]);
                Assert.AreEqual(
                    playerCells.Sum(cell => geometry.PositionWeights[cell]),
                    searchBoard.PositionScores[player]
                );

                // 合法手は、盤面全体を手を調べる順番に調べた場合と同じ順番で返す
                int[] expectedMoves = geometry
                    .PlayableCells.Where(cell =>
                        ReversiRules.CanPlace(cells, geometry.Topology, cell, player)
                    )
                    .ToArray();
                int moveCount = searchBoard.CollectMoves(player, moveBuffer);
                CollectionAssert.AreEqual(expectedMoves, moveBuffer.Take(moveCount));
                Assert.AreEqual(expectedMoves.Length, moveCounts[player]);
            }
        }

        // 接地ルールの時は、合法手も打てる手の数も、接地ルールで打てる手だけになる
        [Test]
        public void CollectAndCountMoves_MatchRules_WithMustGround()
        {
            ReversiBoard board = CreateThreePlayerBoard();
            var options = new ReversiRuleOptions(mustGround: true);
            var (searchBoard, _) = Prepare(board, options);
            int[] cells = searchBoard.Cells;
            var moveBuffer = new int[cells.Length];
            var moveCounts = new int[PlayerCount];

            searchBoard.CountMovesOfAllPlayers(moveCounts);
            for (int player = 0; player < PlayerCount; player++)
            {
                int[] expectedCells = ReversiRules
                    .GetLegalMoves(board, player, options)
                    .Select(position => position.Y * board.Width + position.X)
                    .ToArray();
                int moveCount = searchBoard.CollectMoves(player, moveBuffer);
                CollectionAssert.AreEquivalent(expectedCells, moveBuffer.Take(moveCount));
                Assert.AreEqual(expectedCells.Length, moveCounts[player]);
            }
        }

        // 作った直後の値が、盤面全体を数え直した値と一致する
        [Test]
        public void Constructor_MatchesRecount()
        {
            var (searchBoard, geometry) = Prepare(CreateThreePlayerBoard());

            AssertMatchesRecount(searchBoard, geometry);
        }

        // 連鎖ルールで連鎖して裏返しても、石数などの差分が盤面全体を数え直した値と一致し、戻すと元の盤面になる
        [Test]
        public void PlaceStone_MatchesRecount_WhenStonesFlipInChain()
        {
            ReversiBoard board = ReversiTestHelper.CreateBoard(".10.", ".110", ".0..");
            var options = new ReversiRuleOptions(rensaFlip: true);
            var (searchBoard, geometry) = Prepare(board, options);
            int[] original = board.CopyCells();
            int checkpoint = searchBoard.Checkpoint;

            searchBoard.PlaceStone(cell: 0, player: 0);
            ReversiRules.PlaceStone(board, x: 0, y: 0, player: 0, options);
            CollectionAssert.AreEqual(board.CopyCells(), searchBoard.Cells);
            AssertMatchesRecount(searchBoard, geometry);

            searchBoard.UndoTo(checkpoint);
            AssertMatchesRecount(searchBoard, geometry);
            CollectionAssert.AreEqual(original, searchBoard.Cells);
        }

        // ループ盤で、別の方向から同じ石を挟んでも、石数などの差分が二重に数えられない
        [Test]
        public void PlaceStone_MatchesRecount_WhenDirectionsOverlapOnLoopBoard(
            [Values] ReversiBanishMode banishMode
        )
        {
            ReversiBoard board = ReversiTestHelper.CreateBoard(".110", ".1.0");
            var options = new ReversiRuleOptions(banishMode: banishMode, loopBoard: true);
            var (searchBoard, geometry) = Prepare(board, options);
            int[] original = board.CopyCells();
            int checkpoint = searchBoard.Checkpoint;

            searchBoard.PlaceStone(cell: 0, player: 0);
            ReversiRules.PlaceStone(board, x: 0, y: 0, player: 0, options);
            CollectionAssert.AreEqual(board.CopyCells(), searchBoard.Cells);
            AssertMatchesRecount(searchBoard, geometry);

            searchBoard.UndoTo(checkpoint);
            AssertMatchesRecount(searchBoard, geometry);
            CollectionAssert.AreEqual(original, searchBoard.Cells);
        }

        // 石を何手か置いても、戻しても、盤面全体を数え直した値と一致する
        // 消滅ルール・落下ルールの時も（石が消えたり落ちたりしても、戻しても）一致する
        // 置いた後の盤面は、ReversiRules.PlaceStone() で置いた盤面と一致する
        [Test]
        public void PlaceStoneAndUndo_MatchRecount(
            [Values(false, true)] bool isLargeBoard,
            [Values] ReversiBanishMode banishMode,
            [Values(false, true)] bool gravityFall,
            [Values(false, true)] bool loopBoard,
            [Values(false, true)] bool rensaFlip
        )
        {
            ReversiBoard board = isLargeBoard
                ? CreateLargeThreePlayerBoard()
                : CreateThreePlayerBoard();
            var options = new ReversiRuleOptions(
                banishMode: banishMode,
                gravityFall: gravityFall,
                loopBoard: loopBoard,
                rensaFlip: rensaFlip
            );
            var (searchBoard, geometry) = Prepare(board, options);
            int[] original = board.CopyCells();
            ReversiBoard expectedBoard = board.Clone();
            var moveBuffer = new int[original.Length];
            var checkpoints = new int[PlayerCount * 2];

            // 消滅ルールなどで打てる手がなくなったら、そこまでにする
            int playedCount = 0;
            for (int turn = 0; turn < checkpoints.Length; turn++)
            {
                int player = turn % PlayerCount;
                int moveCount = searchBoard.CollectMoves(player, moveBuffer);
                if (moveCount == 0)
                    break;

                checkpoints[turn] = searchBoard.Checkpoint;
                int move = moveBuffer[turn % moveCount];
                searchBoard.PlaceStone(move, player);
                ReversiRules.PlaceStone(
                    expectedBoard,
                    move % board.Width,
                    move / board.Width,
                    player,
                    options
                );
                playedCount++;
                CollectionAssert.AreEqual(expectedBoard.CopyCells(), searchBoard.Cells);
                AssertMatchesRecount(searchBoard, geometry);
            }
            Assert.Greater(playedCount, 0);

            for (int turn = playedCount - 1; turn >= 0; turn--)
            {
                searchBoard.UndoTo(checkpoints[turn]);
                AssertMatchesRecount(searchBoard, geometry);
            }
            CollectionAssert.AreEqual(original, searchBoard.Cells);
        }
    }
}
