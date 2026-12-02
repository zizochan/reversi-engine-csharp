using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Zizo.Reversi.Tests
{
    public class ReversiRulesTests
    {
        // ルールの内部処理（盤面の配列とマスのつながりを直接受け取るもの）を試すための準備
        private static (int[] cells, ReversiBoardTopology topology) Prepare(ReversiBoard board) =>
            (board.CopyCells(), board.Topology);

        private static ReversiBoard CreateSmallBoard() =>
            ReversiTestHelper.CreateBoard("....", ".01.", ".10.", "....");

        private static List<(int x, int y)> ToTuples(IEnumerable<ReversiPosition> positions) =>
            positions.Select(position => (position.X, position.Y)).ToList();

        // 挟んだ石を裏返し、変更したマスと変更前の値を、裏返した石 → 置いたマスの順に履歴へ積む
        [Test]
        public void PlaceStone_FlipsStones_AndRecordsPreviousValues()
        {
            var (cells, topology) = Prepare(ReversiTestHelper.CreateBoard(".110"));
            var undoStack = new ReversiUndoStack();

            ReversiRules.PlaceStone(
                cells,
                topology,
                cell: 0,
                player: 0,
                undoStack,
                ReversiBanishMode.None
            );

            CollectionAssert.AreEqual(new[] { 0, 0, 0, 0 }, cells);
            Assert.AreEqual(3, undoStack.Count);
            CollectionAssert.AreEqual(
                new[] { (1, 1), (2, 1), (0, ReversiBoard.Empty) },
                Enumerable
                    .Range(0, undoStack.Count)
                    .Select(index =>
                        (undoStack.GetChangedCell(index), undoStack.GetPreviousValue(index))
                    )
            );
        }

        // 3人以上の場合、挟んだ間の石は誰の石でも裏返す
        [Test]
        public void PlaceStone_FlipsAllOpponents_WithThreePlayers()
        {
            var (cells, topology) = Prepare(ReversiTestHelper.CreateBoard(".120"));

            ReversiRules.PlaceStone(
                cells,
                topology,
                cell: 0,
                player: 0,
                new ReversiUndoStack(),
                ReversiBanishMode.None
            );

            CollectionAssert.AreEqual(new[] { 0, 0, 0, 0 }, cells);
        }

        // 盤面に null を渡すと、どのメソッドも ArgumentNullException を投げる
        [Test]
        public void PublicMethods_Throw_WhenBoardIsNull()
        {
            Assert.Throws<ArgumentNullException>(() => ReversiRules.CanPlace(null, 0, 0, 0));
            Assert.Throws<ArgumentNullException>(() => ReversiRules.GetLegalMoves(null, 0));
            Assert.Throws<ArgumentNullException>(() => ReversiRules.HasAnyMove(null, 0));
            Assert.Throws<ArgumentNullException>(() => ReversiRules.IsEliminated(null, 0));
            Assert.Throws<ArgumentNullException>(() =>
                ReversiRules.GetFlipPositions(null, 0, 0, 0)
            );
            Assert.Throws<ArgumentNullException>(() => ReversiRules.PlaceStone(null, 0, 0, 0));
            Assert.Throws<ArgumentNullException>(() =>
                ReversiRules.PlaceStone(null, 0, 0, 0, out _)
            );
            Assert.Throws<ArgumentNullException>(() => ReversiRules.CheckStart(null, 2));
            Assert.Throws<ArgumentNullException>(() => ReversiRules.FindNextTurn(null, 0, 2));
            Assert.Throws<ArgumentNullException>(() => ReversiRules.GetPlayerResults(null, 2));
        }

        // 打てるのは、隣の石の持ち主以外で、その先に自分の石があるプレイヤー
        [Test]
        public void GetPlaceablePlayers_ReturnsPlayersWhoCanPlace()
        {
            var (cells, topology) = Prepare(ReversiTestHelper.CreateBoard(".120"));
            const long AllPlayers = 0b111;

            long placeablePlayers = ReversiRules.GetPlaceablePlayers(
                cells,
                topology,
                cell: 0,
                AllPlayers
            );

            Assert.AreEqual(0b101, placeablePlayers);
            for (int player = 0; player < 3; player++)
            {
                Assert.AreEqual(
                    ReversiRules.CanPlace(cells, topology, cell: 0, player),
                    (placeablePlayers & (1L << player)) != 0
                );
            }
        }

        // 間に壁や空きマスがある場合は挟めない
        [TestCase(".1#0")]
        [TestCase(".1.0")]
        [TestCase(".11.")]
        public void CanPlace_ReturnsFalse_WhenNotSandwiched(string row)
        {
            var (cells, topology) = Prepare(ReversiTestHelper.CreateBoard(row));

            Assert.IsFalse(ReversiRules.CanPlace(cells, topology, cell: 0, player: 0));
        }

        // 石が置かれているマスには打てない
        [Test]
        public void CanPlace_ReturnsFalse_WhenCellIsOccupied()
        {
            var (cells, topology) = Prepare(ReversiTestHelper.CreateBoard("0110"));

            Assert.IsFalse(ReversiRules.CanPlace(cells, topology, cell: 0, player: 0));
        }

        // 斜め方向にも裏返せる
        [Test]
        public void PlaceStone_FlipsDiagonal()
        {
            var (cells, topology) = Prepare(ReversiTestHelper.CreateBoard("...", ".1.", "..0"));

            ReversiRules.PlaceStone(
                cells,
                topology,
                cell: 0,
                player: 0,
                new ReversiUndoStack(),
                ReversiBanishMode.None
            );

            Assert.AreEqual(0, cells[1 * 3 + 1]);
        }

        // 相手の石を挟めるマスには置ける
        [Test]
        public void CanPlace_ReturnsTrue_WhenStoneCanBeFlipped()
        {
            Assert.IsTrue(ReversiRules.CanPlace(CreateSmallBoard(), x: 2, y: 0, player: 0));
        }

        // 挟めないマス・埋まっているマスには置けない
        [Test]
        public void CanPlace_ReturnsFalse_WhenNothingCanBeFlipped()
        {
            ReversiBoard board = CreateSmallBoard();
            Assert.IsFalse(ReversiRules.CanPlace(board, x: 0, y: 0, player: 0));
            Assert.IsFalse(ReversiRules.CanPlace(board, x: 1, y: 1, player: 0));
        }

        // 間に壁がある場合は挟めない
        [Test]
        public void CanPlace_ReturnsFalse_WhenWallIsBetween()
        {
            Assert.IsFalse(
                ReversiRules.CanPlace(ReversiTestHelper.CreateBoard(".1#0"), x: 0, y: 0, player: 0)
            );
        }

        // 盤外の座標は呼び出し側の誤りとして例外にする
        [Test]
        public void CanPlace_Throws_WhenOutOfBoard()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                ReversiRules.CanPlace(CreateSmallBoard(), x: 4, y: 0, player: 0)
            );
        }

        private static readonly ReversiRuleOptions MustGroundOptions = new(mustGround: true);

        // 接地ルールのテスト用の盤面（一番下の行が地面）
        // プレイヤー0は (2, 0)（石の上）、(1, 1)（真下が空き）、(4, 2)（一番下の行）に挟んで置ける
        private static ReversiBoard CreateGroundBoard() =>
            ReversiTestHelper.CreateBoard("......", "..10..", "..01..");

        // 接地ルールでは、挟めても真下が空きのマスには置けない。一番下の行と、石の上には置ける
        [Test]
        public void GetLegalMoves_MustGround_ExcludesCellsAboveEmpty()
        {
            ReversiBoard board = CreateGroundBoard();

            CollectionAssert.AreEqual(
                new List<(int x, int y)> { (2, 0), (1, 1), (4, 2) },
                ToTuples(ReversiRules.GetLegalMoves(board, player: 0))
            );
            CollectionAssert.AreEqual(
                new List<(int x, int y)> { (2, 0), (4, 2) },
                ToTuples(ReversiRules.GetLegalMoves(board, player: 0, MustGroundOptions))
            );
            Assert.IsFalse(ReversiRules.CanPlace(board, x: 1, y: 1, player: 0, MustGroundOptions));
        }

        // 接地ルールでは、真下が壁のマスにも置ける
        [Test]
        public void CanPlace_MustGround_ReturnsTrue_WhenCellBelowIsWall()
        {
            Assert.IsTrue(
                ReversiRules.CanPlace(
                    ReversiTestHelper.CreateBoard(".10", "#.."),
                    x: 0,
                    y: 0,
                    player: 0,
                    MustGroundOptions
                )
            );
        }

        // 接地ルールでは、接地していなくても挟めることは変わらない（接地していれば置ける）
        [Test]
        public void CanPlace_MustGround_ReturnsFalse_WhenNothingCanBeFlipped()
        {
            Assert.IsFalse(
                ReversiRules.CanPlace(CreateGroundBoard(), x: 0, y: 2, player: 0, MustGroundOptions)
            );
        }

        // 接地ルールで置けないマスは、裏返るマスもなく、置いても盤面は変わらない
        [Test]
        public void GetFlipPositionsAndPlaceStone_MustGround_DoNothing_WhenNotGrounded()
        {
            ReversiBoard board = CreateGroundBoard();
            ReversiBoard original = board.Clone();

            Assert.IsEmpty(
                ReversiRules.GetFlipPositions(board, x: 1, y: 1, player: 0, MustGroundOptions)
            );
            Assert.IsFalse(
                ReversiRules.PlaceStone(board, x: 1, y: 1, player: 0, MustGroundOptions)
            );
            Assert.IsFalse(
                ReversiRules.PlaceStone(board, x: 1, y: 1, player: 0, out _, MustGroundOptions)
            );
            Assert.IsTrue(board.ContentEquals(original));
        }

        // 接地ルールで置ける場合は、通常と同じように裏返す
        [Test]
        public void PlaceStone_MustGround_FlipsStones_WhenGrounded()
        {
            ReversiBoard board = CreateGroundBoard();

            Assert.IsTrue(
                ReversiRules.PlaceStone(
                    board,
                    x: 4,
                    y: 2,
                    player: 0,
                    out IReadOnlyList<ReversiPosition> flipPositions,
                    MustGroundOptions
                )
            );
            CollectionAssert.AreEqual(new List<(int x, int y)> { (3, 2) }, ToTuples(flipPositions));
        }

        // 接地ルールで、浮いたマスにしか打てない場合はパスになり、全員打てなければ終局
        [Test]
        public void FindNextTurn_MustGround_IsGameOver_WhenOnlyFloatingMovesExist()
        {
            ReversiBoard board = ReversiTestHelper.CreateBoard(".10", "...");

            Assert.AreEqual(
                0,
                ReversiRules.FindNextTurn(board, startPlayer: 0, playerCount: 2).Player
            );
            Assert.IsTrue(
                ReversiRules
                    .FindNextTurn(board, startPlayer: 0, playerCount: 2, MustGroundOptions)
                    .IsGameOver
            );
            Assert.IsTrue(
                ReversiRules
                    .FindNextTurn(
                        board,
                        startTurnNumber: 0,
                        ReversiTurnOrder.Rotation(playerCount: 2),
                        MustGroundOptions
                    )
                    .IsGameOver
            );
            Assert.IsFalse(ReversiRules.HasAnyMove(board, player: 0, MustGroundOptions));
        }

        // 接地ルールで、浮いたマスにしか打てない人がいる場合は始められない
        [Test]
        public void CheckStart_MustGround_ReturnsPlayerCannotMove_WhenOnlyFloatingMovesExist()
        {
            ReversiBoard board = ReversiTestHelper.CreateBoard(".01.", "....");

            Assert.IsTrue(ReversiRules.CheckStart(board, playerCount: 2).CanStart);
            ReversiStartCheck startCheck = ReversiRules.CheckStart(
                board,
                playerCount: 2,
                MustGroundOptions
            );
            Assert.AreEqual(ReversiStartError.PlayerCannotMove, startCheck.Error);
        }

        // 消滅ルールでは、挟んだ石は裏返らずに消え、置いた石だけが残る。消したマスを返す
        [Test]
        public void PlaceStone_RemovesSandwichedStones_WithBanishAll()
        {
            ReversiBoard board = ReversiTestHelper.CreateBoard(".110");

            Assert.IsTrue(
                ReversiRules.PlaceStone(
                    board,
                    x: 0,
                    y: 0,
                    player: 0,
                    out IReadOnlyList<ReversiPosition> flipPositions,
                    new ReversiRuleOptions(banishMode: ReversiBanishMode.All)
                )
            );
            Assert.IsTrue(board.ContentEquals(ReversiTestHelper.CreateBoard("0..0")));
            CollectionAssert.AreEqual(
                new List<(int x, int y)> { (1, 0), (2, 0) },
                ToTuples(flipPositions)
            );
        }

        // 消滅ルールの時は、挟んだ石が全て消えるマスになる。消滅ルールでない場合は空
        [Test]
        public void GetBanishPositions_ReturnsAllFlipPositions_WithBanishAll()
        {
            ReversiBoard board = ReversiTestHelper.CreateBoard(".110");

            CollectionAssert.AreEqual(
                new List<(int x, int y)> { (1, 0), (2, 0) },
                ToTuples(
                    ReversiRules.GetBanishPositions(
                        board,
                        x: 0,
                        y: 0,
                        player: 0,
                        new ReversiRuleOptions(banishMode: ReversiBanishMode.All)
                    )
                )
            );
            CollectionAssert.IsEmpty(ReversiRules.GetBanishPositions(board, x: 0, y: 0, player: 0));
        }

        // 隣だけ消滅ルールでは、挟んだ石のうち置いた石の隣の1個だけが消え、残りは裏返る（方向ごとに1個）
        // flipPositions には、裏返った石と消えた石の両方が入る
        [Test]
        public void PlaceStone_RemovesOnlyAdjacentStonePerDirection_WithBanishAdjacent()
        {
            ReversiBoard board = ReversiTestHelper.CreateBoard(".1110", "1....", "0....");
            var options = new ReversiRuleOptions(banishMode: ReversiBanishMode.Adjacent);

            CollectionAssert.AreEquivalent(
                new List<(int x, int y)> { (1, 0), (0, 1) },
                ToTuples(ReversiRules.GetBanishPositions(board, x: 0, y: 0, player: 0, options))
            );
            Assert.IsTrue(
                ReversiRules.PlaceStone(
                    board,
                    x: 0,
                    y: 0,
                    player: 0,
                    out IReadOnlyList<ReversiPosition> flipPositions,
                    options
                )
            );
            Assert.AreEqual(
                ReversiTestHelper.CreateBoard("0.000", ".....", "0....").ToString(),
                board.ToString()
            );
            CollectionAssert.AreEquivalent(
                new List<(int x, int y)> { (1, 0), (2, 0), (3, 0), (0, 1) },
                ToTuples(flipPositions)
            );
        }

        // 隣だけ消滅ルールと連鎖ルールが一緒の時は、裏返って残った石から連鎖し、連鎖で挟んだ石も隣の1個が消える
        // (1, 0) は消え、(2, 0) は裏返る。(2, 0) から下の (2, 1) を挟み、(2, 0) の隣の (2, 1) が消える
        [Test]
        public void PlaceStone_ChainsFromFlippedStones_WithBanishAdjacentAndRensaFlip()
        {
            ReversiBoard board = ReversiTestHelper.CreateBoard(".110", "..1.", "..0.");
            var options = new ReversiRuleOptions(
                rensaFlip: true,
                banishMode: ReversiBanishMode.Adjacent
            );

            Assert.IsTrue(
                ReversiRules.PlaceStone(
                    board,
                    x: 0,
                    y: 0,
                    player: 0,
                    out IReadOnlyList<ReversiPosition> flipPositions,
                    out IReadOnlyList<int> flipChainSteps,
                    out _,
                    options
                )
            );
            Assert.AreEqual(
                ReversiTestHelper.CreateBoard("0.00", "....", "..0.").ToString(),
                board.ToString()
            );
            CollectionAssert.AreEqual(
                new List<(int x, int y)> { (1, 0), (2, 0), (2, 1) },
                ToTuples(flipPositions)
            );
            CollectionAssert.AreEqual(new[] { 0, 0, 1 }, flipChainSteps);
        }

        // ランダム1個消滅ルールでは、挟んだ石のうち1個だけが消え、残りは裏返る
        // 消える石は GetBanishPositions() と一致し、同じ盤面で同じ手を打てば同じ石が消える
        [Test]
        public void PlaceStone_RemovesOneStone_SameAsGetBanishPositions_WithBanishRandom()
        {
            ReversiBoard board = ReversiTestHelper.CreateBoard(".11110");
            ReversiBoard sameBoard = board.Clone();
            var options = new ReversiRuleOptions(banishMode: ReversiBanishMode.Random);

            IReadOnlyList<ReversiPosition> banishPositions = ReversiRules.GetBanishPositions(
                board,
                x: 0,
                y: 0,
                player: 0,
                options
            );
            Assert.IsTrue(ReversiRules.PlaceStone(board, x: 0, y: 0, player: 0, options));
            Assert.IsTrue(ReversiRules.PlaceStone(sameBoard, x: 0, y: 0, player: 0, options));

            Assert.AreEqual(1, banishPositions.Count);
            for (int x = 1; x <= 4; x++)
            {
                bool isBanished = banishPositions[0].X == x;
                Assert.AreEqual(isBanished ? ReversiBoard.Empty : 0, board.GetCell(x, 0));
            }
            Assert.AreEqual(sameBoard.ToString(), board.ToString());
        }

        // ランダム1個消滅ルールでは、盤面が違えば、挟んだ列のどの位置の石も消えうる
        // 挟む列に関係しない2行目の石の並びだけを変えた盤面で、消える位置が全て出てくることを確かめる
        [Test]
        public void PlaceStone_RemovesVariousPositions_WithBanishRandom()
        {
            const int SecondRowPatternCount = 32;
            const int SecondRowWidth = 5;
            var options = new ReversiRuleOptions(banishMode: ReversiBanishMode.Random);
            var banishedXs = new HashSet<int>();
            for (int pattern = 0; pattern < SecondRowPatternCount; pattern++)
            {
                string secondRow = new(
                    Enumerable
                        .Range(0, SecondRowWidth)
                        .Select(bit => ((pattern >> bit) & 1) == 1 ? '#' : '.')
                        .ToArray()
                );
                ReversiBoard board = ReversiTestHelper.CreateBoard(".1110", secondRow);
                foreach (
                    ReversiPosition position in ReversiRules.GetBanishPositions(
                        board,
                        x: 0,
                        y: 0,
                        player: 0,
                        options
                    )
                )
                {
                    banishedXs.Add(position.X);
                }
            }

            CollectionAssert.AreEquivalent(new[] { 1, 2, 3 }, banishedXs);
        }

        // 落下ルールでは、真下が空きマスの石を、列ごとに下の石から順に、盤外・壁・石の上まで落とす
        [Test]
        public void ApplyGravity_DropsStonesOntoBottomWallOrStone()
        {
            ReversiBoard board = ReversiTestHelper.CreateBoard("01", "..", "1#", "..");

            IReadOnlyList<ReversiStoneFall> falls = ReversiRules.ApplyGravity(board);

            Assert.IsTrue(
                board.ContentEquals(ReversiTestHelper.CreateBoard("..", ".1", "0#", "1.")),
                board.ToString()
            );
            CollectionAssert.AreEqual(
                new List<((int x, int y) from, (int x, int y) to)>
                {
                    ((0, 2), (0, 3)),
                    ((0, 0), (0, 2)),
                    ((1, 0), (1, 1)),
                },
                falls.Select(fall => ((fall.From.X, fall.From.Y), (fall.To.X, fall.To.Y))).ToList()
            );
        }

        // 落下ルールでは、裏返した後に落とす。裏返した位置は落ちる前の位置で返す
        [Test]
        public void PlaceStone_GravityFall_DropsAfterFlipping()
        {
            ReversiBoard board = ReversiTestHelper.CreateBoard("...", "01.", "...");

            Assert.IsTrue(
                ReversiRules.PlaceStone(
                    board,
                    x: 2,
                    y: 1,
                    player: 0,
                    out IReadOnlyList<ReversiPosition> flipPositions,
                    out IReadOnlyList<ReversiStoneFall> falls,
                    new ReversiRuleOptions(gravityFall: true)
                )
            );
            Assert.IsTrue(
                board.ContentEquals(ReversiTestHelper.CreateBoard("...", "...", "000")),
                board.ToString()
            );
            CollectionAssert.AreEqual(new List<(int x, int y)> { (1, 1) }, ToTuples(flipPositions));
            Assert.AreEqual(3, falls.Count);
        }

        // 落下ルールでは、落ちた後に挟む形になっても裏返さない（連鎖しない）
        [Test]
        public void PlaceStone_GravityFall_DoesNotChain()
        {
            ReversiBoard board = ReversiTestHelper.CreateBoard(".0...", "1.10.");

            Assert.IsTrue(
                ReversiRules.PlaceStone(
                    board,
                    x: 4,
                    y: 1,
                    player: 1,
                    out _,
                    out IReadOnlyList<ReversiStoneFall> falls,
                    new ReversiRuleOptions(gravityFall: true)
                )
            );
            Assert.IsTrue(
                board.ContentEquals(ReversiTestHelper.CreateBoard(".....", "10111")),
                board.ToString()
            );
            Assert.AreEqual(1, falls.Count);
        }

        // 落下ルールでない場合は、石は落ちない
        [Test]
        public void PlaceStone_DoesNotDrop_WithoutGravityFall()
        {
            ReversiBoard board = ReversiTestHelper.CreateBoard("...", "01.", "...");

            Assert.IsTrue(
                ReversiRules.PlaceStone(
                    board,
                    x: 2,
                    y: 1,
                    player: 0,
                    out _,
                    out IReadOnlyList<ReversiStoneFall> falls
                )
            );
            Assert.IsTrue(board.ContentEquals(ReversiTestHelper.CreateBoard("...", "000", "...")));
            Assert.IsEmpty(falls);
        }

        // 消滅ルールでも、置けるマスと消えるマス（裏返るマス）は変わらない
        [Test]
        public void GetFlipPositions_ReturnsSameAsNormal_WithBanishAll()
        {
            ReversiBoard board = CreateSmallBoard();
            var options = new ReversiRuleOptions(banishMode: ReversiBanishMode.All);

            CollectionAssert.AreEqual(
                ToTuples(ReversiRules.GetLegalMoves(board, player: 0)),
                ToTuples(ReversiRules.GetLegalMoves(board, player: 0, options))
            );
            CollectionAssert.AreEqual(
                ToTuples(ReversiRules.GetFlipPositions(board, x: 2, y: 0, player: 0)),
                ToTuples(ReversiRules.GetFlipPositions(board, x: 2, y: 0, player: 0, options))
            );
        }

        // 打てるマスを、左上から行ごとの順で返す
        [Test]
        public void GetLegalMoves_ReturnsMovesInRowOrder()
        {
            CollectionAssert.AreEqual(
                new List<(int x, int y)> { (4, 2), (5, 3), (2, 4), (3, 5) },
                ToTuples(
                    ReversiRules.GetLegalMoves(ReversiTestHelper.CreateStandardBoard(), player: 0)
                )
            );
        }

        // 裏返るマスの一覧を返す。盤面は変えない
        [Test]
        public void GetFlipPositions_ReturnsFlippedCells_AndKeepsBoard()
        {
            ReversiBoard board = ReversiTestHelper.CreateBoard(".110");

            CollectionAssert.AreEqual(
                new List<(int x, int y)> { (1, 0), (2, 0) },
                ToTuples(ReversiRules.GetFlipPositions(board, x: 0, y: 0, player: 0))
            );
            Assert.AreEqual(ReversiBoard.Empty, board.GetCell(0, 0));
            Assert.AreEqual(2, board.CountCells(1));
        }

        // 置けないマスでは、裏返るマスはない
        [Test]
        public void GetFlipPositions_ReturnsEmpty_WhenCannotPlace()
        {
            Assert.IsEmpty(
                ReversiRules.GetFlipPositions(CreateSmallBoard(), x: 0, y: 0, player: 0)
            );
        }

        // 置いたマスと挟んだ石が自分の色になる
        [Test]
        public void PlaceStone_FlipsSandwichedStones()
        {
            ReversiBoard board = CreateSmallBoard();
            Assert.IsTrue(ReversiRules.PlaceStone(board, x: 2, y: 0, player: 0));
            Assert.AreEqual(0, board.GetCell(2, 0));
            Assert.AreEqual(0, board.GetCell(2, 1));
            Assert.AreEqual(4, board.CountCells(0));
            Assert.AreEqual(1, board.CountCells(1));
        }

        // 複数方向を同時に裏返す
        [Test]
        public void PlaceStone_FlipsMultipleDirections()
        {
            ReversiBoard board = ReversiTestHelper.CreateBoard(".10.", "11..", "0...", "....");
            Assert.IsTrue(ReversiRules.PlaceStone(board, x: 0, y: 0, player: 0));
            Assert.AreEqual(0, board.GetCell(1, 0));
            Assert.AreEqual(0, board.GetCell(0, 1));
            // 斜めは挟めていないので裏返らない
            Assert.AreEqual(1, board.GetCell(1, 1));
        }

        // 置けないマスでは盤面が変わらない
        [Test]
        public void PlaceStone_ReturnsFalse_AndKeepsBoard_WhenCannotPlace()
        {
            ReversiBoard board = CreateSmallBoard();
            Assert.IsFalse(ReversiRules.PlaceStone(board, x: 0, y: 0, player: 0));
            Assert.AreEqual(ReversiBoard.Empty, board.GetCell(0, 0));
        }

        // 置くと同時に、裏返したマスを GetFlipPositions() と同じ順で返す
        [Test]
        public void PlaceStone_ReturnsFlipPositions_SameAsGetFlipPositions()
        {
            ReversiBoard board = ReversiTestHelper.CreateBoard(".10.", "11..", "0...", "....");
            List<(int x, int y)> expected = ToTuples(
                ReversiRules.GetFlipPositions(board, x: 0, y: 0, player: 0)
            );

            Assert.IsTrue(
                ReversiRules.PlaceStone(
                    board,
                    x: 0,
                    y: 0,
                    player: 0,
                    out IReadOnlyList<ReversiPosition> flipPositions
                )
            );
            CollectionAssert.AreEqual(expected, ToTuples(flipPositions));
            Assert.AreEqual(2, flipPositions.Count);
        }

        // 置けない場合は、裏返したマスは空
        [Test]
        public void PlaceStone_ReturnsEmptyFlipPositions_WhenCannotPlace()
        {
            ReversiBoard board = CreateSmallBoard();

            Assert.IsFalse(
                ReversiRules.PlaceStone(
                    board,
                    x: 0,
                    y: 0,
                    player: 0,
                    out IReadOnlyList<ReversiPosition> flipPositions
                )
            );
            Assert.IsEmpty(flipPositions);
        }

        [Test]
        public void HasAnyMove_ReturnsFalse_WhenNoMoveExists()
        {
            ReversiBoard board = ReversiTestHelper.CreateBoard("00..", "....", "....", "....");
            Assert.IsFalse(ReversiRules.HasAnyMove(board, player: 0));
            Assert.IsFalse(ReversiRules.HasAnyMove(board, player: 1));
            Assert.IsTrue(ReversiRules.HasAnyMove(CreateSmallBoard(), player: 1));
        }

        // 盤面に石が1つもないプレイヤーだけが脱落している
        [Test]
        public void IsEliminated_ReturnsTrue_OnlyWhenPlayerHasNoStone()
        {
            ReversiBoard board = ReversiTestHelper.CreateBoard("01.", "...");
            Assert.IsFalse(ReversiRules.IsEliminated(board, player: 0));
            Assert.IsFalse(ReversiRules.IsEliminated(board, player: 1));
            Assert.IsTrue(ReversiRules.IsEliminated(board, player: 2));
        }

        // 脱落したプレイヤーは打てない（以降ずっとパスになる）
        [Test]
        public void IsEliminated_PlayerHasNoMove()
        {
            ReversiBoard board = ReversiTestHelper.CreateBoard("0101.", ".....");
            Assert.IsTrue(ReversiRules.IsEliminated(board, player: 2));
            Assert.IsFalse(ReversiRules.HasAnyMove(board, player: 2));
        }

        // 最後のプレイヤーの次は、最初のプレイヤーに戻る
        [TestCase(0, 1)]
        [TestCase(1, 2)]
        [TestCase(2, 0)]
        public void GetNextPlayer_WrapsAround(int player, int expected)
        {
            Assert.AreEqual(expected, ReversiRules.GetNextPlayer(player, playerCount: 3));
        }

        // 打てるプレイヤーがいれば、そのプレイヤーの手番になる
        [Test]
        public void FindNextTurn_ReturnsStartPlayer_WhenStartPlayerCanMove()
        {
            ReversiTurn turn = ReversiRules.FindNextTurn(
                ReversiTestHelper.CreateBoard("01."),
                startPlayer: 0,
                playerCount: 2
            );

            Assert.AreEqual(0, turn.Player);
            Assert.IsFalse(turn.IsGameOver);
            Assert.IsEmpty(turn.PassedPlayers);
        }

        // 打てないプレイヤーを飛ばし、最後のプレイヤーの次は最初のプレイヤーに戻る
        [Test]
        public void FindNextTurn_SkipsPassedPlayers_AndWrapsAround()
        {
            ReversiTurn turn = ReversiRules.FindNextTurn(
                ReversiTestHelper.CreateBoard("01."),
                startPlayer: 2,
                playerCount: 3
            );

            Assert.AreEqual(0, turn.Player);
            CollectionAssert.AreEqual(new[] { 2 }, turn.PassedPlayers);
        }

        // 全員打てなければ終局
        [Test]
        public void FindNextTurn_IsGameOver_WhenNobodyCanMove()
        {
            ReversiTurn turn = ReversiRules.FindNextTurn(
                ReversiTestHelper.CreateBoard("00."),
                startPlayer: 0,
                playerCount: 2
            );

            Assert.IsTrue(turn.IsGameOver);
            Assert.AreEqual(ReversiTurn.NoPlayer, turn.Player);
            CollectionAssert.AreEqual(new[] { 0, 1 }, turn.PassedPlayers);
        }

        [TestCase(2, 2)]
        [TestCase(-1, 2)]
        [TestCase(0, 1)]
        public void FindNextTurn_Throws_WhenPlayerIsInvalid(int startPlayer, int playerCount)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                ReversiRules.FindNextTurn(CreateSmallBoard(), startPlayer, playerCount)
            );
        }

        // 二手連続（0, 0, 1, 1, …）の順番
        private static ReversiTurnOrder CreateDoubleMoveOrder() =>
            new(playerCount: 2, turnNumber => turnNumber / 2 % 2);

        // 手番の数の上限に達したら、打てるプレイヤーがいても終局する（TurnNumber は上限の通し番号）
        [Test]
        public void FindNextTurn_ReturnsGameOver_WhenEndTurnNumberIsReached()
        {
            var turnOrder = new ReversiTurnOrder(
                playerCount: 2,
                turnNumber => turnNumber % 2,
                endTurnNumber: 2
            );
            ReversiBoard board = ReversiTestHelper.CreateStandardBoard();

            ReversiTurn beforeEnd = ReversiRules.FindNextTurn(board, 1, turnOrder);
            Assert.AreEqual(1, beforeEnd.Player);
            Assert.AreEqual(1, beforeEnd.TurnNumber);

            ReversiTurn atEnd = ReversiRules.FindNextTurn(board, 2, turnOrder);
            Assert.IsTrue(atEnd.IsGameOver);
            Assert.AreEqual(2, atEnd.TurnNumber);
            Assert.IsEmpty(atEnd.PassedPlayers);

            // 上限を超えた通し番号から調べた場合は、TurnNumber はその番号のまま
            ReversiTurn afterEnd = ReversiRules.FindNextTurn(board, 3, turnOrder);
            Assert.IsTrue(afterEnd.IsGameOver);
            Assert.AreEqual(3, afterEnd.TurnNumber);
            Assert.IsEmpty(afterEnd.PassedPlayers);
        }

        // パスしている途中で手番の数の上限に達しても終局する（パスも1手番と数える）
        [Test]
        public void FindNextTurn_CountsPassesTowardEndTurnNumber()
        {
            var turnOrder = new ReversiTurnOrder(
                playerCount: 3,
                turnNumber => turnNumber % 3,
                endTurnNumber: 2
            );

            // プレイヤー2しか打てない盤面で、プレイヤー0から調べると、0・1がパスした後に上限に達する
            ReversiTurn turn = ReversiRules.FindNextTurn(
                ReversiTestHelper.CreateBoard("21."),
                0,
                turnOrder
            );

            Assert.IsTrue(turn.IsGameOver);
            Assert.AreEqual(2, turn.TurnNumber);
            CollectionAssert.AreEqual(new[] { 0, 1 }, turn.PassedPlayers);
        }

        // turnOrder を渡すと、通し番号からその手番のプレイヤーを決める
        [Test]
        public void FindNextTurn_UsesTurnOrder()
        {
            ReversiTurn turn = ReversiRules.FindNextTurn(
                ReversiTestHelper.CreateBoard("01."),
                startTurnNumber: 1,
                CreateDoubleMoveOrder()
            );

            Assert.AreEqual(0, turn.Player);
            Assert.AreEqual(1, turn.TurnNumber);
            Assert.IsEmpty(turn.PassedPlayers);
        }

        // パスも1手番と数え、通し番号の順に次の手番を調べる
        [Test]
        public void FindNextTurn_SkipsPassedTurns_WithTurnOrder()
        {
            ReversiTurn turn = ReversiRules.FindNextTurn(
                ReversiTestHelper.CreateBoard("10."),
                startTurnNumber: 0,
                CreateDoubleMoveOrder()
            );

            Assert.AreEqual(1, turn.Player);
            Assert.AreEqual(2, turn.TurnNumber);
            CollectionAssert.AreEqual(new[] { 0, 0 }, turn.PassedPlayers);
        }

        // 順番に関わらず、全員が続けてパスしたら終局
        [Test]
        public void FindNextTurn_IsGameOver_WhenEveryPlayerPassed_WithTurnOrder()
        {
            ReversiTurn turn = ReversiRules.FindNextTurn(
                ReversiTestHelper.CreateBoard("00."),
                startTurnNumber: 0,
                CreateDoubleMoveOrder()
            );

            Assert.IsTrue(turn.IsGameOver);
            Assert.AreEqual(3, turn.TurnNumber);
            CollectionAssert.AreEqual(new[] { 0, 0, 1 }, turn.PassedPlayers);
        }

        // 打てるプレイヤーに手番が回ってこない順番の場合は例外を投げる
        [Test]
        public void FindNextTurn_Throws_WhenTurnOrderSkipsMovablePlayer()
        {
            // プレイヤー2だけが打てるが、手番は0と1にしか回ってこない
            var turnOrder = new ReversiTurnOrder(playerCount: 3, turnNumber => turnNumber % 2);

            Assert.Throws<InvalidOperationException>(() =>
                ReversiRules.FindNextTurn(ReversiTestHelper.CreateBoard("21."), 0, turnOrder)
            );
        }

        [Test]
        public void FindNextTurn_Throws_WhenTurnOrderArgumentsAreInvalid()
        {
            Assert.Throws<ArgumentNullException>(() =>
                ReversiRules.FindNextTurn(CreateSmallBoard(), 0, turnOrder: null)
            );
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                ReversiRules.FindNextTurn(CreateSmallBoard(), -1, CreateDoubleMoveOrder())
            );
        }

        // 石数が同じプレイヤーは同じ順位になり、次の順位は人数分飛ぶ
        [Test]
        public void GetPlayerResults_ReturnsStoneCountsAndRanks()
        {
            IReadOnlyList<ReversiPlayerResult> results = ReversiRules.GetPlayerResults(
                ReversiTestHelper.CreateBoard("0011.2"),
                playerCount: 3
            );

            CollectionAssert.AreEqual(new[] { 0, 1, 2 }, results.Select(result => result.Player));
            CollectionAssert.AreEqual(
                new[] { 2, 2, 1 },
                results.Select(result => result.StoneCount)
            );
            CollectionAssert.AreEqual(new[] { 1, 1, 3 }, results.Select(result => result.Rank));
        }

        private static readonly ReversiRuleOptions LoopBoardOptions = new(loopBoard: true);

        // ループ盤では、端を越えて反対側の石と挟める
        [Test]
        public void PlaceStone_FlipsAcrossEdge_WithLoopBoard()
        {
            ReversiBoard board = ReversiTestHelper.CreateBoard(".#01");

            Assert.IsFalse(ReversiRules.CanPlace(board, x: 0, y: 0, player: 0));
            Assert.IsTrue(ReversiRules.PlaceStone(board, x: 0, y: 0, player: 0, LoopBoardOptions));
            Assert.AreEqual(ReversiTestHelper.CreateBoard("0#00").ToString(), board.ToString());
        }

        // ループ盤でも、壁は越えられない
        [Test]
        public void CanPlace_DoesNotCrossWall_WithLoopBoard()
        {
            ReversiBoard board = ReversiTestHelper.CreateBoard(".#01#");

            Assert.IsFalse(ReversiRules.CanPlace(board, x: 0, y: 0, player: 0, LoopBoardOptions));
        }

        // ループ盤で、別の方向から同じ石を挟んだ場合は、1回だけ裏返す（裏返るマスの一覧にも1回だけ入る）
        // 縦2マスの盤では、右と右下（右上）の方向が (2, 0) で重なる
        [Test]
        public void PlaceStone_FlipsEachStoneOnce_WhenDirectionsOverlapOnLoopBoard()
        {
            ReversiBoard board = ReversiTestHelper.CreateBoard(".110", ".1.0");

            CollectionAssert.AreEqual(
                new[] { (1, 0), (2, 0), (1, 1) },
                ToTuples(
                    ReversiRules.GetFlipPositions(board, x: 0, y: 0, player: 0, LoopBoardOptions)
                )
            );
            Assert.IsTrue(
                ReversiRules.PlaceStone(
                    board,
                    x: 0,
                    y: 0,
                    player: 0,
                    out IReadOnlyList<ReversiPosition> flipPositions,
                    LoopBoardOptions
                )
            );
            CollectionAssert.AreEqual(new[] { (1, 0), (2, 0), (1, 1) }, ToTuples(flipPositions));
            Assert.AreEqual(
                ReversiTestHelper.CreateBoard("0000", ".0.0").ToString(),
                board.ToString()
            );
        }

        // ループ盤でも、接地ルールの地面は盤面の一番下のまま（一番下の行の下は、上の行につながらない）
        [Test]
        public void CanPlace_TreatsBottomRowAsGround_WithLoopBoardAndMustGround()
        {
            ReversiBoard board = ReversiTestHelper.CreateBoard("....", "1.01");
            var options = new ReversiRuleOptions(mustGround: true, loopBoard: true);

            Assert.IsTrue(ReversiRules.CanPlace(board, x: 1, y: 1, player: 0, options));
            Assert.IsFalse(ReversiRules.CanPlace(board, x: 1, y: 1, player: 0, MustGroundOptions));
        }

        private static readonly ReversiRuleOptions RensaFlipOptions = new(rensaFlip: true);

        // (0, 0) に置くと (1, 0) が裏返り、そこから (1, 1)、さらに (2, 1) と連鎖して裏返る盤面
        private static ReversiBoard CreateRensaBoard() =>
            ReversiTestHelper.CreateBoard(".10.", ".110", ".0..");

        // 連鎖ルールでは、裏返った石からも挟んで裏返し、裏返る石がなくなるまで繰り返す
        [Test]
        public void PlaceStone_FlipsInChain_WithRensaFlip()
        {
            ReversiBoard board = CreateRensaBoard();

            CollectionAssert.AreEqual(
                new[] { (1, 0), (1, 1), (2, 1) },
                ToTuples(
                    ReversiRules.GetFlipPositions(board, x: 0, y: 0, player: 0, RensaFlipOptions)
                )
            );
            Assert.IsTrue(
                ReversiRules.PlaceStone(
                    board,
                    x: 0,
                    y: 0,
                    player: 0,
                    out IReadOnlyList<ReversiPosition> flipPositions,
                    out IReadOnlyList<int> flipChainSteps,
                    out _,
                    RensaFlipOptions
                )
            );
            CollectionAssert.AreEqual(new[] { (1, 0), (1, 1), (2, 1) }, ToTuples(flipPositions));
            CollectionAssert.AreEqual(new[] { 0, 1, 2 }, flipChainSteps);
            Assert.AreEqual(
                ReversiTestHelper.CreateBoard("000.", ".000", ".0..").ToString(),
                board.ToString()
            );
        }

        // 連鎖ルールでない場合は、置いたマスから挟んだ石だけを裏返す
        [Test]
        public void PlaceStone_DoesNotChain_WithoutRensaFlip()
        {
            ReversiBoard board = CreateRensaBoard();

            Assert.IsTrue(
                ReversiRules.PlaceStone(
                    board,
                    x: 0,
                    y: 0,
                    player: 0,
                    out _,
                    out IReadOnlyList<int> flipChainSteps,
                    out _
                )
            );
            CollectionAssert.AreEqual(new[] { 0 }, flipChainSteps);
            Assert.AreEqual(
                ReversiTestHelper.CreateBoard("000.", ".110", ".0..").ToString(),
                board.ToString()
            );
        }

        // 消滅ルールと一緒の時は、挟んだ石が消えて残らないため、連鎖しない
        [Test]
        public void PlaceStone_DoesNotChain_WithRensaFlipAndBanishAll()
        {
            ReversiBoard board = CreateRensaBoard();
            var options = new ReversiRuleOptions(
                banishMode: ReversiBanishMode.All,
                rensaFlip: true
            );

            Assert.IsTrue(ReversiRules.PlaceStone(board, x: 0, y: 0, player: 0, options));
            Assert.AreEqual(
                ReversiTestHelper.CreateBoard("0.0.", ".110", ".0..").ToString(),
                board.ToString()
            );
        }

        // ループ盤で連鎖した時に、一周して裏返した石自身に戻っても、自分の石だけで挟んだことにはしない
        // (1, 0) が裏返った後、縦の列 (1, 1), (1, 2) は (1, 0) 自身にしか挟まれていないため、裏返らない
        [Test]
        public void PlaceStone_DoesNotSandwichWithItself_WithRensaFlipAndLoopBoard()
        {
            ReversiBoard board = ReversiTestHelper.CreateBoard(".10", ".1.", ".1.");
            var options = new ReversiRuleOptions(loopBoard: true, rensaFlip: true);

            Assert.IsTrue(ReversiRules.PlaceStone(board, x: 0, y: 0, player: 0, options));
            Assert.AreEqual(
                ReversiTestHelper.CreateBoard("000", ".1.", ".1.").ToString(),
                board.ToString()
            );
        }

        // 少ない方が勝ちルールでは、石の少ないプレイヤーほど上の順位になる（石数は変わらない）
        [Test]
        public void GetPlayerResults_RanksFewerStonesHigher_WithLessWin()
        {
            IReadOnlyList<ReversiPlayerResult> results = ReversiRules.GetPlayerResults(
                ReversiTestHelper.CreateBoard("0011.2"),
                playerCount: 3,
                new ReversiRuleOptions(lessWin: true)
            );

            CollectionAssert.AreEqual(
                new[] { 2, 2, 1 },
                results.Select(result => result.StoneCount)
            );
            CollectionAssert.AreEqual(new[] { 2, 2, 1 }, results.Select(result => result.Rank));
        }

        // 全員が打てる盤面なら始められる
        [Test]
        public void CheckStart_CanStart_WhenEveryPlayerCanMove()
        {
            ReversiStartCheck startCheck = ReversiRules.CheckStart(
                ReversiTestHelper.CreateStandardBoard(),
                playerCount: 2
            );
            Assert.IsTrue(startCheck.CanStart);
            Assert.AreEqual(ReversiStartError.None, startCheck.Error);
            CollectionAssert.IsEmpty(startCheck.PlayersWithoutMove);
        }

        [TestCase(1)]
        [TestCase(0)]
        public void CheckStart_ReturnsInvalidPlayerCount_WhenPlayerCountIsLessThanTwo(
            int playerCount
        )
        {
            ReversiStartCheck startCheck = ReversiRules.CheckStart(
                ReversiTestHelper.CreateStandardBoard(),
                playerCount
            );
            Assert.IsFalse(startCheck.CanStart);
            Assert.AreEqual(ReversiStartError.InvalidPlayerCount, startCheck.Error);
        }

        // 人数を超える番号の石がある場合は、打てるかより先に弾く
        [Test]
        public void CheckStart_ReturnsInvalidStone_WhenStoneIsOutOfPlayerCount()
        {
            ReversiStartCheck startCheck = ReversiRules.CheckStart(
                ReversiTestHelper.CreateBoard("....", ".012", ".10.", "...."),
                playerCount: 2
            );
            Assert.AreEqual(ReversiStartError.InvalidStone, startCheck.Error);
        }

        // 石が1つもないプレイヤーも、打てないプレイヤーとして返す
        [Test]
        public void CheckStart_ReturnsPlayersWithoutMove_WhenSomePlayersCannotMove()
        {
            ReversiStartCheck startCheck = ReversiRules.CheckStart(
                CreateSmallBoard(),
                playerCount: 4
            );
            Assert.AreEqual(ReversiStartError.PlayerCannotMove, startCheck.Error);
            CollectionAssert.AreEqual(new[] { 2, 3 }, startCheck.PlayersWithoutMove);
        }

        // 石はあっても、挟める位置がなければ始められない
        [Test]
        public void CheckStart_ReturnsPlayerCannotMove_WhenStonesCannotBeSandwiched()
        {
            ReversiStartCheck startCheck = ReversiRules.CheckStart(
                ReversiTestHelper.CreateBoard("01.."),
                playerCount: 2
            );
            Assert.AreEqual(ReversiStartError.PlayerCannotMove, startCheck.Error);
            CollectionAssert.AreEqual(new[] { 1 }, startCheck.PlayersWithoutMove);
        }
    }
}
